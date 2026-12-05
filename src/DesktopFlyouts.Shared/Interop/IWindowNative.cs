// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32.Foundation;

namespace DesktopFlyouts;

[GeneratedComInterface, Guid("EECDBF0E-BAE9-4CB6-A68E-9598E1CB57BB")]
internal partial interface IWindowNative
{
	[PreserveSig]
	HRESULT GetWindowHandle(out HWND window);
}
#endif
