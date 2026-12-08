// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using System.Threading.Tasks;

#if UWP
using Windows.UI.Core;
#endif

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	private bool AreSystemAnimationsEnabled
	{
		get
		{
#if (UWP || WASDK) && !HAS_UNO
			return _systemAnimationsEnabled;
#else
			return true;
#endif
		}
	}

	private bool IsTransitionAnimationRunning
	{
		get
		{
			return _transitionAnimation is not null;
		}
	}

	private bool AreTransitionAnimationsEnabled
	{
		get
		{
			return IsTransitionAnimationEnabled && AreSystemAnimationsEnabled;
		}
	}

	private bool _isTransitionInProgress;
	private CloseTransition? _closeAfterOpen;
	private bool _showAfterClose;
	private DesktopFlyoutPosition? _showAfterClosePosition;
	private IFlyoutAnimation? _transitionAnimation;

	private enum CloseTransition
	{
		Default,
		Swipe,
		Activation,
	}

	/// <summary>
	/// Opens the flyout using a position request resolved for this show operation.
	/// </summary>
	/// <remarks>
	/// A call during an opening transition cancels a deferred close request. A call during closing
	/// is replayed after the close transition completes. <see cref="IsOpen"/> becomes <see langword="true"/> after
	/// the open transition completes.
	/// </remarks>
	public void Show(DesktopFlyoutPosition position)
	{
		if (position is null) throw new ArgumentNullException(nameof(position));

		if (_disposed)
		{
			return;
		}

		if (_isTransitionInProgress)
		{
			if (TransitionState is DesktopFlyoutTransitionState.Opening)
			{
				_closeAfterOpen = null;
			}
			else
			{
				_showAfterClose = true;
				_showAfterClosePosition = position;
			}

			return;
		}

		_showAfterClose = false;
		_showAfterClosePosition = null;
		if (!position.TryResolveTrayIcon(out var anchorPosition))
		{
			return;
		}

		if (UsesCoreWindow)
		{
			CheckCoreWindowIslandsSource(IslandsSource);
		}

		EnsureHost();
		_requestedPosition = position;
		position = anchorPosition;
		_lastTrayIconBounds = position.IsTaskbarAnchor ? position.Anchor : null;
		CancelQueuedOpenLayoutUpdate();

#if !HAS_UNO
		UpdateTaskbarFlyoutVisibilityLease(position);
#endif

		Point? cursorPosition = null;
		if (!position.Anchor.HasValue && position.MonitorSelection is DesktopFlyoutMonitorSelection.Cursor)
		{
			cursorPosition = WindowHelpers.GetCursorPosition();
		}

		_monitorReferenceBounds = position.Anchor ?? new Rectangle(cursorPosition ?? Point.Empty, new Size(1, 1));
		RefreshPlacement();
		StartEnvironmentMonitoring();

		StopAutoCloseTimer();
		StopRestoreActivationTimer();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		_pressPointerId = null;
		_isTransitionInProgress = true;
		UpdateSwipeDismissManipulationMode();
		SetTransitionState(DesktopFlyoutTransitionState.Opening);
		var shouldActivateOnOpen = ShouldActivateOnOpen();
		if (!shouldActivateOnOpen)
		{
			_host!.PreserveActivationState();
		}

		_host!.SetActivationMode(ActivationMode);
#if !HAS_UNO
		PrepareHostLayout(shouldActivateOnOpen);
#else
		_host!.Maximize(_activeWorkArea, shouldActivateOnOpen);
#endif

#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			coreHost.Post(() =>
			{
				if (_disposed) return;
				PrepareOpeningFrame();

				// Queue the visibility change after preparing the initial layout.
				coreHost.Post(() =>
				{
					if (_disposed) return;
					SetOpenTransform();
					if (AreTransitionAnimationsEnabled)
						coreHost.AnimateOpening(_activePopupDirection, _coreWindowTransitionClip,
							shouldActivateOnOpen, ShowCoreWindow);
					else
						ShowCoreWindow(null);
				});

				void ShowCoreWindow(IFlyoutAnimation? windowAnimation)
				{
					if (windowAnimation is null)
					{
						_ = coreHost.UpdateWindowVisibility(true, shouldActivateOnOpen);
					}
					FinishOpening(windowAnimation);
				}
			});
			return;
		}
#endif
#if UWP
		_ = Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, async () =>
#elif WASDK
		DispatcherQueue.TryEnqueue(async () =>
#endif
		{
			if (_disposed)
			{
				return;
			}

			PrepareOpeningFrame();
			await Task.Delay(1);
			if (_disposed)
			{
				return;
			}

			await _host.UpdateWindowVisibility(true, shouldActivateOnOpen);
			FinishOpening();
		});

		void PrepareOpeningFrame()
		{
			RefreshPlacement();
#if !HAS_UNO
			PrepareHostLayout();
#endif
#if UWP
			// A hidden island can keep its brush connected across transparency changes.
			Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
#else
			Presenter.UpdateFlyoutTheme();
#endif
			MeasureFlyoutLayout();
			UpdateFocusSuppression();
			_activePopupDirection = UpdateFlyoutRegion(shouldActivateOnOpen);
			_layoutUpdatePending = false;

			if (!UsesCoreWindow)
			{
				// Set the starting transform before showing the window.
				SetClosedTransform(_activePopupDirection);
			}

			_layoutPanel.UpdateLayout();
		}

		void FinishOpening(IFlyoutAnimation? windowAnimation = null)
		{
			if (_disposed)
			{
				windowAnimation?.Dispose();
				return;
			}

#if WASDK && !HAS_UNO
			// Reconnect island backdrops after the host is visible so the backdrop target has a live XamlRoot.
			Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
#endif

			if (!shouldActivateOnOpen)
			{
				RestartRestoreActivationTimer();
			}

			if (windowAnimation is not null || (AreTransitionAnimationsEnabled && !UsesCoreWindow))
			{
				var animation = windowAnimation ?? CreateFlyoutTranslationAnimation(opening: true);
				_transitionAnimation = animation;
				animation.Completed += OpenAnimation_Completed;
				animation.Start();
			}
			else
			{
				CompleteOpen();
			}
		}
	}

	/// <summary>
	/// Closes the flyout.
	/// </summary>
	/// <remarks>
	/// A call during an opening transition is deferred until the open transition completes. A
	/// call during closing cancels a queued reopen. <see cref="IsOpen"/> becomes
	/// <see langword="false"/> after the close transition completes.
	/// </remarks>
	public void Hide()
	{
		Hide(CloseTransition.Default);
	}

	/// <summary>
	/// Closes the flyout with the Windows notification activation animation.
	/// </summary>
	/// <remarks>
	/// Call after the content's primary action is invoked. With transitions enabled, the flyout
	/// shrinks toward its center and then slides out horizontally. The same lifecycle rules as
	/// <see cref="Hide()"/> apply.
	/// </remarks>
	public void HideAfterActivation()
	{
		Hide(CloseTransition.Activation);
	}

	private void Hide(CloseTransition transition)
	{
		StopAutoCloseTimer();
		StopRestoreActivationTimer();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;

		if (_disposed || _presenterRootGrid is null)
		{
			return;
		}

		if (_isTransitionInProgress)
		{
			if (TransitionState is DesktopFlyoutTransitionState.Opening)
			{
				_closeAfterOpen = transition;
			}
			else
			{
				_showAfterClose = false;
				_showAfterClosePosition = null;
			}

			return;
		}

		if (TransitionState is DesktopFlyoutTransitionState.Closed)
		{
			_showAfterClose = false;
			_showAfterClosePosition = null;
			return;
		}

		CancelQueuedOpenLayoutUpdate();
		_isTransitionInProgress = true;
		UpdateSwipeDismissManipulationMode();
		SetTransitionState(DesktopFlyoutTransitionState.Closing);
		if (_disposed || TransitionState is not DesktopFlyoutTransitionState.Closing || _presenterRootGrid is null)
		{
			return;
		}

		if (transition is not CloseTransition.Swipe)
		{
			SetOpenTransform();
		}

		if (!AreTransitionAnimationsEnabled)
		{
			CompleteClose();
			return;
		}

		if (transition is CloseTransition.Activation && !UsesCoreWindow)
		{
			StartActivationCloseAnimation();
			return;
		}

#if UWP
		if (transition is not CloseTransition.Swipe && _host is CoreWindowHostWindow coreHost)
		{
			var windowAnimation = coreHost.TryAnimateVisibility(
				_activePopupDirection, _coreWindowTransitionClip, opening: false);
			if (windowAnimation is null)
			{
				CompleteClose();
				return;
			}

			_transitionAnimation = windowAnimation;
			windowAnimation.Completed += CloseAnimation_Completed;
			windowAnimation.Start();
			return;
		}
#endif
		var animation = transition is CloseTransition.Swipe
			? CreateSwipeExitAnimation()
			: CreateFlyoutTranslationAnimation(opening: false);
		_transitionAnimation = animation;
		animation.Completed += CloseAnimation_Completed;
		animation.Start();
	}

	private void StopTransitionAnimation()
	{
		StopActivationCloseAnimation();
		if (_transitionAnimation is null)
		{
			return;
		}

		var animation = _transitionAnimation;
		_transitionAnimation = null;
		animation.Completed -= OpenAnimation_Completed;
		animation.Completed -= CloseAnimation_Completed;
		animation.Dispose();
	}

	private void CompleteOpen()
	{
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		SetOpenTransform();
		_isTransitionInProgress = false;

		if (_closeAfterOpen is { } transition)
		{
			_closeAfterOpen = null;
			Hide(transition);
			return;
		}

		IsOpen = true;
		UpdateSwipeDismissManipulationMode();
		if (ShouldActivateOnOpen())
		{
			PrepareInitialFocus();
		}
		else
		{
			RestartRestoreActivationTimer();
		}

		RestartAutoCloseTimer();
		SetTransitionState(DesktopFlyoutTransitionState.Open);
		if (_placementUpdatePending)
		{
			QueueOpenLayoutUpdate();
		}
	}

	private void CompleteClose()
	{
		CancelQueuedOpenLayoutUpdate();
		StopEnvironmentMonitoring();
		_requestedPosition = null;
		_lastTrayIconBounds = null;
		_placementUpdatePending = false;
		StopAutoCloseTimer();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		_pressPointerId = null;
		_isPointerOverFlyout = false;
		_hasFlyoutKeyboardFocus = false;
		RestoreFocusSuppression();
		SetClosedTransform(_activePopupDirection);
		StopActivationCloseAnimation();
		IsOpen = false;
		_ = _host?.UpdateWindowVisibility(false);
#if !HAS_UNO
		ReleaseTaskbarFlyoutVisibilityLease();
#endif
		_isTransitionInProgress = false;
		SetTransitionState(DesktopFlyoutTransitionState.Closed);

		if (_showAfterClose)
		{
			QueueShowAfterClose();
		}
	}

	private bool ShouldActivateOnOpen()
	{
		return ActivationMode is DesktopFlyoutActivationMode.Activate;
	}

	private void SetTransitionState(DesktopFlyoutTransitionState transitionState)
	{
		if (TransitionState == transitionState)
		{
			return;
		}

		TransitionState = transitionState;
		TransitionStateChanged?.Invoke(this, EventArgs.Empty);
	}

	private void QueueShowAfterClose()
	{
#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			coreHost.Post(ShowAfterClose);
			return;
		}
#endif
#if UWP
		_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, ShowAfterClose);
#elif WASDK
		DispatcherQueue.TryEnqueue(ShowAfterClose);
#endif
	}

	private void ShowAfterClose()
	{
		if (_disposed || TransitionState is not DesktopFlyoutTransitionState.Closed || !_showAfterClose || _showAfterClosePosition is null)
		{
			return;
		}

		var position = _showAfterClosePosition!;
		_showAfterClose = false;
		_showAfterClosePosition = null;
		Show(position);
	}

	private void OpenAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not IFlyoutAnimation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= OpenAnimation_Completed;
		_transitionAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteOpen();
		}
	}

	private void CloseAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not IFlyoutAnimation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= CloseAnimation_Completed;
		_transitionAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteClose();
		}
	}

	private void ActivationCloseStoryboard_Completed(object? sender, object e)
	{
		if (!_disposed && _activationCloseStoryboard is not null && ReferenceEquals(sender, _activationCloseStoryboard))
		{
			CompleteClose();
		}
	}
}
