// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts.SampleApp.Shared;

internal sealed record FlyoutSampleConfiguration(
	DesktopFlyoutWorkAreaPosition Position = DesktopFlyoutWorkAreaPosition.BottomRight,
	DesktopFlyoutPopupDirection Direction = DesktopFlyoutPopupDirection.Auto)
{
	internal static FlyoutSampleConfiguration For(DesktopFlyoutSampleKind kind) => kind switch
	{
		DesktopFlyoutSampleKind.StartMenu => new(DesktopFlyoutWorkAreaPosition.BottomCenter),
		DesktopFlyoutSampleKind.ControlCenter => new(),
		DesktopFlyoutSampleKind.AppNotification => new(
			DesktopFlyoutWorkAreaPosition.BottomRight, DesktopFlyoutPopupDirection.RightToLeft),
		DesktopFlyoutSampleKind.NotificationCenter => new(Direction: DesktopFlyoutPopupDirection.RightToLeft),
		DesktopFlyoutSampleKind.Widgets => new(
			DesktopFlyoutWorkAreaPosition.BottomLeft, DesktopFlyoutPopupDirection.LeftToRight),
		DesktopFlyoutSampleKind.DesktopSwitchIndicator => new(DesktopFlyoutWorkAreaPosition.BottomCenter),
		_ => new(),
	};
}
