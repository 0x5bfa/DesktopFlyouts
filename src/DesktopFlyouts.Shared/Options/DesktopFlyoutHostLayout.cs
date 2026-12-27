// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;

namespace DesktopFlyouts;

/// <summary>
/// Maps the physical frame and its content into the same host-local coordinate system.
/// </summary>
internal readonly record struct DesktopFlyoutHostLayout(Rectangle HostBounds, Rectangle RelativePhysicalRegion,
	Rectangle RelativePhysicalContent, double RasterizationScale)
{
	internal DesktopFlyoutDipRegion DipRegion => ToDips(RelativePhysicalRegion);
	internal DesktopFlyoutDipRegion DipContent => ToDips(RelativePhysicalContent);

	public static DesktopFlyoutHostLayout Create(Rectangle hostBounds, Rectangle screenRegion, Rectangle content, double rasterizationScale)
	{
		if (hostBounds.Width <= 0 || hostBounds.Height <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(hostBounds), "Host dimensions must be positive.");
		}

		if (rasterizationScale <= 0 || double.IsNaN(rasterizationScale) || double.IsInfinity(rasterizationScale))
		{
			throw new ArgumentOutOfRangeException(nameof(rasterizationScale), "Rasterization scale must be finite and positive.");
		}

		if (!hostBounds.Contains(screenRegion))
		{
			throw new ArgumentOutOfRangeException(nameof(screenRegion), "The flyout region must fit within the host.");
		}

		screenRegion.Offset(-hostBounds.X, -hostBounds.Y);
		content.Offset(-hostBounds.X, -hostBounds.Y);
		return new(hostBounds, screenRegion, content, rasterizationScale);
	}

	internal double GetClosedOffset(DesktopFlyoutPopupDirection direction)
	{
		// Measure to the clipped frame edge in pixels before rounding the travel to whole DIPs.
		var frame = RelativePhysicalRegion;
		var content = RelativePhysicalContent;
		return direction switch
		{
			DesktopFlyoutPopupDirection.LeftToRight => -Math.Ceiling((content.Right - frame.Left) / RasterizationScale),
			DesktopFlyoutPopupDirection.RightToLeft => Math.Ceiling((frame.Right - content.Left) / RasterizationScale),
			DesktopFlyoutPopupDirection.TopToBottom => -Math.Ceiling((content.Bottom - frame.Top) / RasterizationScale),
			DesktopFlyoutPopupDirection.BottomToTop => Math.Ceiling((frame.Bottom - content.Top) / RasterizationScale),
			_ => 0,
		};
	}

	private DesktopFlyoutDipRegion ToDips(Rectangle bounds) => new(
		bounds.X / RasterizationScale, bounds.Y / RasterizationScale,
		bounds.Width / RasterizationScale, bounds.Height / RasterizationScale);
}
