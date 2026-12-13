// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DesktopFlyouts.UnitTests;

[TestClass]
public sealed class DesktopFlyoutChromeMetricsTests
{
	[TestMethod]
	[DataRow(-1920, -1080, 1.0)]
	[DataRow(0, 0, 1.25)]
	[DataRow(1920, 120, 1.5)]
	[DataRow(-2560, 240, 2.0)]
	public void VisualEdgeGapIsIndependentOfShadowPadding(int x, int y, double scale)
	{
		var monitor = new Rectangle(x, y, 1920, 1080);
		var area = DesktopFlyoutChromeMetrics.InsetWorkArea(monitor, scale);
		var visual = new Rectangle(area.Right - 400, area.Bottom - 300, 400, 300);
		var frame = DesktopFlyoutChromeMetrics.IncludeShadow(visual, monitor, scale);
		var edge = (int)Math.Ceiling(DesktopFlyoutChromeMetrics.ScreenEdgeGap * scale);
		var shadow = (int)Math.Ceiling(DesktopFlyoutChromeMetrics.ShadowMargin * scale);
		Assert.AreEqual(edge, monitor.Right - visual.Right);
		Assert.AreEqual(edge, monitor.Bottom - visual.Bottom);
		Assert.AreEqual(shadow, frame.Right - visual.Right);
		Assert.AreEqual(shadow, frame.Bottom - visual.Bottom);
		Assert.AreEqual(visual.Width + 2 * shadow, frame.Width);
		Assert.IsTrue(monitor.Contains(frame));
	}

	[TestMethod]
	[DataRow(DesktopFlyoutAnchorSide.Above)]
	[DataRow(DesktopFlyoutAnchorSide.Below)]
	[DataRow(DesktopFlyoutAnchorSide.Left)]
	[DataRow(DesktopFlyoutAnchorSide.Right)]
	public void NonFloatingPlacementTouchesTheTaskbarOnAnySide(DesktopFlyoutAnchorSide side)
	{
		var monitor = new Rectangle(-1000, -500, 1000, 500);
		var (area, taskbar, anchor, expected) = side switch
		{
			DesktopFlyoutAnchorSide.Above => (
				Rectangle.FromLTRB(-1000, -500, 0, -40), new Rectangle(-1000, -40, 1000, 40),
				new Rectangle(-500, -40, 0, 0), DesktopFlyoutContactEdges.Bottom),
			DesktopFlyoutAnchorSide.Below => (
				Rectangle.FromLTRB(-1000, -460, 0, 0), new Rectangle(-1000, -500, 1000, 40),
				new Rectangle(-500, -460, 0, 0), DesktopFlyoutContactEdges.Top),
			DesktopFlyoutAnchorSide.Left => (
				Rectangle.FromLTRB(-1000, -500, -40, 0), new Rectangle(-40, -500, 40, 500),
				new Rectangle(-40, -250, 0, 0), DesktopFlyoutContactEdges.Right),
			_ => (
				Rectangle.FromLTRB(-960, -500, 0, 0), new Rectangle(-1000, -500, 40, 500),
				new Rectangle(-960, -250, 0, 0), DesktopFlyoutContactEdges.Left),
		};
		var position = DesktopFlyoutPosition.ForAnchor(anchor, side,
			transitionDirection: DesktopFlyoutPopupDirection.RightToLeft);
		var inset = DesktopFlyoutChromeMetrics.InsetWorkArea(area, 1.25, isFloating: false);
		var resolved = DesktopFlyoutPositionResolver.Resolve(position, inset, new Size(140, 100));

		Assert.AreEqual(DesktopFlyoutPopupDirection.RightToLeft, resolved.TransitionDirection);
		Assert.AreEqual(expected, DesktopFlyoutChromeMetrics.GetContactEdges(resolved.Bounds, monitor, taskbar));
		Assert.AreEqual(area, inset);
	}

	[TestMethod]
	public void WorkAreaPlacementOnlyTouchesScreenAndTaskbarWhenNonFloating()
	{
		var monitor = new Rectangle(0, 0, 1920, 1080);
		var taskbar = new Rectangle(0, 1040, 1920, 40);
		var area = new Rectangle(0, 0, 1920, 1040);
		var position = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight,
			transitionDirection: DesktopFlyoutPopupDirection.BottomToTop);
		var size = new Size(320, 200);
		var docked = DesktopFlyoutPositionResolver.Resolve(position, DesktopFlyoutChromeMetrics.InsetWorkArea(area, 1.25, isFloating: false), size);
		var floating = DesktopFlyoutPositionResolver.Resolve(position, DesktopFlyoutChromeMetrics.InsetWorkArea(area, 1.25), size);

		Assert.AreEqual(DesktopFlyoutContactEdges.Right | DesktopFlyoutContactEdges.Bottom,
			DesktopFlyoutChromeMetrics.GetContactEdges(docked.Bounds, monitor, taskbar));
		Assert.AreEqual(DesktopFlyoutContactEdges.None, DesktopFlyoutChromeMetrics.GetContactEdges(floating.Bounds, monitor, taskbar));
		Assert.AreEqual(15, area.Right - floating.Bounds.Right);
		Assert.AreEqual(15, area.Bottom - floating.Bounds.Bottom);
	}

	[TestMethod]
	public void ContactEdgesIncludeOppositeSidesAndExcludeCornerOnlyContact()
	{
		var monitor = new Rectangle(0, 0, 1920, 1080);
		Assert.AreEqual(DesktopFlyoutContactEdges.Left | DesktopFlyoutContactEdges.Right,
			DesktopFlyoutChromeMetrics.GetContactEdges(new Rectangle(0, 100, 1920, 500), monitor, null));
		Assert.AreEqual(DesktopFlyoutContactEdges.None,
			DesktopFlyoutChromeMetrics.GetContactEdges(new Rectangle(1820, -20, 100, 20), monitor, null));
	}

	[TestMethod]
	public void TinyWorkAreaRetainsAValidViewportAndClipsShadowToMonitor()
	{
		var monitor = new Rectangle(-10, -20, 5, 3);
		var visual = DesktopFlyoutChromeMetrics.InsetWorkArea(monitor, 2);
		Assert.IsTrue(visual.Width > 0 && visual.Height > 0);
		Assert.IsTrue(monitor.Contains(visual));
		Assert.AreEqual(monitor, DesktopFlyoutChromeMetrics.IncludeShadow(visual, monitor, 2));
	}
}
