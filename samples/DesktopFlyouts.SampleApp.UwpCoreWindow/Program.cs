// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts;

public static class Program
{
	[System.STAThread]
	private static void Main()
	{
		XamlHostingKit.XamlApplication.Start(_ => new App());
	}
}
