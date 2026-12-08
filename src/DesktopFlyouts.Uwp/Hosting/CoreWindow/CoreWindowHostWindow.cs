// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;
using WinRT;
using XamlHostingKit;
using static DesktopFlyouts.CoreWindowNative;

namespace DesktopFlyouts;

/// <summary>Hosts system XAML in the desktop window owned by the hosted application.</summary>
internal sealed unsafe class CoreWindowHostWindow : IDesktopFlyoutHostWindow
{
	private const uint ProcessPostedActionMessage = PInvoke.WM_APP + 1;
	private const nuint SubclassId = 1;
	private const int BlurBehind = 3;
	private const int AcrylicHostBackdrop = 5;
	private static readonly HWND HwndTopmost = (HWND)(nint)(-1);

	[ThreadStatic]
	private static CoreWindowHostWindow? _currentHost;

	private readonly XamlWindow _window;
	private readonly HWND _host, _child;
	private readonly Queue<Action> _postedActions = new();
	private Action? _cancelFirstFrameWait;
	private UIElement? _content;
	private bool _hasShown;
	private bool _blurred, _positioning, _neverActivate, _transitionCloaked, _disposed;
	private Rectangle? _windowRegion;
	private Rectangle? _windowBounds;
	private HWND _preservedForeground, _preservedActive, _preservedFocus;

	public event EventHandler? WindowInactivated;
	public event EventHandler? SystemSettingsChanged;
	public event EventHandler? DisplayAreaChanged;

	public bool IsReady
	{
		get
		{
			return !_disposed && PInvoke.IsWindow(_host) && PInvoke.IsWindow(_child);
		}
	}

	public double XamlIslandRasterizationScale
	{
		get
		{
			if (!IsReady) return 1.0D;
			HMONITOR monitor = PInvoke.MonitorFromWindow(_host, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
			return GetMonitorScale(monitor);
		}
	}
	public bool IsHostBackdropBrushEnabled
	{
		get
		{
			return _blurred;
		}
	}

	[SupportedOSPlatformGuard("windows10.0.17763")]
	internal static bool IsWindows1809 { get; } = Environment.OSVersion.Version is { Major: 10, Build: 17763 };

	internal static unsafe double GetMonitorScale(Rectangle bounds)
	{
		var rect = new RECT { left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom };
		return GetMonitorScale(PInvoke.MonitorFromRect(&rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));
	}

	private static double GetMonitorScale(HMONITOR monitor)
	{
		return GetDpiForMonitor(monitor, 0, out uint dpi, out _) >= 0 && dpi > 0
			? dpi / 96.0D : 1.0D;
	}

	private CoreWindowHostWindow(XamlWindow window)
	{
		_window = window;
		_host = GetWindowHandle(window);
		_child = PInvoke.GetWindow(_host, GET_WINDOW_CMD.GW_CHILD);
		if (_host.IsNull || _child.IsNull)
		{
			throw new InvalidOperationException("XamlHostingKit did not create the CoreWindow host.");
		}
	}

	internal static HWND GetWindowHandle(XamlWindow window)
	{
		Marshal.ThrowExceptionForHR(window.As<IWindowNative>().GetWindowHandle(out var hwnd));
		return hwnd;
	}

	internal static CoreWindowHostWindow CreateFlyoutHost()
	{
		if (_currentHost is not null)
		{
			throw new InvalidOperationException("The current XamlHostingKit window already hosts a flyout.");
		}

		var window = XamlWindow.Current ?? throw new InvalidOperationException("Create the flyout after XamlApplication.Start has initialized the window.");
		var host = new CoreWindowHostWindow(window);
		if (!PInvoke.SetWindowSubclass(host._host, &WindowProcedure, SubclassId, 0))
		{
			int error = Marshal.GetLastPInvokeError();
			throw new Win32Exception(error, $"Subclass the CoreWindow host: {new Win32Exception(error).Message}");
		}
		_currentHost = host;
		try
		{
			host.Initialize();
			return host;
		}
		catch
		{
			host.Dispose();
			throw;
		}
	}

	public void SetContent(UIElement content)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		_window.Content = content;
		_content = content;
	}

	public void PreserveActivationState()
	{
		if (_disposed) return;
		_preservedForeground = PInvoke.GetForegroundWindow();
		_preservedActive = PInvoke.GetActiveWindow();
		_preservedFocus = PInvoke.GetFocus();
	}

	public void RestoreActivationState()
	{
		if (_disposed) return;
		if (!_preservedForeground.IsNull) PInvoke.SetForegroundWindow(_preservedForeground);
		if (!_preservedActive.IsNull) PInvoke.SetActiveWindow(_preservedActive);
		if (!_preservedFocus.IsNull) PInvoke.SetFocus(_preservedFocus);
	}

	public void MoveAndResize(Rectangle rect, bool activate = true)
	{
		if (_disposed || _host.IsNull || _windowBounds?.Equals(rect) == true) return;
		PositionWindows(rect, activate);
		_windowBounds = rect;
	}

	internal Point ContentOrigin
	{
		get
		{
			return _windowBounds is { } bounds
		? new(bounds.X, bounds.Y)
		: Point.Empty;
		}
	}

	private void PositionWindows(Rectangle bounds, bool activate)
	{
		var left = bounds.X;
		var top = bounds.Y;
		var flags = SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;

		_positioning = true;
		try
		{
			if (!PInvoke.SetWindowPos(_host, HWND.Null, left, top, bounds.Width, bounds.Height,
				activate ? SET_WINDOW_POS_FLAGS.SWP_NOZORDER : flags))
			{
				int error = Marshal.GetLastPInvokeError();
				throw new Win32Exception(error, $"Position the CoreWindow host: {new Win32Exception(error).Message}");
			}
		}
		finally
		{
			_positioning = false;
		}
		if (!PInvoke.SetWindowPos(_child, HWND.Null, 0, 0, bounds.Width, bounds.Height, flags))
		{
			int error = Marshal.GetLastPInvokeError();
			throw new Win32Exception(error, $"Position the CoreWindow child: {new Win32Exception(error).Message}");
		}
	}

	public void Maximize(Rectangle workArea, bool activate = true)
	{
		MoveAndResize(workArea, activate);
	}

	public void SetHWndRectRegion(Rectangle rect)
	{
		if (_disposed || _windowRegion?.Equals(rect) == true) return;
		if (SetRectRegion(_host, rect) && SetRectRegion(_child, rect)) _windowRegion = rect;
	}

	private static bool SetRectRegion(HWND window, Rectangle rect)
	{
		HRGN region = PInvoke.CreateRectRgn(rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height);
		if (region.IsNull) return false;
		if (PInvoke.SetWindowRgn(window, region, false) != 0) return true;
		PInvoke.DeleteObject(region);
		return false;
	}

	public Task UpdateWindowVisibility(bool isVisible, bool activate = true)
	{
		if (_disposed) return Task.CompletedTask;
		_hasShown |= isVisible;
		var command = isVisible
			? activate ? SHOW_WINDOW_CMD.SW_SHOW : SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE
			: SHOW_WINDOW_CMD.SW_HIDE;
		if (isVisible && !_transitionCloaked) SetBackdropVisibility(true);
		PInvoke.ShowWindow(_host, command);
		PInvoke.ShowWindow(_child, command);
		if (isVisible && activate)
		{
			ActivateWindow();
		}
		else if (!isVisible)
		{
			SetBackdropVisibility(false);
			if (_transitionCloaked) TrySetTransitionCloak(false);
		}
		return Task.CompletedTask;
	}

	internal void AnimateOpening(DesktopFlyoutPopupDirection direction, Rectangle clip, bool activate,
		Action<IFlyoutAnimation?> complete)
	{
		if (_hasShown)
		{
			complete(TryAnimateVisibility(direction, clip, opening: true, activate: activate));
			return;
		}
		if (!CanAnimateVisibility(clip) || !TrySetTransitionCloak(true))
		{
			complete(null);
			return;
		}

		// Let System XAML render its first frame while the window is still cloaked.
		// Some systems do not render cloaked windows, so bound the wait.
		var timeout = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
		_cancelFirstFrameWait = CancelWait;
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
			CompositionTarget.Rendered += FrameReady;
		else
			CompositionTarget.Rendering += FrameReady;
		timeout.Tick += FrameReady;
		timeout.Start();
		_ = UpdateWindowVisibility(true, activate: false);

		void FrameReady(object? sender, object args)
		{
			if (_cancelFirstFrameWait is null) return;
			CancelWait();
			// On versions with only Rendering, finish the current render tick first.
			if (!TryPost(StartTransition)) StartTransition();
		}

		void CancelWait()
		{
			_cancelFirstFrameWait = null;
			timeout.Stop();
			timeout.Tick -= FrameReady;
			if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134))
				CompositionTarget.Rendered -= FrameReady;
			else
				CompositionTarget.Rendering -= FrameReady;
		}

		void StartTransition()
		{
			if (_disposed) return;
			complete(TryAnimateVisibility(direction, clip, opening: true, activate: activate));
		}
	}

	private bool CanAnimateVisibility(Rectangle clip)
	{
		return CoreWindowDwmAnimation.IsSupported && IsReady && clip.Width > 0 && clip.Height > 0 &&
			PInvoke.GetWindowRect(_host, out RECT bounds) && bounds.right > bounds.left && bounds.bottom > bounds.top;
	}

	internal IFlyoutAnimation? TryAnimateVisibility(DesktopFlyoutPopupDirection direction, Rectangle clip,
		bool opening, bool activate = false)
	{
		if (!CanAnimateVisibility(clip))
		{
			if (opening && _transitionCloaked) _ = UpdateWindowVisibility(false);
			return null;
		}

		if (opening && !_transitionCloaked)
		{
			// Give DWM a full-size window to animate while keeping the initial frame hidden.
			if (!TrySetTransitionCloak(true)) return null;
			_ = UpdateWindowVisibility(true, activate: false);
		}

		if (!CoreWindowDwmAnimation.TryAnimate(_host, clip, direction, opening, ChangeVisibility))
		{
			if (opening) _ = UpdateWindowVisibility(false);
			return null;
		}

		if (opening && activate) ActivateWindow();
		return new CoreWindowDwmAnimation(this, opening);

		bool ChangeVisibility()
		{
			// The shell changes its accent policy after arming DWM and before changing the cloak.
			SetBackdropVisibility(opening);
			if (TrySetTransitionCloak(!opening)) return true;
			if (!opening) SetBackdropVisibility(true);
			return false;
		}
	}

	private bool TrySetTransitionCloak(bool cloaked)
	{
		int value = cloaked ? 1 : 0;
		int result = PInvoke.DwmSetWindowAttribute(_host, DWMWINDOWATTRIBUTE.DWMWA_CLOAK, &value, sizeof(int));
		if (result < 0)
		{
			Debug.WriteLine($"DWM flyout cloak change failed (0x{result:X8}).");
			return false;
		}

		_transitionCloaked = cloaked;
		return true;
	}

	private void ActivateWindow()
	{
		PInvoke.SetForegroundWindow(_host);
		PInvoke.SetFocus(_child);
	}

	public void SetActivationMode(DesktopFlyoutActivationMode activationMode)
	{
		if (_disposed || _host.IsNull) return;
		_neverActivate = activationMode is DesktopFlyoutActivationMode.NeverActivate;
		var style = (WindowExtendedStyles)PInvoke.GetWindowLong(_host, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
		_window.ExtendedStyles = GetFlyoutExtendedStyles(style);
		PInvoke.SetWindowPos(_host, HwndTopmost, 0, 0, 0, 0,
			SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
			SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
	}

	private WindowExtendedStyles GetFlyoutExtendedStyles(WindowExtendedStyles style)
	{
		const WindowExtendedStyles excluded = WindowExtendedStyles.AppWindow | WindowExtendedStyles.DialogModalFrame |
			WindowExtendedStyles.WindowEdge | WindowExtendedStyles.ClientEdge | WindowExtendedStyles.StaticEdge |
			WindowExtendedStyles.NoActivate;
		style = (style & ~excluded) | WindowExtendedStyles.ToolWindow;
		if (_neverActivate) style |= WindowExtendedStyles.NoActivate;
		return style;
	}

	public bool TryPreTranslateMessage(nint message)
	{
		return false;
	}

	bool IDesktopFlyoutHostWindow.NavigateFocus(XamlSourceFocusNavigationReason reason)
	{
		return NavigateFocus();
	}

	internal bool NavigateFocus()
	{
		return _content is not null && FocusManager.TryMoveFocus(FocusNavigationDirection.Next);
	}

	internal void Post(Action action)
	{
		if (!TryPost(action))
		{
			throw new InvalidOperationException("Could not queue work on the CoreWindow host.");
		}
	}

	internal bool TryPost(Action action)
	{
		// Post to the HWND so work is also processed while the XAML window is hidden.
		lock (_postedActions)
		{
			if (_disposed || !PInvoke.PostMessage(_host, ProcessPostedActionMessage, default, default))
			{
				return false;
			}

			_postedActions.Enqueue(action);
			return true;
		}
	}

	private void Initialize()
	{
		_window.Styles = WindowStyles.Popup | WindowStyles.ClipChildren;
		SetActivationMode(DesktopFlyoutActivationMode.Activate);
		UpdateBackdrop();
	}

	private void UpdateBackdrop()
	{
		bool transparent;
		try
		{
			transparent = _window.SystemWindow.As<IWindowPrivate>().set_IsBackgroundTransparent(true).Value >= 0;
		}
		catch (Exception error) when (error is COMException or InvalidCastException)
		{
			Debug.WriteLine(error);
			transparent = false;
		}

		_blurred = transparent && !new AccessibilitySettings().HighContrast && TaskbarTheme.IsTransparencyEnabled();
		_blurred = SetBackdropVisibility(true) && _blurred;
		if (_transitionCloaked || !PInvoke.IsWindowVisible(_host)) SetBackdropVisibility(false);
	}

	private bool SetBackdropVisibility(bool visible)
	{
		// On 1809 the XAML brush samples the host backdrop. State 3 creates a
		// separate DWM blur visual that does not get the window animation's clip.
		var policy = new ACCENT_POLICY
		{
			State = visible && _blurred ? IsWindows1809 ? AcrylicHostBackdrop : BlurBehind : 0,
			Flags = 0x400,
		};
		var attribute = new WINDOWCOMPOSITIONATTRIBDATA
		{
			Attribute = WINDOWCOMPOSITIONATTRIB.WCA_ACCENT_POLICY,
			Data = (nint)(&policy),
			Size = (nuint)sizeof(ACCENT_POLICY),
		};
		try
		{
			return SetWindowCompositionAttribute(_host, ref attribute) != 0;
		}
		catch (EntryPointNotFoundException)
		{
			return false;
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_cancelFirstFrameWait?.Invoke();
		_ = UpdateWindowVisibility(false);
		lock (_postedActions)
		{
			_disposed = true;
			_postedActions.Clear();
		}
		PInvoke.RemoveWindowSubclass(_host, &WindowProcedure, SubclassId);
		_currentHost = null;
		if (_content is not null && PInvoke.IsWindow(_host))
		{
			_window.Content = null;
		}
		_content = null;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
	private static LRESULT WindowProcedure(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclassId, nuint data)
	{
		var host = _currentHost;
		if (host is not null && host._host == window)
		{
			try
			{
				switch (message)
				{
					case PInvoke.WM_STYLECHANGING when unchecked((int)wParam.Value) == (int)WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE:
						// XamlHostingKit can reapply its cached extended styles during a DWM frame change.
						var styles = (STYLESTRUCT*)lParam.Value;
						styles->styleNew = (uint)host.GetFlyoutExtendedStyles((WindowExtendedStyles)styles->styleNew);
						break;
					case PInvoke.WM_SIZE when host._positioning:
						// Position the hosted child after changing the parent bounds.
						return default;
					case ProcessPostedActionMessage:
						Action? action;
						lock (host._postedActions)
						{
							host._postedActions.TryDequeue(out action);
						}
						action?.Invoke();
						return default;
					case PInvoke.WM_ACTIVATE when (ushort)wParam.Value == PInvoke.WA_INACTIVE && PInvoke.IsWindowVisible(window):
						if (PInvoke.GetAncestor((HWND)lParam.Value, GET_ANCESTOR_FLAGS.GA_ROOT) != window)
						{
							host.WindowInactivated?.Invoke(host, EventArgs.Empty);
						}
						break;
					case PInvoke.WM_SETTINGCHANGE:
					case PInvoke.WM_THEMECHANGED:
						host.UpdateBackdrop();
						host.SystemSettingsChanged?.Invoke(host, EventArgs.Empty);
						break;
					case PInvoke.WM_DISPLAYCHANGE:
					case PInvoke.WM_DPICHANGED:
						host.DisplayAreaChanged?.Invoke(host, EventArgs.Empty);
						break;
					case PInvoke.WM_NCDESTROY:
						PInvoke.RemoveWindowSubclass(window, &WindowProcedure, SubclassId);
						_currentHost = null;
						break;
				}
			}
			catch (Exception error)
			{
				Debug.WriteLine(error);
			}
		}
		return PInvoke.DefSubclassProc(window, message, wParam, lParam);
	}
}
