// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if !HAS_UNO

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;
using System.Threading;

#if UWP
using System.Runtime.InteropServices.Marshalling;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
using Windows.Win32.System.Com;
using Windows.Win32.System.WinRT;
using Windows.Win32.System.WinRT.Xaml;
using WinRT;
#elif WASDK
using Microsoft.UI;
using Microsoft.UI.Content;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
#endif

namespace DesktopFlyouts;

internal unsafe partial class XamlIslandHostWindow : IDisposable
{
	private const string WindowClassNamePrefix = "DesktopFlyoutHostClass";
	private const string WindowName = "DesktopFlyoutHostWindow";
	private const string NonRudeProperty = "NonRudeHWND";
	private static readonly Lock s_cbtHookTargetsLock = new();
	private static readonly Dictionary<uint, List<XamlIslandHostWindow>> s_cbtHookTargetsByThread = [];

	[ThreadStatic]
	private static Dictionary<HWND, WeakReference<XamlIslandHostWindow>>? s_hosts;

	private bool _classRegistered;
	private readonly string _windowClassName = $"{WindowClassNamePrefix}.{Guid.NewGuid():N}";

	private HWND _xamlHwnd = default;
	private HHOOK _cbtHook = default;
	private uint _cbtHookThreadId;
	private HWND _preservedForegroundHWnd = default;
	private HWND _preservedActiveHWnd = default;
	private HWND _preservedFocusHWnd = default;
	private readonly HashSet<HWND> _subclassedXamlWindows = [];
	private RectInt32? _windowRegion;
	private bool _destroying;
	private bool _disposed;
	private DesktopFlyoutActivationMode _activationMode = DesktopFlyoutActivationMode.Activate;

#if UWP
	private HWND _coreHwnd = default;
	private CoreWindow? _coreWindow = null;

	private IDesktopWindowXamlSourceNative2 _pdwxsn2 = null!;

	internal bool IsHostBackdropBrushEnabled { get; private set; }
#endif

	internal HWND HWnd
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get;
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private set;
	}

	internal DesktopWindowXamlSource? DesktopWindowXamlSource
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get;
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private set;
	}

	internal Rect WindowSize
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			RECT rect;
			PInvoke.GetWindowRect(HWnd, &rect);
			return new(rect.X, rect.Y, rect.Width, rect.Height);
		}
	}

	internal double XamlIslandRasterizationScale
	{
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		get
		{
			var window = _xamlHwnd.IsNull ? HWnd : _xamlHwnd;
			var dpi = PInvoke.GetDpiForWindow(window);
			if (dpi > 0)
			{
				return dpi / 96.0D;
			}

#if UWP
			return 1.0D;
#else
			var scale = DesktopWindowXamlSource?.SiteBridge.SiteView.RasterizationScale ?? 1.0D;
			return double.IsFinite(scale) && scale > 0 ? scale : 1.0D;
#endif
		}
	}

	internal event EventHandler? WindowInactivated;
	internal event EventHandler? SystemSettingsChanged;
	internal event EventHandler? DisplayAreaChanged;

	internal event EventHandler? CloseRequested;

	private bool _wrappingFocus;
	internal bool ActivationDenied { get; private set; }
	internal bool HasForeground => IsReady && IsFlyoutWindow(PInvoke.GetForegroundWindow());
	internal bool TrackingOwnedPopup { get; private set; }

	internal bool IsReady => !_disposed && !_destroying && PInvoke.IsWindow(HWnd) && PInvoke.IsWindow(_xamlHwnd);

	internal XamlIslandHostWindow()
	{
		try
		{
			WNDCLASSW wndClass = default;
			wndClass.lpfnWndProc = &HostWindowProc;
			wndClass.hInstance = PInvoke.GetModuleHandle(null);

			fixed (char* className = _windowClassName, windowName = WindowName)
			{
				wndClass.lpszClassName = className;
				if (PInvoke.RegisterClass(&wndClass) == 0)
				{
					throw new Win32Exception(Marshal.GetLastPInvokeError());
				}
				_classRegistered = true;

				HWnd = PInvoke.CreateWindowEx(
					WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST,
					className, windowName, WINDOW_STYLE.WS_POPUP, 0, 0, 0, 0,
					HWND.Null, HMENU.Null, wndClass.hInstance, null);
				if (HWnd.IsNull)
				{
					throw new Win32Exception(Marshal.GetLastPInvokeError());
				}
			}

			// Creation messages use DefWindowProc until CreateWindowEx returns.
			(s_hosts ??= new())[HWnd] = new(this);
			// The clipped host still spans the monitor. Opt out of shell full-screen
			// detection before the first show so opening a flyout doesn't trigger Do not disturb.
			if (!PInvoke.SetProp(HWnd, NonRudeProperty, new HANDLE(1)))
			{
				Trace.TraceWarning($"Could not set {NonRudeProperty} on the flyout host (error {Marshal.GetLastPInvokeError()}).");
			}

			// Both window regions use offsets from the physical left edge.
			EnsureLeftToRight(HWnd);
			InitializeDesktopWindowXamlSource();
			EnsureLeftToRight(_xamlHwnd);
			DesktopWindowXamlSource!.TakeFocusRequested += Source_TakeFocusRequested;
			if (!IsReady)
			{
				throw new InvalidOperationException("XAML Island initialization did not produce a live window.");
			}
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	private static void EnsureLeftToRight(HWND window)
	{
		var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
		if ((style & WINDOW_EX_STYLE.WS_EX_LAYOUTRTL) != 0)
		{
			PInvoke.SetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)(style & ~WINDOW_EX_STYLE.WS_EX_LAYOUTRTL));
		}
	}

	internal void SetContent(UIElement content)
	{
		if (_disposed)
		{
			return;
		}

		DesktopWindowXamlSource!.Content = content;
		ApplyActivationModeToWindows();
	}

	internal void PreserveActivationState()
	{
		if (_disposed)
		{
			return;
		}

		_preservedForegroundHWnd = PInvoke.GetForegroundWindow();
		_preservedActiveHWnd = PInvoke.GetActiveWindow();
		_preservedFocusHWnd = PInvoke.GetFocus();
	}

	internal void RestoreActivationState()
	{
		if (_disposed)
		{
			return;
		}

		if (!_preservedForegroundHWnd.IsNull)
		{
			PInvoke.SetForegroundWindow(_preservedForegroundHWnd);
		}

		if (!_preservedActiveHWnd.IsNull)
		{
			PInvoke.SetActiveWindow(_preservedActiveHWnd);
		}

		if (!_preservedFocusHWnd.IsNull)
		{
			PInvoke.SetFocus(_preservedFocusHWnd);
		}
	}

	internal void MoveAndResize(RectInt32 rect, bool activate = true)
	{
		if (_disposed)
		{
			return;
		}

		RECT currentBounds;
		if (PInvoke.GetWindowRect(HWnd, &currentBounds)
			&& currentBounds.left == rect.X
			&& currentBounds.top == rect.Y
			&& currentBounds.right - currentBounds.left == rect.Width
			&& currentBounds.bottom - currentBounds.top == rect.Height)
		{
			return;
		}

		// Size the island through WinUI's site bridge (or WM_SIZE for UWP) only.
		var flags = activate ? 0 : SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
		PInvoke.SetWindowPos(HWnd, HWND.HWND_TOP, rect.X, rect.Y, rect.Width, rect.Height, flags);
	}

	internal void Maximize(System.Drawing.Rectangle workArea, bool activate = true)
	{
		MoveAndResize(new RectInt32 { X = workArea.X, Y = workArea.Y, Width = workArea.Width, Height = workArea.Height }, activate);
	}

	internal void SetHWndRectRegion(RectInt32 rect)
	{
		if (_disposed || _windowRegion?.Equals(rect) == true)
		{
			return;
		}

		var hostUpdated = SetWindowRectRegion(HWnd, rect);
		var islandUpdated = SetWindowRectRegion(_xamlHwnd, rect);
		if (hostUpdated && islandUpdated)
		{
			_windowRegion = rect;
		}
	}

	private static bool SetWindowRectRegion(HWND hWnd, RectInt32 rect)
	{
		HRGN region = PInvoke.CreateRectRgn(rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height);
		if (region.IsNull)
		{
			return false;
		}

		if (PInvoke.SetWindowRgn(hWnd, region, false) == 0)
		{
			PInvoke.DeleteObject(region);
			return false;
		}

		return true;
	}

	internal ValueTask UpdateWindowVisibility(bool isVisible, bool activate = true)
	{
		if (!IsReady)
		{
			return default;
		}

		TrackingOwnedPopup = false;
		ActivationDenied = false;
		var command = isVisible
			? activate ? SHOW_WINDOW_CMD.SW_SHOW : SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE
			: SHOW_WINDOW_CMD.SW_HIDE;

		PInvoke.ShowWindow(HWnd, command);
#if UWP
		PInvoke.ShowWindow(_xamlHwnd, command);
#else
		if (isVisible)
		{
			if (activate)
			{
				DesktopWindowXamlSource?.SiteBridge.Show();
			}
			else
			{
				PInvoke.ShowWindow(_xamlHwnd, command);
			}
		}
		else
		{
			DesktopWindowXamlSource?.SiteBridge.Hide();
		}
#endif

		if (isVisible)
		{
			ApplyActivationModeToWindows();

			if (activate)
			{
				ActivationDenied = !PInvoke.SetForegroundWindow(HWnd) && !HasForeground;
			}
		}

		return default;
	}

	internal void SetActivationMode(DesktopFlyoutActivationMode activationMode)
	{
		if (!IsReady)
		{
			return;
		}

		_activationMode = activationMode;
		ApplyActivationModeToWindows();
	}

	private void ApplyActivationModeToWindows()
	{
		var neverActivate = _activationMode is DesktopFlyoutActivationMode.NeverActivate;
		UpdateCbtHook(neverActivate);
		if (neverActivate)
		{
			RefreshXamlIslandWindowSubclasses();
		}

		SetNoActivateStyle(HWnd, neverActivate);

		foreach (var hWnd in new List<HWND>(_subclassedXamlWindows))
		{
			SetNoActivateStyle(hWnd, neverActivate);
		}

		if (!neverActivate)
		{
			UnsubclassXamlIslandWindows();
		}
	}

	private void UpdateCbtHook(bool enabled)
	{
		if (enabled)
		{
			EnsureCbtHook();
			return;
		}

		RemoveCbtHook();
	}

	private void EnsureCbtHook()
	{
		if (_cbtHook != HHOOK.Null)
		{
			return;
		}

		_cbtHookThreadId = PInvoke.GetCurrentThreadId();
		_cbtHook = PInvoke.SetWindowsHookEx(
			WINDOWS_HOOK_ID.WH_CBT,
			&CbtHookProc,
			HINSTANCE.Null,
			_cbtHookThreadId);

		if (_cbtHook != HHOOK.Null)
		{
			RegisterCbtHookTarget(_cbtHookThreadId);
		}
	}

	private void RemoveCbtHook()
	{
		if (_cbtHook == HHOOK.Null)
		{
			return;
		}

		PInvoke.UnhookWindowsHookEx(_cbtHook);
		_cbtHook = default;
		UnregisterCbtHookTarget(_cbtHookThreadId);
		_cbtHookThreadId = 0;
	}

	private void RegisterCbtHookTarget(uint threadId)
	{
		lock (s_cbtHookTargetsLock)
		{
			if (!s_cbtHookTargetsByThread.TryGetValue(threadId, out var targets))
			{
				targets = [];
				s_cbtHookTargetsByThread[threadId] = targets;
			}

			if (!targets.Contains(this))
			{
				targets.Add(this);
			}
		}
	}

	private void UnregisterCbtHookTarget(uint threadId)
	{
		if (threadId == 0)
		{
			return;
		}

		lock (s_cbtHookTargetsLock)
		{
			if (!s_cbtHookTargetsByThread.TryGetValue(threadId, out var targets))
			{
				return;
			}

			targets.Remove(this);
			if (targets.Count == 0)
			{
				s_cbtHookTargetsByThread.Remove(threadId);
			}
		}
	}

	private static XamlIslandHostWindow[] GetCbtHookTargets(uint threadId)
	{
		lock (s_cbtHookTargetsLock)
		{
			return s_cbtHookTargetsByThread.TryGetValue(threadId, out var targets)
				? [.. targets]
				: [];
		}
	}

#if UWP
	public bool TryPreTranslateMessage(nint message)
	{
		if (!IsReady)
		{
			return false;
		}

		BOOL result = false;

		_pdwxsn2.PreTranslateMessage((MSG*)message, &result);

		return result;
	}
#endif

	private void Source_TakeFocusRequested(DesktopWindowXamlSource sender, DesktopWindowXamlSourceTakeFocusRequestedEventArgs args)
	{
		var reason = args.Request.Reason;
		if (_wrappingFocus || !HasForeground || _activationMode is DesktopFlyoutActivationMode.NeverActivate ||
			reason is not (XamlSourceFocusNavigationReason.First or XamlSourceFocusNavigationReason.Last))
		{
			return;
		}

		try
		{
			_wrappingFocus = true;
			NavigateFocus(reason);
		}
		finally
		{
			_wrappingFocus = false;
		}
	}

	internal bool NavigateFocus(XamlSourceFocusNavigationReason reason = XamlSourceFocusNavigationReason.Programmatic)
	{
		if (!IsReady || _activationMode is DesktopFlyoutActivationMode.NeverActivate)
		{
			return false;
		}

		PInvoke.SetFocus(_xamlHwnd);

		var result = DesktopWindowXamlSource?.NavigateFocus(new(reason));
		return result?.WasFocusMoved ?? false;
	}

	private static void SetNoActivateStyle(HWND hWnd, bool enabled)
	{
		if (hWnd.IsNull)
		{
			return;
		}

		var exStyle = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(hWnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
		exStyle = enabled
			? exStyle | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
			: exStyle & ~WINDOW_EX_STYLE.WS_EX_NOACTIVATE;

		PInvoke.SetWindowLong(hWnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)exStyle);
		PInvoke.SetWindowPos(
			hWnd,
			HWND.Null,
			0,
			0,
			0,
			0,
			SET_WINDOW_POS_FLAGS.SWP_NOMOVE |
			SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
			SET_WINDOW_POS_FLAGS.SWP_NOZORDER |
			SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE |
			SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
	}

	private void RefreshXamlIslandWindowSubclasses()
	{
		if (_xamlHwnd.IsNull)
		{
			return;
		}

		SubclassXamlIslandWindow(_xamlHwnd);
		SubclassChildWindows(HWnd);
		SubclassChildWindows(_xamlHwnd);
	}

	private void SubclassChildWindows(HWND parentHWnd)
	{
		for (var childHWnd = PInvoke.GetWindow(parentHWnd, GET_WINDOW_CMD.GW_CHILD);
			!childHWnd.IsNull;
			childHWnd = PInvoke.GetWindow(childHWnd, GET_WINDOW_CMD.GW_HWNDNEXT))
		{
			SubclassXamlIslandWindow(childHWnd);
			SubclassChildWindows(childHWnd);
		}
	}

	private void SubclassXamlIslandWindow(HWND hWnd)
	{
		if (!_subclassedXamlWindows.Contains(hWnd) &&
			PInvoke.GetWindowThreadProcessId(hWnd, null) == PInvoke.GetCurrentThreadId() &&
			PInvoke.SetWindowSubclass(hWnd, &XamlWindowProc, (nuint)HWnd.Value, 0))
		{
			_subclassedXamlWindows.Add(hWnd);
		}
	}

	private void UnsubclassXamlIslandWindows()
	{
		foreach (var hWnd in _subclassedXamlWindows)
		{
			PInvoke.RemoveWindowSubclass(hWnd, &XamlWindowProc, (nuint)HWnd.Value);
		}

		_subclassedXamlWindows.Clear();
	}

	private void InitializeDesktopWindowXamlSource()
	{
		DesktopWindowXamlSource = new();

#if UWP
		_pdwxsn2 = QueryHostInterface<IDesktopWindowXamlSourceNative2>(
			(IWinRTObject)DesktopWindowXamlSource, IID.IID_IDesktopWindowXamlSourceNative2);
		Marshal.ThrowExceptionForHR(_pdwxsn2.AttachToWindow(HWnd));
		HWND xamlHwnd = default;
		Marshal.ThrowExceptionForHR(_pdwxsn2.get_WindowHandle(&xamlHwnd));
		_xamlHwnd = xamlHwnd;

		// DesktopWindowXamlSource is hosted by a Win32 window. Opt that window into
		// Composition host backdrop sampling (Windows 11+); XAML transparency alone
		// does not enable it. This does not paint a backdrop across the whole host.
		BOOL enableHostBackdrop = true;
		IsHostBackdropBrushEnabled = SUCCEEDED(PInvoke.DwmSetWindowAttribute(
			HWnd,
			Windows.Win32.Graphics.Dwm.DWMWINDOWATTRIBUTE.DWMWA_USE_HOSTBACKDROPBRUSH,
			&enableHostBackdrop,
			(uint)sizeof(BOOL)));

		RECT wRect;
		PInvoke.GetClientRect(HWnd, &wRect);
		PInvoke.SetWindowPos(_xamlHwnd, HWND.Null, 0, 0, wRect.right - wRect.left, wRect.bottom - wRect.top, SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);

		var xst = Window.Current.As<IXamlSourceTransparency>();
		xst.set_IsBackgroundTransparent(true);

		// Get CoreWindow and its HWND
		_coreWindow = CoreWindow.GetForCurrentThread();
		var pcwi = QueryHostInterface<ICoreWindowInterop>((IWinRTObject)_coreWindow, IID.IID_ICoreWindowInterop);
		HWND coreHwnd = default;
		Marshal.ThrowExceptionForHR(pcwi.get_WindowHandle(&coreHwnd));
		_coreHwnd = coreHwnd;

#elif WASDK
		DesktopWindowXamlSource!.Initialize(Win32Interop.GetWindowIdFromWindow(HWnd));
		DesktopWindowXamlSource.SiteBridge.ResizePolicy = ContentSizePolicy.ResizeContentToParentWindow;
		_xamlHwnd = (HWND)Win32Interop.GetWindowFromWindowId(DesktopWindowXamlSource.SiteBridge.WindowId);
#endif

		ApplyActivationModeToWindows();
	}

#if UWP
	private static T QueryHostInterface<T>(IWinRTObject source, Guid iid)
	{
		void* result = null;
		var hr = ((IUnknown*)source.NativeObject.ThisPtr)->QueryInterface(&iid, &result);
		GC.KeepAlive(source);
		Marshal.ThrowExceptionForHR(hr);
		try
		{
			return (T)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance((nint)result, CreateObjectFlags.None);
		}
		finally
		{
			Marshal.Release((nint)result);
		}
	}
#endif

	private static XamlIslandHostWindow? FindHost(HWND window)
	{
		return s_hosts is not null && s_hosts.TryGetValue(window, out var reference) &&
			reference.TryGetTarget(out var host) ? host : null;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
	private static LRESULT HostWindowProc(HWND window, uint message, WPARAM wParam, LPARAM lParam)
	{
		try
		{
			var host = FindHost(window);
			if (message == PInvoke.WM_NCDESTROY)
			{
				PInvoke.RemoveProp(window, NonRudeProperty);
				s_hosts?.Remove(window);
				host?.OnHostDestroyed();
			}
			else if (host is not null && !host._disposed && !host._destroying)
			{
				return host.WndProc(window, message, wParam, lParam);
			}
		}
		catch (Exception error)
		{
			Trace.TraceError(error.ToString());
			if (message == PInvoke.WM_CLOSE)
			{
				return default;
			}
		}

		return PInvoke.DefWindowProc(window, message, wParam, lParam);
	}

	private void OnHostDestroyed()
	{
		HWnd = default;
		_xamlHwnd = default;
#if UWP
		_coreHwnd = default;
#endif
		if (!_disposed)
		{
			QueueCloseRequest();
		}
	}

	private void QueueCloseRequest()
	{
		if (CloseRequested is null)
		{
			return;
		}

#if UWP
		_ = _coreWindow?.Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, Notify);
#else
		DispatcherQueue.GetForCurrentThread()?.TryEnqueue(Notify);
#endif

		void Notify()
		{
			if (!_disposed)
			{
				try
				{
					CloseRequested?.Invoke(this, EventArgs.Empty);
				}
				catch (Exception error)
				{
					Trace.TraceError(error.ToString());
				}
			}
		}
	}

	private LRESULT WndProc(HWND hWnd, uint uMsg, WPARAM wParam, LPARAM lParam)
	{
		switch (uMsg)
		{
			case PInvoke.WM_DESTROY:
				// External DestroyWindow bypasses Dispose. Release the island while its child
				// HWND is still alive, before Windows destroys it and sends WM_NCDESTROY.
				_destroying = true;
				ReleaseXamlIsland();
				return PInvoke.DefWindowProc(hWnd, uMsg, wParam, lParam);
			case PInvoke.WM_CLOSE:
				QueueCloseRequest();
				return default;
#if UWP
			case PInvoke.WM_SIZE:
				{
					var x = LOWORD(lParam);
					var y = HIWORD(lParam);

					if (_xamlHwnd != default)
					{
						PInvoke.SetWindowPos(_xamlHwnd, HWND.Null, 0, 0, x, y, SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
					}

					if (_coreHwnd != default)
					{
						PInvoke.SendMessage(_coreHwnd, PInvoke.WM_SIZE, (WPARAM)(nuint)x, y);
					}
				}
				break;
#endif
			case PInvoke.WM_SETTINGCHANGE:
			case PInvoke.WM_THEMECHANGED:
				{
#if UWP
					// Process CoreWindow message
					if (_coreHwnd != default)
					{
						PInvoke.SendMessage(_coreHwnd, uMsg, wParam, lParam);
					}
#endif
					if (uMsg == PInvoke.WM_SETTINGCHANGE)
					{
						DisplayAreaChanged?.Invoke(this, EventArgs.Empty);
					}

					if (uMsg != PInvoke.WM_SETTINGCHANGE || (uint)(nuint)wParam != (uint)Windows.Win32.UI.WindowsAndMessaging.SYSTEM_PARAMETERS_INFO_ACTION.SPI_SETWORKAREA)
					{
						SystemSettingsChanged?.Invoke(this, EventArgs.Empty);
					}
				}
				break;
			case PInvoke.WM_DISPLAYCHANGE:
			case PInvoke.WM_DPICHANGED:
				DisplayAreaChanged?.Invoke(this, EventArgs.Empty);
				break;
			case PInvoke.WM_SETFOCUS:
				{
					if (_activationMode is DesktopFlyoutActivationMode.NeverActivate)
					{
						RestoreActivationState();
						return (LRESULT)0;
					}

					if (_xamlHwnd != default)
					{
						PInvoke.SetFocus(_xamlHwnd);
					}

					return (LRESULT)0;
				}
			case PInvoke.WM_ACTIVATE:
				TrackingOwnedPopup = false;
				if (LOWORD((nint)(nuint)wParam) == PInvoke.WA_INACTIVE && PInvoke.IsWindowVisible(hWnd))
				{
					TrackingOwnedPopup = IsFlyoutWindow((HWND)lParam.Value);
					if (!TrackingOwnedPopup)
					{
						WindowInactivated?.Invoke(this, EventArgs.Empty);
					}
				}
				return _activationMode is DesktopFlyoutActivationMode.NeverActivate
					? default : PInvoke.DefWindowProc(hWnd, uMsg, wParam, lParam);
			case PInvoke.WM_MOUSEACTIVATE:
				{
					if (_activationMode is DesktopFlyoutActivationMode.NeverActivate)
					{
						RestoreActivationState();
						return (LRESULT)(int)PInvoke.MA_NOACTIVATE;
					}

					return PInvoke.DefWindowProc(hWnd, uMsg, wParam, lParam);
				}
			default:
				{
					return PInvoke.DefWindowProc(hWnd, uMsg, wParam, lParam);
				}
		}

		return (LRESULT)0;
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
	private static LRESULT XamlWindowProc(HWND window, uint message, WPARAM wParam, LPARAM lParam, nuint subclassId, nuint data)
	{
		try
		{
			var host = FindHost((HWND)(nint)subclassId);
			if (message == PInvoke.WM_NCDESTROY)
			{
				PInvoke.RemoveWindowSubclass(window, &XamlWindowProc, subclassId);
				host?._subclassedXamlWindows.Remove(window);
			}
			else if (host is not null && host._activationMode is DesktopFlyoutActivationMode.NeverActivate &&
				(message == PInvoke.WM_MOUSEACTIVATE || message == PInvoke.WM_SETFOCUS))
			{
				host.RestoreActivationState();
				return message == PInvoke.WM_MOUSEACTIVATE ? (LRESULT)(int)PInvoke.MA_NOACTIVATE : default;
			}
		}
		catch (Exception error)
		{
			Debug.WriteLine(error);
		}

		return PInvoke.DefSubclassProc(window, message, wParam, lParam);
	}

	[UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
	private static LRESULT CbtHookProc(int code, WPARAM wParam, LPARAM lParam)
	{
		try
		{
			if (code >= 0 && (code == PInvoke.HCBT_ACTIVATE || code == PInvoke.HCBT_SETFOCUS))
			{
				var targetHWnd = (HWND)(nint)(nuint)wParam;
				foreach (var target in GetCbtHookTargets(PInvoke.GetCurrentThreadId()))
				{
					if (target._activationMode is DesktopFlyoutActivationMode.NeverActivate && target.IsFlyoutWindow(targetHWnd))
					{
						target.RestoreActivationState();
						return (LRESULT)1;
					}
				}
			}
		}
		catch (Exception error)
		{
			Debug.WriteLine(error);
		}

		return PInvoke.CallNextHookEx(HHOOK.Null, code, wParam, lParam);
	}

	private bool IsFlyoutWindow(HWND hWnd)
	{
		if (hWnd.IsNull)
		{
			return false;
		}

		if (hWnd == HWnd || hWnd == _xamlHwnd)
		{
			return true;
		}

		if (_subclassedXamlWindows.Contains(hWnd))
		{
			return true;
		}

		if (!HWnd.IsNull && PInvoke.IsChild(HWnd, hWnd))
		{
			return true;
		}

		if (!_xamlHwnd.IsNull && PInvoke.IsChild(_xamlHwnd, hWnd))
		{
			return true;
		}

		var rootHWnd = PInvoke.GetAncestor(hWnd, GET_ANCESTOR_FLAGS.GA_ROOT);
		if (!rootHWnd.IsNull && (rootHWnd == HWnd || rootHWnd == _xamlHwnd))
		{
			return true;
		}

		var rootOwnerHWnd = PInvoke.GetAncestor(hWnd, GET_ANCESTOR_FLAGS.GA_ROOTOWNER);
		return !rootOwnerHWnd.IsNull && (rootOwnerHWnd == HWnd || rootOwnerHWnd == _xamlHwnd);
	}

	private void ReleaseXamlIsland()
	{
		RemoveCbtHook();
		UnsubclassXamlIslandWindows();

		var source = DesktopWindowXamlSource;
		DesktopWindowXamlSource = null;
		if (source is not null)
		{
			try
			{
				try
				{
					source.TakeFocusRequested -= Source_TakeFocusRequested;
					source.Content = null;
				}
				finally
				{
					source.Dispose();
				}
			}
			catch (Exception error)
			{
				Trace.TraceError(error.ToString());
			}
		}
#if UWP
		_pdwxsn2 = null!;
#endif
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		ReleaseXamlIsland();
#if UWP
		// WM_NCDESTROY uses this dispatcher to notify the owner after external destruction.
		_coreWindow = null;
#endif

		if (!_destroying && !HWnd.IsNull)
		{
			PInvoke.DestroyWindow(HWnd);
		}
		if (_classRegistered)
		{
			fixed (char* className = _windowClassName)
			{
				PInvoke.UnregisterClass(className, PInvoke.GetModuleHandle(null));
			}
		}
	}
}
#endif
