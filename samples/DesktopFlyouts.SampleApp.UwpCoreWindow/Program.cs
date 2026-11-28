// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

namespace DesktopFlyouts.SampleApp;

internal static class Program
{
	[STAThread]
	private static int Main()
	{
		App? app = null;
		using var application = XamlApplication.Start(() => app = new App());
		app!.Start();
		application.Run();

		return 0;
	}
}
