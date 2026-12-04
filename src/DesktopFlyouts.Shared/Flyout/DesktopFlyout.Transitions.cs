// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using System.Numerics;
using System.Threading.Tasks;

#if UWP
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
#elif WASDK
#if !HAS_UNO
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
#else
using Microsoft.UI.Xaml.Hosting;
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
	private CloseTransition? _closeAfterOpen;
	private bool _showAfterClose;
	private DesktopFlyoutPosition? _showAfterClosePosition;
	private IFlyoutAnimation? _transitionAnimation;
#if UWP
	private double _slideX, _slideY;
#endif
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
	public void Show(DesktopFlyoutPosition position)
	{
		if (position is null) throw new ArgumentNullException(nameof(position));

		if (_disposed)
		{
			return;
		}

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

			return;
		}

		_showAfterClose = false;
		_showAfterClosePosition = null;
		if (!position.TryResolveTrayIcon(out var anchorPosition))
		{
			return;
		}

		EnsureHost();
		_requestedPosition = position;
		position = anchorPosition;
		_lastTrayIconBounds = position.IsTaskbarAnchor ? position.Anchor : null;
		CancelOpenFlyoutLayoutUpdate();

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
		_isPopupAnimationPlaying = true;
		UpdateSwipeDismissManipulationMode();
		SetTransitionState(DesktopFlyoutTransitionState.Opening);
		var shouldActivateOnOpen = ShouldActivateOnOpen();
		if (!shouldActivateOnOpen)
		{
			_host!.PreserveActivationState();
		}

		_host!.SetActivationMode(ActivationMode);
#if !HAS_UNO
		PrepareHostContainerLayout(shouldActivateOnOpen);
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
					var animate = AreTransitionAnimationsEnabled;
					SetOpenTransform();
					var windowAnimation = animate ? coreHost.TryAnimateVisibility(
						_activePopupDirection, _coreWindowTransitionClip,
						opening: true, activate: shouldActivateOnOpen) : null;
					if (windowAnimation is null)
					{
						if (animate) SetClosedTransform(_activePopupDirection);
						_ = coreHost.UpdateWindowVisibility(true, shouldActivateOnOpen);
					}
					FinishOpening(windowAnimation);
				});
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
			PrepareHostContainerLayout();
#endif
			Presenter.UpdateFlyoutTheme();
			MeasureFlyoutLayout();
			UpdateFocusSuppression();
			_activePopupDirection = UpdateFlyoutRegion(shouldActivateOnOpen);
			_layoutUpdatePending = false;

			if (!UsesCoreWindow)
			{
				// Set the starting transform before showing the window.
				SetClosedTransform(_activePopupDirection);
			}

			_hostContainer.UpdateLayout();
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

			if (windowAnimation is not null || AreTransitionAnimationsEnabled)
			{
				var animation = windowAnimation ?? CreateFlyoutTranslationAnimation(opening: true);
				_transitionAnimation = animation;
				animation.Completed += OpenCompositionAnimation_Completed;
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

		CancelOpenFlyoutLayoutUpdate();
		_isPopupAnimationPlaying = true;
		UpdateSwipeDismissManipulationMode();
		SetTransitionState(DesktopFlyoutTransitionState.Closing);
		if (_disposed || TransitionState is not DesktopFlyoutTransitionState.Closing || RootGrid is null)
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

		IFlyoutAnimation? windowAnimation = null;
#if UWP
		if (transition is CloseTransition.Default && _host is CoreWindowHostWindow coreHost)
		{
			windowAnimation = coreHost.TryAnimateVisibility(
				_activePopupDirection, _coreWindowTransitionClip, opening: false);
		}
#endif
		var animation = windowAnimation ?? CreateFlyoutTranslationAnimation(opening: false, fromCurrentTransform: transition is CloseTransition.Swipe);
		_transitionAnimation = animation;
		animation.Completed += CloseCompositionAnimation_Completed;
		animation.Start();
	}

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
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		SetOpenTransform();
		_isPopupAnimationPlaying = false;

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
			UpdateOpenFlyoutLayout();
		}
	}

	private void CompleteClose()
	{
		CancelOpenFlyoutLayoutUpdate();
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
		_isPopupAnimationPlaying = false;
		SetTransitionState(DesktopFlyoutTransitionState.Closed);

		if (_showAfterClose)
		{
			QueueShowAfterClose();
		}
	}

	private IFlyoutAnimation CreateFlyoutTranslationAnimation(bool opening, bool fromCurrentTransform = false)
	{
		var popupDirection = _activePopupDirection;
		var isVertical = IsVerticalDirection;
		var closedOffset = isVertical ? GetClosedYOffset(popupDirection) : GetClosedXOffset(popupDirection);
		var currentOffset = isVertical ? GetRootTranslationY() : GetRootTranslationX();
		var from = opening
			? fromCurrentTransform ? currentOffset : closedOffset
			: fromCurrentTransform ? currentOffset : 0;
		var to = opening ? 0 : closedOffset;
		var duration = CompositionTransitionHelpers.GetFlyoutSlideTiming(opening, isVertical, out var controlPoint1, out var controlPoint2);
		if (!opening && fromCurrentTransform)
		{
			// Continue the drag's linear travel through the remaining distance.
			duration = TimeSpan.FromMilliseconds(Math.Max(1, Math.Truncate(Math.Abs(to - from) * 0.4D)));
			controlPoint1 = Vector2.Zero;
			controlPoint2 = Vector2.One;
		}

#if UWP
		if (_host is CoreWindowHostWindow coreHost)
		{
			if (!fromCurrentTransform)
			{
				duration = TimeSpan.FromMilliseconds(opening ? 500 : 167);
				controlPoint1 = new Vector2(0.1F, 0.9F);
				controlPoint2 = new Vector2(0.2F, 1.0F);
			}

			if (CoreWindowHostWindow.IsWindows1809)
			{
				var root = RootGrid ?? throw new InvalidOperationException($"{PART_RootGrid} is not initialized.");
				var property = isVertical ? "Translation.Y" : "Translation.X";
				// 1809 rejects GetElementVisual on an element that uses UIElement.Translation.
				var compositor = Window.Current.Compositor;
				if (fromCurrentTransform)
				{
					return CompositionTransitionHelpers.CreateTranslationAnimation(
						root, property, (float)from, (float)to, duration, controlPoint1, controlPoint2, compositor: compositor);
				}

				// The layout panel clips both the content and its brush at the fixed HWND bounds.
				var distance = GetCoreWindow1809SlideDistance(closedOffset);
				return CompositionTransitionHelpers.CreateTranslationAnimation(root, property,
					opening ? distance : 0, opening ? 0 : distance, duration, controlPoint1, controlPoint2,
					fadeIn: opening, compositor: compositor);
			}

			return new CoreWindowSlideAnimation(coreHost, duration, controlPoint1, controlPoint2, progress =>
			{
				var offset = from + (to - from) * progress;
				SetRootTranslation(isVertical ? 0 : offset, isVertical ? offset : 0);
			});
		}
#endif
		var rootGrid = RootGrid ?? throw new InvalidOperationException($"{PART_RootGrid} is not initialized.");
#if HAS_UNO
		var targetProperty = isVertical ? "Offset.Y" : "Offset.X";
#else
		var targetProperty = isVertical ? "Translation.Y" : "Translation.X";
#endif
		return CompositionTransitionHelpers.CreateTranslationAnimation(
			rootGrid, targetProperty, (float)from, (float)to, duration, controlPoint1, controlPoint2);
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
		var x = GetClosedXOffset(popupDirection);
		var y = GetClosedYOffset(popupDirection);
#if UWP
		if (UsesCoreWindow && CoreWindowHostWindow.IsWindows1809)
		{
			if (RootGrid is { } root) root.Opacity = 0;
			SetRootTranslation(GetCoreWindow1809SlideDistance(x), GetCoreWindow1809SlideDistance(y));
			return;
		}
#endif
		if (RootGrid is not null)
		{
			RootGrid.Opacity = 1;
		}
		SetRootTranslation(x, y);
	}

	private double GetRootTranslationX()
	{
#if UWP
		if (UsesCoreWindow)
		{
			return _slideX;
		}
#endif
#if HAS_UNO
		return RootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(RootGrid).Offset.X;
#else
		return RootGrid?.Translation.X ?? 0;
#endif
	}

	private double GetRootTranslationY()
	{
#if UWP
		if (UsesCoreWindow)
		{
			return _slideY;
		}
#endif
#if HAS_UNO
		return RootGrid is null ? 0 : ElementCompositionPreview.GetElementVisual(RootGrid).Offset.Y;
#else
		return RootGrid?.Translation.Y ?? 0;
#endif
	}

	private void SetRootTranslation(double x, double y)
	{
#if UWP
		if (UsesCoreWindow)
		{
			_slideX = x;
			_slideY = y;
			if (CoreWindowHostWindow.IsWindows1809)
			{
				if (RootGrid is { } root) root.Translation = new Vector3((float)x, (float)y, 0);
			}
			else
			{
				ApplyCoreWindowSlideOffset();
			}
			return;
		}
#endif
		if (RootGrid is not null)
		{
#if HAS_UNO
			ElementCompositionPreview.GetElementVisual(RootGrid).Offset = new Vector3((float)x, (float)y, 0);
#else
			RootGrid.Translation = new Vector3((float)x, (float)y, 0);
#endif
		}
	}

#if UWP
	private static float GetCoreWindow1809SlideDistance(double offset) => 80 * Math.Sign(offset);

	private void ApplyCoreWindowSlideOffset()
	{
		if (_host is CoreWindowHostWindow host)
		{
			var scale = GetLayoutScale();
			host.SetSlideOffset((int)Math.Round(_slideX * scale), (int)Math.Round(_slideY * scale));
		}
	}
#endif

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

	private void OpenCompositionAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not IFlyoutAnimation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= OpenCompositionAnimation_Completed;
		_transitionAnimation = null;
		animation.Dispose();
		if (!_disposed)
		{
			CompleteOpen();
		}
	}

	private void CloseCompositionAnimation_Completed(object? sender, EventArgs e)
	{
		if (sender is not IFlyoutAnimation animation || !ReferenceEquals(_transitionAnimation, animation))
		{
			return;
		}

		animation.Completed -= CloseCompositionAnimation_Completed;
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
