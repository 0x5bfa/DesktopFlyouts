// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

#if UWP
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
#elif WASDK
#if HAS_UNO
using Microsoft.UI.Xaml.Hosting;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
#endif
using Microsoft.UI.Xaml.Media.Animation;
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

	private bool IsTransitionAnimationRunning => _transitionAnimation is not null;

	private bool AreTransitionAnimationsEnabled => IsTransitionAnimationEnabled && AreSystemAnimationsEnabled;

	private bool IsVerticalDirection => _activePopupDirection is DesktopFlyoutPopupDirection.BottomToTop or DesktopFlyoutPopupDirection.TopToBottom;

	private bool _isPopupAnimationPlaying;
	private int _transitionVersion;
	private CloseTransition? _closeAfterOpen;
	private bool _showAfterClose;
	private DesktopFlyoutPosition? _showAfterClosePosition;
	private CompositionAnimationOperation? _transitionAnimation;
	private Storyboard? _activationCloseStoryboard;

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
	public void Show(DesktopFlyoutPosition position) => _ = TryShow(position);

	/// <summary>
	/// Attempts to open the flyout at the requested position.
	/// </summary>
	/// <returns>
	/// <see langword="true"/> if the request was accepted, including a reopen queued during closing.
	/// <see langword="false"/> if the flyout was disposed, initial tray bounds were unavailable,
	/// or opening could not be scheduled.
	/// </returns>
	/// <remarks>
	/// During opening, a request cancels a deferred close. During closing, the position is
	/// resolved when the queued request runs. Observe <see cref="TransitionStateChanged"/>
	/// to track asynchronous completion.
	/// </remarks>
	/// <exception cref="ArgumentNullException"><paramref name="position"/> is null.</exception>
	public bool TryShow(DesktopFlyoutPosition position)
	{
		ArgumentNullException.ThrowIfNull(position);

		if (_disposed)
		{
			return false;
		}

#if !HAS_UNO
		RecoverDestroyedHost();
		if (_disposed)
		{
			return false;
		}
#endif

		if (_isPopupAnimationPlaying)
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

			return true;
		}

		_showAfterClose = false;
		_showAfterClosePosition = null;
		if (!position.TryResolveTrayIcon(out var initialPosition) || _disposed)
		{
			return false;
		}

		EnsureHost();
		var host = _host!;
		var version = ++_transitionVersion;
		bool shouldActivateOnOpen;
		try
		{
			_requestedPosition = position;
			CancelOpenFlyoutLayoutUpdate();

#if !HAS_UNO
			UpdateTaskbarFlyoutVisibilityLease(initialPosition);
#endif

			Point? cursorPosition = null;
			if (!initialPosition.Anchor.HasValue && initialPosition.MonitorSelection is DesktopFlyoutMonitorSelection.Cursor)
			{
				cursorPosition = WindowHelpers.GetCursorPosition();
			}

			_monitorReferenceBounds = initialPosition.Anchor ?? new Rectangle(cursorPosition ?? Point.Empty, new Size(1, 1));
			RefreshPlacement(initialPosition);
			StartEnvironmentMonitoring();

			StopAutoCloseTimer();
			StopRestoreActivationTimer();
			StopSwipeDismissRestoreAnimation();
			_isSwipeDismissDragging = false;
			_pressPointerId = null;
			_isPopupAnimationPlaying = true;
			UpdateSwipeDismissManipulationMode();
			SetTransitionState(DesktopFlyoutTransitionState.Opening);
			if (!CanContinueOpening())
			{
				return false;
			}
			shouldActivateOnOpen = ShouldActivateOnOpen();
			if (!shouldActivateOnOpen)
			{
				host.PreserveActivationState();
			}

			host.SetActivationMode(ActivationMode);
#if !HAS_UNO
			UpdateHostBounds(shouldActivateOnOpen);
			PrepareHostContainerLayout();
#else
			host.Maximize(_activeWorkArea, shouldActivateOnOpen);
#endif

			QueueTransition(() => _ = OpenAsync(), () => AbortTransition(version));
			// Synchronous dispatcher rejection aborts this transition and advances the version.
			return !_disposed && version == _transitionVersion;
		}
		catch
		{
			AbortTransition(version);
			throw;
		}

		bool CanContinueOpening()
		{
			if (_disposed || version != _transitionVersion)
			{
				return false;
			}

#if !HAS_UNO
			return !RecoverDestroyedHost();
#else
			return true;
#endif
		}

		async Task OpenAsync()
		{
			try
			{
				if (!CanContinueOpening())
				{
					return;
				}

				RefreshPlacement();
#if !HAS_UNO
				UpdateHostBounds(false);
				PrepareHostContainerLayout();
#endif
				Presenter.UpdateFlyoutTheme();
				MeasureFlyoutLayout();
				UpdateFocusSuppression();
				_activePopupDirection = UpdateFlyoutRegion(shouldActivateOnOpen);
				_layoutUpdatePending = false;

				// Ensure to hide first
				SetClosedTransform(_activePopupDirection);

				_hostContainer.UpdateLayout();
#if HAS_UNO
				await Task.Delay(1);
#else
				await WaitForOpeningFrameAsync();
#endif
				if (!CanContinueOpening())
				{
					return;
				}

				await host.UpdateWindowVisibility(true, shouldActivateOnOpen);
				if (!CanContinueOpening())
				{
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
#if !HAS_UNO
				else if (host.ActivationDenied && AbortIfLightDismissible(version))
				{
					return;
				}
				else if (host.HasForeground && _closeAfterOpen is null)
#else
				else if (_closeAfterOpen is null)
#endif
				{
					PrepareInitialFocus();
					if (!CanContinueOpening())
					{
						return;
					}
				}

				if (AreTransitionAnimationsEnabled)
				{
					var animation = CreateFlyoutTranslationAnimation(opening: true);
					_transitionAnimation = animation;
					animation.Completed += OpenCompositionAnimation_Completed;
					animation.Start();
				}
				else
				{
					CompleteOpen();
				}
			}
			catch (Exception error)
			{
				AbortTransition(version);
				Trace.TraceError(error.ToString());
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
	public void Hide() => Hide(CloseTransition.Default);

	/// <summary>
	/// Closes the flyout with the Windows notification activation animation.
	/// </summary>
	/// <remarks>
	/// Call after the content's primary action is invoked. With transitions enabled, the flyout
	/// shrinks toward its center and then slides out horizontally. The same lifecycle rules as
	/// <see cref="Hide()"/> apply.
	/// </remarks>
	public void HideAfterActivation() => Hide(CloseTransition.Activation);

	private void Hide(CloseTransition transition)
	{
		StopAutoCloseTimer();
		StopRestoreActivationTimer();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;

		if (_disposed || RootGrid is null)
		{
			return;
		}

		if (_isPopupAnimationPlaying)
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

		var version = ++_transitionVersion;
		try
		{
			CancelOpenFlyoutLayoutUpdate();
			_isPopupAnimationPlaying = true;
			UpdateSwipeDismissManipulationMode();
			SetTransitionState(DesktopFlyoutTransitionState.Closing);
			if (_disposed || TransitionState is not DesktopFlyoutTransitionState.Closing || RootGrid is null)
			{
				return;
			}

			Presenter.IsEnabled = false;
			_hostContainer.IsHitTestVisible = false;
			if (transition is not CloseTransition.Swipe)
			{
				SetOpenTransform();
			}

			if (!AreTransitionAnimationsEnabled)
			{
				CompleteClose();
				return;
			}

			if (transition is CloseTransition.Activation)
			{
				StartActivationCloseAnimation();
				return;
			}

			var animation = CreateFlyoutTranslationAnimation(opening: false, fromCurrentTransform: transition is CloseTransition.Swipe);
			_transitionAnimation = animation;
			animation.Completed += CloseCompositionAnimation_Completed;
			animation.Start();
		}
		catch
		{
			AbortTransition(version);
			throw;
		}
	}

#if !HAS_UNO
	private bool AbortIfLightDismissible(int version)
	{
		if (!IsLightDismissEnabled)
		{
			return false;
		}

		AbortTransition(version);
		return true;
	}

	private static async Task WaitForOpeningFrameAsync()
	{
		// A hidden island may not render until shown. Bound the wait in that case.
		var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		CompositionTarget.Rendered += OnRendered;
		try
		{
			await Task.WhenAny(frame.Task, Task.Delay(32));
		}
		finally
		{
			CompositionTarget.Rendered -= OnRendered;
		}

		void OnRendered(object? sender, object args) => frame.TrySetResult();
	}
#endif

	private void StartActivationCloseAnimation()
	{
		var rootGrid = RootGrid!;
		rootGrid.RenderTransform = new CompositeTransform();
		rootGrid.RenderTransformOrigin = new(0.5, 0.5);

		// Windows 11 ToastStoryboard_Activated shrinks around the center, then slides out.
		var storyboard = new Storyboard { Duration = new Duration(TimeSpan.FromMilliseconds(667)) };
		AddTrack("ScaleX", 0, 1, 333, 0.9, new(0.17, 0), new(0, 1));
		AddTrack("ScaleY", 0, 1, 333, 0.9, new(0.17, 0), new(0, 1));
		AddTrack("TranslateX", 500, 0, 667, 400, new(1, 0), new(1, 1));

		_activationCloseStoryboard = storyboard;
		storyboard.Completed += ActivationCloseStoryboard_Completed;
		storyboard.Begin();

		void AddTrack(string property, int startMilliseconds, double from, int endMilliseconds, double to,
			Windows.Foundation.Point controlPoint1, Windows.Foundation.Point controlPoint2)
		{
			var track = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
			track.KeyFrames.Add(new LinearDoubleKeyFrame
			{
				KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(startMilliseconds)),
				Value = from,
			});
			track.KeyFrames.Add(new SplineDoubleKeyFrame
			{
				KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(endMilliseconds)),
				KeySpline = new KeySpline { ControlPoint1 = controlPoint1, ControlPoint2 = controlPoint2 },
				Value = to,
			});
			Storyboard.SetTarget(track, rootGrid);
			Storyboard.SetTargetProperty(track, $"(UIElement.RenderTransform).(CompositeTransform.{property})");
			storyboard.Children.Add(track);
		}
	}

	private void StopActivationCloseAnimation()
	{
		if (_activationCloseStoryboard is not { } storyboard)
		{
			return;
		}

		_activationCloseStoryboard = null;
		storyboard.Completed -= ActivationCloseStoryboard_Completed;
		storyboard.Stop();
		RootGrid?.ClearValue(UIElement.RenderTransformProperty);
		RootGrid?.ClearValue(UIElement.RenderTransformOriginProperty);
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
		animation.Completed -= OpenCompositionAnimation_Completed;
		animation.Completed -= CloseCompositionAnimation_Completed;
		animation.Dispose();
	}

	private void CompleteOpen()
	{
		var version = _transitionVersion;
		try
		{
			StopSwipeDismissRestoreAnimation();
			_isSwipeDismissDragging = false;
			SetOpenTransform();

			if (_closeAfterOpen is null)
			{
				IsOpen = true;
				if (_disposed || version != _transitionVersion)
				{
					return;
				}
				if (!ShouldActivateOnOpen())
				{
					RestartRestoreActivationTimer();
				}
			}

			if (_disposed || version != _transitionVersion)
			{
				return;
			}
			_isPopupAnimationPlaying = false;
			if (_closeAfterOpen is { } transition)
			{
				_closeAfterOpen = null;
				Hide(transition);
				return;
			}

			UpdateSwipeDismissManipulationMode();
			RestartAutoCloseTimer();
			SetTransitionState(DesktopFlyoutTransitionState.Open);
			if (!_disposed && version == _transitionVersion && _placementUpdatePending)
			{
				UpdateOpenFlyoutLayout();
			}
		}
		catch
		{
			AbortTransition(version);
			throw;
		}
	}

	private void CompleteClose()
	{
		var version = _transitionVersion;
		ResetClosedState();
		if (!_disposed && version == _transitionVersion && _showAfterClose)
		{
			QueueShowAfterClose(version);
		}
	}

	private void AbortTransition(int version)
	{
		if (_disposed || version != _transitionVersion)
		{
			return;
		}

		_transitionVersion++;
		_showAfterClose = false;
		_showAfterClosePosition = null;
		try
		{
			ResetClosedState();
		}
		catch (Exception error)
		{
			Trace.TraceError(error.ToString());
		}
	}

	private void ResetClosedState()
	{
		// Finish releasing independent resources even if one of the XAML operations fails.
		ExceptionDispatchInfo? failure = null;
		_isPopupAnimationPlaying = true;
		Cleanup(CancelOpenFlyoutLayoutUpdate);
		Cleanup(StopTransitionAnimation);
		Cleanup(StopEnvironmentMonitoring);
		Cleanup(StopAutoCloseTimer);
		Cleanup(StopRestoreActivationTimer);
		Cleanup(StopSwipeDismissRestoreAnimation);
		_requestedPosition = null;
		_lastTrayIconBounds = null;
		_placementUpdatePending = false;
		_layoutUpdatePending = false;
		_isSwipeDismissDragging = false;
		_pressPointerId = null;
		_isPointerOverFlyout = false;
		_hasFlyoutKeyboardFocus = false;
		_closeAfterOpen = null;
		Cleanup(RestoreFocusSuppression);
		Cleanup(() => SetClosedTransform(_activePopupDirection));
		Cleanup(() => _ = _host?.UpdateWindowVisibility(false));
		Cleanup(() => Presenter.IsEnabled = true);
		Cleanup(() => _hostContainer.IsHitTestVisible = true);
		Cleanup(() => Presenter.InitialFocusTarget?.IsTabStop = false);
#if !HAS_UNO
		Cleanup(ReleaseTaskbarFlyoutVisibilityLease);
#endif
		Cleanup(() => IsOpen = false);
		Cleanup(UpdateSwipeDismissManipulationMode);
		_isPopupAnimationPlaying = false;
		Cleanup(() => SetTransitionState(DesktopFlyoutTransitionState.Closed));
		failure?.Throw();

		void Cleanup(Action action)
		{
			try
			{
				action();
			}
			catch (Exception error)
			{
				failure ??= ExceptionDispatchInfo.Capture(error);
			}
		}
	}

	private CompositionAnimationOperation CreateFlyoutTranslationAnimation(bool opening, bool fromCurrentTransform = false)
	{
		var rootGrid = RootGrid ?? throw new InvalidOperationException($"{PART_RootGrid} is not initialized.");
		var popupDirection = _activePopupDirection;
		var isVertical = IsVerticalDirection;
#if HAS_UNO
		// Uno's Visual exposes Offset, while WinUI and UWP expose Translation on UIElement.
		var targetProperty = isVertical ? "Offset.Y" : "Offset.X";
#else
		var targetProperty = isVertical ? "Translation.Y" : "Translation.X";
#endif
		var closedOffset = isVertical ? GetClosedYOffset(popupDirection) : GetClosedXOffset(popupDirection);
		var currentOffset = isVertical ? GetRootTranslationY() : GetRootTranslationX();
		var from = opening
			? fromCurrentTransform ? currentOffset : closedOffset
			: fromCurrentTransform ? currentOffset : 0;
		var to = opening ? 0 : closedOffset;
		if (!opening && fromCurrentTransform)
		{
			// Continue the drag's linear travel through the remaining distance.
			var duration = TimeSpan.FromMilliseconds(Math.Max(1, Math.Truncate(Math.Abs(to - from) * 0.4D)));
			return CompositionTransitionHelpers.CreateTranslationAnimation(
				rootGrid, targetProperty, (float)from, (float)to, duration, Vector2.Zero, Vector2.One);
		}

		return CompositionTransitionHelpers.CreateFlyoutTranslationAnimation(
			rootGrid,
			targetProperty,
			(float)from,
			(float)to,
			opening,
			isVertical);
	}

	private void SetOpenTransform()
	{
		if (RootGrid is not null)
		{
			RootGrid.Opacity = 1;
		}
		SetRootTranslation(0, 0);
	}

	private void SetClosedTransform(DesktopFlyoutPopupDirection popupDirection)
	{
		if (RootGrid is not null)
		{
			RootGrid.Opacity = 1;
		}
		SetRootTranslation(GetClosedXOffset(popupDirection), GetClosedYOffset(popupDirection));
	}

	private double GetRootTranslationX()
	{
#if HAS_UNO
		return RootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(RootGrid).Offset.X;
#else
		return RootGrid?.Translation.X ?? 0;
#endif
	}

	private double GetRootTranslationY()
	{
#if HAS_UNO
		return RootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(RootGrid).Offset.Y;
#else
		return RootGrid?.Translation.Y ?? 0;
#endif
	}

	private void SetRootTranslation(double x, double y)
	{
		if (RootGrid is not null)
		{
#if HAS_UNO
			ElementCompositionPreview.GetElementVisual(RootGrid).Offset = new Vector3((float)x, (float)y, 0);
#else
			RootGrid.Translation = new Vector3((float)x, (float)y, 0);
#endif
		}
	}

	private double GetClosedXOffset(DesktopFlyoutPopupDirection popupDirection)
	{
		return popupDirection switch
		{
			DesktopFlyoutPopupDirection.LeftToRight => -Math.Ceiling(_hostContainer.ContentBounds.Right),
			DesktopFlyoutPopupDirection.RightToLeft => Math.Ceiling(_hostContainer.ActualWidth - _hostContainer.ContentBounds.Left),
			_ => 0,
		};
	}

	private double GetClosedYOffset(DesktopFlyoutPopupDirection popupDirection)
	{
		return popupDirection switch
		{
			DesktopFlyoutPopupDirection.TopToBottom => -Math.Ceiling(_hostContainer.ContentBounds.Bottom),
			DesktopFlyoutPopupDirection.BottomToTop => Math.Ceiling(_hostContainer.ActualHeight - _hostContainer.ContentBounds.Top),
			_ => 0,
		};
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

	private void QueueTransition(Action action, Action onRejected)
	{
#if UWP
		_ = DispatchAsync();

		async Task DispatchAsync()
		{
			try
			{
				if (await Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, () => action()))
				{
					return;
				}
			}
			catch (Exception error)
			{
				Trace.TraceError(error.ToString());
			}
			onRejected();
		}
#elif WASDK
		if (!DispatcherQueue.TryEnqueue(() => action()))
		{
			onRejected();
		}
#endif
	}

	private void QueueShowAfterClose(int version)
	{
		QueueTransition(() =>
		{
			if (version == _transitionVersion)
			{
				try
				{
					ShowAfterClose();
				}
				catch (Exception error)
				{
					Trace.TraceError(error.ToString());
				}
			}
		}, () =>
		{
			if (version == _transitionVersion)
			{
				_showAfterClose = false;
				_showAfterClosePosition = null;
			}
		});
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
}
