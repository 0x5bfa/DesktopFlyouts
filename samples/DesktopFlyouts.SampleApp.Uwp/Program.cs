// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Runtime.Versioning;
using Windows.ApplicationModel;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.WinRT;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopFlyouts;

public class Program
{
	[SupportedOSPlatformGuard("windows10.0.22000")]
	internal static bool UseXamlIslands { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

	[STAThread]
	static void Main()
	{
		if (UseXamlIslands)
		{
			PInvoke.RoInitialize(RO_INIT_TYPE.RO_INIT_SINGLETHREADED);
			if (!HasPackageIdentity() || !HasWinUIFramework())
			{
				PInvoke.MessageBox(HWND.Null,
					"XAML Islands requires Microsoft.UI.Xaml.2.8. Launch the UWP sample using the Local Machine (Packaged) profile in Visual Studio.",
					"DesktopFlyouts sample app (UWP)", MESSAGEBOX_STYLE.MB_OK | MESSAGEBOX_STYLE.MB_ICONERROR);
				return;
			}

			new App().RunXamlIslands();
			return;
		}

		XamlApplication.Start(_ => new App());
	}

	private static unsafe bool HasPackageIdentity()
	{
		uint length = 0;
		return PInvoke.GetCurrentPackageFullName(&length, default) == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER;
	}

	private static bool HasWinUIFramework()
	{
		foreach (var dependency in Package.Current.Dependencies)
		{
			if (dependency.Id.Name == "Microsoft.UI.Xaml.2.8") return true;
		}
		return false;
	}
}
