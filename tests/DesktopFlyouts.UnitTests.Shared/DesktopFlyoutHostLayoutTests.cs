// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DesktopFlyouts.UnitTests;

[TestClass]
public sealed class DesktopFlyoutHostLayoutTests
{
	[TestMethod]
	[DataRow(-1920, -1080, 1.0)]
	[DataRow(0, 0, 1.25)]
	[DataRow(1920, 120, 1.5)]
	[DataRow(-2560, 240, 2.0)]
	public void HostLayoutMapsScreenRegionToMonitorLocalPhysicalAndDipCoordinates(int monitorX, int monitorY, double scale)
	{
		var monitor = new Rectangle(monitorX, monitorY, 2560, 1440);
		var screenRegion = new Rectangle(monitor.Right - 430, monitor.Bottom - 290, 410, 260);

		var content = Rectangle.Inflate(screenRegion, -15, -15);
		var layout = DesktopFlyoutHostLayout.Create(monitor, screenRegion, content, scale);

		Assert.AreEqual(monitor, layout.HostBounds);
		Assert.AreEqual(new Rectangle(2130, 1150, 410, 260), layout.RelativePhysicalRegion);
		Assert.AreEqual(2130 / scale, layout.DipRegion.X, 0.001);
		Assert.AreEqual(1150 / scale, layout.DipRegion.Y, 0.001);
		Assert.AreEqual(410 / scale, layout.DipRegion.Width, 0.001);
		Assert.AreEqual(260 / scale, layout.DipRegion.Height, 0.001);
		Assert.AreEqual(new DesktopFlyoutDipRegion(2145 / scale, 1165 / scale, 380 / scale, 230 / scale), layout.DipContent);
		Assert.AreEqual(layout.RelativePhysicalRegion.X, layout.DipRegion.X * scale, 0.001);
		Assert.AreEqual(layout.RelativePhysicalRegion.Y, layout.DipRegion.Y * scale, 0.001);
		Assert.AreEqual(layout.RelativePhysicalRegion.Width, layout.DipRegion.Width * scale, 0.001);
		Assert.AreEqual(layout.RelativePhysicalRegion.Height, layout.DipRegion.Height * scale, 0.001);
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public void ClippedShadowKeepsContentAtTheSameScreenPositionForBothHostSizes(bool frameSizedHost)
	{
		var monitor = new Rectangle(-1920, -1080, 1920, 1080);
		var content = new Rectangle(-305, -205, 300, 200);
		var frame = DesktopFlyoutChromeMetrics.IncludeShadow(content, monitor, 1.25);
		var host = frameSizedHost ? frame : monitor;
		var layout = DesktopFlyoutHostLayout.Create(host, frame, content, 1.25);

		Assert.AreEqual(new DesktopFlyoutDipRegion(frameSizedHost ? 0 : 1280, frameSizedHost ? 0 : 688, 256, 176), layout.DipRegion);
		Assert.AreEqual(new DesktopFlyoutDipRegion(layout.DipRegion.X + 12, layout.DipRegion.Y + 12, 240, 160), layout.DipContent);
		Assert.AreEqual(content.Left, host.Left + layout.DipContent.X * 1.25, 0.001);
		Assert.AreEqual(content.Top, host.Top + layout.DipContent.Y * 1.25, 0.001);
		Assert.AreEqual(-252d, layout.GetClosedOffset(DesktopFlyoutPopupDirection.LeftToRight));
		Assert.AreEqual(244d, layout.GetClosedOffset(DesktopFlyoutPopupDirection.RightToLeft));
		Assert.AreEqual(-172d, layout.GetClosedOffset(DesktopFlyoutPopupDirection.TopToBottom));
		Assert.AreEqual(164d, layout.GetClosedOffset(DesktopFlyoutPopupDirection.BottomToTop));
	}

	[TestMethod]
	public void HostBoundsRemainMonitorSizedAcrossDifferentPhysicalRegions()
	{
		var monitor = new Rectangle(-1920, 0, 1920, 1080);
		DesktopFlyoutHostLayout Layout(Rectangle content) => DesktopFlyoutHostLayout.Create(
			monitor, DesktopFlyoutChromeMetrics.IncludeShadow(content, monitor, 1.25), content, 1.25);
		var smallContent = Layout(new Rectangle(-1700, 720, 300, 200));
		var largerContent = Layout(new Rectangle(-1700, 600, 620, 430));
		var reducedWorkArea = Layout(new Rectangle(-1700, 500, 620, 360));

		Assert.AreEqual(monitor, smallContent.HostBounds);
		Assert.AreEqual(monitor, largerContent.HostBounds);
		Assert.AreEqual(monitor, reducedWorkArea.HostBounds);
		Assert.AreNotEqual(smallContent.RelativePhysicalRegion, largerContent.RelativePhysicalRegion);
		Assert.AreNotEqual(largerContent.RelativePhysicalRegion, reducedWorkArea.RelativePhysicalRegion);
	}

	[TestMethod]
	[DataRow(1.0)]
	[DataRow(1.25)]
	[DataRow(1.5)]
	[DataRow(1.75)]
	public void RepeatedResizesKeepPhysicalEdgesFixedAcrossMonitorOrigins(double scale)
	{
		var random = new Random(42);
		foreach (var monitor in new[] { new Rectangle(-1920, -200, 1920, 1080), new Rectangle(0, 0, 2560, 1440) })
		{
			var area = DesktopFlyoutChromeMetrics.InsetWorkArea(monitor, scale);
			foreach (var placement in Enum.GetValues<DesktopFlyoutWorkAreaPosition>())
			{
				var request = DesktopFlyoutPosition.InWorkArea(placement);
				var (x, y) = placement switch
				{
					DesktopFlyoutWorkAreaPosition.TopLeft => (0d, 0d),
					DesktopFlyoutWorkAreaPosition.TopCenter => (0.5, 0d),
					DesktopFlyoutWorkAreaPosition.TopRight => (1d, 0d),
					DesktopFlyoutWorkAreaPosition.LeftCenter => (0d, 0.5),
					DesktopFlyoutWorkAreaPosition.RightCenter => (1d, 0.5),
					DesktopFlyoutWorkAreaPosition.BottomLeft => (0d, 1d),
					DesktopFlyoutWorkAreaPosition.BottomCenter => (0.5, 1d),
					DesktopFlyoutWorkAreaPosition.BottomRight => (1d, 1d),
					_ => throw new ArgumentOutOfRangeException(nameof(placement)),
				};
				for (var step = 0; step < 64; step++)
				{
					var size = new Size(random.Next(1, area.Width + 1), random.Next(1, area.Height + 1));
					var content = DesktopFlyoutPositionResolver.Resolve(request, area, size).Bounds;
					var frame = DesktopFlyoutChromeMetrics.IncludeShadow(content, monitor, scale);
					var layout = DesktopFlyoutHostLayout.Create(monitor, frame, content, scale);
					var dip = layout.DipContent;
					var left = monitor.Left + dip.X * scale;
					var top = monitor.Top + dip.Y * scale;
					var context = $"{placement} at {scale}, step {step}, size {size}";
					Assert.AreEqual(size, content.Size, context);
					Assert.IsTrue(area.Contains(content), context);
					Assert.IsTrue(layout.RelativePhysicalRegion.Contains(layout.RelativePhysicalContent), context);
					// Centered placements may round by half a physical pixel.
					Assert.AreEqual(area.Left + x * area.Width, left + x * dip.Width * scale, 0.501, context);
					Assert.AreEqual(area.Top + y * area.Height, top + y * dip.Height * scale, 0.501, context);
				}
			}
		}
	}

	[TestMethod]
	public void HostLayoutRejectsNonPositiveOrNonFiniteRasterizationScale()
	{
		var monitor = new Rectangle(-1920, 0, 1920, 1080);
		var region = new Rectangle(-1700, 720, 300, 200);

		foreach (var scale in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
		{
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => DesktopFlyoutHostLayout.Create(monitor, region, region, scale));
		}
	}

	[TestMethod]
	public void HostLayoutRejectsRegionOutsideMonitorInsteadOfProducingInvalidLocalCoordinates()
	{
		Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => DesktopFlyoutHostLayout.Create(
			new Rectangle(-1920, 0, 1920, 1080),
			new Rectangle(0, 1000, 200, 100),
			new Rectangle(0, 1000, 200, 100),
			1.0));
	}
}
