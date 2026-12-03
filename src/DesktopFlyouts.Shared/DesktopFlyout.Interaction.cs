// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Numerics;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private bool _isPressAnimationActive;
	private DispatcherTimer? _autoCloseTimer;
	private DispatcherTimer? _restoreActivationTimer;
	private CompositionAnimationOperation? _pressScaleAnimation;
	private CompositionAnimationOperation? _swipeDismissRestoreAnimation;
#if !HAS_UNO
	private (UIElement Element, Pointer Pointer)? _swipeDismissMouseCapture;
#endif
	private double _pressScaleTargetScale = 1.0D;
	private int _swipeDismissGesture;
	private int _restoreActivationTickCount;
	private readonly List<(Control Control, bool IsTabStop)> _suppressedTabStopStates = [];
	private readonly List<(FrameworkElement Element, bool AllowFocusOnInteraction)> _suppressedInteractionFocusStates = [];
	private bool _isSwipeDismissDragging;
	private bool _isPointerOverFlyout;
	private bool _hasFlyoutKeyboardFocus;
	private bool _isFocusManagerGettingFocusSubscribed;
	private bool IsSwipeDismissInProgress => _isSwipeDismissDragging || _swipeDismissRestoreAnimation is not null;

	/// <summary>
	/// Moves focus into the flyout's XAML island.
	/// </summary>
	/// <param name="reason">The focus navigation reason used by the XAML hosting layer.</param>
	/// <remarks>
	/// Focus cannot be moved into the flyout while <see cref="ActivationMode"/> is
	/// <see cref="DesktopFlyoutActivationMode.NeverActivate"/>.
	/// </remarks>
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
		_host.NavigateFocus(XamlSourceFocusNavigationReason.Programmatic);

		// Keep the first real child unfocused until the user presses Tab.
		Presenter.Focus(FocusState.Programmatic);
	}

	private void RestartAutoCloseTimer()
	{
		StopAutoCloseTimer();

		if (_disposed || !IsOpen || _isPopupAnimationPlaying || AutoCloseDelay <= TimeSpan.Zero ||
			IsSwipeDismissInProgress || (IsSwipeToDismissEnabled && (_isPointerOverFlyout || _hasFlyoutKeyboardFocus)))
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
		var rootGrid = RootGrid;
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

		return element is FrameworkElement frameworkElement &&
			rootGrid.XamlRoot is not null &&
			ReferenceEquals(frameworkElement.XamlRoot, rootGrid.XamlRoot);
	}

	private void UpdateSwipeDismissManipulationMode()
	{
		var mode = !_disposed && IsSwipeToDismissEnabled && IsOpen && !_isPopupAnimationPlaying
			? IsVerticalDirection ? ManipulationModes.TranslateY : ManipulationModes.TranslateX
			: ManipulationModes.System;
		_hostContainer.ManipulationMode = mode;
		if (mode == ManipulationModes.System)
		{
			ReleaseSwipeDismissMouseCapture();
		}
	}

	private void ReleaseSwipeDismissMouseCapture()
	{
#if !HAS_UNO
		if (_swipeDismissMouseCapture is { } capture)
		{
			_swipeDismissMouseCapture = null;
			capture.Element.ReleasePointerCapture(capture.Pointer);
		}
#endif
	}

	private bool CanStartSwipeDismiss()
	{
		return IsSwipeToDismissEnabled && IsOpen && !_isPopupAnimationPlaying &&
			!IsSwipeDismissInProgress && GetSwipeDismissEndOffset() != 0;
	}

	private bool IsSwipeDismissSource(object? source)
	{
		for (var element = source as DependencyObject; element is not null && element != _hostContainer;
			element = VisualTreeHelper.GetParent(element))
		{
			if (element is ButtonBase or TextBox or RichEditBox or PasswordBox or ComboBox or Slider or ScrollBar or ToggleSwitch)
			{
				return false;
			}

			if (element == RootGrid)
			{
				return true;
			}
		}

		return false;
	}

	private double GetSwipeDismissEndOffset()
	{
		return IsVerticalDirection ? GetClosedYOffset(_activePopupDirection) : GetClosedXOffset(_activePopupDirection);
	}

	private void UpdateSwipeDismiss(double cumulativeTranslation)
	{
		var endOffset = GetSwipeDismissEndOffset();
		var direction = Math.Sign(endOffset);
		var distance = Math.Clamp(direction * cumulativeTranslation, 0, Math.Abs(endOffset));
		var offset = direction * distance;
		SetRootTranslation(IsVerticalDirection ? 0 : offset, IsVerticalDirection ? offset : 0);
		// Windows marks the commit point with a discrete opacity change.
		RootGrid!.Opacity = distance >= GetResolvedSwipeDismissThreshold() ? 0.99 : 1;
	}

	private void CancelSwipeDismiss()
	{
		if (_isSwipeDismissDragging)
		{
			_isSwipeDismissDragging = false;
			AnimateSwipeDismissRestore();
		}
	}

	private double GetSwipeDismissDistance()
	{
		return Math.Abs(IsVerticalDirection ? GetRootTranslationY() : GetRootTranslationX());
	}

	private double GetResolvedSwipeDismissThreshold()
	{
		var bounds = _hostContainer.ContentBounds;
		var size = IsVerticalDirection ? bounds.Height : bounds.Width;
		var threshold = double.IsFinite(SwipeDismissThreshold) ? SwipeDismissThreshold : size / 2;
		return Math.Clamp(threshold, 1.0D, Math.Max(1.0D, Math.Abs(GetSwipeDismissEndOffset())));
	}

	private void AnimateSwipeDismissRestore()
	{
		RootGrid!.Opacity = 1;

		if (!AreTransitionAnimationsEnabled || GetSwipeDismissDistance() == 0)
		{
			CompleteSwipeDismissRestore();
			return;
		}

		_swipeDismissRestoreAnimation = CreateFlyoutTranslationAnimation(opening: true, fromCurrentTransform: true);
		_swipeDismissRestoreAnimation.Completed += SwipeDismissRestoreAnimation_Completed;
		_swipeDismissRestoreAnimation.Start();
	}

	private void CompleteSwipeDismissRestore()
	{
		SetOpenTransform();
		RestartAutoCloseTimer();
		if (_layoutUpdatePending || _placementUpdatePending)
		{
			UpdateOpenFlyoutLayout();
		}
	}

	private void StopSwipeDismissRestoreAnimation()
	{
		if (_swipeDismissRestoreAnimation is null)
		{
			return;
		}

		var animation = _swipeDismissRestoreAnimation;
		_swipeDismissRestoreAnimation = null;
		animation.Completed -= SwipeDismissRestoreAnimation_Completed;
		animation.Dispose();
	}

	private void RestorePressedScale()
	{
		if (!_isPressAnimationActive)
		{
			return;
		}

		_isPressAnimationActive = false;
		AnimatePressedScale(1.0D, TimeSpan.FromMilliseconds(240));
	}

	private void ResetPressedScale()
	{
		_isPressAnimationActive = false;
		StopPressedScaleAnimation();
		_pressScaleTargetScale = 1.0D;
		SetRootScale(1.0D, 1.0D);
	}

	private void AnimatePressedScale(double scale, TimeSpan duration)
	{
		if (RootGrid is null)
		{
			return;
		}

		if (!AreSystemAnimationsEnabled)
		{
			StopPressedScaleAnimation();
			SetRootScale(scale, scale);
			_pressScaleTargetScale = scale;
			return;
		}

		var currentScaleX = _pressScaleAnimation is null ? GetRootScaleX() : _pressScaleTargetScale;
		var currentScaleY = _pressScaleAnimation is null ? GetRootScaleY() : _pressScaleTargetScale;

		StopPressedScaleAnimation();
		_pressScaleTargetScale = scale;
		SetRootScale(currentScaleX, currentScaleY);
		var animation = CompositionTransitionHelpers.CreateScaleAnimation(
			RootGrid,
			new Vector3((float)currentScaleX, (float)currentScaleY, 1),
			new Vector3((float)scale, (float)scale, 1),
			duration);
		_pressScaleAnimation = animation;
		animation.Completed += PressScaleAnimation_Completed;
		animation.Start();
	}

	private void StopPressedScaleAnimation()
	{
		if (_pressScaleAnimation is null)
		{
			return;
		}

		var animation = _pressScaleAnimation;
		_pressScaleAnimation = null;
		animation.Completed -= PressScaleAnimation_Completed;
		animation.Dispose();
	}

	private bool IsPressedScaleEnabled()
	{
		return AreSystemAnimationsEnabled && Math.Abs(GetResolvedPressedScale() - 1.0D) > 0.001D;
	}

	private double GetResolvedPressedScale()
	{
		if (double.IsNaN(Presenter.PressedScale) || double.IsInfinity(Presenter.PressedScale))
		{
			return 1.0D;
		}

		return Math.Clamp(Presenter.PressedScale, 0.1D, 2.0D);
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
		if (RootGrid is null)
		{
			return;
		}

		RestoreFocusSuppression();
		SuppressFocus(RootGrid);
	}

	private void SuppressFocus(DependencyObject element)
	{
		if (element is Control control)
		{
			_suppressedTabStopStates.Add((control, control.IsTabStop));
			control.IsTabStop = false;
		}

		if (element is FrameworkElement frameworkElement)
		{
			_suppressedInteractionFocusStates.Add((frameworkElement, frameworkElement.AllowFocusOnInteraction));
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
		foreach (var (element, allowFocusOnInteraction) in _suppressedInteractionFocusStates)
		{
			element.AllowFocusOnInteraction = allowFocusOnInteraction;
		}

		foreach (var (control, isTabStop) in _suppressedTabStopStates)
		{
			control.IsTabStop = isTabStop;
		}

		_suppressedInteractionFocusStates.Clear();
		_suppressedTabStopStates.Clear();
	}
}
