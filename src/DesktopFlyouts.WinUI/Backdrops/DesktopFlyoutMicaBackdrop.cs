// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Composition.SystemBackdrops;

namespace DesktopFlyouts;

internal sealed partial class DesktopFlyoutMicaBackdrop : DesktopFlyoutSystemBackdrop
{
	internal DesktopFlyoutMicaBackdrop(bool useLightTheme)
		: base(useLightTheme)
	{
	}

	protected override ISystemBackdropControllerWithTargets? TryCreateController(SystemBackdropConfiguration configuration)
	{
		if (!MicaController.IsSupported())
		{
			return null;
		}

		var palette = GetPalette();
		var controller = new MicaController();
		try
		{
			controller.FallbackColor = palette.FallbackColor;
			controller.TintColor = palette.TintColor;
			controller.TintOpacity = (float)palette.TintOpacity;
			controller.LuminosityOpacity = (float)palette.LuminosityOpacity;
			controller.Kind = MicaKind.Base;
			return controller;
		}
		catch
		{
			controller.Dispose();
			throw;
		}
	}
}
