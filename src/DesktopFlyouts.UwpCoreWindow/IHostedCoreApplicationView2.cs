// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DesktopFlyouts;

[ComVisible(true), Guid("68EB7ADF-917F-48EB-9AEB-7DE53E086AB1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IHostedCoreApplicationView2
{
	[PreserveSig] int GetIids(out uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] out Guid[] values);
	[PreserveSig] int GetRuntimeClassName([MarshalAs(UnmanagedType.HString)] out string? name);
	[PreserveSig] int GetTrustLevel(out int trust);
	[PreserveSig] int GetDispatcher([MarshalAs(UnmanagedType.IInspectable)] out object dispatcher);
}
#endif
