// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if !HAS_UNO

using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32.Foundation;
using Windows.Win32.System.WinRT;

namespace DesktopFlyouts;

[GeneratedComInterface, Guid("06636C29-5A17-458D-8EA2-2422D997A922")]
internal partial interface IWindowPrivate // aka IXamlSourceTransparency
{
	[PreserveSig()]
	HRESULT GetIids(out int iidCount, out nint iids);

	[PreserveSig]
	HRESULT GetRuntimeClassName(out HSTRING className);

	[PreserveSig]
	HRESULT GetTrustLevel(out int trustLevel);

	[PreserveSig]
	HRESULT get_IsBackgroundTransparent([MarshalAs(UnmanagedType.I1)] out bool pvalue);

	[PreserveSig]
	HRESULT set_IsBackgroundTransparent([MarshalAs(UnmanagedType.I1)] bool value);
}
#endif
