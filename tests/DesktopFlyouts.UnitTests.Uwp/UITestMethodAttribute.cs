// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.System;

namespace DesktopFlyouts.UnitTests;

// The UWP MSTest attribute dispatches through CoreApplication.MainView.
// A desktop XAML island has a DispatcherQueue but no CoreApplication view.
internal sealed class UITestMethodAttribute([CallerFilePath] string file = "", [CallerLineNumber] int line = 0) : TestMethodAttribute(file, line)
{
	internal static DispatcherQueue Dispatcher { get; set; } = null!;

	public override Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
	{
		var completion = new TaskCompletionSource<TestResult[]>(TaskCreationOptions.RunContinuationsAsynchronously);
		if (!Dispatcher.TryEnqueue(async () =>
		{
			try
			{
				completion.SetResult(await base.ExecuteAsync(testMethod));
			}
			catch (Exception error)
			{
				completion.SetException(error);
			}
		}))
		{
			throw new InvalidOperationException("The UWP test dispatcher has shut down.");
		}

		return completion.Task;
	}
}
