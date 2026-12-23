// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DesktopFlyouts.UnitTests;

[TestClass]
public sealed class DesktopFlyoutEnvironmentTests
{
	[TestMethod]
	[DataRow(0, 3437, 3203, 210)]
	[DataRow(-1200, 1200, -72, -1152)]
	public void Mirrored_taskbar_bounds_place_the_flyout_over_the_physical_icon(
		int taskbarX, int taskbarWidth, int shellIconX, int physicalIconX)
	{
		var taskbar = new Rectangle(taskbarX, 760, taskbarWidth, 40);
		var icon = WindowHelpers.ReflectHorizontalTaskbarIconBounds(new(shellIconX, 770, 24, 24), taskbar);
		Assert.AreEqual(new Rectangle(physicalIconX, 770, 24, 24), icon);

		var workArea = new Rectangle(taskbarX, 0, taskbarWidth, 760);
		var monitor = new Rectangle(taskbarX, 0, taskbarWidth, 800);
		var edgeAnchor = WindowHelpers.GetTaskbarEdgeAnchor(icon, taskbar, monitor, out var edge);
		var position = DesktopFlyoutPosition.FromTaskbarBounds(edgeAnchor).ResolveTaskbarAnchor(edge, monitor);
		var placement = DesktopFlyoutPositionResolver.Resolve(position, workArea, new(80, 120));
		Assert.AreEqual(new Rectangle(physicalIconX - 28, 640, 80, 120), placement.Bounds);
	}

	[TestMethod]
	public void Only_unambiguous_mirrored_icons_are_corrected_once()
	{
		var bar = new Rectangle(-1000, 0, 1000, 40);
		var tray = new Rectangle(-1000, 0, 200, 40);
		var raw = new Rectangle(-48, 8, 24, 24);
		var physical = new Rectangle(-976, 8, 24, 24);
		Assert.AreEqual(physical, WindowHelpers.ResolveTrayBounds(raw, bar, tray));
		Assert.AreEqual(physical, WindowHelpers.ResolveTrayBounds(physical, bar, tray));
		Assert.AreEqual(raw, WindowHelpers.ResolveTrayBounds(raw, bar, bar));
		Assert.AreEqual(raw, WindowHelpers.ResolveTrayBounds(raw, bar, Rectangle.Empty));
	}

	[TestMethod]
	[DataRow(-1920, 0, 16)]
	[DataRow(0, 1040, 24)]
	[DataRow(1920, 0, 32)]
	[DataRow(-1920, 1040, 40)]
	public void Tray_correction_requires_full_containment_on_the_same_horizontal_bar(int left, int top, int size)
	{
		var bar = new Rectangle(left, top, 1920, 40);
		var raw = new Rectangle(left + 1800, top, size, size);
		var expected = new Rectangle(left + 120 - size, top, size, size);
		var tray = new Rectangle(left, top, 120, 40);
		Assert.AreEqual(expected, WindowHelpers.ResolveTrayBounds(raw, bar, tray));
		Assert.AreEqual(expected, WindowHelpers.ResolveTrayBounds(expected, bar, tray));

		tray.Width--;
		Assert.AreEqual(raw, WindowHelpers.ResolveTrayBounds(raw, bar, tray));
		tray.Width = 1801;
		Assert.AreEqual(raw, WindowHelpers.ResolveTrayBounds(raw, bar, tray));

		var overflow = new Rectangle(raw.X, top - size, size, size);
		Assert.AreEqual(overflow, WindowHelpers.ResolveTrayBounds(overflow, bar, tray));
		var vertical = new Rectangle(left, top, 40, 1080);
		Assert.AreEqual(expected, WindowHelpers.ResolveTrayBounds(expected, vertical, tray));
	}

	[TestMethod]
	public void Reflection_preserves_overflow_and_vertical_taskbar_bounds()
	{
		var overflowIcon = new Rectangle(900, 720, 24, 24);
		var verticalIcon = new Rectangle(8, 720, 24, 24);
		Assert.AreEqual(overflowIcon,
			WindowHelpers.ReflectHorizontalTaskbarIconBounds(overflowIcon, new(0, 760, 1000, 40)));
		Assert.AreEqual(verticalIcon,
			WindowHelpers.ReflectHorizontalTaskbarIconBounds(verticalIcon, new(0, 0, 40, 800)));
	}

	[TestMethod]
	[DataRow(0, 0, 40, 800, 40, 0, 960, 800)]
	[DataRow(0, 0, 1000, 40, 0, 40, 1000, 760)]
	[DataRow(960, 0, 40, 800, 0, 0, 960, 800)]
	[DataRow(0, 760, 1000, 40, 0, 0, 1000, 760)]
	public void Visible_auto_hide_bar_is_excluded_on_each_edge(int x, int y, int width, int height,
		int expectedX, int expectedY, int expectedWidth, int expectedHeight)
	{
		var monitor = new Rectangle(0, 0, 1000, 800);
		var actual = WindowHelpers.ExcludeTaskbarFromWorkArea(monitor, new(x, y, width, height), monitor);
		Assert.AreEqual(new Rectangle(expectedX, expectedY, expectedWidth, expectedHeight), actual);
	}

	[TestMethod]
	public void Already_reserved_appbar_is_not_subtracted_twice()
	{
		var monitor = new Rectangle(-1200, -100, 1200, 900);
		var workArea = new Rectangle(-1200, -100, 1200, 850);
		Assert.AreEqual(workArea, WindowHelpers.ExcludeTaskbarFromWorkArea(workArea, new(-1200, 750, 1200, 50), monitor));
	}

	[TestMethod]
	public void Only_the_visible_part_of_a_sliding_bar_is_excluded()
	{
		var monitor = new Rectangle(-1200, -100, 1200, 900);
		Assert.AreEqual(new Rectangle(-1200, -100, 1200, 880),
			WindowHelpers.ExcludeTaskbarFromWorkArea(monitor, new(-1200, 780, 1200, 50), monitor));
		Assert.AreEqual(monitor, WindowHelpers.ExcludeTaskbarFromWorkArea(monitor, new(-1200, 800, 1200, 50), monitor));
	}

	[TestMethod]
	public void Bars_on_multiple_edges_combine_with_the_registered_work_area()
	{
		var monitor = new Rectangle(0, 0, 1000, 800);
		var workArea = new Rectangle(0, 30, 1000, 770);
		workArea = WindowHelpers.ExcludeTaskbarFromWorkArea(workArea, new(0, 0, 1000, 30), monitor);
		workArea = WindowHelpers.ExcludeTaskbarFromWorkArea(workArea, new(0, 760, 1000, 40), monitor);
		workArea = WindowHelpers.ExcludeTaskbarFromWorkArea(workArea, new(0, 0, 50, 800), monitor);
		Assert.AreEqual(new Rectangle(50, 30, 950, 730), workArea);
		Assert.AreEqual(workArea, WindowHelpers.ExcludeTaskbarFromWorkArea(workArea, new(1200, 0, 50, 800), monitor));
	}

	[TestMethod]
	[DataRow(0, 16)]
	[DataRow(16, 0)]
	[DataRow(-1, 16)]
	[DataRow(16, -1)]
	public void Tray_requests_reject_non_positive_bounds(int width, int height)
	{
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => new Rectangle(0, 0, width, height));
		Assert.IsFalse(request.TryResolveTrayIcon(out _));
	}

	[TestMethod]
	public void A_tray_request_reads_fresh_bounds_and_recomputes_the_side()
	{
		Rectangle? icon = new Rectangle(900, 770, 24, 24);
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => icon);
		Assert.IsTrue(request.TryResolveTrayIcon(out var first));
		var bottom = first.ResolveTaskbarAnchor(TaskbarEdge.Bottom, new(0, 0, 1000, 800));
		Assert.AreEqual(icon, bottom.Anchor);
		Assert.AreEqual(DesktopFlyoutAnchorSide.Above, bottom.AnchorSide);

		icon = new Rectangle(-1180, 200, 24, 24);
		Assert.IsTrue(request.TryResolveTrayIcon(out var second));
		var left = second.ResolveTaskbarAnchor(TaskbarEdge.Left, new(-1200, -100, 1200, 900));
		Assert.AreEqual(icon, left.Anchor);
		Assert.AreEqual(DesktopFlyoutAnchorSide.Right, left.AnchorSide);
		Assert.AreEqual(new Rectangle(900, 770, 24, 24), bottom.Anchor, "Resolving again must not mutate the previous placement.");

		icon = null;
		Assert.IsFalse(request.TryResolveTrayIcon(out _));
		icon = new Rectangle(500, 0, 24, 24);
		Assert.IsTrue(request.TryResolveTrayIcon(out var restored));
		Assert.AreEqual(icon, restored.Anchor);
	}

	[TestMethod]
	public void Explicit_anchors_and_work_area_requests_are_not_reinterpreted()
	{
		var anchor = DesktopFlyoutPosition.ForAnchor(new(200, 300, 40, 20), DesktopFlyoutAnchorSide.Left);
		Assert.IsTrue(anchor.TryResolveTrayIcon(out var resolved));
		Assert.AreSame(anchor, resolved);
		var workArea = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		Assert.IsTrue(workArea.TryResolveTrayIcon(out resolved));
		Assert.AreSame(workArea, resolved);
	}
}
