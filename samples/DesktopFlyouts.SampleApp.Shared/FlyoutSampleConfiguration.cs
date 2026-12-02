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
	internal static FlyoutSampleConfiguration For(DesktopFlyoutSampleKind kind) => kind switch
	{
		DesktopFlyoutSampleKind.StartMenu => new(DesktopFlyoutWorkAreaPosition.BottomLeft),
		DesktopFlyoutSampleKind.ControlCenter => new(CanEditPosition: true, CanEditBehavior: true),
		DesktopFlyoutSampleKind.AppNotification => new(
			DesktopFlyoutWorkAreaPosition.TopRight, DesktopFlyoutPopupDirection.RightToLeft,
			CanEditPosition: true, CanEditDirection: true, CanEditSeverity: true),
		DesktopFlyoutSampleKind.DesktopSwitchIndicator => new(DesktopFlyoutWorkAreaPosition.TopCenter),
		_ => new(),
	};

	internal DesktopFlyoutPosition CreatePosition() => DesktopFlyoutPosition.InWorkArea(
		Position, DesktopFlyoutMonitorSelection.Cursor, Direction);
}
