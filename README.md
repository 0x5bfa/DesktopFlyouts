<h1 align="center">Desktop Flyouts</h1>
<p align="center">WinUI library for showing desktop flyouts easily from tray icons or programmatically.</p>

## Supported builds

The Desktop Flyouts packages provide the maximum backward compatibility:

| Platform | Minimum OS target | .NET target |
| --- | --- | --- |
| [![DesktopFlyouts.WinUI on NuGet](https://img.shields.io/nuget/v/DesktopFlyouts.WinUI?label=DesktopFlyouts.WinUI)](https://www.nuget.org/packages/DesktopFlyouts.WinUI) | ![Windows 10](https://img.shields.io/badge/Windows%2010-1809-555555?labelColor=0078D4) | .NET 10 |
| [![DesktopFlyouts.Uwp on NuGet](https://img.shields.io/nuget/v/DesktopFlyouts.Uwp?label=DesktopFlyouts.Uwp)](https://www.nuget.org/packages/DesktopFlyouts.Uwp) | ![Windows](https://img.shields.io/badge/Windows%2010-1507-555555?labelColor=0078D4) | .NET 10 |
| [![DesktopFlyouts.Uno on NuGet](https://img.shields.io/nuget/v/DesktopFlyouts.Uno?label=DesktopFlyouts.Uno)](https://www.nuget.org/packages/DesktopFlyouts.Uno) | ![Windows](https://img.shields.io/badge/Linux-X11-555555?labelColor=0078D4) | .NET 10 |

The WinUI and UWP packages will automatically selects the appropriate system flyout style as shown below:

| Windows 10 | Windows 11 |
| --- | --- |
| ![win10 screenshot](docs/win10.png) | ![win11 screenshot](docs/win11.png) |

## Documentation

- [Getting started](docs/README.md)
- [API reference](docs/api-reference.md)
- [Changelog](CHANGE_LOG.md)

## Contributing

1. Prerequisites
    - A Windows version supported by your Visual Studio installation. See the
      [Getting started](docs/README.md#getting-started) for the packages' runtime requirements.
    - Visual Studio with the Windows application build tools for your target
    - .NET 10 SDK or later
2. Clone the repo
3. Open the solution
4. Build the solution
