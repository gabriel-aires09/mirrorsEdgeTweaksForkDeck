# Packaging MET for apt / dnf / pacman and Publishing a GitHub Release

This is a step-by-step guide for producing installable packages for the
three major Linux package managers — `.deb` (apt, Debian/Ubuntu/Mint/Pop!_OS),
`.rpm` (dnf, Fedora/RHEL/openSUSE), and `.pkg.tar.zst` (pacman, Arch/Manjaro/
EndeavourOS) — from the Avalonia build described in
[AVALONIA_PORT.md](AVALONIA_PORT.md), and attaching all of them plus a source
archive to a GitHub Release.

None of the packaging tools below (`dpkg-deb`, `rpmbuild`, `makepkg`) are
installed in every environment by default — install notes are called out per
section. This document assumes you're building on a Linux machine (a real
one, a VM, or per-distro Docker containers — see the "Building all three
without three machines" note near the end).

## 0. Important caveat: this is "download and install a file," not "add a repo"

`apt install mirrorsedgetweaks`, `dnf install mirrorsedgetweaks`, and
`pacman -S mirrorsedgetweaks` — where the package manager fetches the
package *by name* from a configured repository — only work if the package is
published to a repo those tools already know about (Ubuntu's archive, a PPA,
Fedora's repos, COPR, the official Arch repos, or the AUR). Getting into any
of those is a separate, much larger undertaking (sponsorship/review
processes, ongoing maintenance commitments, etc.) and isn't what this guide
sets up.

What this guide produces is a package **file** attached to a GitHub Release
that a user downloads and installs locally — which for all three of these
package managers is still done with the real `apt`/`dnf`/`pacman` command
(not a separate installer), e.g.:

```bash
# apt (Debian/Ubuntu) - after downloading the .deb from the Release page
sudo apt install ./mirrorsedgetweaks_4.4.2_amd64.deb

# dnf (Fedora) - after downloading the .rpm
sudo dnf install ./mirrorsedgetweaks-4.4.2-1.x86_64.rpm

# pacman (Arch) - after downloading the .pkg.tar.zst
sudo pacman -U ./mirrorsedgetweaks-4.4.2-1-x86_64.pkg.tar.zst
```

This is exactly how most third-party Linux software (Discord, Slack, VS
Code, etc.) distributes outside their native package manager's repos — a
downloaded package file installed with the native tool, which correctly
registers it, resolves dependencies, and lets `apt`/`dnf`/`pacman` manage
uninstall/upgrade going forward. If you later want the friendlier "just
`apt install` by name" experience, see the "Later: real repos" note at the
end.

## 1. Build the self-contained publish output (shared by all three packages)

All three package formats wrap the same publish output — build it once:

```bash
cd MirrorsEdgeTweaks
dotnet publish MirrorsEdgeTweaks.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o ./publish
```

This produces `./publish/MirrorsEdgeTweaks` (and a `.pdb`, which you don't
need to package — see the `.gitignore`/exclude notes below). Confirm it's
executable:

```bash
chmod +x ./publish/MirrorsEdgeTweaks
```

If you also want an Arch/Fedora **arm64** build (e.g. for Fedora/Arch on a
Raspberry Pi or ARM laptop), repeat with `-r linux-arm64 -o ./publish-arm64`
— `NativeSharpLzo`'s package ships that RID too (see
[AVALONIA_PORT.md §1](AVALONIA_PORT.md)). Everything below assumes `x86_64`/
`amd64`; do the same steps a second time with the arm64 output for an arm64
package if you need one.

## 2. Building the `.deb` (apt)

### Prerequisites

`dpkg-deb` — almost always already installed on any Debian-family system
(part of `dpkg`). If missing: `sudo apt install dpkg-dev`.

### Step by step

1. Create the package's directory skeleton (this mirrors the root filesystem
   layout the package will install into):

   ```bash
   mkdir -p pkg-deb/mirrorsedgetweaks/DEBIAN
   mkdir -p pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks
   mkdir -p pkg-deb/mirrorsedgetweaks/usr/bin
   mkdir -p pkg-deb/mirrorsedgetweaks/usr/share/applications
   mkdir -p pkg-deb/mirrorsedgetweaks/usr/share/icons/hicolor/256x256/apps
   ```

2. Copy the published binary in and symlink it onto `PATH`:

   ```bash
   cp publish/MirrorsEdgeTweaks pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks/
   chmod +x pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks/MirrorsEdgeTweaks
   ln -s /usr/lib/mirrorsedgetweaks/MirrorsEdgeTweaks \
         pkg-deb/mirrorsedgetweaks/usr/bin/mirrorsedgetweaks
   ```

3. Write `pkg-deb/mirrorsedgetweaks/DEBIAN/control` (the package manifest —
   version must match the one you're tagging the GitHub Release with):

   ```
   Package: mirrorsedgetweaks
   Version: 4.4.2
   Section: games
   Priority: optional
   Architecture: amd64
   Maintainer: Gabriel Aires <aires514@gmail.com>
   Description: Companion tweaks tool for Mirror's Edge (2008)
    Unlocks/adjusts FOV, aspect ratio, developer console, keybinds,
    PhysX cloth tuning, audio backend, and other settings for Mirror's Edge
    by patching the game's own compiled files and config.
   ```

   Note the single leading space before "Unlocks..." on the description's
   continuation line — required by the Debian control file format.

4. (Optional but recommended) add a desktop entry so the app shows up in app
   launchers/menus, at
   `pkg-deb/mirrorsedgetweaks/usr/share/applications/mirrorsedgetweaks.desktop`:

   ```
   [Desktop Entry]
   Type=Application
   Name=Mirror's Edge Tweaks
   Comment=Companion tweaks tool for Mirror's Edge (2008)
   Exec=/usr/bin/mirrorsedgetweaks
   Icon=mirrorsedgetweaks
   Terminal=false
   Categories=Game;Utility;
   ```

   For the `Icon=mirrorsedgetweaks` line to actually show an icon, convert
   `Icon.ico` to a `256x256` PNG (e.g. via GIMP, or `magick convert Icon.ico
   -resize 256x256 mirrorsedgetweaks.png` if ImageMagick is installed) and
   place it at
   `pkg-deb/mirrorsedgetweaks/usr/share/icons/hicolor/256x256/apps/mirrorsedgetweaks.png`.

5. Build the `.deb`:

   ```bash
   dpkg-deb --build --root-owner-group \
     pkg-deb/mirrorsedgetweaks \
     mirrorsedgetweaks_4.4.2_amd64.deb
   ```

6. Sanity-check it before uploading anywhere:

   ```bash
   dpkg-deb --info mirrorsedgetweaks_4.4.2_amd64.deb
   dpkg-deb --contents mirrorsedgetweaks_4.4.2_amd64.deb
   ```

## 3. Building the `.rpm` (dnf)

### Prerequisites

```bash
sudo dnf install rpm-build rpmdevtools
```

(On a non-Fedora machine cross-building an `.rpm`, install the equivalent
`rpm`/`rpmbuild` package for your distro, or use a Fedora container — see
the note at the end.)

### Step by step

1. Set up the standard RPM build tree (this creates
   `~/rpmbuild/{SPECS,SOURCES,BUILD,RPMS,SRPMS}`):

   ```bash
   rpmdev-setuptree
   ```

2. RPM builds from a source tarball, not a loose directory — package the
   publish output into one, named `<name>-<version>.tar.gz`:

   ```bash
   mkdir -p mirrorsedgetweaks-4.4.2
   cp publish/MirrorsEdgeTweaks mirrorsedgetweaks-4.4.2/
   tar czf ~/rpmbuild/SOURCES/mirrorsedgetweaks-4.4.2.tar.gz mirrorsedgetweaks-4.4.2
   ```

3. Write the spec file at `~/rpmbuild/SPECS/mirrorsedgetweaks.spec`:

   ```spec
   Name:           mirrorsedgetweaks
   Version:        4.4.2
   Release:        1%{?dist}
   Summary:        Companion tweaks tool for Mirror's Edge (2008)
   License:        MIT
   URL:            https://github.com/<your-user>/MirrorsEdgeTweaks
   Source0:        %{name}-%{version}.tar.gz
   ExclusiveArch:  x86_64

   %description
   Unlocks/adjusts FOV, aspect ratio, developer console, keybinds,
   PhysX cloth tuning, audio backend, and other settings for Mirror's Edge
   by patching the game's own compiled files and config.

   %prep
   %setup -q

   %build
   # Nothing to build - the binary is already compiled (self-contained publish).

   %install
   mkdir -p %{buildroot}/usr/lib/%{name}
   mkdir -p %{buildroot}/usr/bin
   install -m 0755 MirrorsEdgeTweaks %{buildroot}/usr/lib/%{name}/MirrorsEdgeTweaks
   ln -s /usr/lib/%{name}/MirrorsEdgeTweaks %{buildroot}/usr/bin/mirrorsedgetweaks

   %files
   /usr/lib/%{name}/MirrorsEdgeTweaks
   /usr/bin/mirrorsedgetweaks

   %changelog
   * Mon Jan 01 2026 Gabriel Aires <aires514@gmail.com> - 4.4.2-1
   - Initial packaged release
   ```

   Replace `License:` with whatever's actually in this repo's `LICENSE` file,
   and update the changelog entry's date/version each release. Adjust
   `Source0`'s expected internal folder name (`%{name}-%{version}`) to match
   whatever you named the folder inside the tarball in step 2.

4. Build it:

   ```bash
   rpmbuild -bb ~/rpmbuild/SPECS/mirrorsedgetweaks.spec
   ```

   The finished package lands at
   `~/rpmbuild/RPMS/x86_64/mirrorsedgetweaks-4.4.2-1.<dist>.x86_64.rpm` (the
   `<dist>` tag, e.g. `fc41`, comes from whatever Fedora/RHEL version you
   built on — this is normal and expected, just note the exact filename it
   produces when you upload it).

5. Sanity-check it:

   ```bash
   rpm -qip ~/rpmbuild/RPMS/x86_64/mirrorsedgetweaks-4.4.2-1.*.x86_64.rpm
   rpm -qlp ~/rpmbuild/RPMS/x86_64/mirrorsedgetweaks-4.4.2-1.*.x86_64.rpm
   ```

## 4. Building the `.pkg.tar.zst` (pacman)

### Prerequisites

```bash
sudo pacman -S base-devel
```

(`base-devel` includes `makepkg`, the standard Arch package-build tool.)

**Important**: `makepkg` refuses to run as root by default, and Arch's own
tooling generally assumes you're building as a normal (non-root) user with
`sudo` available for the install step — plan your build environment
accordingly (a normal user account on Arch, or in a container, add a
non-root user first).

### Step by step

1. Create a build directory and a `PKGBUILD` file inside it:

   ```bash
   mkdir mirrorsedgetweaks-pkgbuild && cd mirrorsedgetweaks-pkgbuild
   ```

2. Write `PKGBUILD`:

   ```bash
   pkgname=mirrorsedgetweaks
   pkgver=4.4.2
   pkgrel=1
   pkgdesc="Companion tweaks tool for Mirror's Edge (2008)"
   arch=('x86_64')
   url="https://github.com/<your-user>/MirrorsEdgeTweaks"
   license=('MIT')
   source=("MirrorsEdgeTweaks::https://github.com/<your-user>/MirrorsEdgeTweaks/releases/download/v${pkgver}/MirrorsEdgeTweaks-linux-x64")
   sha256sums=('SKIP')  # replace with the real sha256sum of the release asset - see step 3

   package() {
       install -Dm755 "${srcdir}/MirrorsEdgeTweaks" \
           "${pkgdir}/usr/lib/${pkgname}/MirrorsEdgeTweaks"
       install -d "${pkgdir}/usr/bin"
       ln -s "/usr/lib/${pkgname}/MirrorsEdgeTweaks" \
           "${pkgdir}/usr/bin/mirrorsedgetweaks"
   }
   ```

   This version of the `PKGBUILD` downloads the binary from a GitHub Release
   URL directly (the idiomatic Arch approach — `source=()` arrays normally
   point at a real download URL, not a local file). Adjust the release asset
   filename/URL to match whatever you actually name the uploaded binary in
   step 6 below. Alternatively, for local/offline building instead of
   downloading, use a local file path in `source=()` and skip the checksum
   step (`sha256sums=('SKIP')` already does this, but that's not recommended
   for anything you publish for others to build from).

3. Once you know the real download URL (after uploading to the GitHub
   Release — see §5), compute and fill in the real checksum instead of
   `SKIP`:

   ```bash
   sha256sum publish/MirrorsEdgeTweaks
   ```

4. Build the package:

   ```bash
   makepkg -f
   ```

   This produces `mirrorsedgetweaks-4.4.2-1-x86_64.pkg.tar.zst` in the same
   directory.

5. Sanity-check it:

   ```bash
   pacman -Qip mirrorsedgetweaks-4.4.2-1-x86_64.pkg.tar.zst
   ```

### Alternative: publish to the AUR instead of attaching a binary package

The more idiomatic way to distribute to pacman users is the **AUR** (Arch
User Repository), via a `-bin` package (e.g. `mirrorsedgetweaks-bin`) whose
`PKGBUILD` downloads and installs the release binary, similar to the
`PKGBUILD` above. This lets users install with `yay -S mirrorsedgetweaks-bin`
or `paru -S mirrorsedgetweaks-bin` (AUR helpers) instead of manually
downloading a `.pkg.tar.zst`. This requires an AUR account and pushing the
`PKGBUILD` to a `ssh://aur@aur.archlinux.org/mirrorsedgetweaks-bin.git`
repo — see the [AUR submission guidelines](https://wiki.archlinux.org/title/AUR_submission_guidelines)
if you want to go this route later; it's optional and separate from
attaching the `.pkg.tar.zst` to the GitHub Release.

## 5. Creating the GitHub Release with all artifacts

1. Tag the commit you're releasing:

   ```bash
   git tag v4.4.2
   git push origin v4.4.2
   ```

2. Create a source code archive (GitHub auto-generates one from the tag, but
   if you want a hand-picked one that excludes build artifacts):

   ```bash
   git archive --format=tar.gz --prefix=MirrorsEdgeTweaks-4.4.2/ \
     -o MirrorsEdgeTweaks-4.4.2-source.tar.gz v4.4.2
   ```

3. Using the [`gh` CLI](https://cli.github.com/) (install via your distro's
   package manager, e.g. `sudo apt install gh` / `sudo dnf install gh` /
   `sudo pacman -S github-cli`), create the release and upload every
   artifact in one command:

   ```bash
   gh release create v4.4.2 \
     mirrorsedgetweaks_4.4.2_amd64.deb \
     ~/rpmbuild/RPMS/x86_64/mirrorsedgetweaks-4.4.2-1.*.x86_64.rpm \
     mirrorsedgetweaks-pkgbuild/mirrorsedgetweaks-4.4.2-1-x86_64.pkg.tar.zst \
     MirrorsEdgeTweaks-4.4.2-source.tar.gz \
     --title "v4.4.2" \
     --notes "See CHANGELOG.md for details."
   ```

   Without `gh`, do the same thing manually via the GitHub web UI:
   Releases → Draft a new release → pick the `v4.4.2` tag → drag all four
   files into the assets area → Publish release.

4. Double-check the uploaded filenames match exactly what any `PKGBUILD`
   `source=()` URL or install instructions reference — GitHub Release asset
   URLs are of the form
   `https://github.com/<user>/<repo>/releases/download/<tag>/<filename>`,
   and a typo here is the single most common thing that breaks a `PKGBUILD`
   or a doc's install command after the fact.

## 6. What to tell end users (README / release notes)

```markdown
## Installation

Download the package for your distro from the
[latest release](https://github.com/<your-user>/MirrorsEdgeTweaks/releases/latest),
then:

**Debian / Ubuntu / Mint / Pop!_OS (apt)**
    sudo apt install ./mirrorsedgetweaks_4.4.2_amd64.deb

**Fedora / RHEL / openSUSE (dnf)**
    sudo dnf install ./mirrorsedgetweaks-4.4.2-1.fc41.x86_64.rpm

**Arch / Manjaro / EndeavourOS (pacman)**
    sudo pacman -U ./mirrorsedgetweaks-4.4.2-1-x86_64.pkg.tar.zst
```

(Fill in the exact `.rpm` filename you actually produced — it includes the
`<dist>` tag from whichever Fedora/RHEL version built it, per §3 step 4.)

## 7. Building all three without three separate machines

You don't need a real Debian, Fedora, and Arch machine on hand — each
section's build tooling (`dpkg-deb`, `rpmbuild`, `makepkg`) only needs to run
*inside a container matching that distro*, since the actual binary being
packaged (the self-contained `dotnet publish` output from §1) is built once
and just gets copied into each container:

```bash
# .deb, from any machine with Docker
docker run --rm -v "$PWD":/work -w /work debian:bookworm \
  bash -c "apt-get update && apt-get install -y dpkg-dev && <your §2 commands>"

# .rpm
docker run --rm -v "$PWD":/work -w /work fedora:41 \
  bash -c "dnf install -y rpm-build rpmdevtools && <your §3 commands>"

# .pkg.tar.zst (needs a non-root user - see the makepkg note in §4)
docker run --rm -v "$PWD":/work -w /work archlinux:latest \
  bash -c "pacman -Sy --noconfirm base-devel && useradd -m builder && \
           chown -R builder /work && su builder -c '<your §4 commands>'"
```

This is also exactly the shape a GitHub Actions workflow for automating
this on every tag push would take — a matrix job per distro, each running in
that distro's official container image, all three uploading their artifact
to the same release via `gh release upload` or the
`softprops/action-gh-release` action. Setting up that automation is a
reasonable next step once the manual process above has been run through at
least once by hand and confirmed to work.

## 8. Automating this with GitHub Actions

This section is the CI version of §1-§5, structured as one workflow file:
`dotnet publish` runs once, its output is handed to three parallel packaging
jobs (one per distro, each in that distro's own container, mirroring §7's
Docker approach), and a final job collects all three artifacts plus a
source archive and publishes the GitHub Release. It triggers on pushing a
tag matching `v*.*.*` (e.g. `v4.4.2`), matching the `git tag`/`git push`
step from §5.1.

To use this, save the content below as
`.github/workflows/release.yml` yourself — nothing has been written to the
repo's `.github/` folder by this session, per your instruction to keep this
documentation-only.

```yaml
name: Release

on:
  push:
    tags:
      - "v*.*.*"

permissions:
  contents: write   # required for the final job to create the GitHub Release

env:
  # Strips the leading "v" from the tag (v4.4.2 -> 4.4.2) for use in
  # package filenames/version fields throughout every job below.
  VERSION: ${{ github.ref_name }}

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "10.0.x"

      - name: Publish self-contained linux-x64 build
        run: |
          dotnet publish MirrorsEdgeTweaks/MirrorsEdgeTweaks.csproj \
            -c Release -r linux-x64 --self-contained true \
            -p:PublishSingleFile=true \
            -p:IncludeNativeLibrariesForSelfExtract=true \
            -o ./publish

      - name: Strip the leading "v" from the tag into a plain version string
        run: echo "PKGVER=${VERSION#v}" >> "$GITHUB_ENV"

      - uses: actions/upload-artifact@v4
        with:
          name: linux-x64-binary
          path: publish/MirrorsEdgeTweaks

  package-deb:
    needs: build
    runs-on: ubuntu-latest
    steps:
      - uses: actions/download-artifact@v4
        with:
          name: linux-x64-binary
          path: publish

      - name: Strip the leading "v" from the tag
        run: echo "PKGVER=${VERSION#v}" >> "$GITHUB_ENV"

      - name: Build .deb
        run: |
          mkdir -p pkg-deb/mirrorsedgetweaks/DEBIAN
          mkdir -p pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks
          mkdir -p pkg-deb/mirrorsedgetweaks/usr/bin
          mkdir -p pkg-deb/mirrorsedgetweaks/usr/share/applications

          cp publish/MirrorsEdgeTweaks pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks/
          chmod +x pkg-deb/mirrorsedgetweaks/usr/lib/mirrorsedgetweaks/MirrorsEdgeTweaks
          ln -s /usr/lib/mirrorsedgetweaks/MirrorsEdgeTweaks \
                pkg-deb/mirrorsedgetweaks/usr/bin/mirrorsedgetweaks

          cat > pkg-deb/mirrorsedgetweaks/DEBIAN/control <<EOF
          Package: mirrorsedgetweaks
          Version: ${PKGVER}
          Section: games
          Priority: optional
          Architecture: amd64
          Maintainer: Gabriel Aires <aires514@gmail.com>
          Description: Companion tweaks tool for Mirror's Edge (2008)
           Unlocks/adjusts FOV, aspect ratio, developer console, keybinds,
           PhysX cloth tuning, audio backend, and other settings for Mirror's Edge
           by patching the game's own compiled files and config.
          EOF

          cat > pkg-deb/mirrorsedgetweaks/usr/share/applications/mirrorsedgetweaks.desktop <<EOF
          [Desktop Entry]
          Type=Application
          Name=Mirror's Edge Tweaks
          Comment=Companion tweaks tool for Mirror's Edge (2008)
          Exec=/usr/bin/mirrorsedgetweaks
          Icon=mirrorsedgetweaks
          Terminal=false
          Categories=Game;Utility;
          EOF

          dpkg-deb --build --root-owner-group \
            pkg-deb/mirrorsedgetweaks \
            "mirrorsedgetweaks_${PKGVER}_amd64.deb"

      - uses: actions/upload-artifact@v4
        with:
          name: deb-package
          path: mirrorsedgetweaks_*.deb

  package-rpm:
    needs: build
    runs-on: ubuntu-latest
    container: fedora:41
    steps:
      - uses: actions/download-artifact@v4
        with:
          name: linux-x64-binary
          path: publish

      - name: Install rpmbuild
        run: dnf install -y rpm-build rpmdevtools

      - name: Strip the leading "v" from the tag
        run: echo "PKGVER=${VERSION#v}" >> "$GITHUB_ENV"

      - name: Build .rpm
        run: |
          rpmdev-setuptree
          mkdir -p "mirrorsedgetweaks-${PKGVER}"
          cp publish/MirrorsEdgeTweaks "mirrorsedgetweaks-${PKGVER}/"
          tar czf ~/rpmbuild/SOURCES/"mirrorsedgetweaks-${PKGVER}.tar.gz" \
            "mirrorsedgetweaks-${PKGVER}"

          cat > ~/rpmbuild/SPECS/mirrorsedgetweaks.spec <<EOF
          Name:           mirrorsedgetweaks
          Version:        ${PKGVER}
          Release:        1%{?dist}
          Summary:        Companion tweaks tool for Mirror's Edge (2008)
          License:        MIT
          URL:            https://github.com/${{ github.repository }}
          Source0:        %{name}-%{version}.tar.gz
          ExclusiveArch:  x86_64

          %description
          Unlocks/adjusts FOV, aspect ratio, developer console, keybinds,
          PhysX cloth tuning, audio backend, and other settings for Mirror's Edge
          by patching the game's own compiled files and config.

          %prep
          %setup -q

          %build
          # Nothing to build - the binary is already compiled (self-contained publish).

          %install
          mkdir -p %{buildroot}/usr/lib/%{name}
          mkdir -p %{buildroot}/usr/bin
          install -m 0755 MirrorsEdgeTweaks %{buildroot}/usr/lib/%{name}/MirrorsEdgeTweaks
          ln -s /usr/lib/%{name}/MirrorsEdgeTweaks %{buildroot}/usr/bin/mirrorsedgetweaks

          %files
          /usr/lib/%{name}/MirrorsEdgeTweaks
          /usr/bin/mirrorsedgetweaks
          EOF

          rpmbuild -bb ~/rpmbuild/SPECS/mirrorsedgetweaks.spec
          cp ~/rpmbuild/RPMS/x86_64/*.rpm .

      - uses: actions/upload-artifact@v4
        with:
          name: rpm-package
          path: "*.rpm"

  package-pacman:
    needs: build
    runs-on: ubuntu-latest
    container: archlinux:latest
    steps:
      - uses: actions/download-artifact@v4
        with:
          name: linux-x64-binary
          path: publish

      - name: Install makepkg and create a non-root build user
        run: |
          pacman -Sy --noconfirm base-devel sudo
          useradd -m builder
          echo "builder ALL=(ALL) NOPASSWD:ALL" >> /etc/sudoers
          chown -R builder /__w

      - name: Strip the leading "v" from the tag
        run: echo "PKGVER=${VERSION#v}" >> "$GITHUB_ENV"

      - name: Build .pkg.tar.zst
        run: |
          cat > PKGBUILD <<EOF
          pkgname=mirrorsedgetweaks
          pkgver=${PKGVER}
          pkgrel=1
          pkgdesc="Companion tweaks tool for Mirror's Edge (2008)"
          arch=('x86_64')
          url="https://github.com/${{ github.repository }}"
          license=('MIT')
          source=("MirrorsEdgeTweaks::file://\$(pwd)/publish/MirrorsEdgeTweaks")
          sha256sums=('SKIP')

          package() {
              install -Dm755 "\${srcdir}/MirrorsEdgeTweaks" \\
                  "\${pkgdir}/usr/lib/\${pkgname}/MirrorsEdgeTweaks"
              install -d "\${pkgdir}/usr/bin"
              ln -s "/usr/lib/\${pkgname}/MirrorsEdgeTweaks" \\
                  "\${pkgdir}/usr/bin/mirrorsedgetweaks"
          }
          EOF
          chown builder:builder PKGBUILD
          su builder -c "makepkg -f"

      - uses: actions/upload-artifact@v4
        with:
          name: pacman-package
          path: "*.pkg.tar.zst"

  release:
    needs: [package-deb, package-rpm, package-pacman]
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0   # full history, needed for `git archive` against the tag

      - uses: actions/download-artifact@v4
        with:
          path: artifacts
          merge-multiple: true

      - name: Build source archive
        run: |
          git archive --format=tar.gz --prefix="MirrorsEdgeTweaks-${VERSION#v}/" \
            -o "artifacts/MirrorsEdgeTweaks-${VERSION#v}-source.tar.gz" "${{ github.ref_name }}"

      - name: Create GitHub Release
        uses: softprops/action-gh-release@v2
        with:
          files: artifacts/*
          generate_release_notes: true
```

Notes specific to this workflow, beyond what §1-§5 already cover:

- **`permissions: contents: write`** at the top level is required — without
  it, the default `GITHUB_TOKEN` `softprops/action-gh-release` uses can't
  create a release, and the job fails with a 403.
- **`container: fedora:41` / `container: archlinux:latest`** run that job's
  steps inside the named Docker image on the GitHub-hosted runner, rather
  than needing self-hosted Fedora/Arch machines — this is the CI equivalent
  of §7's manual `docker run` commands.
- **The pacman job's `useradd`/`sudoers` dance** exists because `makepkg`
  refuses to run as root (the same constraint noted in §4) and the
  `archlinux:latest` container runs as root by default — this creates a
  throwaway `builder` user for that one step. `chown -R builder /__w` covers
  the GitHub Actions container workspace mount path; if this ever changes
  upstream, `pwd` inside the job will tell you the actual path to chown.
  For simplicity, this job's `PKGBUILD` also switched `source=()` to a
  `file://` path to the already-downloaded artifact instead of re-fetching
  from the release (which doesn't exist yet at this point in the workflow)
  — if you also want a "real" AUR-style `PKGBUILD` that fetches from the
  published release URL for use outside CI, keep that as a **separate** file
  from the one this job generates inline.
- **`VERSION`/`PKGVER`** — `github.ref_name` on a tag push is the tag itself
  (`v4.4.2`); every job strips the leading `v` into `PKGVER` since Debian/RPM/
  pacman version fields conventionally don't include it.
- **Trigger scope**: `on: push: tags: "v*.*.*"` only runs this workflow when
  you push a tag in that shape — ordinary commits/PRs to `main` won't
  trigger a release build. Push the tag itself to fire it:
  ```bash
  git tag v4.4.2
  git push origin v4.4.2
  ```
- **Untested**: like the rest of this document, this workflow hasn't been
  run — no GitHub Actions runner was available to validate it in this
  session. Treat it as a strong starting point, not a guarantee; the first
  real run against an actual tag push is the real test, and container image
  tags (`fedora:41`, `archlinux:latest`) will need bumping over time as
  those distros release new versions.

## Later: real repos (optional, out of scope here)

If down the line you want `sudo apt install mirrorsedgetweaks` to work
without a local file (i.e., a real hosted repo apt/dnf/pacman already know
about), the respective paths are:
- **apt**: host a PPA (Ubuntu, via Launchpad) or a self-hosted APT repo
  (`reprepro`/`aptly`) that users add with `add-apt-repository`.
- **dnf**: a [COPR](https://copr.fedorainfracloud.org/) repo (Fedora's
  equivalent of a PPA) or a self-hosted DNF/YUM repo (`createrepo_c`).
- **pacman**: the AUR (per §4's note above) is the practical option for an
  independent project; a fully "official" Arch repo isn't realistically
  attainable for a third-party tool.

Each of these is a meaningfully larger, ongoing commitment (repo hosting,
signing keys, review processes) compared to attaching package files to
GitHub Releases, and isn't necessary to give users a working
`apt install`/`dnf install`/`pacman -U` experience via downloaded files as
described above.
