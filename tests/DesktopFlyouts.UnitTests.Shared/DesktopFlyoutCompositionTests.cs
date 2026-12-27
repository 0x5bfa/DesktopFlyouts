// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
#if UWP
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
#else
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static DesktopFlyouts.UnitTests.FlyoutTestHelpers;

namespace DesktopFlyouts.UnitTests;

public sealed partial class DesktopFlyoutLifecycleTests
{
	public TestContext TestContext { get; set; } = null!;

	[UITestMethod]
	[DataRow("en-US")]
	[DataRow("he-IL")]
	public async Task Desktop_pixels_keep_the_bottom_right_corner_fixed_during_resize(string culture)
	{
		const int inset = 8;
		(int Width, int Height)[] sizes = [(160, 80), (160, 200), (280, 200), (208, 112), (160, 80)];
		using var flyout = CreateFlyout();
		flyout.Width = sizes[0].Width;
		flyout.Height = sizes[0].Height;
		var island = (DesktopFlyoutIsland)flyout.Islands[0];
		island.Height = new GridLength(1, GridUnitType.Star);
		island.Content = new Grid
		{
			Background = new SolidColorBrush(Colors.Black),
			Children = { new Border { Margin = new Thickness(inset), Background = new SolidColorBrush(Colors.Lime) } },
		};
		ShowWithUICulture(flyout, BottomRight, culture);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var host = GetHost(flyout)!;
		var panel = (DesktopFlyoutLayoutPanel)host.DesktopWindowXamlSource!.Content;
		var scale = panel.XamlRoot.RasterizationScale;
		var right = (int)Math.Round(host.WindowSize.X + panel.ContentBounds.Right * scale);
		var bottom = (int)Math.Round(host.WindowSize.Y + panel.ContentBounds.Bottom * scale);
		var crop = new Size(
			(int)Math.Ceiling(sizes.Max(s => s.Width) * scale),
			(int)Math.Ceiling(sizes.Max(s => s.Height) * scale));
		var origin = new Point(right - crop.Width, bottom - crop.Height);
#if UWP
		var dispatcher = Windows.System.DispatcherQueue.GetForCurrentThread();
#else
		var dispatcher = panel.DispatcherQueue;
#endif

		// Keep pixel capture independent of the XAML thread, including during a layout stall.
		await Task.Run(() =>
		{
			using var bitmap = new Bitmap(crop.Width, crop.Height);
			using var graphics = Graphics.FromImage(bitmap);
			var timeout = Stopwatch.StartNew();
			Rectangle? anchor = null;
			ulong previous = 0;
			var measurements = new (ulong Refresh, Rectangle Marker)[sizes.Length];
			var samples = 0;
			var index = 0;
			var settled = 0;
			while (settled < 3)
			{
				Marshal.ThrowExceptionForHR(DwmFlush());
				graphics.CopyFromScreen(origin, Point.Empty, crop);
				var refresh = GetRefreshCount();
				var marker = MeasureMarker(bitmap, (int)Math.Round(36 * scale));
				if (anchor is Rectangle first)
				{
					Assert.AreEqual(previous + 1, refresh, "Nonconsecutive desktop refreshes. Capture incomplete.");
					Assert.IsFalse(marker.IsEmpty, $"Marker missing or obscured on refresh {refresh}.");
					Assert.AreEqual(first.Right, marker.Right, $"Right edge moved on refresh {refresh}: {marker}.");
					Assert.AreEqual(first.Bottom, marker.Bottom, $"Bottom edge moved on refresh {refresh}: {marker}.");
				}
				previous = refresh;
				samples++;
				if (index == sizes.Length)
				{
					settled++;
					continue;
				}

				// Allow for the 1-DIP chrome border and layout rounding when recognizing sizes.
				// The fixed edges above must match exactly, even between two requested sizes.
				var size = sizes[index];
				Assert.IsLessThan(TimeSpan.FromSeconds(5), timeout.Elapsed, $"Expected {size}, last visible marker {marker} at {origin}, scale {scale}.");
				if (Math.Abs(marker.Width - (size.Width - 2 * (inset + 1)) * scale) > 2 ||
					Math.Abs(marker.Height - (size.Height - 2 * (inset + 1)) * scale) > 2)
				{
					continue;
				}
				measurements[index] = (refresh, marker);
				anchor ??= marker;
				timeout.Restart();
				if (++index < sizes.Length)
				{
					var next = sizes[index];
					Assert.IsTrue(dispatcher.TryEnqueue(() =>
					{
						flyout.Width = next.Width;
						flyout.Height = next.Height;
					}));
				}
			}
			for (var i = 0; i < sizes.Length; i++)
			{
				TestContext.WriteLine($"Refresh {measurements[i].Refresh}, requested {sizes[i]} DIPs, marker {measurements[i].Marker} px in capture.");
			}
			TestContext.WriteLine($"Captured {samples} desktop samples at scale {scale}.");
		});
	}

	// Measure two scan lines inside the solid marker, avoiding rounded corners and shadows.
	private static Rectangle MeasureMarker(Bitmap bitmap, int offset)
	{
		bool IsGreen(int x, int y)
		{
			var color = bitmap.GetPixel(x, y);
			return color.G > 128 && color.G > color.B + 64 && color.G > color.R + 64;
		}

		int x = bitmap.Width - offset, y = bitmap.Height - offset;
		if (!IsGreen(x, y))
		{
			return Rectangle.Empty;
		}
		int left = x, right = x, top = y, bottom = y;
		while (left > 0 && IsGreen(left - 1, y)) left--;
		while (right < bitmap.Width && IsGreen(right, y)) right++;
		while (top > 0 && IsGreen(x, top - 1)) top--;
		while (bottom < bitmap.Height && IsGreen(x, bottom)) bottom++;
		return Rectangle.FromLTRB(left, top, right, bottom);
	}

	// DWM_TIMING_INFO is packed to one byte. Only cbSize and cRefresh are needed.
	[StructLayout(LayoutKind.Explicit, Size = 292)]
	private struct TimingInfo
	{
		[FieldOffset(0)] public uint Size;
		[FieldOffset(36)] public ulong Refresh;
	}

	private static unsafe ulong GetRefreshCount()
	{
		var info = new TimingInfo { Size = (uint)sizeof(TimingInfo) };
		Marshal.ThrowExceptionForHR(DwmGetCompositionTimingInfo(0, &info));
		return info.Refresh;
	}

	[DllImport("dwmapi.dll", ExactSpelling = true)]
	private static extern int DwmFlush();

	[DllImport("dwmapi.dll", ExactSpelling = true)]
	private static extern unsafe int DwmGetCompositionTimingInfo(nint window, TimingInfo* info);
}
