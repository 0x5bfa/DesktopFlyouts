// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DesktopFlyouts;

// Managed implementation of the application-view interface expected by hosted system XAML.
[ComVisible(true), Guid("638BB2DB-451D-4661-B099-414F34FFB9F1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IHostedCoreApplicationView
{
	[PreserveSig] int GetIids(out uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] out Guid[] values);
	[PreserveSig] int GetRuntimeClassName([MarshalAs(UnmanagedType.HString)] out string? name);
	[PreserveSig] int GetTrustLevel(out int trust);
	[PreserveSig] int GetCoreWindow([MarshalAs(UnmanagedType.IInspectable)] out object core);
	[PreserveSig] int AddActivated([MarshalAs(UnmanagedType.Interface)] object handler, out long token);
	[PreserveSig] int RemoveActivated(long token);
	[PreserveSig] int GetIsMain(out byte value);
	[PreserveSig] int GetIsHosted(out byte value);
}
#endif
