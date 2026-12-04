// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.Win32;
using Windows.Win32.System.WinRT;

namespace DesktopFlyouts;

public class Program
{
	[STAThread]
	static void Main()
	{
		// Enable one startup path for the host you want to debug.
		//RunXamlIslands();
		RunCoreWindow();
	}

	private static void RunCoreWindow() => XamlApplication.Start(_ => new CoreWindowApp());

	private static void RunXamlIslands()
	{
		PInvoke.RoInitialize(RO_INIT_TYPE.RO_INIT_SINGLETHREADED);
		_ = new IslandApplication();
	}
}
