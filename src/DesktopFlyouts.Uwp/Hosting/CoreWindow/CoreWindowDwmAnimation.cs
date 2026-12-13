// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Win32.Foundation;

namespace DesktopFlyouts;

internal sealed unsafe partial class CoreWindowDwmAnimation : IFlyoutAnimation
{
	private const uint ShowStoryboard = 56;
	private const uint HideStoryboard = 57;
	private const int FlyoutThemeTarget = 7;
	private const uint TrayTransitionFlag = 0x02000000;
	private const uint ShowTarget = 0x00200000;
	private const uint HideTarget = 0x20000000;

	// Use the Windows 10 tray transition, including the 22H2 release.
	internal static bool IsSupported { get; } = RuntimeInformation.ProcessArchitecture == Architecture.X64
		&& Environment.OSVersion.Version is { Major: 10, Minor: 0, Build: >= 10240 and <= 19045 };

	private readonly Timer _timer;
	private readonly TimeSpan _duration;
	private bool _disposed;
	public event EventHandler? Completed;

	internal CoreWindowDwmAnimation(CoreWindowHostWindow host, bool opening)
	{
		_duration = GetDuration(opening);
		// DWM runs independently of the XAML dispatcher. Complete on the HWND's
		// message loop even when the CoreWindow is cloaked or XAML stops ticking.
		_timer = new Timer(_ => host.TryPost(Complete));
	}

	public void Start()
	{
		_timer.Change(_duration, Timeout.InfiniteTimeSpan);
	}

	public void Dispose()
	{
		_disposed = true;
		_timer.Dispose();
	}

	private void Complete()
	{
		if (!_disposed)
		{
			Completed?.Invoke(this, EventArgs.Empty);
		}
	}

	internal static bool TryAnimate(HWND window, Rectangle clipBounds, DesktopFlyoutPopupDirection direction,
		bool opening, Func<bool> changeVisibility)
	{
		uint edge;
		switch (direction)
		{
			case DesktopFlyoutPopupDirection.BottomToTop:
				edge = opening ? 79u : 80u;
				break;
			case DesktopFlyoutPopupDirection.TopToBottom:
				edge = opening ? 80u : 79u;
				break;
			case DesktopFlyoutPopupDirection.LeftToRight:
				edge = opening ? 78u : 77u;
				break;
			case DesktopFlyoutPopupDirection.RightToLeft:
				edge = opening ? 77u : 78u;
				break;
			default:
				return false;
		}

		// DWM ignores empty clip rectangles. Use the full work area in desktop coordinates.
		RECT clip = new() { left = clipBounds.Left, top = clipBounds.Top, right = clipBounds.Right, bottom = clipBounds.Bottom };
		uint storyboard = opening ? ShowStoryboard : HideStoryboard;
		Guid transition = Guid.Empty;
		bool visibilityChanged = false;
		try
		{
			int result = DwmpBeginTransitionRequestWithGUID(storyboard, &transition);
			if (result < 0)
			{
				Debug.WriteLine($"DWM flyout transition request failed (0x{result:X8}).");
				return false;
			}

			try
			{
				uint target = TrayTransitionFlag | (opening ? ShowTarget : HideTarget) | edge;
				result = DwmpTransitionWindowWithRects(window, target, null, null, null, null, &clip);
				if (result < 0)
				{
					Debug.WriteLine($"DWM flyout window transition failed (0x{result:X8}).");
					return false;
				}

				visibilityChanged = changeVisibility();
				return visibilityChanged;
			}
			finally
			{
				DwmpEndTransitionRequest(storyboard);
			}
		}
		catch (EntryPointNotFoundException)
		{
			return visibilityChanged;
		}
	}

	private static TimeSpan GetDuration(bool opening)
	{
		uint duration = 0;
		nint theme = OpenThemeData(HWND.Null, "Animations");
		if (theme != 0)
		{
			try
			{
				const uint bufferSize = 52; // Largest TA_TRANSFORM variant (TA_TRANSFORM_CLIP).
				byte* transform = stackalloc byte[(int)bufferSize];
				for (uint index = 0; index < 2; index++)
				{
					if (GetThemeAnimationTransform(theme, opening ? ShowStoryboard : HideStoryboard,
						FlyoutThemeTarget, index, transform, bufferSize, out uint size) >= 0 && size >= sizeof(ThemeTransformHeader))
					{
						var header = (ThemeTransformHeader*)transform;
						duration = Math.Max(duration, header->StartTime + header->Duration);
					}
				}
			}
			finally
			{
				CloseThemeData(theme);
			}
		}

		return TimeSpan.FromMilliseconds(duration != 0 ? duration : opening ? 500 : 167);
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct ThemeTransformHeader
	{
		internal uint Type;
		internal uint TimingFunction;
		internal uint StartTime;
		internal uint Duration;
		internal uint Flags;
	}

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("dwmapi.dll", EntryPoint = "#145")]
	private static partial int DwmpBeginTransitionRequestWithGUID(uint storyboard, Guid* transition);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("dwmapi.dll", EntryPoint = "#141")]
	private static partial int DwmpTransitionWindowWithRects(HWND window, uint target, RECT* source,
		RECT* destination, RECT* sourceClient, RECT* destinationClient, RECT* clip);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("dwmapi.dll", EntryPoint = "#140")]
	private static partial int DwmpEndTransitionRequest(uint storyboard);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)]
	private static partial nint OpenThemeData(HWND window, string themeClass);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("uxtheme.dll")]
	private static partial int CloseThemeData(nint theme);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("uxtheme.dll")]
	private static partial int GetThemeAnimationTransform(nint theme, uint storyboard, int target,
		uint index, void* transform, uint capacity, out uint size);
}
