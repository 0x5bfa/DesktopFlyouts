// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP_CORE_WINDOW
using Windows.UI.Xaml;

namespace DesktopFlyouts;

internal static class CoreWindowFlyoutStyles
{
	private static readonly CoreWindowFlyoutResources Resources = new();

	internal static Style CreatePresenterStyle()
	{
		return (Style)Resources["DesktopFlyoutPresenterStyle"];
	}

	internal static Style CreateIslandPresenterStyle()
	{
		return (Style)Resources["DesktopFlyoutIslandPresenterStyle"];
	}
}

internal sealed partial class CoreWindowFlyoutResources : ResourceDictionary
{
	internal CoreWindowFlyoutResources()
	{
		InitializeComponent();
	}
}
#endif
