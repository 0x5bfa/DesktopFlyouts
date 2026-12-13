// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;

namespace DesktopFlyouts;

[Flags]
internal enum DesktopFlyoutContactEdges
{
	None = 0,
	Left = 1,
	Top = 2,
	Right = 4,
	Bottom = 8,
}

internal static class DesktopFlyoutChromeMetrics
{
	internal const double AnchorGap = 12;
	internal const double ScreenEdgeGap = 12;
	internal const double ShadowMargin = 12;
	internal const double IslandSpacing = 12;

	internal static Rectangle InsetWorkArea(Rectangle area, double scale, DesktopFlyoutAnchorSide? adjacentSide = null,
		bool isFloating = true)
	{
		if (!isFloating)
		{
			return area;
		}

		var gap = (int)Math.Ceiling(ScreenEdgeGap * scale);
		var horizontal = Math.Min(gap, Math.Max(0, (area.Width - 1) / 2));
		var vertical = Math.Min(gap, Math.Max(0, (area.Height - 1) / 2));
		return Rectangle.FromLTRB(
			area.Left + (adjacentSide == DesktopFlyoutAnchorSide.Right ? 0 : horizontal),
			area.Top + (adjacentSide == DesktopFlyoutAnchorSide.Below ? 0 : vertical),
			area.Right - (adjacentSide == DesktopFlyoutAnchorSide.Left ? 0 : horizontal),
			area.Bottom - (adjacentSide == DesktopFlyoutAnchorSide.Above ? 0 : vertical));
	}

	internal static DesktopFlyoutContactEdges GetContactEdges(Rectangle frame, Rectangle monitor, Rectangle? taskbar)
	{
		if (frame.Width <= 0 || frame.Height <= 0)
		{
			return DesktopFlyoutContactEdges.None;
		}

		var horizontalScreenOverlap = frame.Left < monitor.Right && frame.Right > monitor.Left;
		var verticalScreenOverlap = frame.Top < monitor.Bottom && frame.Bottom > monitor.Top;
		var edges = DesktopFlyoutContactEdges.None;

		if (verticalScreenOverlap && frame.Left == monitor.Left) edges |= DesktopFlyoutContactEdges.Left;
		if (horizontalScreenOverlap && frame.Top == monitor.Top) edges |= DesktopFlyoutContactEdges.Top;
		if (verticalScreenOverlap && frame.Right == monitor.Right) edges |= DesktopFlyoutContactEdges.Right;
		if (horizontalScreenOverlap && frame.Bottom == monitor.Bottom) edges |= DesktopFlyoutContactEdges.Bottom;

		if (taskbar is Rectangle bar)
		{
			var horizontalTaskbarOverlap = frame.Left < bar.Right && frame.Right > bar.Left;
			var verticalTaskbarOverlap = frame.Top < bar.Bottom && frame.Bottom > bar.Top;
			if (verticalTaskbarOverlap && frame.Left == bar.Right) edges |= DesktopFlyoutContactEdges.Left;
			if (horizontalTaskbarOverlap && frame.Top == bar.Bottom) edges |= DesktopFlyoutContactEdges.Top;
			if (verticalTaskbarOverlap && frame.Right == bar.Left) edges |= DesktopFlyoutContactEdges.Right;
			if (horizontalTaskbarOverlap && frame.Bottom == bar.Top) edges |= DesktopFlyoutContactEdges.Bottom;
		}

		return edges;
	}

	internal static Rectangle IncludeShadow(Rectangle visual, Rectangle monitor, double scale)
	{
		var shadow = (int)Math.Ceiling(ShadowMargin * scale);
		return Rectangle.Intersect(Rectangle.FromLTRB(visual.Left - shadow, visual.Top - shadow, visual.Right + shadow, visual.Bottom + shadow), monitor);
	}
}
