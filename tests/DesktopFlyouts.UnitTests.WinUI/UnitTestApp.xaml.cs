// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;

namespace DesktopFlyouts.UnitTests.WinUI;

public partial class UnitTestApp : Application
{
	private Window? _window;

	internal Task? ColdStartCheck { get; private set; }

	public UnitTestApp()
	{
		InitializeComponent();
	}

	protected override async void OnLaunched(LaunchActivatedEventArgs args)
	{
		var dispatcherQueue = DispatcherQueue.GetForCurrentThread();
		dispatcherQueue.EnsureSystemDispatcherQueue();
		UITestMethodAttribute.DispatcherQueue = dispatcherQueue;

		// Capture the first flyout result before a Window can initialize XAML styling.
		ColdStartCheck = DesktopFlyoutLifecycleTests.CheckColdStartAsync();
		await ColdStartCheck.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);

		_window = new UnitTestAppWindow();
		_window.Activate();
		try
		{
			Environment.ExitCode = await MicrosoftTestingPlatformApplication.RunAsync(Environment.GetCommandLineArgs()[1..]);
		}
		finally
		{
			_window.Close();
			Exit();
		}
	}
}
