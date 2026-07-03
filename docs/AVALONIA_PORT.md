# Porting MET to a Cross-Platform / Linux-Native Tool (Avalonia)

This document started as a **manual porting guide** (§0-§11): before/after
snippets for every WPF/WinForms/Win32 call site that blocked a native Linux
build, expanding on [ARCHITECTURE.md §6 Option B](ARCHITECTURE.md). §1-§8
were then applied to the working tree by hand; §12-§14 document a
verification pass and a follow-up pass that fixed the resulting bugs and
finished the remaining WPF→Avalonia UI-shell port, with explicit sign-off to
edit source directly rather than stay in snippet form. As of §14, `dotnet
build` on `MirrorsEdgeTweaks.csproj` succeeds with 0 errors.

Per-file line numbers refer to the state of the code at the time each
section was written; re-check them before relying on them, since the
numbers will have drifted as later sections' changes landed.

## 0. Suggested project structure

Rather than converting `MirrorsEdgeTweaks.csproj` in place, split it:

```
MirrorsEdgeTweaks/                  # existing WPF app — untouched, keeps building on Windows
MirrorsEdgeTweaks.Core/             # NEW: Services/, Helpers/, Models/, Versions/ moved here,
                                     #      target net10.0 (no -windows), zero WPF/WinForms refs
MirrorsEdgeTweaks.Avalonia/         # NEW: App.axaml, MainWindow.axaml, ViewModels ported to
                                     #      Avalonia types, references MirrorsEdgeTweaks.Core
MirrorsEdgeTweaks.Tests/            # existing — retarget to reference Core project instead
```

This keeps the Windows WPF build alive (Option A users are unaffected) while
the Avalonia build (Option B) grows alongside it. The `Services`/`Helpers`
split already described in ARCHITECTURE.md §3 makes this mechanical: almost
everything in `Services/`, `Helpers/`, `Models/`, `Versions/` moves to
`Core` verbatim (see §7 for the two exceptions: `FolderPickerService.cs` and
`CalculationHelper.cs`'s `ResolutionHelper`).

---

## 1. `MirrorsEdgeTweaks.csproj` — project/TFM

**Before** (`MirrorsEdgeTweaks/MirrorsEdgeTweaks.csproj:1-19,34-41`):
```xml
<Project Sdk="Microsoft.NET.Sdk">

	<PropertyGroup>
		<OutputType>WinExe</OutputType>
		<TargetFramework>net10.0-windows</TargetFramework>
		<Nullable>enable</Nullable>
		<UseWPF>true</UseWPF>
		<UseWindowsForms>true</UseWindowsForms>
		<ImplicitUsings>enable</ImplicitUsings>
		<ApplicationIcon>Icon.ico</ApplicationIcon>
		<ApplicationManifest>app.manifest</ApplicationManifest>
		<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
		...
	</PropertyGroup>
	...
	<ItemGroup>
		<PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
		<PackageReference Include="Eliot.UELib" Version="1.13.3" />
		<PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.9" />
		<PackageReference Include="Microsoft.Xaml.Behaviors.Wpf" Version="1.1.142" />
		<PackageReference Include="NativeSharpLzo" Version="0.3.5" />
		<PackageReference Include="MaterialDesignThemes" Version="5.3.2" />
	</ItemGroup>

</Project>
```

**After** — new `MirrorsEdgeTweaks.Avalonia/MirrorsEdgeTweaks.Avalonia.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk">

	<PropertyGroup>
		<OutputType>WinExe</OutputType>
		<TargetFramework>net10.0</TargetFramework>
		<Nullable>enable</Nullable>
		<ImplicitUsings>enable</ImplicitUsings>
		<ApplicationIcon>Icon.ico</ApplicationIcon>
		<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>
	</PropertyGroup>

	<ItemGroup>
		<PackageReference Include="Avalonia" Version="11.*" />
		<PackageReference Include="Avalonia.Desktop" Version="11.*" />
		<PackageReference Include="Avalonia.Themes.Fluent" Version="11.*" />
		<PackageReference Include="Avalonia.Fonts.Inter" Version="11.*" />
		<PackageReference Include="Material.Avalonia" Version="3.*" />
		<PackageReference Include="Avalonia.Xaml.Behaviors" Version="11.*" />
		<PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
		<PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.9" />
	</ItemGroup>

	<ItemGroup>
		<ProjectReference Include="..\MirrorsEdgeTweaks.Core\MirrorsEdgeTweaks.Core.csproj" />
	</ItemGroup>

</Project>
```

Notes:
- No `UseWPF`/`UseWindowsForms`, no `-windows` TFM suffix.
- `MaterialDesignThemes` (WPF-only) → `Material.Avalonia` (community package with a
  near-identical control/resource naming scheme: `materialDesign:` XAML prefix
  becomes `material:` or stays similar depending on the package version — verify
  exact namespace at integration time).
- `Microsoft.Xaml.Behaviors.Wpf` → `Avalonia.Xaml.Behaviors` (or `Avalonia.Xaml.Interactivity` +
  `Avalonia.Xaml.Interactions`), needed for `Behaviors/SmoothScrollBehavior.cs`.
- `Eliot.UELib` has no WPF dependency — carries over into `MirrorsEdgeTweaks.Core` unchanged.
- **`NativeSharpLzo` (0.3.5) — resolved, not a blocker.** Checked the
  installed NuGet package's contents directly
  (`~/.nuget/packages/nativesharplzo/0.3.5/runtimes/`): it ships native
  binaries for `linux-x64`, `linux-arm`, `linux-arm64`, `browser-wasm`,
  `win-x64`, and `win-x86` — so `.u` package decompression (§5a of
  ARCHITECTURE.md) works unmodified on Linux, **provided the app is
  published with an explicit runtime identifier** (e.g. `dotnet publish -r
  linux-x64`). A RID-less `dotnet build`/`dotnet publish` does not
  reliably select the correct native asset for a package like this that
  ships multiple platforms' binaries side by side — see "Building and
  running on Linux" near the end of this document for the actual publish
  commands. No managed LZO reimplementation or manual P/Invoke swap is
  needed.

---

## 2. `App.xaml` / `App.xaml.cs` — application entry point

**Before** (`MirrorsEdgeTweaks/App.xaml.cs`, full file):
```csharp
using Microsoft.Extensions.DependencyInjection;
using MirrorsEdgeTweaks.Services;
using MirrorsEdgeTweaks.ViewModels;
using System.Windows;

namespace MirrorsEdgeTweaks
{
    public partial class App : System.Windows.Application
    {
        private IServiceProvider? _services;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var services = new ServiceCollection();
            ConfigureServices(services);
            _services = services.BuildServiceProvider();
            var window = _services.GetRequiredService<MainWindow>();
            window.Show();
        }

        private static void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IDialogService, DialogService>();
            services.AddSingleton<IFileService, FileService>();
            // ... (~30 more AddSingleton lines, unchanged by the port)
            services.AddSingleton<MainWindow>();
        }
    }
}
```

**After** (`MirrorsEdgeTweaks.Avalonia/App.axaml.cs`):
```csharp
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using MirrorsEdgeTweaks.Services;
using MirrorsEdgeTweaks.ViewModels;

namespace MirrorsEdgeTweaks.Avalonia
{
    public partial class App : Application
    {
        private IServiceProvider? _services;

        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var services = new ServiceCollection();
                ConfigureServices(services);
                _services = services.BuildServiceProvider();
                desktop.MainWindow = _services.GetRequiredService<MainWindow>();
            }

            base.OnFrameworkInitializationCompleted();
        }

        private static void ConfigureServices(IServiceCollection services)
        {
            // identical registrations, minus FolderPickerService (see §3)
            // and ResolutionHelper's DI wrapper if one is introduced (see §5)
        }
    }
}
```

The entry point (`Program.cs`, new file — Avalonia templates generate this)
also needs a `BuildAvaloniaApp()` static method calling
`AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()`, which has no
WPF equivalent to diff against — it's new, not ported.

---

## 3. `Services/FolderPickerService.cs` — folder picker dialog

**Before** (`MirrorsEdgeTweaks/Services/FolderPickerService.cs`, full file):
```csharp
namespace MirrorsEdgeTweaks.Services
{
    public interface IFolderPickerService
    {
        string? PickFolder(string description, string? initialPath);
    }

    public class FolderPickerService : IFolderPickerService
    {
        public string? PickFolder(string description, string? initialPath)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog();
            dialog.Description = description;
            dialog.UseDescriptionForTitle = true;

            if (!string.IsNullOrEmpty(initialPath))
            {
                dialog.SelectedPath = initialPath;
            }

            System.Windows.Forms.DialogResult result = dialog.ShowDialog();
            return result == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath)
                ? dialog.SelectedPath
                : null;
        }
    }
}
```

**After** — the interface must become `async` (Avalonia's storage API is
Task-based and needs a `Window`/`TopLevel` handle, unlike WinForms):
```csharp
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace MirrorsEdgeTweaks.Avalonia.Services
{
    public interface IFolderPickerService
    {
        Task<string?> PickFolderAsync(string description, string? initialPath);
    }

    public class FolderPickerService(Window owner) : IFolderPickerService
    {
        public async Task<string?> PickFolderAsync(string description, string? initialPath)
        {
            var storageProvider = owner.StorageProvider;
            IStorageFolder? startLocation = !string.IsNullOrEmpty(initialPath)
                ? await storageProvider.TryGetFolderFromPathAsync(initialPath)
                : null;

            var result = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = description,
                SuggestedStartLocation = startLocation,
                AllowMultiple = false
            });

            return result.Count > 0 ? result[0].Path.LocalPath : null;
        }
    }
}
```

This is a breaking interface change (`PickFolder` → `PickFolderAsync`), so
every call site (view models calling `IFolderPickerService.PickFolder(...)`)
needs to switch to `await ... PickFolderAsync(...)` and their own methods
need to already be `async` (most already are, since they call other async
services). Because it needs a `Window`/`TopLevel` reference, this service
can no longer live in `MirrorsEdgeTweaks.Core` — it's UI-layer only and stays
in the Avalonia project, injected with the main window.

---

## 4. `Helpers/CalculationHelper.cs` — display resolution enumeration (`ResolutionHelper`)

**Before** (`MirrorsEdgeTweaks/Helpers/CalculationHelper.cs:375-379,396-442`):
```csharp
[DllImport("user32.dll")]
public static extern int EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);

[DllImport("user32.dll")]
public static extern int EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

// ...

public static List<Resolution> GetAvailableResolutions()
{
    var resolutions = new List<Resolution>();
    var resolutionSet = new HashSet<string>();

    try
    {
        DEVMODE devMode = new DEVMODE();
        devMode.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));

        int modeNum = 0;
        while (EnumDisplaySettings(null, modeNum, ref devMode) != 0)
        {
            if (devMode.dmPelsWidth > 0 && devMode.dmPelsHeight > 0)
            {
                string resolutionKey = $"{devMode.dmPelsWidth}x{devMode.dmPelsHeight}";
                if (!resolutionSet.Contains(resolutionKey) &&
                    devMode.dmPelsWidth >= 800 && devMode.dmPelsHeight >= 600 &&
                    devMode.dmPelsWidth <= 7680 && devMode.dmPelsHeight <= 4320)
                {
                    resolutions.Add(new Resolution { Width = devMode.dmPelsWidth, Height = devMode.dmPelsHeight });
                    resolutionSet.Add(resolutionKey);
                }
            }
            modeNum++;
        }
    }
    catch (Exception)
    {
        resolutions.AddRange(new[]
        {
            new Resolution { Width = 1920, Height = 1080 },
            new Resolution { Width = 2560, Height = 1440 },
            new Resolution { Width = 1366, Height = 768 },
            new Resolution { Width = 1280, Height = 720 }
        });
    }

    return resolutions.OrderBy(r => r.Width).ThenBy(r => r.Height).ToList();
}
```

**After** — X11/Wayland has no equivalent of `EnumDisplaySettings` (a list of
every mode a monitor *supports*, e.g. 1920x1080@60/@144); Avalonia only
exposes the screens' *current* bounds via `Screens`, not every supported
mode. The pragmatic replacement narrows scope to "resolutions of the
attached screen(s), plus a fixed fallback list" — this is a behavior change,
not a 1:1 API swap, and should be called out to the user in the UI copy if
adopted:
```csharp
using Avalonia.Controls;

namespace MirrorsEdgeTweaks.Avalonia.Helpers
{
    public static class ResolutionHelper
    {
        public record Resolution(int Width, int Height)
        {
            public string DisplayText => $"{Width} x {Height}";
        }

        public static List<Resolution> GetAvailableResolutions(TopLevel topLevel)
        {
            var resolutions = new List<Resolution>();
            var seen = new HashSet<(int, int)>();

            foreach (var screen in topLevel.Screens?.All ?? [])
            {
                var w = screen.Bounds.Width;
                var h = screen.Bounds.Height;
                if (w >= 800 && h >= 600 && seen.Add((w, h)))
                    resolutions.Add(new Resolution(w, h));
            }

            if (resolutions.Count == 0)
            {
                resolutions.AddRange(new[]
                {
                    new Resolution(1920, 1080),
                    new Resolution(2560, 1440),
                    new Resolution(1366, 768),
                    new Resolution(1280, 720)
                });
            }

            return resolutions.OrderBy(r => r.Width).ThenBy(r => r.Height).ToList();
        }
    }
}
```
Like `FolderPickerService`, this needs a live `TopLevel`/`Window` reference
to call `Screens`, so it moves out of `Core` into the Avalonia UI project (or
takes the screen list as a plain parameter computed by the caller, keeping
the pure logic — dedup/sort/fallback — testable in `Core`).

---

## 5. `ViewModels/LanguageSettingsViewModel.cs` — Windows Registry

**Before** (`MirrorsEdgeTweaks/ViewModels/LanguageSettingsViewModel.cs:152-153,352-368`):
```csharp
UpdateRegistryValue(@"SOFTWARE\WOW6432Node\EA Games\Mirror's Edge", "Language", languageConfig.RegistryLanguage);
UpdateRegistryValue(@"SOFTWARE\WOW6432Node\EA Games\Mirror's Edge", "Locale", languageConfig.Locale);

// ...

private void UpdateRegistryValue(string keyPath, string valueName, string newValue)
{
    using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(keyPath, true))
    {
        if (key == null)
        {
            using (var createdKey = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(keyPath))
            {
                createdKey?.SetValue(valueName, newValue, Microsoft.Win32.RegistryValueKind.String);
            }
        }
        else
        {
            key.SetValue(valueName, newValue, Microsoft.Win32.RegistryValueKind.String);
        }
    }
}
```

`Microsoft.Win32.Registry` throws `PlatformNotSupportedException` on Linux —
there is no registry to fall back to unless the game is run through the same
Proton prefix, in which case the "registry" is a pair of text files
(`system.reg`/`user.reg`) inside `compatdata/<appid>/pfx/`. This is the one
feature in Option B's scope that genuinely cannot be a clean API swap. Two
honest choices, not a drop-in replacement:

**Option 5a — drop the feature on Linux** (simplest, matches "OS registry
doesn't exist" reality):
```csharp
private void UpdateRegistryValue(string keyPath, string valueName, string newValue)
{
    if (!OperatingSystem.IsWindows())
    {
        _dialogService.ShowMessage("Not Supported on Linux",
            "Language switching relies on the Windows Registry and is not available " +
            "on this platform. Change the game's language from its own in-game menu instead.",
            DialogMessageType.Warning);
        return;
    }

    using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(keyPath, true);
    // ... unchanged Windows-only body, guarded by the check above
}
```

**Option 5b — write directly into the Proton prefix's `.reg` files**
(functional parity, much more code, needs the prefix path resolved the same
way §6 below resolves it):
```csharp
private void UpdateRegistryValueLinux(string prefixPath, string keyPath, string valueName, string newValue)
{
    string regFile = Path.Combine(prefixPath, "system.reg");
    var lines = File.ReadAllLines(regFile).ToList();
    string sectionHeader = $"[{keyPath.Replace('\\', '\\')}]"; // Wine .reg uses backslashes verbatim
    int sectionIndex = lines.FindIndex(l => l.TrimEnd() == sectionHeader);
    // ... locate/replace or insert `"{valueName}"="{newValue}"` under that section,
    // respecting Wine's .reg text format (timestamps, #arch comments) — nontrivial,
    // easy to corrupt the prefix's registry if the format isn't matched exactly.
    File.WriteAllLines(regFile, lines);
}
```
5b is risky (hand-editing Wine's registry file format outside of `wine
regedit`/`wine reg add` is fragile) — if pursued, prefer shelling out to
`wine reg add "HKLM\Software\..." /v Language /d <value> /f` with
`WINEPREFIX` set to the prefix path, rather than editing the `.reg` text
directly.

---

## 6. Documents-folder / Proton prefix resolution

**Before** (`MirrorsEdgeTweaks/Helpers/GameDocumentsPaths.cs`, full file —
already mostly portable, shown here as the baseline to extend):
```csharp
using MirrorsEdgeTweaks.Models;
using System.IO;

namespace MirrorsEdgeTweaks.Helpers
{
    public static class GameDocumentsPaths
    {
        public static string GetConfigDirectory(GameConfiguration config) =>
            !string.IsNullOrEmpty(config.ConfigDirectoryOverride)
                ? config.ConfigDirectoryOverride
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "EA Games", "Mirror's Edge", "TdGame", "Config");

        public static string GetPublishedDirectory(GameConfiguration config) =>
            Path.Combine(Path.GetDirectoryName(GetConfigDirectory(config))!, "Published");
    }
}
```

This file needs **no structural change** — `ConfigDirectoryOverride` already
exists precisely for the "config isn't under this OS's Documents folder"
case (per its own doc comment, written with Proton/Steam Deck already in
mind). What's missing is a helper to *compute* that override automatically
on Linux instead of asking the user to browse to it manually every time:

**After** — new `MirrorsEdgeTweaks.Core/Helpers/ProtonPrefixLocator.cs`:
```csharp
using System.IO;

namespace MirrorsEdgeTweaks.Core.Helpers
{
    public static class ProtonPrefixLocator
    {
        private const string MirrorsEdgeAppId = "17410"; // Steam AppID for Mirror's Edge

        public static string? FindConfigDirectory()
        {
            string steamRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".steam", "steam", "steamapps", "compatdata", MirrorsEdgeAppId,
                "pfx", "drive_c", "users", "steamuser", "Documents");

            string candidate = Path.Combine(steamRoot, "EA Games", "Mirror's Edge", "TdGame", "Config");
            return Directory.Exists(candidate) ? candidate : null;
        }
    }
}
```
Called once at startup (or when the game directory is set) to pre-fill
`GameConfiguration.ConfigDirectoryOverride` if found, falling back to the
existing manual folder-picker flow (§3) if not — e.g. a custom Steam library
location under `~/.local/share/Steam` or a non-default `compatdata` path
would still need the manual override. This is additive, not a
before/after replacement of existing logic.

---

## 7. `Services/GameLauncherService.cs` — launching the game

**Before** (`MirrorsEdgeTweaks/Services/GameLauncherService.cs:99-134`, the
actual `cmd.exe` fallback — note the real signature takes `workingDirectory`
and the shared `launchErrors` list, not just `exePath`/`arguments`):
```csharp
private static bool TryStartViaCmd(
    string exePath,
    string arguments,
    string workingDirectory,
    List<string> launchErrors)
{
    try
    {
        string cmdArguments = string.IsNullOrWhiteSpace(arguments)
            ? $"/c start \"\" \"{exePath}\""
            : $"/c start \"\" \"{exePath}\" {arguments}";

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = cmdArguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        Process? process = Process.Start(startInfo);
        if (process == null)
        {
            launchErrors.Add("cmd fallback: Process.Start returned null.");
            return false;
        }

        return true;
    }
    catch (Exception ex)
    {
        launchErrors.Add($"cmd fallback: {ex.Message}");
        return false;
    }
}
```
Called from `Launch()` at line 41:
```csharp
if (TryStartViaCmd(exePath, arguments, workingDirectory, launchErrors))
{
    return;
}
```

**After** — on Linux there is no `.exe` to `Process.Start` directly (even
with Wine on `PATH`, the game must run inside its *own* Proton prefix, with
Steam's compat tooling, not a bare `wine MirrorsEdge.exe`, or saves/DRM
ticket state can diverge). The reliable option is delegating to Steam
itself. Replace the method (keep it a drop-in replacement for the same call
site, so `Launch()` itself barely changes):
```csharp
private static bool TryStartViaSteam(List<string> launchErrors)
{
    try
    {
        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = "steam",
            Arguments = "steam://rungameid/17410",
            UseShellExecute = false
        };

        Process? process = Process.Start(startInfo);
        if (process == null)
        {
            launchErrors.Add("steam fallback: Process.Start returned null.");
            return false;
        }

        return true;
    }
    catch (Exception ex)
    {
        launchErrors.Add($"steam fallback: {ex.Message}");
        return false;
    }
}
```
And update the call site at line 41:
```csharp
if (TryStartViaSteam(launchErrors))
{
    return;
}
```
Note the new method ignores `exePath`/`workingDirectory` entirely — it no
longer launches a specific file, just tells Steam to run the game. This
trades away the "launch this exact .exe with these arguments" precision the
Windows path has — custom launch arguments (`LaunchArgumentsViewModel`)
would need to be written into Steam's own launch-options field for the game
(`~/.local/share/Steam/userdata/<id>/config/localconfig.vdf` or via Steam's
`LaunchOptions` in `appmanifest_17410.acf`) rather than passed on this
process's command line — a materially different mechanism, not just a
different shell command.

---

## 8. `Services/GameProcessMonitor.cs` — "is the game running" detection

**Before** (`MirrorsEdgeTweaks/Services/GameProcessMonitor.cs`, full file):
```csharp
using System.Diagnostics;
using System.Windows.Threading;

namespace MirrorsEdgeTweaks.Services
{
    public interface IGameProcessMonitor
    {
        event Action<bool>? RunningStateChanged;
        bool IsGameRunning { get; }
        void Start();
        void Stop();
    }

    public class GameProcessMonitor : IGameProcessMonitor
    {
        private const string ProcessName = "MirrorsEdge";

        private readonly DispatcherTimer _timer;
        private bool _isGameRunning;

        public event Action<bool>? RunningStateChanged;

        public bool IsGameRunning => _isGameRunning;

        public GameProcessMonitor()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1500)
            };
            _timer.Tick += (_, _) => Poll();
        }

        public void Start()
        {
            Poll();
            _timer.Start();
        }

        public void Stop() => _timer.Stop();

        private void Poll()
        {
            bool running = IsProcessRunning();
            if (running == _isGameRunning)
            {
                return;
            }

            _isGameRunning = running;
            RunningStateChanged?.Invoke(running);
        }

        private static bool IsProcessRunning()
        {
            Process[] processes = Process.GetProcessesByName(ProcessName);
            try
            {
                return processes.Length > 0;
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }
    }
}
```

**After** — only two changes needed, both mechanical (the polling structure,
`Start`/`Stop`/`Poll`/`RunningStateChanged` — all stay exactly as-is):

1. **Line 2**: swap the `using` — `System.Windows.Threading` (WPF) →
   `Avalonia.Threading` (Avalonia ships a `DispatcherTimer` with the same
   type name, same `Interval`/`Tick`/`Start`/`Stop` members, so line 18's
   field declaration and the constructor at lines 25-32 need **no other
   edit**):
   ```csharp
   // before
   using System.Windows.Threading;

   // after
   using Avalonia.Threading;
   ```

2. **`IsProcessRunning()` (lines 54-68)** — widen the name match, since Wine
   sometimes reports the process with the `.exe` suffix still attached:
   ```csharp
   // before
   private static bool IsProcessRunning()
   {
       Process[] processes = Process.GetProcessesByName(ProcessName);
       try
       {
           return processes.Length > 0;
       }
       finally
       {
           foreach (Process process in processes)
           {
               process.Dispose();
           }
       }
   }

   // after
   private static bool IsProcessRunning()
   {
       Process[] processes = Process.GetProcessesByName(ProcessName)
           .Concat(Process.GetProcessesByName(ProcessName + ".exe"))
           .ToArray();
       try
       {
           return processes.Length > 0;
       }
       finally
       {
           foreach (Process process in processes)
           {
               process.Dispose();
           }
       }
   }
   ```
   (needs `using System.Linq;` added at the top if not already implicit via
   `ImplicitUsings`).

`Process.GetProcessesByName` itself is portable .NET and — because it reads
the *host* process table — will see the Wine-wrapped game process running
under Proton on the same Linux host as MET, without needing prefix-specific
plumbing (unlike the registry case in §5, there's no "inside vs. outside the
prefix" boundary here, since `/proc` is host-wide). Verify empirically
whether Proton reports the process as `MirrorsEdge` or `MirrorsEdge.exe`
before relying on either name alone — the `.Concat(...)` above covers both
without needing that answer up front.

---

## 9. Already-portable files (no changes needed)

Confirmed via inspection — call these out in the paper as evidence that most
of the patching engine (ARCHITECTURE.md §5) survives the port untouched:

- `MirrorsEdgeTweaks/Services/SettingsStore.cs` — plain `.ini` file I/O via
  `IFileService`, no Windows APIs.
- `MirrorsEdgeTweaks/Helpers/GameDocumentsPaths.cs` — see §6, structurally
  fine as-is.
- All `Helpers/*Patcher.cs` classes (`ExePatcher.cs`, `PhysXTimingPatcher.cs`,
  etc.), `PatternHelper.cs`, `PatchUtility.cs` — pure
  `File.ReadAllBytes`/`WriteAllBytes` byte-array manipulation.
- The UELib package-reading layer (`UePackageLocator.cs`, `PackageService.cs`,
  `PackageSplicer.cs`, `BytecodeBuilder.cs`, `OffsetFinderService.cs`) —
  pure .NET, **except** its dependency on `NativeSharpLzo` for LZO
  decompression (§1 blocker).

## 10. Files needing a `System.Windows.Media` → `Avalonia.Media` swap only

Mechanical, no logic change — e.g. `GameDataService.cs` sets
`_console.ConsoleStatusForeground` using `System.Windows.Media.Brushes.Green/
Orange/Gray`; the Avalonia equivalent is `Avalonia.Media.Brushes.Green/
Orange/Gray` (same member names, different assembly). Grep for
`System.Windows.Media` across `ViewModels/`/`Services/` to find every such
site before starting the port — these are the "search and replace" cases,
distinct from the structural ones above.

## 11. XAML-layer notes (not exhaustively diffed here)

`MainWindow.xaml` is 2450 lines; porting it to `.axaml` is mechanical for
most controls (`Grid`, `TabControl`, `TextBox`, `Slider`, `ComboBox` all
exist in Avalonia with matching names/most properties) but has a few
non-mechanical spots worth flagging before starting:

- `BlurEffect Radius="12" KernelType="Gaussian"` — Avalonia's
  `Avalonia.Media.Effects.BlurEffect` has no `KernelType`; it's always
  Gaussian. Drop the attribute, keep `Radius`.
- `materialDesign:DialogHost` / `materialDesign:PackIcon` — Material.Avalonia
  ships equivalents; confirm exact XAML namespace/control names against the
  package version chosen, they've shifted across Material.Avalonia releases.
- `EventManager.RegisterClassHandler(typeof(ComboBoxItem), ...)` in
  `MainWindow.xaml.cs:22` — no Avalonia equivalent; the mouse re-selection
  workaround it implements needs to be reworked as either a per-item
  attached behavior or dropped if Avalonia's `ComboBox` doesn't have the bug
  it was working around in WPF.

---

## 12. Verification pass — bugs found in the applied changes

After the changes in §1-§8 were applied to the working tree by hand, a
verification pass (`dotnet build`) turned up a mix of typos and a few
incomplete ports. This section documents what was found and fixed, so the
history of *why* the code looks the way it does is preserved even though the
fixes were applied directly (with explicit sign-off) rather than staying in
snippet form like the rest of this document.

**`MirrorsEdgeTweaks.csproj`**
- `<AvaloniaUseCompiledBindingsByDefault>true<AvaloniaUseCompiledBindingsByDefault>`
  was malformed XML (missing `/` on the closing tag) — this alone fails the
  build before any C# is even compiled.
- The `ProjectReference` pointed at `..\MirrosEdgeTweaks.Core\MirrorsEdgeTweaks.Core.csproj`
  (folder name missing an "r") — moot anyway, since no `MirrorsEdgeTweaks.Core`
  project was ever created on disk. Per the earlier decision to skip the
  `Core`/`Avalonia` project split (§0 note above) and do the conversion
  in-place, this reference was removed rather than fixed.
- `Eliot.UELib` and `NativeSharpLzo` — the two packages the entire `.u`
  package patching engine (§9) depends on — had been dropped from the
  package list entirely. Restored both; `CalculationHelper.cs` and a dozen
  other files (`PackageService.cs`, `UePackageLocator.cs`,
  `OffsetFinderService.cs`, all the `*Patcher.cs` helpers, etc.) `using
  UELib` directly and would not compile without them.
- Version pins were stale against what's actually on NuGet today: pinning
  `Avalonia`/`Avalonia.Desktop`/`Avalonia.Themes.Fluent`/`Avalonia.Fonts.Inter`
  to `11.*` conflicted with `Material.Avalonia 3.*`, which now requires
  Avalonia ≥ 12. Bumped those four to `12.*`. `Avalonia.Xaml.Behaviors` has
  no 12.x release on NuGet yet (highest is `11.3.0.6`), so it stayed pinned
  to `11.*` — NuGet resolves this fine since its own minimum constraint is
  `>= 11.0.0`, not an exact match.

**`App.xaml.cs`**
- Leftover `using System.Windows;` alongside `using Avalonia;` made every
  bare reference to `Application` ambiguous (`CS0104`) since both namespaces
  declare a type with that name. Removed the WPF using.
- `OnFrameworkInitalizationCompleted` (both the override and the `base.` call)
  was misspelled — missing "iz" — which meant it wasn't actually overriding
  Avalonia's `OnFrameworkInitializationCompleted()` at all. Fixed both
  occurrences.

**`Helpers/CalculationHelper.cs`**
- The new Avalonia-based resolution logic had been added as a **class nested
  inside the old `ResolutionHelper` class** rather than replacing it, so
  callers would have needed `ResolutionHelper.ResolutionHelper.GetAvailableResolutions(...)`.
  Removed the outer class's now-dead `Resolution`/`DEVMODE`/`DISPLAY_DEVICE`
  members and promoted the inner class's contents to be `ResolutionHelper`
  itself, restoring the flat `ResolutionHelper.GetAvailableResolutions(...)`
  shape the rest of the codebase expects.
- The whole file's namespace had been changed to `MirrorsEdgeTweaks.Avalonia.Helpers`,
  but this file also contains `ByteArrayHelper` and the FOV/aspect-ratio math
  that has no Avalonia dependency and is used from files that still `using
  MirrorsEdgeTweaks.Helpers`. Reverted the namespace back to
  `MirrorsEdgeTweaks.Helpers` — only `ResolutionHelper` needs `Avalonia.Controls`
  (for `TopLevel`), which is a `using` inside this file, not a reason to move
  the whole namespace.
- `GetAvailableResolutions(TopLevel topLevel)` took a non-nullable `TopLevel`,
  but nothing in the codebase can currently supply one — `MainWindow` has
  not been ported to Avalonia yet (see the new §13 below), so there is no
  real window/`TopLevel` reference available at any call site today. Changed
  the parameter to `TopLevel?` and made the screen-enumeration loop
  null-tolerant, so it falls back to the fixed resolution list when `null` is
  passed. This is a **stopgap**, not the final shape — once `MainWindow` is
  ported, callers should pass the real `TopLevel` instead of `null`.
- `2560, 1400` in the fallback resolution list was a typo for the original
  `2560, 1440` — fixed.

**`ViewModels/GraphicsTweaksViewModel.cs`** (not part of §4's original
snippet, but broken by the `ResolutionHelper` shape change above and never
updated):
- Its two `ResolutionHelper.GetAvailableResolutions()` call sites (no
  arguments) no longer matched the new signature. Updated both to
  `GetAvailableResolutions(null)`, consistent with the stopgap above.
- `new ResolutionHelper.Resolution { Width = resX, Height = resY }` used
  object-initializer syntax against what is now a positional `record`, which
  only accepts constructor syntax. Changed to `new ResolutionHelper.Resolution(resX, resY)`.

**`Services/FolderPickerService.cs`**
- The interface (`IFolderPickerService`) still declared the old synchronous
  `PickFolder(...)`, while the class implemented a differently-named,
  differently-shaped `PickFolderAysnc(...)` (typo) — the class no longer
  implemented its own interface at all (`CS0535`). Updated the interface to
  `Task<string?> PickFolderAsync(...)` to match the implementation, and fixed
  the method name typo.
- `owner.storageProvider` (lowercase) doesn't exist — the actual Avalonia
  `Window` property is `StorageProvider` (PascalCase). Fixed the casing.
- The namespace had also been changed to `MirrorsEdgeTweaks.Avalonia.Services`;
  reverted to `MirrorsEdgeTweaks.Services` for the same reason as
  `CalculationHelper.cs` above — there's no real project boundary in the
  current in-place-conversion layout, and every other service still lives
  under `MirrorsEdgeTweaks.Services`.

**`ViewModels/MainViewModel.cs`** (broken by the interface becoming async,
never updated):
- `SelectGameDirectory()` was already `async Task`; its call site just needed
  `await` added in front of `PickFolderAsync(...)`.
- `SelectConfigDirectory()` was `void`; changed to `async Task` (still valid
  under `[RelayCommand]`, which generates an `AsyncRelayCommand` for `Task`-
  returning methods) and added `await`.

**`ViewModels/LanguageSettingsViewModel.cs`** — the most serious functional
regression found:
- `private voide UpdateRegistryValue(...)` — typo (`voide` instead of `void`)
  — would not compile.
- The rewritten method only *opened* the registry key and never called
  `SetValue`; the original create-key-if-missing / set-value logic had been
  deleted rather than preserved under the `OperatingSystem.IsWindows()` guard
  as Option 5a intended. As written, this meant **language switching did
  nothing at all, even on Windows** — the key was opened and immediately
  discarded. Restored the original body inside the guarded branch.
- Both call sites of `UpdateRegistryValue(...)` (in the method that applies a
  language change) had also been commented out, so even a correctly-written
  method would never run. Uncommented both.
- Minor copy typos in the new "not supported" dialog text — "plataform" →
  "platform", "languague" → "language".

**`Services/GameProcessMonitor.cs`** — this was the file with **no changes
attempted at all** (§8 of this document was written but never applied):
- Applied the `using System.Windows.Threading;` → `using Avalonia.Threading;`
  swap.
- Widened `IsProcessRunning()` to also check for a `MirrorsEdge.exe`-suffixed
  process name (`Process.GetProcessesByName(ProcessName).Concat(Process.GetProcessesByName(ProcessName + ".exe"))`),
  per the Wine-naming caveat in §8, and added the `using System.Linq;` it needs.

**`Helpers/ProtonPrefixLocator.cs`** (new file, §6) — two silent path bugs
that wouldn't fail to compile but would make the helper never find a real
Proton prefix:
- `"steam", "steam"` → `".steam", "steam"` (missing the leading dot — Steam's
  actual hidden folder is `~/.steam`, not `~/steam`).
- `"comptdata"` → `"compatdata"` (typo).

## 13. Remaining build errors (not fixed in this pass — out of scope)

After the fixes above, `dotnet build` still fails with **123 errors**, all of
them pre-existing and unrelated to §1-§8 — they come entirely from the UI
shell, which per the "Suggested order of work" below is step 3/4 and has not
been started yet:

- `MainWindow.xaml` / `MainWindow.xaml.cs` — still a WPF `Window` (`System.Windows`,
  `System.Windows.Controls`, `System.Windows.Input.MouseButtonEventArgs`).
  There is no `.axaml` file yet at all; `App.xaml` is also still the old WPF
  markup file, not an `.axaml`.
- `Behaviors/SmoothScrollBehavior.cs` — still targets WPF's `ScrollViewer`/
  `DependencyObject`/`DependencyProperty`.
- `Helpers/ConfirmationDialog.cs`, `KeybindCaptureDialog.cs`, `MessageDialog.cs`,
  `TweaksScriptsUIVersionDialog.cs` — all still reference `System.Windows.Controls`
  and WPF input event types (`KeyEventArgs`, `MouseButtonEventArgs`,
  `MouseWheelEventArgs`).
- `System.Windows.Media.Brush`/`Brushes` — used across `GraphicsTweaksViewModel.cs`,
  `MainViewModel.cs`, `PatchesViewModel.cs`, `LaunchArgumentsViewModel.cs` (this
  is exactly the mechanical `System.Windows.Media` → `Avalonia.Media` swap
  already called out in §10, just not yet applied anywhere).
- `AssemblyInfo.cs` — a tracked source file (not build-generated) declaring a
  WPF `ThemeInfo` attribute via `System.Windows.ResourceDictionaryLocation`.
  Purely WPF theming metadata with no Avalonia equivalent; once the UI shell
  is ported this file should simply be deleted rather than converted.

None of this was touched in this pass — fixing it means actually doing the
UI-layer port (rewriting `MainWindow.xaml` as `.axaml`, rewriting the four
dialog helpers against Avalonia's window/dialog APIs, and the `Brush` swap
across five view models), which is a substantially larger, separate piece of
work matching steps 3-4 below, not a bug fix.

## 14. Finishing the UI-shell port — §13's errors resolved

This section documents the pass that eliminated all 127 remaining errors
from §13, bringing `dotnet build` on `MirrorsEdgeTweaks.csproj` to a clean
**0 errors**. As with §12, this was applied directly to source with explicit
sign-off, not left as snippets.

### Files created

- **`App.axaml`** — new Avalonia markup replacing the deleted `App.xaml`:
  Material.Avalonia's `MaterialTheme`, `DialogHostStyles`, `MaterialIconStyles`,
  plus `Application.Styles` entries porting the old `ModernScrollBar`,
  `fadeOverlay`, `Grid.blurred`, and `TabItem`/`TabItem:selected` styles.
- **`MainWindow.axaml`** — the full 2450-line `MainWindow.xaml` ported to
  Avalonia markup (see "Non-mechanical decisions" below for what couldn't be
  translated 1:1).
- **`Program.cs`** — this genuinely didn't exist anywhere in the tree before
  now (flagged as missing back in §2's discussion of the entry point). Its
  absence was masked until this pass because nothing else compiled far
  enough to reach a "no entry point" (`CS5001`) error. Standard Avalonia
  template shape: `Main(string[] args)` calling
  `BuildAvaloniaApp().StartWithClassicDesktopLifetime(args)`, and
  `BuildAvaloniaApp()` calling `AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()`.

### Files deleted

- `App.xaml`, `MainWindow.xaml` — superseded by their `.axaml` counterparts.
- `AssemblyInfo.cs` — WPF-only `ThemeInfo`/`ResourceDictionaryLocation`
  attribute with no Avalonia equivalent and no reason to keep once WPF is
  gone (removed in §12, listed here again for completeness since it's part
  of the same "delete the dead WPF scaffolding" theme).

### Files rewritten

- `Behaviors/SmoothScrollBehavior.cs` — full port to `AvaloniaProperty`-based
  attached properties (WPF's `DependencyProperty`/`DependencyObject` have no
  Avalonia equivalent by those names).
- `Helpers/ConfirmationDialog.cs`, `KeybindCaptureDialog.cs`, `MessageDialog.cs`,
  `TweaksScriptsUIVersionDialog.cs` — each ported from `System.Windows.Controls.UserControl`
  built up in C# to Avalonia's `UserControl` + the `DialogHost.Avalonia`
  package's `DialogHost` (see below — this needed a new package, not just a
  namespace swap).
- `Services/DialogService.cs` — ported to `DialogHostAvalonia`/`Dispatcher.UIThread`.
- `MainWindow.xaml.cs` — ported to `Avalonia.Controls.Window`.
- `MirrorsEdgeTweaks.csproj` — added two packages this work newly needed:
  `DialogHost.Avalonia 0.12.*` (Material.Avalonia doesn't bundle a dialog
  host; this is the community port of MaterialDesignInXaml's `DialogHost`)
  and `Material.Icons.Avalonia 3.0.*` (Material.Avalonia doesn't bundle
  icons either; needed to replace `materialDesign:PackIcon`).
- `ViewModels/PatchesViewModel.cs`, `LanguageSettingsViewModel.cs`,
  `GraphicsTweaksViewModel.cs` — a few `System.Windows.Media`/
  `System.Windows.Application.Current.Dispatcher` call sites that survived
  §12's sweep (that pass covered `MainViewModel.cs`, `GameDataService.cs`,
  `AudioSettingsViewModel.cs`, `ModsViewModel.cs`; these three were the
  stragglers, only surfacing once the cascading errors from the WPF UI shell
  cleared enough for the compiler to reach them).

### Gotcha: `global::Avalonia` prefix needed project-wide

`App` lives in namespace `MirrorsEdgeTweaks.Avalonia` (a deliberate choice
made back in §2, to signal "this is the Avalonia entry point" — see the
discussion of why `App.xaml.cs`'s namespace changed). The side effect: any
*bare* `Avalonia.Media.X` or `Avalonia.Threading.X` reference written inside
`namespace MirrorsEdgeTweaks.ViewModels` (or `.Services`, `.Helpers`, etc.)
resolves `Avalonia` to the sibling namespace `MirrorsEdgeTweaks.Avalonia`
first, per ordinary C# namespace lookup — producing errors like `CS0234:
The type or namespace name 'Media' does not exist in the namespace
'MirrorsEdgeTweaks.Avalonia'`, which is a confusing message if you don't
already know why. The fix applied everywhere (18 files) was prefixing every
bare `Avalonia.` reference with `global::`, e.g. `global::Avalonia.Media.IBrush`.
**This will bite again** if any future code adds a plain `Avalonia.X`
reference from inside the `MirrorsEdgeTweaks` namespace tree without the
`global::` prefix — worth a code-review checklist item, or worth revisiting
whether `App` should keep living in the `.Avalonia` sub-namespace at all.

### Non-mechanical decisions

1. **`DialogHost.CloseDialogCommand`** — WPF's version is a static
   `RoutedCommand`. `DialogHost.Avalonia`'s equivalent is an *instance*
   property on a live `DialogHost` control, which the four dialog helpers
   (built as bare `UserControl`s with no visual-tree reference back to the
   host) can't reach. Switched all four to the static method
   `DialogHost.Close("RootDialog", value)` instead — same effect, different
   API shape.
2. **Icons** — `materialDesign:PackIcon` → `materialIcons:MaterialIcon`
   (from the newly-added `Material.Icons.Avalonia` package).
3. **`x:DataType`** — `AvaloniaUseCompiledBindingsByDefault=true` (set back
   in §1's csproj rewrite) requires an explicit `x:DataType` on any XAML file
   using compiled bindings. Added `x:DataType="vm:MainViewModel"` to
   `MainWindow.axaml`. Note this only surfaced on a **clean** rebuild — an
   incremental build can mask a missing `x:DataType` due to stale generated
   binding code, so always verify with `dotnet build` after `rm -rf obj bin`
   if something like this is suspected.
4. **Dropped, no Avalonia equivalent**:
   - `EventManager.RegisterClassHandler` ComboBox re-click workaround
     (`MainWindow.xaml.cs`, flagged as a known drop back in §11) — removed
     outright, per that section's own recommendation, since it's unknown
     whether Avalonia's `ComboBox` has the WPF bug this worked around.
   - WPF's pointer-capture-on-load behavior in `KeybindCaptureDialog` —
     Avalonia doesn't support capturing a pointer outside a live pointer
     event; the dialog now relies on `DialogHost` already blocking
     background input while open, which covers the same practical need
     (user can't interact with anything behind the dialog) without an exact
     mechanism match.
   - `TextBlock.Foreground` attached-property inheritance on two
     `StackPanel`s — Avalonia's compiled-bindings XAML compiler rejected the
     plain-string attached-property assignment WPF allowed here. Removed
     rather than reworked; the affected text falls back to its default
     foreground color instead of inheriting the panel's override. **Not
     resolved** — worth a follow-up if that specific text needs to match a
     non-default color.
5. **Simplified, not a straight port**:
   - `StatusBar`/`StatusBarItem` (no Avalonia control by that name) → a
     two-column `Grid`.
   - WPF `Style.Triggers`/`DataTrigger` → Avalonia's `:selected` pseudo-class
     selectors and bound `Classes`.
   - `BodyLightBrush()`'s dynamic resource lookup (`PatchesViewModel.cs`,
     originally `System.Windows.Application.Current.TryFindResource("MaterialDesignBodyLight")`)
     → hardcoded to `Brushes.Gray`. The dynamic lookup depended on a WPF
     MaterialDesignInXaml resource key that doesn't necessarily exist under
     the same name in Material.Avalonia's resource dictionary.
   - The brand hex color `#cd2129` → nearest named Material swatch, `Red`
     (an approximation, not a color-matched value).
   - `CompositionTarget.Rendering` (used by the smooth-scroll animation) →
     a `DispatcherTimer` running at approximately 60fps, since Avalonia has
     no direct per-frame render-tick event exposed the same way.
   - The mouse-wheel delta scale inside `SmoothScrollBehavior` was rescaled
     by an constant (0.5 → 60) to compensate for a difference in how
     Avalonia reports wheel-delta magnitude versus WPF — **this constant is
     unverified** (chosen to be "roughly right" without a live display to
     test scroll feel against), and should be tuned by hand once the app can
     actually be run and scrolled.
   - `ResizeMode="CanMinimize"` → `CanResize="False"` — the closest Avalonia
     property, though it isn't a precise match (Avalonia separates
     minimize/maximize button visibility from resizability differently than
     WPF's single `ResizeMode` enum).

### Known remaining issues

- Many `{DynamicResource MaterialDesignXxx}` references throughout
  `MainWindow.axaml` (divider colors, card backgrounds) were left as-is with
  no confirmed matching key in Material.Avalonia's resource dictionary.
  Since Avalonia resource lookups fail silently at runtime rather than at
  compile time, these will not show up as build errors — only as visually
  wrong/missing accents when the app actually runs. Needs a runtime pass
  with a real display to catch.
- The `ResolutionHelper.GetAvailableResolutions(TopLevel?)` nullable
  stopgap from §12 was **not** wired up to the real `MainWindow` `TopLevel`
  now that `MainWindow` exists as an actual Avalonia window — still passes
  `null` at both call sites in `GraphicsTweaksViewModel.cs`, so resolution
  detection still only shows the fixed fallback list rather than real
  screen bounds. This is a reasonable next follow-up now that a real window
  reference exists to wire through.
- Nothing in this pass was verified visually or at runtime — only
  `dotnet build` was used to validate correctness. This environment has no
  display, so layout, styling, and the unverified scroll-speed constant
  above all need a real run on a machine with a screen before this is
  considered functionally complete, not just compiling.
- `MirrorsEdgeTweaks.Tests.csproj` still targets `net10.0-windows` and was
  never touched by any part of this port (it wasn't in scope — the 127
  errors fixed in this section were all in `MirrorsEdgeTweaks.csproj`).
  Running `dotnet build` against the test project on this Linux machine
  fails with `NETSDK1100` ("targeting Windows on this operating system")
  before it even gets to compiling test code. Retargeting it to `net10.0`
  (matching the main project, per §1) is a small, separate follow-up.

## Suggested order of work (original plan) vs. actual status

The list below was the original plan, written before any of §1-§14 was
applied. Kept for context, annotated with what actually happened — the real
sequence of events diverged from it in a few places (notably: no `Core`/
`Avalonia` project split happened, and the UI shell was ported in one large
pass rather than a minimal-then-incremental rollout).

1. ~~Confirm the `NativeSharpLzo` Linux-binary question (§1)~~ — **done**,
   resolved as a non-blocker (see §1's updated note above).
2. ~~Split `Core`/`Avalonia` projects (§0)~~ — **not done, and no longer
   planned**. The in-place single-project conversion path was chosen instead
   partway through (see the namespace-reversion decisions in §12) — there is
   one `MirrorsEdgeTweaks.csproj`, no separate `Core` project exists.
3. Port `App`/`MainWindow` shell (§2, §11) — **done** (§14), though not
   incrementally with a minimal single-tab UI as originally suggested; the
   full 2450-line `MainWindow.xaml` was ported in one pass by an agent
   iterating against `dotnet build`.
4. Port view models tab-by-tab, fixing `System.Windows.Media` references
   (§10) — **done** (§12 and §14 together covered every view model that had
   `System.Windows.Media`/`Application.Current.Dispatcher` references).
5. Address the three genuinely-Linux-specific behavior changes — registry
   (§5), launcher (§7), Proton prefix auto-detection (§6) — **done at the
   code level** in §12, but **none of the three have been validated against
   a real Steam Deck / Proton prefix**, since this environment has no game
   install or Proton setup to test against. Still the right next step before
   trusting these in practice.
6. Re-run `MirrorsEdgeTweaks.Tests` — **not done**. The Tests project still
   targets `net10.0-windows` and fails to even restore/build on this Linux
   machine (`NETSDK1100`) regardless of anything else — see §14's "Known
   remaining issues." Retargeting it to `net10.0` is a small prerequisite
   before this step is possible at all.

### What's actually left, in priority order

1. **Retarget `MirrorsEdgeTweaks.Tests.csproj`** to `net10.0` so the existing
   test suite (`SettingsStoreTests.cs`, `GraphicsSettingsServiceTests.cs`,
   `AppSettingsServiceTests.cs`, `KeybindDefinitionsTests.cs`,
   `TdGameVersionCatalogTests.cs`) can even run on Linux, then run it.
2. **Run the app on a real display** (`dotnet run`, see "Building and
   running on Linux" below) — nothing in §14's UI port has been visually
   verified. Expect to find and fix: missing `MaterialDesignXxx`
   `DynamicResource` styling, the unverified scroll-speed constant in
   `SmoothScrollBehavior.cs`, and general layout issues from the XAML→AXAML
   conversion.
3. **Validate the three Linux-specific behaviors against a real Steam Deck
   or Proton prefix**: registry write fallback (§5), Steam-launch fallback
   (§7), and Proton-prefix auto-detection (§6, `ProtonPrefixLocator.cs`).
4. **Wire a real `TopLevel` into `ResolutionHelper.GetAvailableResolutions`**
   now that `MainWindow` exists as a real Avalonia window, replacing the
   `null` stopgap in `GraphicsTweaksViewModel.cs`.

## Building and running on Linux

### Quick run (no packaging, for local testing/iteration)

```bash
cd MirrorsEdgeTweaks
dotnet run
```

### Publishing an executable

The app depends on a native library, `NativeSharpLzo`, which ships separate
binaries per platform/architecture (`linux-x64`, `linux-arm64`, `linux-arm`,
`win-x64`, `win-x86`, `browser-wasm` — confirmed by inspecting the installed
NuGet package's `runtimes/` folder). Because of this, publishing **must**
specify an explicit runtime identifier (`-r linux-x64` or similar) — a
RID-less `dotnet publish` does not reliably select the correct native asset
when a package ships multiple platforms side by side like this one does.

**Framework-dependent** (smaller output; target machine needs the .NET 10
runtime installed):
```bash
dotnet publish -c Release -r linux-x64 --self-contained false -o ./publish
```

**Self-contained** (bundles the .NET runtime; runs on a machine with no .NET
installed at all — e.g. a fresh Steam Deck):
```bash
dotnet publish -c Release -r linux-x64 --self-contained true -o ./publish
```

**Single-file** (one binary instead of a folder of DLLs):
```bash
dotnet publish -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o ./publish
```

Any of the above produce `./publish/MirrorsEdgeTweaks`:
```bash
chmod +x ./publish/MirrorsEdgeTweaks
./publish/MirrorsEdgeTweaks
```

Use `linux-arm64` in place of `linux-x64` for ARM targets (e.g. Raspberry
Pi) — `NativeSharpLzo` ships that RID too. The Steam Deck itself is x86_64,
so `linux-x64` is correct for it.

**This has not been run yet.** Everything in §12-§14 was validated with
`dotnet build` only, in an environment with no display — the first actual
launch is also the first real test of whether the ported Avalonia UI
renders and behaves correctly. See "What's actually left" above.
