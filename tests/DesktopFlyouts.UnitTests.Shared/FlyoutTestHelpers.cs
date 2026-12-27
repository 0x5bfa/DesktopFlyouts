// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Globalization;
#if UWP
using Windows.UI.Xaml;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Foundation;

namespace DesktopFlyouts.UnitTests;

internal static class FlyoutTestHelpers
{
#if UWP
	internal const DesktopFlyoutActivationMode TestActivationMode = DesktopFlyoutActivationMode.NoActivateOnOpen;

	internal static DesktopFlyoutBackdropBrush? GetBackdrop(this Windows.UI.Xaml.Controls.Grid element)
		=> element.Background as DesktopFlyoutBackdropBrush;
#else
	internal const DesktopFlyoutActivationMode TestActivationMode = DesktopFlyoutActivationMode.NeverActivate;

	internal static DesktopFlyoutSystemBackdrop? GetBackdrop(this SystemBackdropElement element)
		=> element.SystemBackdrop as DesktopFlyoutSystemBackdrop;
#endif

	internal static void ShowWithUICulture(DesktopFlyout flyout, DesktopFlyoutPosition position, string culture)
	{
		var previous = CultureInfo.CurrentUICulture;
		try
		{
			CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
			flyout.Show(position);
		}
		finally
		{
			CultureInfo.CurrentUICulture = previous;
		}
	}

	// A mirrored element's local origin can map to its physical right edge.
	internal static Rect BoundsIn(FrameworkElement element, UIElement relativeTo)
	{
		return element.TransformToVisual(relativeTo).TransformBounds(new(0, 0, element.ActualWidth, element.ActualHeight));
	}

	internal static void AssertBounds(Rect expected, Rect actual)
	{
		Assert.AreEqual(expected.X, actual.X, 1, "X");
		Assert.AreEqual(expected.Y, actual.Y, 1, "Y");
		Assert.AreEqual(expected.Width, actual.Width, 1, "Width");
		Assert.AreEqual(expected.Height, actual.Height, 1, "Height");
	}
}
