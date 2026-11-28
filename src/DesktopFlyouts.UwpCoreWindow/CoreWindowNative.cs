// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.UI.Core;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.SystemInformation;
using Windows.Win32.System.WinRT;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopFlyouts;

internal static class CoreWindowNative
{
	[StructLayout(LayoutKind.Sequential)]
	internal struct AccentPolicy
	{
		internal int State, Flags, Color, Animation;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct CompositionAttribute
	{
		internal int Attribute;
		internal IntPtr Data;
		internal UIntPtr Size;
	}

	// The .NET Framework marshaller rejects WNDCLASSW* and its managed layout
	// differs from the native layout. Copy the fields into a blittable structure.
	[StructLayout(LayoutKind.Sequential)]
	private struct WindowClass
	{
		internal uint Style;
		internal IntPtr WindowProcedure;
		internal int ClassExtra, WindowExtra;
		internal IntPtr Instance, Icon, Cursor, Background, MenuName, ClassName;
	}

	[DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
	private static extern ushort RegisterClassW(ref WindowClass windowClass);

	internal static unsafe ushort RegisterClass(in WNDCLASSW windowClass)
	{
		var native = new WindowClass
		{
			Style = (uint)windowClass.style,
			WindowProcedure = (IntPtr)windowClass.lpfnWndProc,
			ClassExtra = windowClass.cbClsExtra,
			WindowExtra = windowClass.cbWndExtra,
			Instance = (IntPtr)windowClass.hInstance,
			Icon = (IntPtr)windowClass.hIcon,
			Cursor = (IntPtr)windowClass.hCursor,
			Background = (IntPtr)windowClass.hbrBackground,
			MenuName = (IntPtr)windowClass.lpszMenuName.Value,
			ClassName = (IntPtr)windowClass.lpszClassName.Value,
		};
		return RegisterClassW(ref native);
	}

	[DllImport("ntdll.dll", ExactSpelling = true)]
	internal static extern int RtlGetVersion(ref OSVERSIONINFOEXW version);

	[DllImport("combase.dll", ExactSpelling = true)]
	internal static extern int RoActivateInstance(HSTRING name, [MarshalAs(UnmanagedType.IInspectable)] out object instance);

	[DllImport("combase.dll", ExactSpelling = true)]
	internal static extern int RoGetActivationFactory(HSTRING name, ref Guid iid,
		[MarshalAs(UnmanagedType.IInspectable)] out object factory);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[DllImport("Windows.UI.Xaml.dll", ExactSpelling = true)]
	internal static extern int CreateXamlUIPresenter(
		[MarshalAs(UnmanagedType.IUnknown)] object? hostingFrame,
		[MarshalAs(UnmanagedType.IUnknown)] object? hostingView);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[DllImport("Windows.UI.dll", EntryPoint = "#1500", CharSet = CharSet.Unicode, ExactSpelling = true,
		CallingConvention = CallingConvention.Winapi)]
	internal static extern int CreateHostedCoreWindow(int type, string title, int left, int top, int width, int height,
		uint flags, HWND parent, ref Guid iid, [MarshalAs(UnmanagedType.IInspectable)] out object coreWindow);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[DllImport("user32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool SetWindowCompositionAttribute(HWND window, ref CompositionAttribute attribute);

	[DllImport("combase.dll", EntryPoint = "#100", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
	internal static extern void CoSetASTATestMode(uint mode);

	// The WinRT string API set changed on Windows 10 1511. Bind to the desktop exports across the supported builds.
	[DllImport("combase.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	internal static extern int WindowsCreateString(string value, uint length, out HSTRING handle);

	[DllImport("combase.dll", ExactSpelling = true)]
	internal static extern int WindowsDeleteString(HSTRING handle);

	// CsWin32 uses api-ms-win-shcore-scaling-l1-1-1. Keep the documented desktop export.
	[DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(HMONITOR monitor, MONITOR_DPI_TYPE type, out uint x, out uint y);

	internal static void CheckWin32(bool succeeded, string operation)
	{
		if (!succeeded)
		{
			int error = Marshal.GetLastWin32Error();
			throw new Win32Exception(error, operation + ": " + new Win32Exception(error).Message);
		}
	}
}
#endif
