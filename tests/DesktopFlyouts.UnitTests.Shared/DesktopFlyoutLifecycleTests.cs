// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
#if UWP
using UnitTestApp = DesktopFlyouts.UnitTests.Uwp.App;
using BackdropElement = Windows.UI.Xaml.Controls.Grid;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
#else
using UnitTestApp = DesktopFlyouts.UnitTests.WinUI.UnitTestApp;
using BackdropElement = Microsoft.UI.Xaml.Controls.SystemBackdropElement;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.Win32;
using static DesktopFlyouts.UnitTests.FlyoutTestHelpers;

namespace DesktopFlyouts.UnitTests;

[TestClass]
[DoNotParallelize]
public sealed partial class DesktopFlyoutLifecycleTests
{
	[UITestMethod]
	public async Task First_show_opens_before_any_window_content_loads()
	{
		var check = ((UnitTestApp)Application.Current).ColdStartCheck;
		Assert.IsNotNull(check);
		await check;
	}

	internal static async Task CheckColdStartAsync()
	{
		using var flyout = CreateFlyout();
		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);

		var island = flyout.Presenter.ContainerFromIndex(0) as DesktopFlyoutIslandPresenter;
		Assert.IsNotNull(island);
		await WaitForLoaded(island);
		Assert.IsNotNull(FindBackdropElement(island));
	}

	[UITestMethod]
	public unsafe void Host_opts_out_of_shell_full_screen_detection_before_first_show()
	{
		using var host = new XamlIslandHostWindow();
		Assert.IsFalse(PInvoke.IsWindowVisible(host.HWnd));
		fixed (char* name = "NonRudeHWND")
		{
			Assert.AreEqual((nint)1, NativeTestMethods.GetPropW(host.HWnd, name));
		}
	}

	[UITestMethod]
	public async Task Repeated_open_close_reuses_connected_backdrops_on_the_UI_thread()
	{
		using var errors = new WrongThreadErrors();
		using var flyout = CreateFlyout();
		var ownerThread = Environment.CurrentManagedThreadId;
		flyout.TransitionStateChanged += (_, _) =>
		{
			Assert.AreEqual(ownerThread, Environment.CurrentManagedThreadId);
#if UWP
			Assert.IsTrue(flyout.Dispatcher.HasThreadAccess);
#else
			Assert.IsTrue(flyout.DispatcherQueue.HasThreadAccess);
#endif
		};

		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var island = (Control)GetPresenter(flyout).ContainerFromIndex(0);
		await WaitForLoaded(island);
		var backdrop = FindBackdropElement(island)?.GetBackdrop();
		Assert.IsNotNull(backdrop);
		var element = FindBackdropElement(island);
		Assert.IsNotNull(element);
		Assert.AreSame(backdrop, element.GetBackdrop());

		for (var cycle = 0; cycle < 25; cycle++)
		{
			flyout.Hide();
			await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
			flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
			Assert.AreSame(backdrop, FindBackdropElement(island)?.GetBackdrop(), $"Backdrop changed on open {cycle + 2}.");
			Assert.AreSame(backdrop, element.GetBackdrop());

			// Exercise wrapper finalization while the backdrop is still connected.
			GC.Collect();
			GC.WaitForPendingFinalizers();
		}

		flyout.Dispose();
		Assert.IsNull(FindBackdropElement(island)?.GetBackdrop());
		GC.Collect();
		GC.WaitForPendingFinalizers();
		errors.AssertNone();
	}

	[UITestMethod]
	public async Task Island_has_an_opaque_fallback_and_preserves_its_border_on_backdrop_disconnect()
	{
		using var flyout = CreateFlyout();
		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);

		var island = (DesktopFlyoutIslandPresenter)flyout.Presenter.ContainerFromIndex(0);
		await WaitForLoaded(island);
		var element = FindBackdropElement(island);
		Assert.IsNotNull(element);
#if UWP
		// UWP stores the fallback on the brush itself. Clearing the owner removes that brush.
		var root = element;
		var brush = element.GetBackdrop();
		Assert.IsNotNull(brush);
		Assert.AreEqual(byte.MaxValue, brush.FallbackColor.A);
#else
		var root = (Grid)VisualTreeHelper.GetParent(element);
#endif
		var border = root.BorderBrush;
		Assert.IsNotNull(border);

		island.ClearOwnerBackdrop();

		Assert.IsNull(element.GetBackdrop());
#if UWP
		Assert.IsNull(root.Background);
#else
		Assert.IsInstanceOfType<SolidColorBrush>(root.Background);
		Assert.AreEqual(byte.MaxValue, ((SolidColorBrush)root.Background).Color.A);
#endif
		Assert.AreSame(border, root.BorderBrush);
	}

	[UITestMethod]
	public async Task Library_chrome_is_not_exposed_as_consumer_styles()
	{
		using var flyout = CreateFlyout();
		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsFalse(typeof(FrameworkElement).IsAssignableFrom(typeof(DesktopFlyout)));
		foreach (var name in new[] { "Style", "Template", "Background", "BorderBrush", "Margin", "FlyoutPresenterStyle", "IslandContainerStyle", "BackdropKind" })
		{
			Assert.IsNull(typeof(DesktopFlyout).GetProperty(name));
		}

		var presenter = GetPresenter(flyout);
		Assert.IsFalse(presenter.GetType().IsPublic);
		Assert.IsFalse(presenter.ContainerFromIndex(0).GetType().IsPublic);
	}

	[UITestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task Hide_during_opening_completes_closed_and_can_open_again(bool animationsEnabled)
	{
		using var flyout = CreateFlyout();
		flyout.IsTransitionAnimationEnabled = animationsEnabled;
		for (var cycle = 0; cycle < 10; cycle++)
		{
			flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
			Assert.AreEqual(DesktopFlyoutTransitionState.Opening, flyout.TransitionState);
			flyout.Hide();
			await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
			Assert.IsFalse(flyout.IsOpen);
		}

		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(flyout.IsOpen);
	}

	[UITestMethod]
	public async Task Dispose_cancels_an_open_that_is_already_queued()
	{
		using var errors = new WrongThreadErrors();
		using var flyout = CreateFlyout();
		flyout.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		Assert.AreEqual(DesktopFlyoutTransitionState.Opening, flyout.TransitionState);
		flyout.Dispose();

		// Let the queued callback and any layout-delay continuations run.
		await Task.Delay(250);
		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);
		Assert.IsFalse(flyout.IsOpen);
		Assert.AreEqual(0, GetPresenter(flyout).Items.Count);
		errors.AssertNone();
	}

	[UITestMethod]
	public async Task Deactivation_is_deferred_and_cannot_close_a_reopened_flyout()
	{
		using var flyout = CreateFlyout();
		flyout.IsLightDismissEnabled = true;
		var position = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var window = GetHost(flyout)!.HWnd;
		PInvoke.SendMessage(window, PInvoke.WM_ACTIVATE, default, default);
		Assert.AreEqual(DesktopFlyoutTransitionState.Open, flyout.TransitionState);
		flyout.Hide();
		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(flyout.Presenter.IsEnabled);

		PInvoke.SendMessage(window, PInvoke.WM_ACTIVATE, default, default);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
	}

	[UITestMethod]
	public async Task Window_close_request_hides_the_flyout_and_keeps_its_host()
	{
		using var flyout = CreateFlyout();
		flyout.ActivationMode = DesktopFlyoutActivationMode.Activate;
		var position = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var window = GetHost(flyout)!.HWnd;

		GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
		PInvoke.SendMessage(window, PInvoke.WM_CLOSE, default, default);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
		Assert.IsTrue(PInvoke.IsWindow(window));
		Assert.IsFalse(PInvoke.IsWindowVisible(window));

		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.AreEqual(window, GetHost(flyout)!.HWnd);
	}

	[UITestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task Failed_transition_releases_the_host_visibility_and_can_open_again(bool closing)
	{
		using var flyout = CreateFlyout();
		var position = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		var failingState = closing ? DesktopFlyoutTransitionState.Closing : DesktopFlyoutTransitionState.Opening;
		flyout.TransitionStateChanged += FailTransition;
		if (closing)
		{
			flyout.Show(position);
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
			Assert.ThrowsExactly<InvalidOperationException>(flyout.Hide);
		}
		else
		{
			Assert.ThrowsExactly<InvalidOperationException>(() => flyout.Show(position));
		}

		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);
		Assert.IsFalse(flyout.IsOpen);
		Assert.IsFalse(PInvoke.IsWindowVisible(GetHost(flyout)!.HWnd));

		flyout.TransitionStateChanged -= FailTransition;
		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);

		void FailTransition(object? sender, EventArgs e)
		{
			if (flyout.TransitionState == failingState)
			{
				throw new InvalidOperationException("Injected transition failure.");
			}
		}
	}

	[UITestMethod]
	[DataRow(false, false)]
	[DataRow(false, true)]
	[DataRow(true, false)]
	[DataRow(true, true)]
	public async Task Invalidated_host_is_replaced_during_opening_and_after_show(bool waitForOpen, bool destroyWindow)
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		if (waitForOpen)
		{
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		}

		var oldHost = GetHost(flyout)!;
		var window = oldHost.HWnd;
		if (destroyWindow)
		{
			Assert.IsTrue(PInvoke.DestroyWindow(window));
		}
		else
		{
			oldHost.Dispose();
		}
		Assert.IsNull(oldHost.DesktopWindowXamlSource);
		Assert.IsFalse(PInvoke.IsWindow(window));
		Assert.IsFalse(oldHost.IsReady);
		// A pending opening continuation must not affect the new host.
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var replacement = GetHost(flyout)!;
		Assert.AreNotSame(oldHost, replacement);
		Assert.IsTrue(replacement.IsReady);
		Assert.IsTrue(PInvoke.IsWindowVisible(replacement.HWnd));
		Assert.IsNotNull(flyout.Presenter.ContainerFromIndex(0));
	}

	[UITestMethod]
	public async Task External_destruction_closes_the_flyout_without_an_explicit_hide()
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var host = GetHost(flyout)!;
		Assert.IsNotNull(host.DesktopWindowXamlSource);
		Assert.IsTrue(PInvoke.DestroyWindow(host.HWnd));
		Assert.IsNull(host.DesktopWindowXamlSource);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
		Assert.IsFalse(flyout.IsOpen);
		Assert.IsNull(GetHost(flyout));
		Assert.IsNull(GetEnvironmentTimer(flyout));

		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(GetHost(flyout)!.IsReady);
	}

	[UITestMethod]
	public async Task Queued_placement_failure_releases_monitoring_and_allows_retry()
	{
		using var flyout = CreateFlyout();
		var fail = false;
		var failureObserved = false;
		var position = DesktopFlyoutPosition.FromTrayIconBounds(() =>
		{
			if (fail)
			{
				failureObserved = true;
				throw new InvalidOperationException("Injected asynchronous bounds failure.");
			}
			return new Rectangle(100, 100, 16, 16);
		});

		flyout.Show(position);
		Assert.IsNotNull(GetEnvironmentTimer(flyout));
		fail = true;
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
		Assert.IsTrue(failureObserved);
		Assert.IsNull(GetEnvironmentTimer(flyout));
		Assert.IsNull(GetLayoutMonitor(flyout));
		Assert.IsNull(GetTaskbarLease(flyout));
		Assert.IsFalse(PInvoke.IsWindowVisible(GetHost(flyout)!.HWnd));

		fail = false;
		flyout.Show(position);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(flyout.IsOpen);
	}

	[UITestMethod]
	public async Task Failed_close_discards_the_reopen_requested_by_the_subscriber()
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var reads = 0;
		var queued = DesktopFlyoutPosition.FromTrayIconBounds(() =>
		{
			reads++;
			return new Rectangle(100, 100, 16, 16);
		});
		flyout.TransitionStateChanged += FailClosing;
		Assert.ThrowsExactly<InvalidOperationException>(flyout.Hide);
		flyout.TransitionStateChanged -= FailClosing;
		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);

		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		flyout.Hide();
		await Task.Yield();
		Assert.AreEqual(0, reads);
		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);

		void FailClosing(object? sender, EventArgs e)
		{
			if (flyout.TransitionState == DesktopFlyoutTransitionState.Closing)
			{
				Assert.IsTrue(flyout.TryShow(queued));
				throw new InvalidOperationException("Injected failure after queuing a reopen.");
			}
		}
	}

	[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_environmentTimer")]
	private static extern ref DispatcherTimer? GetEnvironmentTimer(DesktopFlyout flyout);

	[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_taskbarLayoutMonitor")]
	private static extern ref TaskbarLayoutMonitor? GetLayoutMonitor(DesktopFlyout flyout);

	[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_taskbarFlyoutVisibilityLease")]
	private static extern ref TaskbarFlyoutVisibilityLease? GetTaskbarLease(DesktopFlyout flyout);

	[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_host")]
	private static extern ref XamlIslandHostWindow? GetHost(DesktopFlyout flyout);

	private static DesktopFlyout CreateFlyout()
	{
		var flyout = new DesktopFlyout
		{
			Width = 160, Height = 80,
			IsTransitionAnimationEnabled = false,
			IsLightDismissEnabled = false,
			ActivationMode = TestActivationMode,
		};
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = new TextBlock { Text = "Lifecycle regression test" } });
		return flyout;
	}

	private static ItemsControl GetPresenter(DesktopFlyout flyout)
	{
		return (ItemsControl)typeof(DesktopFlyout).GetProperty("Presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(flyout)!;
	}

	[UITestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task Live_tray_bounds_move_the_open_flyout_without_reopening_and_stop_sampling_when_closed(bool animationsEnabled)
	{
		using var flyout = CreateFlyout();
		flyout.IsTransitionAnimationEnabled = animationsEnabled;
		flyout.Width = 160;
		var area = WindowHelpers.GetFlyoutWorkAreaRect();
		Rectangle? bounds = new Rectangle(area.X + area.Width / 3, area.Y + area.Height / 3, 24, 24);
		var reads = 0;
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => { reads++; return bounds; });
		var openings = 0;
		flyout.TransitionStateChanged += (_, _) => { if (flyout.TransitionState is DesktopFlyoutTransitionState.Opening) { openings++; } };
		Assert.IsTrue(flyout.TryShow(request));
		Assert.AreEqual(1, reads, "Initial placement must reuse the first synchronous lookup.");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(flyout.Presenter);
		var previous = host.FrameBounds;
		var backdrop = FindBackdropElement(flyout.Presenter)?.GetBackdrop();

		bounds = new Rectangle(area.X + area.Width * 2 / 3, area.Y + area.Height * 2 / 3, 24, 24);
		var timeout = Stopwatch.StartNew();
		while (Math.Abs(host.FrameBounds.X - previous.X) + Math.Abs(host.FrameBounds.Y - previous.Y) < 10)
		{
			Assert.IsTrue(timeout.Elapsed < TimeSpan.FromSeconds(3), "The live anchor did not update the actual host layout.");
			await Task.Delay(10);
		}

		var updated = host.FrameBounds;
		AssertBounds(host.ContentBounds, BoundsIn(flyout.Presenter, host));
		Assert.AreEqual(1, openings, "Repositioning must not restart the opening transition.");
		Assert.AreSame(backdrop, FindBackdropElement(flyout.Presenter)?.GetBackdrop());
		bounds = null;
		await Task.Delay(400);
		Assert.AreEqual(updated.X, host.FrameBounds.X, 0.01, "Temporarily missing bounds must keep the last anchor.");
		Assert.AreEqual(updated.Y, host.FrameBounds.Y, 0.01);

		flyout.Hide();
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
		var readsWhenClosed = reads;
		await Task.Delay(400);
		Assert.AreEqual(readsWhenClosed, reads, "Closed flyouts must stop reading shell geometry.");
	}

	[UITestMethod]
	public async Task TryShow_allows_a_fallback_after_an_unavailable_tray_anchor()
	{
		using var flyout = CreateFlyout();
		var reads = 0;
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => { reads++; return null; });
		Assert.IsFalse(flyout.TryShow(request));
		Assert.AreEqual(1, reads);
		Assert.IsNull(GetHost(flyout));
		Assert.IsNull(GetEnvironmentTimer(flyout));

		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.AreEqual(1, reads);
	}

	[UITestMethod]
	public async Task TryShow_during_opening_cancels_a_deferred_close_without_resolving_another_position()
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		flyout.Hide();
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => throw new InvalidOperationException());
		Assert.IsTrue(flyout.TryShow(request));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
	}

	[UITestMethod]
	public void TryShow_validates_the_request_and_rejects_disposed_flyouts()
	{
		using var flyout = CreateFlyout();
		Assert.ThrowsExactly<ArgumentNullException>(() => flyout.TryShow(null!));
		var request = DesktopFlyoutPosition.FromTrayIconBounds(() => throw new InvalidOperationException());
		Assert.ThrowsExactly<InvalidOperationException>(() => flyout.TryShow(request));
		flyout.Dispose();
		Assert.IsFalse(flyout.TryShow(request));
	}

	[UITestMethod]
	public async Task Unavailable_tray_bounds_do_not_open_or_start_monitoring()
	{
		using var flyout = CreateFlyout();
		var reads = 0;
		flyout.Show(DesktopFlyoutPosition.FromTrayIconBounds(() => { reads++; return null; }));
		await Task.Delay(400);
		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);
		Assert.AreEqual(1, reads);
	}

	private static async Task WaitForState(DesktopFlyout flyout, DesktopFlyoutTransitionState expected)
	{
		var timeout = Stopwatch.StartNew();
		while (flyout.TransitionState != expected)
		{
			Assert.IsLessThan(TimeSpan.FromSeconds(5), timeout.Elapsed, $"Timed out waiting for {expected}; actual state: {flyout.TransitionState}.");
			await Task.Delay(10);
		}
	}

	private static async Task WaitForLoaded(FrameworkElement element)
	{
		var timeout = Stopwatch.StartNew();
		while (!element.IsLoaded)
		{
			Assert.IsLessThan(TimeSpan.FromSeconds(5), timeout.Elapsed, "Timed out waiting for the flyout island to load.");
			await Task.Delay(10);
		}
	}

	private static BackdropElement? FindBackdropElement(DependencyObject root)
	{
#if UWP
		if (root is Grid element && VisualTreeHelper.GetParent(element) is DesktopFlyoutIslandPresenter)
#else
		if (root is SystemBackdropElement element)
#endif
		{
			return element;
		}

		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			if (FindBackdropElement(VisualTreeHelper.GetChild(root, i)) is { } child)
			{
				return child;
			}
		}

		return null;
	}

	private sealed class WrongThreadErrors : IDisposable
	{
		private readonly ConcurrentQueue<string> _errors = new();

		internal WrongThreadErrors()
		{
			AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;
		}

		private void OnFirstChanceException(object? sender, FirstChanceExceptionEventArgs args)
		{
			if (args.Exception.HResult == unchecked((int)0x8001010E))
			{
				_errors.Enqueue($"Thread {Environment.CurrentManagedThreadId}: {args.Exception}");
			}
		}

        internal void AssertNone()
        {
            Assert.IsTrue(_errors.IsEmpty, string.Join(Environment.NewLine, _errors));
        }

        public void Dispose()
        {
            AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;
        }
    }
}
