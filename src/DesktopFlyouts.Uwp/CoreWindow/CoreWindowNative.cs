// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace DesktopFlyouts;

internal static partial class CoreWindowNative
{
	[StructLayout(LayoutKind.Sequential)]
	internal struct AccentPolicy
	{
		internal int State;
		internal uint Flags;
		internal uint GradientColor;
		internal uint AnimationId;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct CompositionAttribute
	{
		internal int Attribute;
		internal nint Data;
		internal nuint Size;
	}

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("user32.dll")]
	internal static partial int SetWindowCompositionAttribute(HWND window, ref CompositionAttribute attribute);

	[DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
	[LibraryImport("shcore.dll")]
	internal static partial int GetDpiForMonitor(HMONITOR monitor, int dpiType, out uint x, out uint y);

	internal static void CheckWin32(bool succeeded, string operation)
	{
		if (!succeeded)
		{
			int error = Marshal.GetLastPInvokeError();
			throw new Win32Exception(error, operation + ": " + new Win32Exception(error).Message);
		}
	}
}
