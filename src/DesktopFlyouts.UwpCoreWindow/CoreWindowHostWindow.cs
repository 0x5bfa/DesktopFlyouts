// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel.Core;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.WinRT;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;
using RectInt32 = DesktopFlyouts.CoreWindowRect;
using static DesktopFlyouts.CoreWindowNative;

namespace DesktopFlyouts;

/// <summary>Hosts system XAML in the desktop window owned by the hosted application.</summary>
internal sealed class CoreWindowHostWindow : IDesktopFlyoutHostWindow
{
	private const uint ProcessPostedActionMessage = PInvoke.WM_APP;
	private const nuint SlideTimerId = 1;
	private static readonly Guid CoreWindowIid = new("79B9D5F2-879E-4B89-B798-79E47598030C");
	private readonly string _className = "DesktopFlyouts.CoreWindow." + Guid.NewGuid().ToString("N");
	private readonly HINSTANCE _instance = PInvoke.GetModuleHandle(null);
	private readonly WNDPROC _windowProc;
	private readonly Queue<Action> _postedActions = new();
	private readonly int _threadId = Thread.CurrentThread.ManagedThreadId;
	private readonly int _width, _height;
	private IntPtr _host, _child;
	private CoreWindow? _core;
	private IFrameworkViewCom? _framework;
	private HostedCoreApplicationView? _view;
	private Application? _application;
	private Window? _window;
	private UIElement? _content;
	private Action? _restoreBackdrop;
	private Action? _slideTick;
	private bool _classRegistered, _highContrast, _blurred, _running, _disposed;
	private DesktopFlyoutActivationMode _activationMode = DesktopFlyoutActivationMode.Activate;
	private RectInt32? _windowRegion;
	private RectInt32? _windowBounds;
	private Point _slideOffset;
	private HWND _preservedForeground, _preservedActive, _preservedFocus;

	public event EventHandler? WindowInactivated;
	public event EventHandler? SystemSettingsChanged;
	public event EventHandler? DisplayAreaChanged;

	public bool IsReady => !_disposed && _host != IntPtr.Zero && _child != IntPtr.Zero && _framework is not null && _window is not null;
	public double XamlIslandRasterizationScale
	{
		get
		{
			if (_host == IntPtr.Zero) return 1.0D;
			HMONITOR monitor = PInvoke.MonitorFromWindow((HWND)_host, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
			return GetMonitorScale(monitor);
		}
	}
	public bool IsHostBackdropBrushEnabled => _blurred;

	internal static unsafe double GetMonitorScale(Rectangle bounds)
	{
		var rect = new RECT { left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom };
		return GetMonitorScale(PInvoke.MonitorFromRect(&rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));
	}

	private static double GetMonitorScale(HMONITOR monitor)
	{
		return GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _) >= 0 && dpi > 0
			? dpi / 96.0D : 1.0D;
	}

	private CoreWindowHostWindow(int width, int height)
	{
		_width = width;
		_height = height;
		_windowProc = WindowProcedure;
	}

	/// <summary>Creates a host for an initialized XAML application on the calling STA.</summary>
	/// <remarks>Initialize WinRT before calling this method and dispose the host before uninitializing WinRT.</remarks>
	internal static CoreWindowHostWindow CreateHost(Application application, int width = 360, int height = 160)
	{
		if (application is null) throw new ArgumentNullException(nameof(application));
		var host = new CoreWindowHostWindow(width, height);

		try
		{
			host.Initialize(application);
			return host;
		}
		catch
		{
			host.Dispose();
			throw;
		}
	}

	internal static CoreWindowHostWindow CreateFlyoutHost()
	{
		return XamlApplication.Current?.Host ?? throw new InvalidOperationException("Start the XAML application before showing a flyout.");
	}

	public void SetContent(UIElement content)
	{
		if (_disposed) throw new ObjectDisposedException(nameof(CoreWindowHostWindow));
		VerifyThread();
		if (ReferenceEquals(_content, content)) return;
		DetachContent();
		_content = content;
		_window!.Content = content;
		ApplyContentBackdrop(content);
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

	public void MoveAndResize(RectInt32 rect, bool activate = true)
	{
		if (_disposed || _host == IntPtr.Zero || _windowBounds?.Equals(rect) == true) return;
		PositionWindows(rect, _slideOffset, activate, resizeChild: true);
		_windowBounds = rect;
	}

	internal Point ContentOrigin => _windowBounds is { } bounds
		? new(bounds.X + _slideOffset.X, bounds.Y + _slideOffset.Y)
		: Point.Empty;

	internal void SetSlideOffset(int x, int y)
	{
		var offset = new Point(x, y);
		if (_disposed || _slideOffset == offset) return;
		if (_windowBounds is { } bounds)
		{
			PositionWindows(bounds, offset, activate: false, resizeChild: false);
		}
		_slideOffset = offset;
	}

	internal unsafe bool TryStartSlideTimer(Action tick)
	{
		VerifyThread();
		if (PInvoke.SetTimer((HWND)_host, SlideTimerId, 15, null) == 0)
		{
			return false;
		}
		_slideTick = tick;
		return true;
	}

	internal void StopSlideTimer()
	{
		if (_slideTick is null) return;
		_slideTick = null;
		PInvoke.KillTimer((HWND)_host, SlideTimerId);
	}

	private void PositionWindows(RectInt32 bounds, Point offset, bool activate, bool resizeChild)
	{
		var left = bounds.X + Math.Max(0, Math.Min(bounds.Width, offset.X));
		var top = bounds.Y + Math.Max(0, Math.Min(bounds.Height, offset.Y));
		var width = bounds.Width - Math.Min(bounds.Width, Math.Abs(offset.X));
		var height = bounds.Height - Math.Min(bounds.Height, Math.Abs(offset.Y));
		var flags = SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
		var childFlags = resizeChild ? flags : flags | SET_WINDOW_POS_FLAGS.SWP_NOSIZE;

		// DWM blurs the parent HWND. Its client area clips the full-size child.
		CheckWin32(PInvoke.SetWindowPos((HWND)_host, HWND.Null, left, top, width, height,
			activate ? SET_WINDOW_POS_FLAGS.SWP_NOZORDER : flags), "Position the CoreWindow host");
		CheckWin32(PInvoke.SetWindowPos((HWND)_child, HWND.Null,
			bounds.X + offset.X - left, bounds.Y + offset.Y - top, bounds.Width, bounds.Height, childFlags),
			"Position the CoreWindow child");
	}

	public void Maximize(Rectangle workArea, bool activate = true)
	{
		MoveAndResize(new RectInt32 { X = workArea.X, Y = workArea.Y, Width = workArea.Width, Height = workArea.Height }, activate);
	}

	public void SetHWndRectRegion(RectInt32 rect)
	{
		if (_disposed || _windowRegion?.Equals(rect) == true) return;
		if (SetRectRegion((HWND)_host, rect) && SetRectRegion((HWND)_child, rect)) _windowRegion = rect;
	}

	private static bool SetRectRegion(HWND window, RectInt32 rect)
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
		var command = isVisible
			? activate ? SHOW_WINDOW_CMD.SW_SHOW : SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE
			: SHOW_WINDOW_CMD.SW_HIDE;
		PInvoke.ShowWindow((HWND)_host, command);
		PInvoke.ShowWindow((HWND)_child, command);
		if (isVisible && activate)
		{
			PInvoke.SetForegroundWindow((HWND)_host);
			PInvoke.SetFocus((HWND)_child);
		}
		return Task.CompletedTask;
	}

	public void SetActivationMode(DesktopFlyoutActivationMode activationMode)
	{
		if (_disposed || _host == IntPtr.Zero) return;
		_activationMode = activationMode;
		var style = WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST;
		if (activationMode is DesktopFlyoutActivationMode.NeverActivate) style |= WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
		PInvoke.SetWindowLongPtr((HWND)_host, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, new IntPtr((long)style));
		PInvoke.SetWindowPos((HWND)_host, HWND.Null, 0, 0, 0, 0,
			SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
			SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
	}

	public bool TryPreTranslateMessage(nint message)
	{
		return false;
	}

	public bool NavigateFocus(XamlSourceFocusNavigationReason reason = XamlSourceFocusNavigationReason.Programmatic)
	{
		return _window?.Content is not null && FocusManager.TryMoveFocus(FocusNavigationDirection.Next);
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
		// The legacy WinRT projection cannot pass these managed callbacks to CoreDispatcher.
		VerifyThread();
		if (_disposed || !PInvoke.PostMessage((HWND)_host, ProcessPostedActionMessage, default, default))
		{
			return false;
		}

		_postedActions.Enqueue(action);
		return true;
	}

	/// <summary>Runs the hosted message loop on the owning STA.</summary>
	internal unsafe void Run()
	{
		VerifyThread();
		if (_disposed)
		{
			throw new ObjectDisposedException(nameof(CoreWindowHostWindow));
		}

		if (_running)
		{
			throw new InvalidOperationException("The hosted message loop is already running.");
		}

		_running = true;
		try
		{
			// Keep the desktop thread pumping while the hosted XAML window is hidden.
			MSG message;
			while (true)
			{
				int result = PInvoke.GetMessage(&message, HWND.Null, 0, 0).Value;
				CheckWin32(result >= 0, "Read the hosted window message queue");
				if (result == 0)
				{
					Debug.WriteLine($"CoreWindow message loop received WM_QUIT (exit code {message.wParam.Value}).");
					break;
				}

				if (message.hwnd == (HWND)_host && message.message == ProcessPostedActionMessage)
				{
					if (_postedActions.Count > 0)
					{
						_postedActions.Dequeue().Invoke();
					}
					continue;
				}

				if (message.hwnd == (HWND)_host && message.message == PInvoke.WM_TIMER && message.wParam.Value == SlideTimerId)
				{
					_slideTick?.Invoke();
					continue;
				}

				PInvoke.TranslateMessage(&message);
				PInvoke.DispatchMessage(&message);
			}
		}
		finally
		{
			_running = false;
		}
	}

	/// <summary>Exits the hosted XAML message loop on its owning thread.</summary>
	internal void Exit()
	{
		VerifyThread();
		if (_host != IntPtr.Zero)
		{
			PInvoke.PostQuitMessage(0);
		}
	}

	private void VerifyThread()
	{
		if (_threadId != Thread.CurrentThread.ManagedThreadId)
		{
			throw new InvalidOperationException("Call the CoreWindow host on its owning STA thread.");
		}
	}

	private unsafe void Initialize(Application application)
	{
		_application = application;

		fixed (char* className = _className)
		fixed (char* title = "DesktopFlyouts CoreWindow")
		{
			var windowClass = new WNDCLASSW
			{
				lpszClassName = className,
				hInstance = _instance,
				lpfnWndProc = (delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT>)Marshal.GetFunctionPointerForDelegate(_windowProc),
				hCursor = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW),
			};
			CheckWin32(CoreWindowNative.RegisterClass(in windowClass) != 0, "Register the popup window class");
			_classRegistered = true;
			_host = (IntPtr)PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST, className, title,
				WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_CLIPCHILDREN, 0, 0, _width, _height, HWND.Null, HMENU.Null, _instance, null);
		}

		CheckWin32(_host != IntPtr.Zero, "Create the popup HWND");
		Guid iid = CoreWindowIid;
		int result = CreateHostedCoreWindow(2, string.Empty, 0, 0, _width, _height, 0, (HWND)_host, ref iid, out object coreObject);
		if (result < 0)
		{
			throw new COMException($"Create hosted CoreWindow failed (0x{result:X8}).", result);
		}

		CoreWindow core = (CoreWindow)coreObject;
		_core = core;
		result = ((ICoreWindowInterop)(object)core).get_WindowHandle(out _child);
		if (result < 0)
		{
			throw new COMException($"Get CoreWindow HWND failed (0x{result:X8}).", result);
		}

		if (_child == IntPtr.Zero)
		{
			throw new InvalidOperationException("The hosted CoreWindow has no HWND.");
		}

		const string frameworkViewClassName = "Windows.UI.Xaml.FrameworkView";
		result = WindowsCreateString(frameworkViewClassName, (uint)frameworkViewClassName.Length, out HSTRING frameworkViewClass);
		if (result < 0)
		{
			throw new COMException($"Create framework view class name failed (0x{result:X8}).", result);
		}

		IFrameworkViewCom framework;
		try
		{
			result = RoActivateInstance(frameworkViewClass, out object instance);
			if (result < 0)
			{
				throw new COMException($"Activate FrameworkView failed (0x{result:X8}).", result);
			}

			framework = (IFrameworkViewCom)instance;
		}
		finally
		{
			WindowsDeleteString(frameworkViewClass);
		}

		_framework = framework;
		CoreApplicationView? systemView = null;
		try
		{
			systemView = CoreApplication.GetCurrentView();
		}
		catch (Exception error) when (error.HResult == unchecked((int)0x80070490))
		{
			Debug.WriteLine("CoreApplication.GetCurrentView: no current view is registered.");
		}

		var view = new HostedCoreApplicationView(core, systemView);
		try
		{
			result = framework.Initialize(view);
			if (result < 0)
			{
				throw new COMException($"FrameworkView.Initialize failed (0x{result:X8}).", result);
			}

			_view = view;
		}
		catch
		{
			view.Dispose();
			throw;
		}

		result = framework.SetWindow(core);
		if (result < 0)
		{
			throw new COMException($"FrameworkView.SetWindow failed (0x{result:X8}).", result);
		}

		InitializeWindow();
	}

	/// <summary>Releases the hosted window and XAML view on the owning STA.</summary>
	public void Dispose()
	{
		VerifyThread();
		if (_disposed)
		{
			return;
		}

		if (_running)
		{
			throw new InvalidOperationException("Exit the hosted message loop before disposing the host.");
		}

		_disposed = true;
		StopSlideTimer();
		_postedActions.Clear();
		try
		{
			DetachContent();
			if (_window != null) _window.Content = null;
			_content = null;
			_window = null;
		}
		finally
		{
			if (_view != null && _framework != null)
			{
				int result = _framework.Uninitialize();
				Debug.WriteLine($"FrameworkView.Uninitialize: 0x{result:X8}");
			}

			_view?.Dispose();
			_view = null;
			if (_framework != null)
			{
				Marshal.ReleaseComObject(_framework);
				_framework = null;
			}

			if (_core != null)
			{
				Marshal.ReleaseComObject(_core);
				_core = null;
			}

			if (_host != IntPtr.Zero)
			{
				PInvoke.DestroyWindow((HWND)_host);
				_host = IntPtr.Zero;
			}
			if (_classRegistered)
			{
				UnregisterWindowClass();
			}

			GC.KeepAlive(_windowProc);
			GC.KeepAlive(_application);
		}
	}

	private unsafe void UnregisterWindowClass()
	{
		fixed (char* className = _className)
		{
			PInvoke.UnregisterClass(className, _instance);
		}
	}

	private unsafe void InitializeWindow()
	{
		_window = Window.Current ?? throw new InvalidOperationException("System XAML did not create a Window.");
		int transparencyResult;
		try
		{
			transparencyResult = ((IWindowPrivate)(object)_window).put_IsBackgroundTransparent(1);
		}
		catch (COMException error) { transparencyResult = error.ErrorCode; }
		catch (InvalidCastException error) { transparencyResult = error.HResult; }
		Debug.WriteLine($"IWindowPrivate transparent background: 0x{transparencyResult:X8}");
		bool transparent = transparencyResult >= 0;
		if ((IntPtr)PInvoke.GetParent((HWND)_child) != _host)
		{
			PInvoke.SetLastError(WIN32_ERROR.ERROR_SUCCESS);
			CheckWin32(PInvoke.SetParent((HWND)_child, (HWND)_host) != HWND.Null || Marshal.GetLastWin32Error() == 0, "Parent the CoreWindow HWND");
		}
		PInvoke.SetLastError(WIN32_ERROR.ERROR_SUCCESS);
		CheckWin32(PInvoke.SetWindowLongPtr((HWND)_child, WINDOW_LONG_PTR_INDEX.GWL_STYLE,
			new IntPtr((long)(WINDOW_STYLE.WS_CHILD | WINDOW_STYLE.WS_VISIBLE))) != IntPtr.Zero ||
			Marshal.GetLastWin32Error() == 0, "Set the CoreWindow child style");
		CheckWin32(PInvoke.SetWindowPos((HWND)_child, HWND.Null, 0, 0, _width, _height, SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED),
			"Size the CoreWindow child");

		var contrast = new HIGHCONTRASTW { cbSize = (uint)sizeof(HIGHCONTRASTW) };
		_highContrast = PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETHIGHCONTRAST,
			contrast.cbSize, &contrast, 0) && (contrast.dwFlags & HIGHCONTRASTW_FLAGS.HCF_HIGHCONTRASTON) != 0;
		_blurred = false;
		if (!_highContrast && transparent &&
			!Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
				"EnableTransparency", 1), 0))
		{
			var policy = new AccentPolicy { State = 3 };
			var attribute = new CompositionAttribute { Attribute = 19, Data = (IntPtr)(&policy), Size = (UIntPtr)sizeof(AccentPolicy) };
			try { _blurred = SetWindowCompositionAttribute((HWND)_host, ref attribute); }
			catch (EntryPointNotFoundException) { }
		}
		Debug.WriteLine($"DWM blur-behind enabled: {_blurred}");
	}

	private void ApplyContentBackdrop(UIElement content)
	{
		if (content is Panel panel)
		{
			if (_highContrast)
			{
				Windows.UI.Xaml.Media.Brush? original = panel.Background;
				uint rgb = PInvoke.GetSysColor(SYS_COLOR_INDEX.COLOR_WINDOW);
				string color = $"#{(byte)rgb:X2}{(byte)(rgb >> 8):X2}{(byte)(rgb >> 16):X2}";
				var background = (Windows.UI.Xaml.Media.Brush)XamlReader.Load(
					$"<SolidColorBrush xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Color=\"{color}\" />");
				panel.Background = background;
				_restoreBackdrop = () =>
				{
					if (ReferenceEquals(panel.Background, background))
					{
						panel.Background = original;
					}
				};
			}
			else if (_blurred && panel.Background is SolidColorBrush brush)
			{
				double original = brush.Opacity;
				double tinted = original * 0.8;
				brush.Opacity = tinted;
				_restoreBackdrop = () =>
				{
					if (brush.Opacity == tinted)
					{
						brush.Opacity = original;
					}
				};
			}
		}
	}

	private void DetachContent()
	{
		_restoreBackdrop?.Invoke();
		_restoreBackdrop = null;
	}

	private LRESULT WindowProcedure(HWND window, uint message, WPARAM wParam, LPARAM lParam)
	{
		try
		{
			switch (message)
			{
				case PInvoke.WM_ACTIVATE when (ushort)wParam.Value == PInvoke.WA_INACTIVE && PInvoke.IsWindowVisible(window):
					if (PInvoke.GetAncestor((HWND)lParam.Value, GET_ANCESTOR_FLAGS.GA_ROOT) != window)
					{
						WindowInactivated?.Invoke(this, EventArgs.Empty);
					}
					return default;
				case PInvoke.WM_SETTINGCHANGE:
				case PInvoke.WM_THEMECHANGED:
					SystemSettingsChanged?.Invoke(this, EventArgs.Empty);
					break;
				case PInvoke.WM_DISPLAYCHANGE:
				case PInvoke.WM_DPICHANGED:
					DisplayAreaChanged?.Invoke(this, EventArgs.Empty);
					break;
				case PInvoke.WM_CLOSE:
					WindowInactivated?.Invoke(this, EventArgs.Empty);
					return default;
			}
		}
		catch (Exception error)
		{
			Debug.WriteLine(error);
			return default;
		}
		return PInvoke.DefWindowProc(window, message, wParam, lParam);
	}
}
