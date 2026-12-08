// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP
using Windows.UI.Xaml;
#elif !HAS_UNO
using Microsoft.UI.Xaml;
#endif

namespace DesktopFlyouts;

/// <summary>
/// Provides the shared DesktopFlyouts theme resources to application XAML.
/// </summary>
public sealed class DesktopFlyoutsResources : ResourceDictionary
{
	/// <summary>
	/// Loads the theme resources packaged with the current DesktopFlyouts flavor.
	/// </summary>
	public DesktopFlyoutsResources()
	{
#if UWP
		Source = new System.Uri("ms-appx:///DesktopFlyouts.Uwp/Themes/DesktopFlyouts_ThemeResources.xaml");
#elif HAS_UNO
		Source = new System.Uri("ms-appx:///Themes/DesktopFlyouts_ThemeResources.xaml");
#else
		Source = new System.Uri("ms-appx:///DesktopFlyouts.WinUI/Themes/DesktopFlyouts_ThemeResources.xaml");
#endif
	}

	[System.ThreadStatic]
	private static ResourceDictionary? _styles;

	internal static Style GetPresenterStyle(string presenterStyle)
	{
#if HAS_UNO
		const string prefix = "Linux";
#else
		var prefix = System.OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? "Windows11" : "Windows10";
#endif
#if UWP
		// Older System XAML must load a dictionary compiled without Windows 11 templates.
		var path = prefix == "Windows11"
			? "ms-appx:///DesktopFlyouts.Uwp/Themes/DesktopFlyouts.xaml"
			: "ms-appx:///DesktopFlyouts.Uwp/Themes/DesktopFlyouts.Windows10.xaml";
#elif HAS_UNO
		const string path = "ms-appx:///Themes/DesktopFlyouts.xaml";
#else
		const string path = "ms-appx:///DesktopFlyouts.WinUI/Themes/DesktopFlyouts.xaml";
#endif
		var styles = _styles ??= new ResourceDictionary { Source = new System.Uri(path) };
		return (Style)styles[prefix + presenterStyle];
	}
}
