// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

#if UWP
using Windows.Devices.Input;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;
#elif WASDK
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private DispatcherTimer? _autoCloseTimer;
	private bool _isPointerOverFlyout;

	private void RestartAutoCloseTimer()
	{
		StopAutoCloseTimer();

		if (_disposed || !IsOpen || _isPopupAnimationPlaying || AutoCloseDelay <= TimeSpan.Zero ||
			IsSwipeDismissInProgress || (IsSwipeToDismissEnabled &&
				(_isPointerOverFlyout || _hasFlyoutKeyboardFocus || _pressPointerId.HasValue)))
		{
			return;
		}

		_autoCloseTimer = new() { Interval = AutoCloseDelay };
		_autoCloseTimer.Tick += AutoCloseTimer_Tick;
		_autoCloseTimer.Start();
	}

	private void StopAutoCloseTimer()
	{
		if (_autoCloseTimer is null)
		{
			return;
		}

		_autoCloseTimer.Stop();
		_autoCloseTimer.Tick -= AutoCloseTimer_Tick;
		_autoCloseTimer = null;
	}

	private void AutoCloseTimer_Tick(object? sender, object e)
	{
		StopAutoCloseTimer();

		if (IsOpen && !_isPopupAnimationPlaying)
		{
			Hide();
		}
	}

	private void RootGrid_PointerEntered(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			_isPointerOverFlyout = true;
			if (IsSwipeToDismissEnabled)
			{
				StopAutoCloseTimer();
			}
		}
	}

	private void RootGrid_PointerExited(object sender, PointerRoutedEventArgs e)
	{
#if !HAS_UNO
		if (!UsesCoreWindow || _swipeDismissPointerCapture is null)
		{
			EndFlyoutPress(e.Pointer.PointerId);
		}
#else
		EndFlyoutPress(e.Pointer.PointerId);
#endif
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
		{
			_isPointerOverFlyout = false;
			if (IsSwipeToDismissEnabled)
			{
				RestartAutoCloseTimer();
			}
		}
	}
}
