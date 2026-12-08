// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Runtime.Versioning;
using Windows.UI.Xaml;

namespace DesktopFlyouts;

[SupportedOSPlatform("windows10.0.17763")]
public sealed partial class MainDesktopMenuFlyout : DesktopMenuFlyout
{
	public MainDesktopMenuFlyout()
	{
		InitializeComponent();
	}

	private void Exit_Click(object sender, RoutedEventArgs e)
	{
		App.ExitApplication();
	}
}
