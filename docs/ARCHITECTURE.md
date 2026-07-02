# Mirror's Edge Tweaks — How It Works

This document explains how the MirrorsEdgeTweaks (MET) codebase is organized and how it
manipulates the game, aimed at someone who wants to modify or port the tool — in
particular, at running/adapting it for the **Steam Deck (SteamOS / Arch Linux)**.

## 1. What the tool does

MET is a companion app for **Mirror's Edge (2008)**, built on Unreal Engine 3. It does not
modify game logic by hand — it patches the game's own compiled files (its `.exe` and its
UE3 `.u` script packages) and its `.ini` config files to unlock/adjust settings that are
otherwise hardcoded or hidden. See [README.md](../README.md) for the full feature list
(FOV, aspect ratio, developer console, keybinds, PhysX cloth tuning, audio backend swap,
etc.).

## 2. Tech stack

- **Language/runtime**: C#, `.NET 10.0`, target framework `net10.0-windows`
  ([MirrorsEdgeTweaks.csproj](../MirrorsEdgeTweaks/MirrorsEdgeTweaks.csproj)).
- **UI**: WPF (`UseWPF=true`) + WinForms (`UseWindowsForms=true`, used only for the folder
  picker dialog). Both are **Windows-only UI frameworks** — this is the main blocker for a
  native Linux build (see §6).
- **MVVM**: `CommunityToolkit.Mvvm` for view models, `Microsoft.Xaml.Behaviors.Wpf` for
  XAML behaviors, `MaterialDesignThemes` for styling.
- **DI**: `Microsoft.Extensions.DependencyInjection`, wired up in
  [App.xaml.cs](../MirrorsEdgeTweaks/App.xaml.cs).
- **Unreal Engine package I/O**: `Eliot.UELib` (reads/writes `.u` package files) +
  `NativeSharpLzo` (LZO decompression for compressed UE3 packages).

## 3. Project layout

```
MirrorsEdgeTweaks/
├── App.xaml(.cs)          # DI container setup, app entry point
├── MainWindow.xaml(.cs)   # Main window / tab shell
├── Models/                # GameConfiguration — the in-memory record of paths/state
├── ViewModels/            # One VM per feature tab (Graphics, Audio, Keybinds, Console, ...)
├── Services/              # Business logic — see §4/§5 below
├── Helpers/               # Static patchers, pattern scanners, calculators, static data tables
├── Versions/              # Embedded JSON: per-game-version byte offsets/signatures
└── Behaviors/             # WPF XAML behaviors
MirrorsEdgeTweaks.Tests/   # xUnit-style tests for the pure-logic Services (no WPF)
```

The codebase is intentionally split so that most **patching logic lives outside WPF** (in
`Services`/`Helpers`), only referencing `System.Windows` at the edges (dialogs, dispatcher).
That separation is what makes a headless/CLI or cross-platform frontend plausible — see §6.

## 4. How the app finds and touches the game

There are two independent sets of files MET edits, discovered via two different paths:

### a) The game installation directory (user-selected)

There is **no automatic detection** of the install directory — no registry probing, no
Steam `libraryfolders.vdf` parsing. The user manually browses to the folder (e.g.
`.../steamapps/common/mirrors edge`) via
[FolderPickerService.cs](../MirrorsEdgeTweaks/Services/FolderPickerService.cs) (wraps
WinForms `FolderBrowserDialog`); validity is just checked by confirming
`TdGame\CookedPC\Engine.u` and `TdGame\CookedPC\TdGame.u` exist under it
([PackageService.cs:34-38](../MirrorsEdgeTweaks/Services/PackageService.cs)). This path is stored in
`GameConfiguration.GameDirectoryPath` ([Models/GameConfiguration.cs](../MirrorsEdgeTweaks/Models/GameConfiguration.cs))
and persisted to `metweaksconfig.ini` next to the executable via
[SettingsStore.cs](../MirrorsEdgeTweaks/Services/SettingsStore.cs).

From that root, MET derives:
- `MirrorsEdge.exe` — patched directly for engine-level fixes (see §5b).
- `TdGame/CookedPC/Engine.u`, `TdGame/CookedPC/TdGame.u`,
  `TdGame/CookedPC/MirrorsEdgeConsole.u` — the UE3 script packages, loaded/patched via
  UELib (see [GameDataService.cs:90-94](../MirrorsEdgeTweaks/Services/GameDataService.cs)).
- `Binaries/soft_oal.dll` — presence indicates the OpenAL Soft backend is installed
  ([AudioSettingsViewModel.cs:73-75](../MirrorsEdgeTweaks/ViewModels/AudioSettingsViewModel.cs)).

### b) The user config directory (Windows "My Documents")

Like most UE3 games, Mirror's Edge stores its own runtime `.ini` files (graphics settings,
input bindings) under the OS's Documents folder, not the install folder:

```
%USERPROFILE%\Documents\EA Games\Mirror's Edge\TdGame\Config\TdEngine.ini
%USERPROFILE%\Documents\EA Games\Mirror's Edge\TdGame\Config\TdInput.ini
```

MET resolves this with `Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)`
— see [GameDataService.cs:356-357](../MirrorsEdgeTweaks/Services/GameDataService.cs) and
[AudioSettingsViewModel.cs:44-45](../MirrorsEdgeTweaks/ViewModels/AudioSettingsViewModel.cs).
This is a **plain .NET API call**, not a Win32 registry/shell call, but on real Windows it
resolves to the real Documents folder. This matters a lot for Proton (§6).

[GraphicsSettingsService.cs](../MirrorsEdgeTweaks/Services/GraphicsSettingsService.cs)
does simple line-based read/modify/write of these `.ini` files (find `key=`, replace the
line, or append if missing) — no registry involved.

## 5. The patching machinery

### a) UE3 package patching (`.u` files)

- [UePackageLocator.cs](../MirrorsEdgeTweaks/Services/UePackageLocator.cs) uses UELib to
  load `Engine.u`/`TdGame.u` headers and, for a given class/function name, deserializes its
  UE3 bytecode to locate constants (e.g. FOV floats, aspect-ratio math) by pattern —
  independent of exact byte offsets, so it survives most re-releases.
- [OffsetFinderService.cs](../MirrorsEdgeTweaks/Services/OffsetFinderService.cs) turns
  those findings into byte offsets, cached per game version.
- [PackageService.cs](../MirrorsEdgeTweaks/Services/PackageService.cs) /
  [PackageSplicer.cs](../MirrorsEdgeTweaks/Services/PackageSplicer.cs) /
  [BytecodeBuilder.cs](../MirrorsEdgeTweaks/Services/BytecodeBuilder.cs) /
  [DecompressionService.cs](../MirrorsEdgeTweaks/Services/DecompressionService.cs) handle
  reading, LZO-decompressing, editing, and rewriting the actual package bytes.
- [Versions/*.json](../MirrorsEdgeTweaks/Versions) (embedded resources) hold per-version
  signature tables consumed by
  [TdGameVersionCatalog.cs](../MirrorsEdgeTweaks/Helpers/TdGameVersionCatalog.cs) and
  [VersionAddressTable.cs](../MirrorsEdgeTweaks/Helpers/VersionAddressTable.cs), so the same
  patch logic works across the `1.0.0.0` base game and the `1.1.0.0` DLC executable.

### b) Executable (`MirrorsEdge.exe`) patching

Several `Helpers/*Patcher.cs` classes do raw byte-pattern search-and-replace on the PE
executable itself — e.g.
[ExePatcher.cs](../MirrorsEdgeTweaks/Helpers/ExePatcher.cs) flips a single conditional jump
opcode (`JNE 0x75` → `JMP 0xEB`) at a pattern-matched offset to fix a render-target bug.
Similarly: [PhysXTimingPatcher.cs](../MirrorsEdgeTweaks/Helpers/PhysXTimingPatcher.cs),
[UniformSensitivityPatcher.cs](../MirrorsEdgeTweaks/Helpers/UniformSensitivityPatcher.cs),
[GamepadButtonPatcher.cs](../MirrorsEdgeTweaks/Helpers/GamepadButtonPatcher.cs),
[MultiFontScalePatcher.cs](../MirrorsEdgeTweaks/Helpers/MultiFontScalePatcher.cs),
[CursorScalePatcher.cs](../MirrorsEdgeTweaks/Helpers/CursorScalePatcher.cs),
[SupersamplePatchHelper.cs](../MirrorsEdgeTweaks/Helpers/SupersamplePatchHelper.cs),
[LoggingPatchHelper.cs](../MirrorsEdgeTweaks/Helpers/LoggingPatchHelper.cs),
[MultiInstancePatchHelper.cs](../MirrorsEdgeTweaks/Helpers/MultiInstancePatchHelper.cs),
[AmbiguousBypassPatchHelper.cs](../MirrorsEdgeTweaks/Helpers/AmbiguousBypassPatchHelper.cs),
[ConfigUnlockHelper.cs](../MirrorsEdgeTweaks/Helpers/ConfigUnlockHelper.cs),
[CommandLineUnlockHelper.cs](../MirrorsEdgeTweaks/Helpers/CommandLineUnlockHelper.cs),
[SetCommandPatchHelper.cs](../MirrorsEdgeTweaks/Helpers/SetCommandPatchHelper.cs),
[ExecFlagPatcher.cs](../MirrorsEdgeTweaks/Helpers/ExecFlagPatcher.cs).

All of these share the pattern in
[PatternHelper.cs](../MirrorsEdgeTweaks/Helpers/PatternHelper.cs) (byte-signature scanning)
and [PatchUtility.cs](../MirrorsEdgeTweaks/Helpers/PatchUtility.cs) (safe file write that
preserves read-only/attribute state). Because this is **pure byte-array manipulation on a
file** (`File.ReadAllBytes` / `File.WriteAllBytes`), it has no dependency on the OS the game
actually runs on — the exe is edited as data, whether it will later run under Windows or
under Proton/Wine.

### c) Windows Registry (language switching)

[LanguageSettingsViewModel.cs:153-154,356-369](../MirrorsEdgeTweaks/ViewModels/LanguageSettingsViewModel.cs)
writes `Language`/`Locale` values under
`HKLM\SOFTWARE\WOW6432Node\EA Games\Mirror's Edge` via `Microsoft.Win32.Registry.LocalMachine`
to switch the game's language — the UI explicitly warns this "requires administrator
privileges" ([LanguageSettingsViewModel.cs:222](../MirrorsEdgeTweaks/ViewModels/LanguageSettingsViewModel.cs)).
This is the **one place** MET touches the registry rather than a file.

### d) Process/EA-App-license edge cases

- [GameProcessMonitor.cs:16,56](../MirrorsEdgeTweaks/Services/GameProcessMonitor.cs) polls
  `Process.GetProcessesByName("MirrorsEdge")` every 1.5s (WPF `DispatcherTimer`) to detect
  "game running" and lock parts of the UI while it's active.
- [OoaService.cs](../MirrorsEdgeTweaks/Services/OoaService.cs) is a niche path only for the
  EA App/Game-Pass build: it reads an AES-encrypted `.dlf` license file from
  `%ProgramData%\Electronic Arts\EA Services\License\` to decrypt the key needed to patch
  OOA-encrypted executables (PE section decrypt/re-encrypt, CRC32 recompute, Authenticode
  stripping). Irrelevant for the common Steam build.

### e) Small helper/UI-only pieces

- [KeybindDefinitions.cs](../MirrorsEdgeTweaks/Helpers/KeybindDefinitions.cs) — static map
  from UI textboxes to UE3 console command strings, plus WPF-`Key` → UE3 key-name table.
- [CalculationHelper.cs](../MirrorsEdgeTweaks/Helpers/CalculationHelper.cs) — FOV/aspect
  ratio/cm-360 math, **plus a Win32 P/Invoke block** (`user32.dll`:
  `EnumDisplaySettings`/`EnumDisplayDevices`, lines ~375-394) used to enumerate display
  modes for the resolution picker.
- [OoaService.cs](../MirrorsEdgeTweaks/Services/OoaService.cs) — reads/writes under
  `Environment.SpecialFolder.CommonApplicationData` (`%ProgramData%`).
- [DownloadService.cs](../MirrorsEdgeTweaks/Services/DownloadService.cs) /
  [DownloadUrls.cs](../MirrorsEdgeTweaks/Helpers/DownloadUrls.cs) — fetches optional runtime
  assets (Tweaks Scripts package, OpenAL Soft DLLs) as ZIPs from GitHub Releases
  (`releases/download/runtime-assets/...`) and extracts them into the game folder.
- [GameLauncherService.cs](../MirrorsEdgeTweaks/Services/GameLauncherService.cs) — launches
  `MirrorsEdge.exe` with `Process.Start`, falling back to `UseShellExecute=true`, then to
  spawning `cmd.exe /c start ...` if both fail. Also fingerprints the Steam build by exact
  file size (`31946072` bytes) to warn if launching outside Steam might not work (DRM ticket).

## 6. Steam Deck / SteamOS considerations

The Steam Deck runs games through **Proton** (Wine-based Windows compatibility layer), not
natively. Two very different approaches exist for using MET there — worth deciding between
before investing in code changes:

### Option A — Run MET itself under Wine/Proton (no code changes)
Since MET is a `.NET 10` **Windows** WPF app (`net10.0-windows`, `UseWPF`, `UseWindowsForms`),
it cannot run natively on Linux as-is. But it may well run *unmodified* inside a Wine
prefix (Proton, or a separate `protontricks`/`bottles`/plain Wine prefix with a
`dotnet10` runtime installed), the same way many Windows-only utilities run on the Deck:
- The `Environment.SpecialFolder.MyDocuments` calls (§4b) resolve fine inside Wine — they
  point at `<prefix>/drive_c/users/<user>/Documents`, which is exactly where Proton also
  places `EA Games/Mirror's Edge/...` for the game itself, **as long as MET runs inside the
  *same* Wine prefix as the game** — this is the critical operational requirement.
  Practically it means running MET via Steam as a "non-Steam game" using the same Proton
  prefix as the Mirror's Edge Steam entry, or launching it with `STEAM_COMPAT_DATA_PATH`/
  `WINEPREFIX` pointed at the game's existing `compatdata/<appid>/pfx` folder — otherwise MET
  will read/write a *different*, empty prefix's Documents folder and never see the game's
  real `TdEngine.ini`/`TdInput.ini`.
- `user32.dll` (`CalculationHelper.cs` display enumeration), the WinForms folder picker,
  and the `cmd.exe` launch fallback in `GameLauncherService.cs` (`cmd.exe` ships with Wine)
  all exist under Wine, so they should function, if with different/virtualized
  display-mode results than a real Windows box.
- The Windows Registry write for language switching
  (`LanguageSettingsViewModel.cs:356-369`) hits Wine's own emulated registry (a set of files
  inside the prefix), so it works, but the "requires administrator privileges" UAC prompt
  has no real meaning under Wine — expect it to just succeed silently.
- `GameProcessMonitor.cs`'s `Process.GetProcessesByName("MirrorsEdge")` (§4d above) queries
  **host** processes via .NET, not the Windows process list inside the Wine prefix. If MET
  itself is also running inside that same Wine prefix, Wine's own process emulation should
  make this resolve correctly (both MET and the game appear as processes *inside* the
  prefix); this is one of the first things worth validating empirically on a Deck, since a
  false negative here just disables the "game is running" UI lock — not fatal, but worth
  knowing about.
- All the actual game patching (§5) is byte-level `File.ReadAllBytes`/`WriteAllBytes` work
  against `.exe`/`.u`/`.ini` files under the chosen game directory — this is entirely
  filesystem-driven and has **no Windows-API dependency**, so patched files work identically
  whether patched from Windows, from Wine on the Deck, or in principle from a Linux-native
  reimplementation. NTFS-style read-only attribute toggling used around some of these writes
  (`FileService.cs:108-124` and throughout `GraphicsSettingsService.cs`) is emulated by Wine
  on top of the Linux filesystem and generally works, but is a reasonable first place to look
  if a config write ever silently fails to take effect.
- The exe/version fingerprinting (`SteamMirrorsEdgeExeSize`, `Versions/*.json` byte
  signatures) is unaffected by OS — Proton runs the same Windows binary as native Windows.

This is the lowest-effort path: no source changes, just correct prefix/path plumbing. The
CHANGELOG already references Steam Deck explicitly
([CHANGELOG.md:33](../CHANGELOG.md)) — the render-target/white-screen patch was called out
as fixing Steam Deck native-resolution play, implying the game itself (not necessarily MET)
has already been validated running under Proton on Deck.

### Option B — Adapt MET into a cross-platform / Linux-native tool
This is a much larger undertaking. It would require:
1. Replacing the WPF/WinForms UI layer with a cross-platform UI (Avalonia is the closest
   drop-in for WPF/MVVM/XAML patterns) or a CLI. `MainWindow.xaml`, `App.xaml`, all
   `Behaviors/`, and the MaterialDesignThemes styling would need to be ported or dropped.
2. Replacing `FolderPickerService.cs`'s WinForms dialog with a cross-platform equivalent
   (Avalonia's own dialog API, or a CLI path argument).
3. Replacing the `user32.dll` P/Invoke in `CalculationHelper.cs` with a cross-platform
   display-enumeration approach (or just drop display auto-detection and let the user type
   a resolution).
4. Changing `GameDataService`/`AudioSettingsViewModel`'s Documents-folder resolution to
   account for the Linux/Proton path layout when *not* running inside the same Wine prefix
   — i.e. resolving `~/.steam/steam/steamapps/compatdata/<appid>/pfx/drive_c/users/steamuser/Documents/EA Games/Mirror's Edge/...`
   directly, rather than relying on `Environment.SpecialFolder.MyDocuments` (which only
   resolves correctly for the *current* Linux user's home directory, not into a separate
   Windows prefix).
5. Retargeting the `.csproj` to a non-`-windows` TFM (e.g. `net10.0`) and dropping
   `UseWPF`/`UseWindowsForms`.
6. `GameLauncherService`'s `cmd.exe` fallback and `Process.Start` on a `.exe` would need to
   instead invoke Proton/Wine to launch the game (e.g. shelling out to
   `steam steam://rungameid/<appid>` or invoking the Proton wrapper directly).
7. `GameProcessMonitor.cs`'s name-based process polling would need to check for the game's
   Wine/Proton process instead of a native Linux process.
8. **`NativeSharpLzo`** (csproj:39, used for `.u` package LZO decompression) is a NuGet
   wrapper that most likely bundles a **native Windows-compiled DLL**. Confirm whether it
   ships a Linux `.so` build before assuming the UELib/decompression layer is truly
   drop-in for Option B — if not, it's the one piece of "pure .NET" patching logic (§5a)
   that would actually need a native-library swap or a managed LZO reimplementation.

Aside from the `NativeSharpLzo` caveat above, the UELib package-reading layer and all of the
byte-pattern exe/`.u` patchers (§5) are pure .NET/file-I/O and would need **no changes** for
Option B. The rewrite work is otherwise concentrated in the UI shell and the handful of
Windows-path/Win32-API/registry call sites listed above.

### Practical recommendation
Given the scope difference, Option A (run the existing app under Proton/Wine, pointed at
the game's own compatdata prefix) is almost certainly the practical starting point, and may
require zero source changes — only verifying `.NET 10` runs under the Deck's Wine/Proton
version and wiring up the shared prefix. Option B only makes sense if the goal is a fully
native Linux/Deck-distributed tool.

## 7. Tests

[MirrorsEdgeTweaks.Tests/](../MirrorsEdgeTweaks.Tests) covers the OS-independent logic in
isolation (no WPF dependency, so they already run fine on Linux under `dotnet test` with the
right SDK): `SettingsStoreTests.cs`, `GraphicsSettingsServiceTests.cs`,
`AppSettingsServiceTests.cs`, `KeybindDefinitionsTests.cs`, `TdGameVersionCatalogTests.cs`.
This is a good indicator of which parts of the codebase are already portable versus tied to
the Windows UI layer.
