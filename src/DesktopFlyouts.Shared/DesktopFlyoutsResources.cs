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
#if WASDK && !HAS_UNO
	[System.ThreadStatic]
	private static ResourceDictionary? _presenterStyles;

	internal static Style GetPresenterStyle(string key)
	{
		var styles = _presenterStyles ??= new ResourceDictionary
		{
			Source = new System.Uri("ms-appx:///DesktopFlyouts.WinUI/Themes/DesktopFlyouts.xaml"),
		};
		return (Style)styles[key];
	}
#endif

	/// <summary>
	/// Loads the theme resources packaged with the current DesktopFlyouts flavor.
	/// </summary>
	public DesktopFlyoutsResources()
	{
#if UWP
		Source = new System.Uri("ms-appx:///DesktopFlyouts.Uwp/Themes/DesktopFlyoutResources.xaml");
#elif HAS_UNO
		Source = new System.Uri("ms-appx:///DesktopFlyouts.Uno/Themes/DesktopFlyoutResources.xaml");
#else
		Source = new System.Uri("ms-appx:///DesktopFlyouts.WinUI/Themes/DesktopFlyoutResources.xaml");
#endif
	}
}
