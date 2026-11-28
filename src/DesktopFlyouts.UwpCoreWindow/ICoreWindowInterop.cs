// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.Runtime.InteropServices;

namespace DesktopFlyouts;

[ComImport, Guid("45D64A29-A63E-4CB6-B498-5781D298CB4F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICoreWindowInterop
{
	[PreserveSig]
	int get_WindowHandle(out IntPtr window);
}
#endif
