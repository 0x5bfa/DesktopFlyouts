// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System.Runtime.InteropServices;

namespace DesktopFlyouts;

[ComImport, Guid("06636C29-5A17-458D-8EA2-2422D997A922"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
internal interface IWindowPrivate
{
	[PreserveSig]
	int get_IsBackgroundTransparent(out byte value);

	[PreserveSig]
	int put_IsBackgroundTransparent(byte value);
}
#endif
