// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
#if !UWP
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopFlyouts.UnitTests;

[TestClass]
[DoNotParallelize]
public sealed class TaskbarLayoutMonitorTests
{
	[UITestMethod]
	public async Task Move_hide_and_destroy_are_coalesced_and_deferred()
	{
		var hwnd = await CreateTestWindow();
		var pending = new Queue<Action>();
		var changes = 0;
		using var monitor = TaskbarLayoutMonitor.TryCreate(new[] { hwnd }, action => { pending.Enqueue(action); return true; }, () => changes++);
		Assert.IsNotNull(monitor);
		try
		{
			Move(hwnd, -31900);
			PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_HIDE);
			await WaitUntil(() => pending.Count > 0);
			Assert.AreEqual(0, changes);
			Assert.AreEqual(1, pending.Count);
			pending.Dequeue()();
			Assert.AreEqual(1, changes);

			Assert.IsTrue(PInvoke.DestroyWindow(hwnd));
			await WaitUntil(() => pending.Count > 0);
			pending.Dequeue()();
			Assert.AreEqual(2, changes);
		}
		finally
		{
			monitor.Dispose();
			if (PInvoke.IsWindow(hwnd))
			{
				PInvoke.DestroyWindow(hwnd);
			}
		}
	}

	[UITestMethod]
	public async Task Other_windows_are_ignored_and_a_replacement_can_be_tracked()
	{
		var first = await CreateTestWindow();
		var second = await CreateTestWindow();
		var pending = new Queue<Action>();
		using var monitor = TaskbarLayoutMonitor.TryCreate(new[] { first }, action => { pending.Enqueue(action); return true; }, () => { });
		Assert.IsNotNull(monitor);
		try
		{
			Move(second, -31900);
			await Task.Delay(80);
			Assert.AreEqual(0, pending.Count);
			monitor.SetWindows(new[] { second });
			Move(second, -31800);
			await WaitUntil(() => pending.Count == 1);
		}
		finally
		{
			monitor.Dispose();
			PInvoke.DestroyWindow(first);
			PInvoke.DestroyWindow(second);
		}
	}

	[UITestMethod]
	public async Task Disposal_cancels_an_already_queued_notification_and_rejected_dispatch_unhooks()
	{
		var window = await CreateTestWindow();
		var pending = new Queue<Action>();
		var changes = 0;
		var monitor = TaskbarLayoutMonitor.TryCreate(new[] { window }, action => { pending.Enqueue(action); return true; }, () => changes++);
		Assert.IsNotNull(monitor);
		try
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			Move(window, -31900);
			await WaitUntil(() => pending.Count == 1);
			monitor.Dispose();
			pending.Dequeue()();
			Assert.AreEqual(0, changes);

			var attempts = 0;
			using var rejected = TaskbarLayoutMonitor.TryCreate(new[] { window }, _ => { attempts++; return false; }, () => Assert.Fail("Rejected notification ran."));
			Assert.IsNotNull(rejected);
			Move(window, -31800);
			await WaitUntil(() => attempts == 1);
			Move(window, -31700);
			await Task.Delay(80);
			Assert.AreEqual(1, attempts);
		}
		finally
		{
			monitor.Dispose();
			PInvoke.DestroyWindow(window);
		}
	}

	private static async Task<HWND> CreateTestWindow()
	{
		var window = CreatePopup();
		await Task.Delay(40);
		return window;
	}

	private static unsafe HWND CreatePopup()
	{
		fixed (char* name = "STATIC")
		{
			var window = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW,
				(PCWSTR)name, default, WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_VISIBLE,
				-32000, -32000, 240, 80, HWND.Null, default, default, null);
			Assert.IsFalse(window.IsNull);
			return window;
		}
	}

	private static void Move(HWND hwnd, int x)
	{
		Assert.IsTrue(PInvoke.SetWindowPos(hwnd, HWND.Null, x, -32000, 240, 80,
			SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE));
	}

	private static async Task WaitUntil(Func<bool> predicate)
	{
		var timeout = Stopwatch.StartNew();
		while (!predicate())
		{
			Assert.IsTrue(timeout.Elapsed < TimeSpan.FromSeconds(3), "Timed out waiting for a native window event.");
			await Task.Delay(10);
		}
	}
}
