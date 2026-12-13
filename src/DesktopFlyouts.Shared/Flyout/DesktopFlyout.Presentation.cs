// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.System;

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private void Presenter_TemplateChanged(object? sender, EventArgs e)
	{
		if (_disposed || ReferenceEquals(_presenterRootGrid, Presenter.RootGrid))
		{
			return;
		}

		var transition = TransitionState;
		var wasAnimating = IsTransitionAnimationRunning;
		StopTransitionAnimation();
		StopSwipeDismissRestoreAnimation();
		ResetSwipeDismissTransform();
		RestoreFocusSuppression();
		_isSwipeDismissDragging = false;
		_pressPointerId = null;
		ReleaseSwipeDismissPointerCapture();
		_isPointerOverFlyout = false;
		_hasFlyoutKeyboardFocus = false;
		DetachPresenterRootHandlers();
		_presenterRootGrid = Presenter.RootGrid;
		if (_presenterRootGrid is null)
		{
			RestartAutoCloseTimer();
			return;
		}

		_presenterRootGrid.Tapped += RootGrid_Tapped;
		_presenterRootGrid.KeyDown += RootGrid_KeyDown;
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
#endif
		{
			_presenterRootGrid.GettingFocus += RootGrid_GettingFocus;
		}
		_presenterRootGrid.GotFocus += RootGrid_FocusChanged;
		_presenterRootGrid.LostFocus += RootGrid_FocusChanged;
		_presenterRootGrid.PointerEntered += RootGrid_PointerEntered;
		_presenterRootGrid.PointerExited += RootGrid_PointerExited;
		AttachFocusManagerHandler();

		if (transition is DesktopFlyoutTransitionState.Closing)
		{
			CompleteClose();
		}
		else if (transition is DesktopFlyoutTransitionState.Open)
		{
			SetOpenTransform();
			RestartAutoCloseTimer();
		}
		else if (transition is DesktopFlyoutTransitionState.Opening && wasAnimating)
		{
			CompleteOpen();
		}
		QueueOpenLayoutUpdate();
	}

	private void RootGrid_Tapped(object sender, TappedRoutedEventArgs e)
	{
		if (!IsClickable || TransitionState is not DesktopFlyoutTransitionState.Open || IsSwipeDismissInProgress || Click is not { } handler)
		{
			return;
		}

		for (var element = e.OriginalSource as DependencyObject; element is not null && !ReferenceEquals(element, sender);
			element = VisualTreeHelper.GetParent(element))
		{
			if (element is ButtonBase)
			{
				return;
			}
		}

		e.Handled = true;
		handler(this, EventArgs.Empty);
	}

	private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Key == VirtualKey.Escape)
		{
			e.Handled = true;
			Hide();
		}
	}

	private void DetachPresenterRootHandlers()
	{
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
#endif
		{
			_presenterRootGrid?.GettingFocus -= RootGrid_GettingFocus;
		}
		_presenterRootGrid?.GotFocus -= RootGrid_FocusChanged;
		_presenterRootGrid?.LostFocus -= RootGrid_FocusChanged;
		_presenterRootGrid?.PointerEntered -= RootGrid_PointerEntered;
		_presenterRootGrid?.Tapped -= RootGrid_Tapped;
		_presenterRootGrid?.KeyDown -= RootGrid_KeyDown;
		_presenterRootGrid?.PointerExited -= RootGrid_PointerExited;
	}
}
