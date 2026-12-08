// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;

#if UWP
using System.Runtime.Versioning;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private DispatcherTimer? _restoreActivationTimer;
	private int _restoreActivationTickCount;
	private readonly List<TabStopState> _suppressedTabStopStates = [];
	private readonly List<InteractionFocusState> _suppressedInteractionFocusStates = [];
	private bool _hasFlyoutKeyboardFocus;
	private bool _isFocusManagerGettingFocusSubscribed;

	private readonly struct TabStopState
	{
		internal TabStopState(Control control, bool isTabStop) { Control = control; IsTabStop = isTabStop; }
		internal Control Control { get; }
		internal bool IsTabStop { get; }
	}

	private readonly struct InteractionFocusState
	{
		internal InteractionFocusState(FrameworkElement element, bool allowFocusOnInteraction)
		{
			Element = element;
			AllowFocusOnInteraction = allowFocusOnInteraction;
		}
		internal FrameworkElement Element { get; }
		internal bool AllowFocusOnInteraction { get; }
	}

	/// <summary>
	/// Moves focus into the flyout's XAML island.
	/// </summary>
	/// <param name="reason">The focus navigation reason used by the XAML hosting layer.</param>
	/// <remarks>
	/// Focus cannot be moved into the flyout while <see cref="ActivationMode"/> is
	/// <see cref="DesktopFlyoutActivationMode.NeverActivate"/>.
	/// </remarks>
#if UWP
	[SupportedOSPlatform("windows10.0.17763")]
#endif
	public void NavigateFocus(XamlSourceFocusNavigationReason reason = XamlSourceFocusNavigationReason.Programmatic)
	{
		_host?.NavigateFocus(reason);
	}

#if UWP
	/// <summary>
	/// Lets the XAML island process a native keyboard message before dispatch.
	/// </summary>
	/// <param name="message">A pointer to the native MSG structure.</param>
	/// <returns><see langword="true"/> if the message was handled; otherwise, <see langword="false"/>.</returns>
	/// <remarks>
	/// UWP desktop-host scenarios should call this from their native message loop so keyboard
	/// navigation and accelerator processing can reach the hosted XAML island.
	/// </remarks>
	public bool TryPreTranslateMessage(nint message)
	{
		return _host?.TryPreTranslateMessage(message) ?? false;
	}
#endif

	private void PrepareInitialFocus()
	{
		if (_host is null)
		{
			return;
		}

		Presenter.IsTabStop = true;
#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			coreHost.NavigateFocus();
		}
		else if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
#endif
		{
			_host.NavigateFocus(XamlSourceFocusNavigationReason.Programmatic);
		}

		// Keep the first real child unfocused until the user presses Tab.
		Presenter.Focus(FocusState.Programmatic);
	}

	private void RestartRestoreActivationTimer()
	{
		StopRestoreActivationTimer();

		if (_disposed || ShouldActivateOnOpen())
		{
			return;
		}

		_restoreActivationTickCount = 0;
		_host?.RestoreActivationState();
		_restoreActivationTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
		_restoreActivationTimer.Tick += RestoreActivationTimer_Tick;
		_restoreActivationTimer.Start();
	}

	private void StopRestoreActivationTimer()
	{
		if (_restoreActivationTimer is null)
		{
			return;
		}

		_restoreActivationTimer.Stop();
		_restoreActivationTimer.Tick -= RestoreActivationTimer_Tick;
		_restoreActivationTimer = null;
		_restoreActivationTickCount = 0;
	}

	private bool IsFlyoutElement(DependencyObject element)
	{
		var rootGrid = _presenterRootGrid;
		if (rootGrid is null)
		{
			return false;
		}

		if (ReferenceEquals(element, Presenter) || ReferenceEquals(element, rootGrid))
		{
			return true;
		}

		var current = element;
		while (current is not null)
		{
			if (ReferenceEquals(current, Presenter) || ReferenceEquals(current, rootGrid))
			{
				return true;
			}

			current = VisualTreeHelper.GetParent(current);
		}

		if (UsesCoreWindow) return false;

#if UWP
		if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362)) return false;
#endif
		return element is FrameworkElement frameworkElement &&
			rootGrid.XamlRoot is not null &&
			ReferenceEquals(frameworkElement.XamlRoot, rootGrid.XamlRoot);
	}

	private void RestoreActivationTimer_Tick(object? sender, object e)
	{
		_host?.RestoreActivationState();
		_restoreActivationTickCount++;

		if (_restoreActivationTickCount >= 8)
		{
			StopRestoreActivationTimer();
		}
	}

#if UWP
	[SupportedOSPlatform("windows10.0.15063")]
#endif
	private void RootGrid_GettingFocus(UIElement sender, GettingFocusEventArgs args)
	{
		if (ActivationMode is not DesktopFlyoutActivationMode.NeverActivate)
		{
			return;
		}

		args.Cancel = true;
		args.Handled = true;
		_host?.RestoreActivationState();
	}

#if UWP
	[SupportedOSPlatform("windows10.0.17763")]
#endif
	private void FocusManager_GettingFocus(object? sender, GettingFocusEventArgs args)
	{
		if (ActivationMode is not DesktopFlyoutActivationMode.NeverActivate || args.NewFocusedElement is not DependencyObject newFocusedElement)
		{
			return;
		}

		if (!IsFlyoutElement(newFocusedElement))
		{
			return;
		}

		args.Cancel = true;
		args.Handled = true;
		_host?.RestoreActivationState();
	}

	private void RootGrid_FocusChanged(object sender, RoutedEventArgs e)
	{
#if UWP
		var focusedElement = UsesCoreWindow ? FocusManager.GetFocusedElement() : GetFocusedIslandElement();
#else
		var focusedElement = _presenterRootGrid?.XamlRoot is { } xamlRoot ? FocusManager.GetFocusedElement(xamlRoot) : null;
#endif
		var hasKeyboardFocus = focusedElement is Control { FocusState: FocusState.Keyboard } focusedControl &&
			IsFlyoutElement(focusedControl);
		if (_hasFlyoutKeyboardFocus == hasKeyboardFocus)
		{
			return;
		}

		_hasFlyoutKeyboardFocus = hasKeyboardFocus;
		if (IsSwipeToDismissEnabled)
		{
			RestartAutoCloseTimer();
		}
#if UWP
		object? GetFocusedIslandElement() =>
			OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362) && _presenterRootGrid?.XamlRoot is { } xamlRoot
				? FocusManager.GetFocusedElement(xamlRoot)
				: null;
#endif
	}

	private void HostWindow_Inactivated(object? sender, EventArgs e)
	{
		if (IsLightDismissEnabled)
		{
			Hide();
		}
		else if (_hasFlyoutKeyboardFocus || _pressPointerId.HasValue)
		{
			_hasFlyoutKeyboardFocus = false;
			_pressPointerId = null;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
	}

	private void AttachFocusManagerHandler()
	{
		if (!_isFocusManagerGettingFocusSubscribed
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)
#endif
		)
		{
			FocusManager.GettingFocus += FocusManager_GettingFocus;
			_isFocusManagerGettingFocusSubscribed = true;
		}
	}

	private void DetachFocusManagerHandler()
	{
		if (_isFocusManagerGettingFocusSubscribed
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)
#endif
		)
		{
			FocusManager.GettingFocus -= FocusManager_GettingFocus;
			_isFocusManagerGettingFocusSubscribed = false;
		}
	}

	private void UpdateFocusSuppression()
	{
		if (ActivationMode is DesktopFlyoutActivationMode.NeverActivate)
		{
			SuppressFocus();
		}
		else
		{
			RestoreFocusSuppression();
		}
	}

	private void SuppressFocus()
	{
		if (_presenterRootGrid is null)
		{
			return;
		}

		RestoreFocusSuppression();
		SuppressFocus(_presenterRootGrid);
	}

	private void SuppressFocus(DependencyObject element)
	{
		if (element is Control control)
		{
			_suppressedTabStopStates.Add(new TabStopState(control, control.IsTabStop));
			control.IsTabStop = false;
		}

		if (element is FrameworkElement frameworkElement
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)
#endif
		)
		{
			_suppressedInteractionFocusStates.Add(new InteractionFocusState(frameworkElement, frameworkElement.AllowFocusOnInteraction));
			frameworkElement.AllowFocusOnInteraction = false;
		}

		var childCount = VisualTreeHelper.GetChildrenCount(element);
		for (var index = 0; index < childCount; index++)
		{
			SuppressFocus(VisualTreeHelper.GetChild(element, index));
		}
	}

	private void RestoreFocusSuppression()
	{
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
#endif
		{
			foreach (var state in _suppressedInteractionFocusStates)
			{
				state.Element.AllowFocusOnInteraction = state.AllowFocusOnInteraction;
			}
		}

		foreach (var state in _suppressedTabStopStates)
		{
			state.Control.IsTabStop = state.IsTabStop;
		}

		_suppressedInteractionFocusStates.Clear();
		_suppressedTabStopStates.Clear();
	}
}
