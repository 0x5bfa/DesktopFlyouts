// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System.Runtime.InteropServices;
using Windows.UI.Xaml;

namespace DesktopFlyouts;

[StructLayout(LayoutKind.Sequential)]
internal struct HostingParameters
{
	internal int Left, Top, Width, Height;
	internal byte Transparent, NavigationClient;
}

[ComImport, Guid("C45F3F8C-61E6-4F9A-BE88-FE4FE6E64F5F"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
internal interface IFrameworkApplicationStaticsPrivate
{
	[PreserveSig]
	int StartInCoreWindowHostingMode(HostingParameters parameters, ApplicationInitializationCallback callback);
}
#endif
