// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using static DesktopFlyouts.UnitTests.FlyoutTestHelpers;

namespace DesktopFlyouts.UnitTests;

public sealed partial class DesktopFlyoutLifecycleTests
{
	private static DesktopFlyoutPosition BottomRight => DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);

	[UITestMethod]
	[DataRow(DesktopFlyoutTransitionState.Opening)]
	[DataRow(DesktopFlyoutTransitionState.Open)]
	[DataRow(DesktopFlyoutTransitionState.Closing)]
	[DataRow(DesktopFlyoutTransitionState.Closed)]
	public async Task Disposing_in_a_transition_notification_stops_pending_work(DesktopFlyoutTransitionState state)
	{
		using var flyout = CreateFlyout();
		var disposed = false;
		flyout.TransitionStateChanged += (_, _) =>
		{
			if (flyout.TransitionState == state)
			{
				disposed = true;
				flyout.Dispose();
			}
		};

		flyout.Show(BottomRight);
		if (state is DesktopFlyoutTransitionState.Closing or DesktopFlyoutTransitionState.Closed)
		{
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
			flyout.Hide();
		}

		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
		Assert.IsTrue(disposed);
		Assert.IsFalse(flyout.IsOpen);
		Assert.IsNull(GetHost(flyout));
		flyout.Show(BottomRight);
		Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);
	}

	[UITestMethod]
	public async Task Reentrant_hide_and_show_replay_once_in_order()
	{
		using var flyout = CreateFlyout();
		var states = new List<DesktopFlyoutTransitionState>();
		flyout.TransitionStateChanged += (_, _) =>
		{
			states.Add(flyout.TransitionState);
			if (states.Count == 1)
			{
				flyout.Hide();
			}
			else if (states.Count == 2)
			{
				flyout.Show(BottomRight);
			}
		};

		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		CollectionAssert.AreEqual(new[]
		{
			DesktopFlyoutTransitionState.Opening,
			DesktopFlyoutTransitionState.Closing,
			DesktopFlyoutTransitionState.Closed,
			DesktopFlyoutTransitionState.Opening,
			DesktopFlyoutTransitionState.Open,
		}, states);
		Assert.IsTrue(flyout.IsOpen);
	}

	[UITestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task Denied_activation_aborts_only_light_dismissible_openings(bool lightDismiss)
	{
		using var flyout = CreateFlyout();
		flyout.IsLightDismissEnabled = lightDismiss;
		flyout.Show(BottomRight);
		// Simulate denial while the opening callback is queued, without changing global foreground policy.
		Assert.AreEqual(lightDismiss, AbortIfLightDismissible(flyout, GetTransitionVersion(flyout)));
		if (lightDismiss)
		{
			Assert.AreEqual(DesktopFlyoutTransitionState.Closed, flyout.TransitionState);
			Assert.IsFalse(PInvoke.IsWindowVisible(GetHost(flyout)!.HWnd));
			flyout.Show(BottomRight);
		}

		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(flyout.IsOpen);
	}

	[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_transitionVersion")]
	private static extern ref int GetTransitionVersion(DesktopFlyout flyout);

	[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AbortIfLightDismissible")]
	private static extern bool AbortIfLightDismissible(DesktopFlyout flyout, int version);

	[UITestMethod]
	public async Task Escape_requires_an_unhandled_key_and_a_light_dismissible_opening_or_open_flyout()
	{
		using var flyout = CreateFlyout();
		flyout.IsLightDismissEnabled = true;
		Assert.IsFalse(flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
		flyout.Show(BottomRight);
		Assert.IsTrue(flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.IsTrue(flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
		Assert.IsFalse(flyout.ShouldDismissOnKey(VirtualKey.Escape, true));
		Assert.IsFalse(flyout.ShouldDismissOnKey(VirtualKey.Tab, false));
		flyout.IsLightDismissEnabled = false;
		Assert.IsFalse(flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
	}

	[UITestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task Only_light_dismissible_popups_take_precedence_over_escape(bool lightDismiss)
	{
		using var flyout = CreateFlyout();
		// A light-dismissible UWP popup needs an active XAML island.
		flyout.ActivationMode = DesktopFlyoutActivationMode.Activate;
		var popup = new Popup
		{
			Child = new Border { Width = 16, Height = 16 },
			IsLightDismissEnabled = lightDismiss,
		};
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = new Grid { Children = { popup } };
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(popup);
		try
		{
			var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			popup.Opened += (_, _) => opened.TrySetResult();
			popup.IsOpen = true;
			await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));
			Assert.IsTrue(popup.IsOpen);
			// Enable dismissal only after opening so foreground policy cannot abort the test setup.
			flyout.IsLightDismissEnabled = true;
			Assert.AreEqual(DesktopFlyoutTransitionState.Open, flyout.TransitionState);
			Assert.AreEqual(!lightDismiss, flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
		}
		finally
		{
			popup.IsOpen = false;
		}
	}

	[UITestMethod]
	public async Task Live_theme_changes_keep_island_content_and_backdrops_in_sync()
	{
		using var flyout = CreateFlyout();
		var title = new TextBlock { Text = "Control Center" };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = title;
		ShowWithUICulture(flyout, BottomRight, "he-IL");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(title);
		var panel = (DesktopFlyoutIslandsPanel)flyout.Presenter.ItemsPanelRoot;
		var initial = flyout.Presenter.ActualTheme;

		async Task CheckTheme(ElementTheme expected)
		{
			var timeout = System.Diagnostics.Stopwatch.StartNew();
			for (var index = 0; index < flyout.Islands.Count; index++)
			{
				// Theme notifications and container generation can follow the property change.
				while (flyout.Presenter.ContainerFromIndex(index) is not FrameworkElement { IsLoaded: true } island ||
					island.ActualTheme != expected ||
					FindBackdropElement(island)?.GetBackdrop() is not { } backdrop ||
					backdrop.UseLightTheme != (expected == ElementTheme.Light))
				{
					Assert.IsLessThan(TimeSpan.FromSeconds(5), timeout.Elapsed, $"Island {index} did not switch to {expected}.");
					await Task.Delay(10);
				}
			}
			Assert.AreEqual(expected, title.ActualTheme);
			Assert.AreEqual(FlowDirection.RightToLeft, title.FlowDirection);
			Assert.AreEqual(DesktopFlyoutTransitionState.Open, flyout.TransitionState);
		}

		var opposite = initial == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
		panel.RequestedTheme = opposite;
		await CheckTheme(opposite);
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = new TextBlock { Text = "Added" } });
		await CheckTheme(opposite);
		flyout.Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
		await CheckTheme(opposite);
		panel.RequestedTheme = ElementTheme.Light;
		await CheckTheme(ElementTheme.Light);
		var lightForeground = ((SolidColorBrush)title.Foreground).Color;
		panel.RequestedTheme = ElementTheme.Dark;
		await CheckTheme(ElementTheme.Dark);
		Assert.IsTrue(((SolidColorBrush)title.Foreground).Color.R > lightForeground.R);
		panel.RequestedTheme = ElementTheme.Default;
		await CheckTheme(initial);
	}

	[UITestMethod]
	public async Task Each_show_uses_the_current_UI_culture_without_overriding_explicit_content_direction()
	{
		using var flyout = CreateFlyout();
		var inherited = new TextBlock { Text = "שלום" };
		var explicitChild = new TextBlock { FlowDirection = FlowDirection.LeftToRight, Text = "123" };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = inherited;
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = explicitChild });

		ShowWithUICulture(flyout, BottomRight, "en-US");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(inherited);
		Assert.AreEqual(FlowDirection.LeftToRight, inherited.FlowDirection);
		flyout.Hide();
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);

		ShowWithUICulture(flyout, BottomRight, "he-IL");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(explicitChild);
		Assert.AreEqual(FlowDirection.RightToLeft, inherited.FlowDirection);
		Assert.AreEqual(FlowDirection.LeftToRight, explicitChild.FlowDirection);
		flyout.Hide();
		await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);

		explicitChild.FlowDirection = FlowDirection.RightToLeft;
		ShowWithUICulture(flyout, BottomRight, "en-US");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		Assert.AreEqual(FlowDirection.LeftToRight, inherited.FlowDirection);
		Assert.AreEqual(FlowDirection.RightToLeft, explicitChild.FlowDirection);
	}

	[UITestMethod]
	public async Task Horizontal_RTL_islands_keep_the_physical_anchor_in_a_left_to_right_host()
	{
		using var flyout = CreateFlyout();
		flyout.IslandsOrientation = Orientation.Horizontal;
		flyout.Width = double.NaN;
		flyout.HorizontalAlignment = HorizontalAlignment.Stretch;
		flyout.MaxWidth = 240;
		((DesktopFlyoutIsland)flyout.Islands[0]).Width = new GridLength(60);
		flyout.Islands.Add(new DesktopFlyoutIsland { Width = new GridLength(40) });
		var area = WindowHelpers.GetFlyoutWorkAreaRect();
		var anchorX = area.X + area.Width * 2 / 3;
		var position = DesktopFlyoutPosition.ForAnchor(new(anchorX, area.Y + area.Height / 2, 0, 0), DesktopFlyoutAnchorSide.Left);
		ShowWithUICulture(flyout, position, "he-IL");
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);

		var host = GetHost(flyout)!;
		var root = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(flyout.Presenter);
		Assert.AreSame(root, host.DesktopWindowXamlSource!.Content);
		Assert.AreEqual(FlowDirection.LeftToRight, root.ReadLocalValue(FrameworkElement.FlowDirectionProperty));
		Assert.AreEqual(FlowDirection.LeftToRight, flyout.Presenter.RootGrid!.FlowDirection);
		AssertBounds(root.ContentBounds, BoundsIn(flyout.Presenter, root));
		var first = (FrameworkElement)flyout.Presenter.ContainerFromIndex(0);
		var second = (FrameworkElement)flyout.Presenter.ContainerFromIndex(1);
		var firstBounds = BoundsIn(first, root);
		var secondBounds = BoundsIn(second, root);
		Assert.AreEqual(12, firstBounds.Left - secondBounds.Right, 1, "The first island should be to the right of the second.");

		var scale = root.XamlRoot.RasterizationScale;
		var gapPixels = Math.Ceiling(DesktopFlyoutChromeMetrics.AnchorGap * scale);
		var expectedRight = (anchorX - host.WindowSize.X - gapPixels) / scale;
		Assert.AreEqual(expectedRight, firstBounds.Right, 2);

		var window = host.HWnd;
		var child = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_CHILD);
		Assert.IsFalse(child.IsNull);
		foreach (var handle in new[] { window, child })
		{
			var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
			Assert.AreEqual((WINDOW_EX_STYLE)0, style & WINDOW_EX_STYLE.WS_EX_LAYOUTRTL);
		}
	}

	[UITestMethod]
	[DataRow("en-US")]
	[DataRow("he-IL")]
	public async Task Resizing_keeps_the_bottom_right_corner_fixed_on_every_rendered_frame(string culture)
	{
		using var flyout = CreateFlyout();
		((DesktopFlyoutIsland)flyout.Islands[0]).Height = new GridLength(1, GridUnitType.Star);
		ShowWithUICulture(flyout, BottomRight, culture);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var host = GetHost(flyout)!;
		var panel = (DesktopFlyoutLayoutPanel)host.DesktopWindowXamlSource!.Content;
		var island = (FrameworkElement)flyout.Presenter.ContainerFromIndex(0);
		await WaitForLoaded(island);
		var element = FindBackdropElement(island);
		Assert.IsNotNull(element);
		var backdrop = element.GetBackdrop();
		Assert.IsNotNull(backdrop);
		var disconnected = false;
#if !UWP
		void OnConnectionChanged() => disconnected |= backdrop is { HasConnectedController: false };
#endif

		var window = host.WindowSize;
		var corner = BoundsIn(island, panel);
		var scale = panel.XamlRoot.RasterizationScale;
		var frames = new List<(Windows.Foundation.Rect Window, Windows.Foundation.Rect Island)>();

		// Record the actual arranged island, not just the placement requested by the flyout.
		void OnRendered(object? sender, RenderedEventArgs args) => frames.Add((host.WindowSize, BoundsIn(island, panel)));

		CompositionTarget.Rendered += OnRendered;
#if UWP
		var token = element.RegisterPropertyChangedCallback(Panel.BackgroundProperty, (_, _) =>
			disconnected |= !ReferenceEquals(backdrop, element.GetBackdrop()));
#else
		backdrop.ControllerConnectionChanged += OnConnectionChanged;
#endif
		try
		{
			foreach (var (width, height) in ResizeSequence())
			{
				var before = frames.Count;
				flyout.Width = width;
				flyout.Height = height;
				var timeout = System.Diagnostics.Stopwatch.StartNew();
				while (frames.Count == before || Math.Abs(frames[^1].Island.Width - width) > 1 ||
					Math.Abs(frames[^1].Island.Height - height) > 1)
				{
					Assert.IsLessThan(TimeSpan.FromSeconds(5), timeout.Elapsed,
						$"Expected {width} x {height} after {frames.Count - before} frames. Actual bounds: {BoundsIn(island, panel)}.");
					await Task.Delay(10);
				}
			}
		}
		finally
		{
			CompositionTarget.Rendered -= OnRendered;
#if UWP
			element.UnregisterPropertyChangedCallback(Panel.BackgroundProperty, token);
#else
			backdrop.ControllerConnectionChanged -= OnConnectionChanged;
#endif
		}

		Assert.IsFalse(disconnected, "Resizing temporarily disconnected or replaced the backdrop.");
		Assert.AreSame(element, FindBackdropElement(flyout.Presenter.ContainerFromIndex(0)));
		Assert.AreSame(backdrop, element.GetBackdrop());
		for (var i = 0; i < frames.Count; i++)
		{
			var frame = frames[i];
			Assert.AreEqual(window, frame.Window, $"Host moved or resized on frame {i}.");
			Assert.AreEqual(corner.Right * scale, frame.Island.Right * scale, 0.5, $"Right edge moved on frame {i}.");
			Assert.AreEqual(corner.Bottom * scale, frame.Island.Bottom * scale, 0.5, $"Bottom edge moved on frame {i}.");
		}
	}

	private static IEnumerable<(int Width, int Height)> ResizeSequence()
	{
		// Exercise both slider-like changes and abrupt jumps with a reproducible sequence.
		yield return (160, 201);
		yield return (283, 201);
		yield return (211, 115);
		for (var i = 0; i < 32; i++)
		{
			var step = Math.Abs(16 - i);
			yield return (160 + 7 * step, 80 + 6 * step);
		}
		var random = new Random(42);
		for (var i = 0; i < 32; i++)
		{
			yield return (random.Next(150, 301), random.Next(80, 221));
		}
		yield return (160, 80);
	}

	[UITestMethod]
	public async Task Repeated_show_hide_bursts_keep_only_the_last_request()
	{
		using var flyout = CreateFlyout();
		for (var cycle = 0; cycle < 12; cycle++)
		{
			flyout.Show(BottomRight);
			flyout.Hide();
			Assert.IsTrue(flyout.TryShow(BottomRight));
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
			Assert.IsTrue(flyout.IsOpen);

			flyout.Hide();
			Assert.IsTrue(flyout.TryShow(BottomRight));
			flyout.Hide();
			await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
			Assert.IsFalse(flyout.IsOpen);
		}
	}

	[UITestMethod]
	public async Task Owned_popup_and_child_activation_do_not_signal_external_deactivation()
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var host = GetHost(flyout)!;
		var notifications = 0;
		host.WindowInactivated += (_, _) => notifications++;
		var popup = CreateOwnedPopup(host.HWnd);
		try
		{
			var child = PInvoke.GetWindow(host.HWnd, GET_WINDOW_CMD.GW_CHILD);
			Assert.IsFalse(child.IsNull);
			foreach (var target in new[] { child, popup })
			{
				PInvoke.SendMessage(host.HWnd, PInvoke.WM_ACTIVATE, default, (LPARAM)(nint)target);
				Assert.IsTrue(host.TrackingOwnedPopup);
				Assert.AreEqual(0, notifications);
			}

			PInvoke.SendMessage(host.HWnd, PInvoke.WM_ACTIVATE, default, default);
			Assert.IsFalse(host.TrackingOwnedPopup);
			Assert.AreEqual(1, notifications);
			Assert.IsTrue(flyout.IsOpen);
			flyout.Hide();
			notifications = 0;
			PInvoke.SendMessage(host.HWnd, PInvoke.WM_ACTIVATE, default, default);
			Assert.AreEqual(0, notifications);
		}
		finally
		{
			PInvoke.DestroyWindow(popup);
		}
	}

	private static unsafe HWND CreateOwnedPopup(HWND owner)
	{
		fixed (char* name = "STATIC")
		{
			var popup = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_NOACTIVATE, (PCWSTR)name, default,
				WINDOW_STYLE.WS_POPUP, 0, 0, 1, 1, owner, default, default, null);
			Assert.IsFalse(popup.IsNull);
			return popup;
		}
	}

	[UITestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task Closing_blocks_input_and_reopening_restores_it(bool afterActivation)
	{
		using var flyout = CreateFlyout();
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var presenter = flyout.Presenter;
		var container = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(presenter);
		var disabled = false;
		var blocked = false;
		var enabledToken = presenter.RegisterPropertyChangedCallback(Control.IsEnabledProperty, (_, _) =>
		{
			disabled |= !presenter.IsEnabled && flyout.TransitionState == DesktopFlyoutTransitionState.Closing;
		});
		var token = container.RegisterPropertyChangedCallback(UIElement.IsHitTestVisibleProperty, (_, _) =>
		{
			blocked |= !container.IsHitTestVisible && flyout.TransitionState == DesktopFlyoutTransitionState.Closing;
		});
		try
		{
			if (afterActivation)
			{
				flyout.HideAfterActivation();
			}
			else
			{
				flyout.Hide();
			}
			await WaitForState(flyout, DesktopFlyoutTransitionState.Closed);
			Assert.IsTrue(disabled);
			Assert.IsTrue(blocked);
			flyout.Show(BottomRight);
			await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
			Assert.IsTrue(container.IsHitTestVisible);
			Assert.IsTrue(presenter.IsEnabled);
		}
		finally
		{
			presenter.UnregisterPropertyChangedCallback(Control.IsEnabledProperty, enabledToken);
			container.UnregisterPropertyChangedCallback(UIElement.IsHitTestVisibleProperty, token);
		}
	}

	[UITestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task Initial_focus_is_inside_the_cycle_and_never_replaces_a_focused_child(bool focusChildOnLoad)
	{
		using var flyout = CreateFlyout();
		flyout.ActivationMode = DesktopFlyoutActivationMode.Activate;
		// A child can take focus before PrepareInitialFocus runs. In that case the temporary
		// stop stays disabled, so trying to focus it would test an invalid precondition.
		var button = new Button { Content = "Action", IsTabStop = focusChildOnLoad };
		if (focusChildOnLoad)
		{
			button.Loaded += (_, _) => button.Focus(FocusState.Programmatic);
		}
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = button;
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(button);
		var presenter = flyout.Presenter;
		var target = presenter.InitialFocusTarget!;
		Assert.AreSame(presenter.RootGrid, VisualTreeHelper.GetParent(target));
		Assert.AreEqual(KeyboardNavigationMode.Cycle, presenter.RootGrid!.TabFocusNavigation);
		Assert.IsFalse(presenter.IsTabStop);
		if (!focusChildOnLoad)
		{
			// Windows can deny foreground activation. In that case opening deliberately
			// skips focus preparation, so exercise it directly without changing OS policy.
			var host = GetHost(flyout)!;
			if (host.ActivationDenied)
			{
				Assert.IsFalse(target.IsTabStop);
				PrepareInitialFocus(flyout);
			}
			Assert.AreSame(target, FocusManager.GetFocusedElement(button.XamlRoot),
				$"Activation denied: {host.ActivationDenied}, foreground: {host.HasForeground}.");
			var focused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			button.GotFocus += (_, _) => focused.TrySetResult();
			button.IsTabStop = true;
			Assert.IsTrue(button.Focus(FocusState.Programmatic));
			await focused.Task.WaitAsync(TimeSpan.FromSeconds(5));
		}
		Assert.AreSame(button, FocusManager.GetFocusedElement(button.XamlRoot));
		PrepareInitialFocus(flyout);
		Assert.AreSame(button, FocusManager.GetFocusedElement(button.XamlRoot));
		Assert.IsFalse(target.IsTabStop);
		flyout.Hide();
		Assert.IsFalse(target.IsTabStop);
	}

	[UITestMethod]
	public async Task Island_navigation_reaches_first_and_last_controls_without_revisiting_the_initial_stop()
	{
		using var flyout = CreateFlyout();
		flyout.ActivationMode = DesktopFlyoutActivationMode.Activate;
		var first = new Button { Content = "First" };
		var last = new Button { Content = "Last" };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = new StackPanel { Children = { first, last } };
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(last);
		var host = GetHost(flyout)!;
		var focused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		last.GotFocus += (_, _) => focused.TrySetResult();
		Assert.IsTrue(host.NavigateFocus(XamlSourceFocusNavigationReason.Last));
		await focused.Task.WaitAsync(TimeSpan.FromSeconds(5));
		Assert.AreSame(last, FocusManager.GetFocusedElement(last.XamlRoot));
		Assert.IsTrue(host.NavigateFocus(XamlSourceFocusNavigationReason.First));
		Assert.AreSame(first, FocusManager.GetFocusedElement(first.XamlRoot));
	}

	[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "PrepareInitialFocus")]
	private static extern void PrepareInitialFocus(DesktopFlyout flyout);
}
