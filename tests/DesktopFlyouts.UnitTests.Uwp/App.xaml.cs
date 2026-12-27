// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.WinRT;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopFlyouts.UnitTests.Uwp;

public sealed partial class App : Application
{
	[STAThread]
	public static unsafe int Main(string[] args)
	{
		// Use the same desktop XAML island hosting model as the UWP sample.
		PInvoke.RoInitialize(RO_INIT_TYPE.RO_INIT_SINGLETHREADED).ThrowOnFailure();
		var app = new App();
		using var xaml = WindowsXamlManager.InitializeForCurrentThread();
		var queue = DispatcherQueue.GetForCurrentThread();
		SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(queue));
		app.InitializeComponent();
		UITestMethodAttribute.Dispatcher = queue;

		// Initialize UWP default styles before creating controls, without loading window content.
		using var source = new DesktopWindowXamlSource();
		var run = app.RunTestsAsync(args);
		MSG message;
		while (!run.IsCompleted && PInvoke.GetMessage(&message, HWND.Null, 0, 0))
		{
			PInvoke.TranslateMessage(&message);
			PInvoke.DispatchMessage(&message);
		}
		GC.KeepAlive(app);
		return run.GetAwaiter().GetResult();
	}

	internal Task? ColdStartCheck { get; private set; }

	private async Task<int> RunTestsAsync(string[] args)
	{
		var ready = new TaskCompletionSource();
		// Let XAML finish loading the implicit presenter styles before the cold-start check.
		if (!DispatcherQueue.GetForCurrentThread().TryEnqueue(DispatcherQueuePriority.Low, ready.SetResult))
		{
			throw new InvalidOperationException("Could not initialize the UWP test dispatcher.");
		}
		await ready.Task;
		ColdStartCheck = DesktopFlyoutLifecycleTests.CheckColdStartAsync();
		await ColdStartCheck.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
		return await MicrosoftTestingPlatformApplication.RunAsync(args);
	}
}
