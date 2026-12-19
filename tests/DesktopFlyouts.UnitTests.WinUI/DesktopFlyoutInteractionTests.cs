// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopFlyouts.UnitTests.WinUI;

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
		flyout.IsLightDismissEnabled = true;
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var popup = new Popup
		{
			XamlRoot = flyout.Presenter.XamlRoot,
			Child = new Border { Width = 16, Height = 16 },
			IsLightDismissEnabled = lightDismiss,
		};
		try
		{
			popup.IsOpen = true;
			Assert.AreEqual(!lightDismiss, flyout.ShouldDismissOnKey(VirtualKey.Escape, false));
		}
		finally
		{
			popup.IsOpen = false;
		}
	}

	[UITestMethod]
	public async Task Host_offsets_stay_left_to_right_with_right_to_left_content()
	{
		using var flyout = CreateFlyout();
		var content = new TextBlock { FlowDirection = FlowDirection.RightToLeft, Text = "שלום" };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = content;
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		var container = VisualTreeHelper.GetParent(flyout.Presenter);
		var canvas = (Canvas)VisualTreeHelper.GetParent(container);
		Assert.AreEqual(FlowDirection.LeftToRight, canvas.ReadLocalValue(FrameworkElement.FlowDirectionProperty));
		Assert.AreEqual(FlowDirection.RightToLeft, content.FlowDirection);
		var window = GetHost(flyout)!.HWnd;
		var child = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_CHILD);
		Assert.IsFalse(child.IsNull);
		foreach (var handle in new[] { window, child })
		{
			var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
			Assert.AreEqual((WINDOW_EX_STYLE)0, style & WINDOW_EX_STYLE.WS_EX_LAYOUTRTL);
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
		var container = (UIElement)VisualTreeHelper.GetParent(presenter);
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
	public async Task Initial_focus_is_inside_the_cycle_and_never_replaces_a_focused_child()
	{
		using var flyout = CreateFlyout();
		flyout.ActivationMode = DesktopFlyoutActivationMode.Activate;
		var button = new Button { Content = "Action" };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = button;
		flyout.Show(BottomRight);
		await WaitForState(flyout, DesktopFlyoutTransitionState.Open);
		await WaitForLoaded(button);
		var presenter = flyout.Presenter;
		var target = presenter.InitialFocusTarget!;
		Assert.AreSame(presenter.RootGrid, VisualTreeHelper.GetParent(target));
		Assert.AreEqual(KeyboardNavigationMode.Cycle, presenter.RootGrid!.TabFocusNavigation);
		Assert.IsFalse(presenter.IsTabStop);
		var focused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		button.GotFocus += (_, _) => focused.TrySetResult();
		Assert.IsTrue(target.Focus(FocusState.Programmatic));
		Assert.IsTrue(button.Focus(FocusState.Programmatic));
		await focused.Task.WaitAsync(TimeSpan.FromSeconds(5));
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
