// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts.SampleApp.Shared;

internal sealed record FlyoutSampleConfiguration(
	DesktopFlyoutWorkAreaPosition Position = DesktopFlyoutWorkAreaPosition.BottomRight,
	DesktopFlyoutPopupDirection Direction = DesktopFlyoutPopupDirection.Auto,
	bool CanEditPosition = false,
	bool CanEditDirection = false,
	bool CanEditSeverity = false,
	bool CanEditBehavior = false)
{
	internal static FlyoutSampleConfiguration For(DesktopFlyoutSampleKind kind)
	{
		return kind switch
		{
			DesktopFlyoutSampleKind.StartMenu => new(DesktopFlyoutWorkAreaPosition.BottomCenter),
			DesktopFlyoutSampleKind.ControlCenter => new(CanEditPosition: true, CanEditBehavior: true),
			DesktopFlyoutSampleKind.AppNotification => new(
				DesktopFlyoutWorkAreaPosition.BottomRight, DesktopFlyoutPopupDirection.RightToLeft,
				CanEditPosition: true, CanEditDirection: true, CanEditSeverity: true),
			DesktopFlyoutSampleKind.NotificationCenter => new(Direction: DesktopFlyoutPopupDirection.RightToLeft),
			DesktopFlyoutSampleKind.Widgets => new(
				DesktopFlyoutWorkAreaPosition.BottomLeft, DesktopFlyoutPopupDirection.LeftToRight),
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => new(DesktopFlyoutWorkAreaPosition.BottomCenter),
			_ => new(),
		};
	}

	internal DesktopFlyoutPosition CreatePosition()
	{
		return DesktopFlyoutPosition.InWorkArea(
		Position, DesktopFlyoutMonitorSelection.Cursor, Direction);
	}
}
