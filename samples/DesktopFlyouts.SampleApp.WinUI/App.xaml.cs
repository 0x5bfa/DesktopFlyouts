// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;
using Windows.ApplicationModel;

namespace DesktopFlyouts;

public partial class App : Application
{
	private Window? _window;

	public App()
	{
		InitializeComponent();

		AppDomain.CurrentDomain.ProcessExit += AppDomain_ProcessExit;
	}

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		TrayIconManager.Default.Initialize(new(
			Path.Combine(Package.Current.InstalledLocation.Path, "Assets\\Tray.ico"),
			"DesktopFlyouts sample app (WinUI)",
			new("28DE460A-8BD6-4539-A406-5F685584FD4D")));

		_window = new Window
		{
			Title = "Shell Flyout Sample App",
			SystemBackdrop = new MicaBackdrop(),
		};
		_window.AppWindow.Resize(new(600, 900));
		_window.ExtendsContentIntoTitleBar = true;
		_window.Content = new RootView();
		_window.Closed += (_, _) => TrayIconManager.Default.Dispose();
		_window.Activate();
		_window.DispatcherQueue.EnsureSystemDispatcherQueue();
	}

	private void AppDomain_ProcessExit(object? sender, EventArgs e)
	{
		TrayIconManager.Default.Dispose();
	}
}
