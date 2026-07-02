# Mirror's Edge Tweaks

A tool for modding, tweaking settings and providing game fixes for Mirror's Edge.

![Version](https://img.shields.io/badge/version-4.4.2-blue.svg)
![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg)
![Platform](https://img.shields.io/badge/platform-Windows-lightgrey.svg)
![License](https://img.shields.io/badge/license-GPL--3.0-green.svg)

<img width="1280" height="720" alt="MET" src="https://github.com/user-attachments/assets/3c072b76-7266-4468-bda7-922386558c7c" />

## Features
- Developer console unlocker
- Command line argument unlocker
- Unlocked configs patch (a persistent alternative to [MEMLA](https://github.com/btbd/memla))
- TdGame version selector
- Tweaks Scripts installer (custom UnrealScript package including cheats and trainer functions, Softimer, etc.)
- Persistent FOV with additional viewmodel and input fixes
- Unlocked aspect ratios with HOR+/VERT+ scaling
- High-res UI fix for resolutions greater than 1080p
- Highly configurable graphics settings
- Adjustable PhysX cloth simulation rates
- Custom keybind manager + speedrun macros
- Xbox/PS3 gamepad button prompt swapper
- Uniform mouse sensitivity, cm/360° converter
- Game language switcher
- OpenAL Soft audio upgrader + bespoke UE3 HRTF support
- Manual override for the game's config directory (`TdEngine.ini`/`TdInput.ini`), for setups where it isn't under the standard Documents folder (e.g. a Proton prefix on Steam Deck)
- Various other QoL

For further information and guides, refer to the [wiki](https://github.com/softsoundd/MirrorsEdgeTweaks/wiki).

## Requirements

- **OS**: Windows 10 or later
- **.NET Runtime**: .NET 10.0 or later
- **Game**: Mirror's Edge (Steam, GOG, EA App/Xbox Game Pass for PC, Retail platforms). All versions supported (1.0.0.0 - 1.1.0.0 DLC)


## Building from Source

### Prerequisites
- Visual Studio 2022 or later
- .NET 10.0 SDK
- Windows 10/11

### Build Steps
```bash
# Clone the repository
git clone https://github.com/gabriel-aires09/mirrorsEdgeTweaksForkDeck.git
cd irrorsEdgeTweaksForkDeck

# Restore NuGet packages
dotnet restore


# Build the solution
# The executable will be in: MirrorsEdgeTweaks/bin/Release/net10.0-windows/win-x64/publish/
dotnet build --configuration Release

# Build a self-contained single-file Windows exe
dotnet publish MirrorsEdgeTweaks/MirrorsEdgeTweaks.csproj --configuration Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableWindowsTargeting=true

```

## Acknowledgments

### Third party software / libraries
- **[UELib](https://github.com/EliotVU/Unreal-Library)** by Eliot van Uytfanghe (EliotVU) - Unreal Engine package reading
- **[NativeSharpLzo](https://github.com/BigBang1112/NativeSharpLzo)** by BigBang1112 - Unreal Engine package decompression (wraps [LZO](http://www.oberhumer.com/opensource/lzo/) by Markus F. X. J. Oberhumer)
- **[OpenAL Soft](https://github.com/kcat/openal-soft)** by Chris Robinson (kcat) - Audio backend upgrade
- **[CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)** by the .NET Foundation - MVVM framework
- **[Microsoft.Xaml.Behaviors.Wpf](https://github.com/microsoft/XamlBehaviorsWpf)** by Microsoft - XAML behaviors for WPF
- **[MaterialDesignThemes](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)** by James Willock - UI theming and controls

Licensing details for each component are listed in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).

### Inspiration and thanks
- EA DICE for creating Mirror's Edge
- The Mirror's Edge community for your continued support and encouragement
- **[UE Viewer](https://github.com/gildor2/UEViewer)** by Konstantin Nosov (Gildor) - Conceptual inspiration for Unreal Engine package decompression

## Changelog

Refer to [CHANGELOG](CHANGELOG.md) for changes.

## Main repository and the original source code

I only made changes so that the code could support the option for the user to select the configuration file, since the Steam Deck doesn't have the same paths for the configuration files. My current setup runs the application through a Wine layer in a Bottles container. 

In the future, I might create a refactored version using Python/dotNet and Qt for Linux and MacOS (CrossOver)

[Mirrors Edge Tweaks](https://github.com/softsoundd/MirrorsEdgeTweaks)