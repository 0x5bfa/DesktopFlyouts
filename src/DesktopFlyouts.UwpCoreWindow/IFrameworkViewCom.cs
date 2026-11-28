// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System.Runtime.InteropServices;

namespace DesktopFlyouts;

[ComImport, Guid("FAAB5CD0-8924-45AC-AD0F-A08FAE5D0324"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
internal interface IFrameworkViewCom
{
	[PreserveSig]
	int Initialize(IHostedCoreApplicationView applicationView);

	[PreserveSig]
	int SetWindow([MarshalAs(UnmanagedType.IInspectable)] object window);

	[PreserveSig]
	int Load([MarshalAs(UnmanagedType.HString)] string entryPoint);

	[PreserveSig]
	int Run();

	[PreserveSig]
	int Uninitialize();
}
#endif
