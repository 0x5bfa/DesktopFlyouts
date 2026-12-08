// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP || (WASDK && !HAS_UNO)
using Windows.UI;

namespace DesktopFlyouts;

internal readonly struct DesktopFlyoutBackdropPalette
{
	internal DesktopFlyoutBackdropPalette(Color tintColor, Color fallbackColor, double tintOpacity, double luminosityOpacity)
	{
		TintColor = tintColor;
		FallbackColor = fallbackColor;
		TintOpacity = tintOpacity;
		LuminosityOpacity = luminosityOpacity;
	}

	internal Color TintColor { get; }
	internal Color FallbackColor { get; }
	internal double TintOpacity { get; }
	internal double LuminosityOpacity { get; }

	internal static DesktopFlyoutBackdropPalette ForTheme(bool useLightTheme, Color? accentColor)
	{
		if (accentColor is Color accent)
		{
			return new(accent, Color.FromArgb(255, accent.R, accent.G, accent.B), 0.8, 0.8);
		}

		return useLightTheme
			? new(Color.FromArgb(255, 243, 243, 243), Color.FromArgb(255, 238, 238, 238), 0.0, 0.9)
			: new(Color.FromArgb(255, 32, 32, 32), Color.FromArgb(255, 28, 28, 28), 0.5, 0.96);
	}
}
#endif
