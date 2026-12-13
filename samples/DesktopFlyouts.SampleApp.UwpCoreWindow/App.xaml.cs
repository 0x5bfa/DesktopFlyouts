// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;

namespace DesktopFlyouts;

public sealed partial class App : Application
{
	internal App()
	{
		InitializeComponent();
	}

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		TrayIconManager.Default.Initialize();
	}
}
