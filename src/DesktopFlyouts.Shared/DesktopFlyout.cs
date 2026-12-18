// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
#if !HAS_UNO
using System.Runtime.Versioning;
#endif

#if UWP
using Windows.Foundation.Metadata;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Markup;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Windows.Foundation.Metadata;
using Windows.UI.ViewManagement;
#endif

namespace DesktopFlyouts;

/// <summary>
/// Displays islands in an independent desktop window with library-owned chrome.
/// </summary>
/// <remarks>
/// Construct and operate the flyout on its UI thread. The native host is created on the
/// first successful show request. Dispose the flyout to release its host and connected content.
/// </remarks>
[ContentProperty(Name = nameof(Islands))]
public partial class DesktopFlyout : DependencyObject, IDisposable
{
	private const string PART_RootGrid = "PART_RootGrid";

	private XamlIslandHostWindow? _host;
#if !HAS_UNO
	// Keep the native viewport monitor-sized; only content and the input region change.
	private readonly Canvas _hostCanvas;
#endif
#if (UWP || WASDK) && !HAS_UNO
	private readonly UISettings _uiSettings;
	private bool _systemAnimationsEnabled;

	[SupportedOSPlatformGuard("windows10.0.19041.0")]
	private readonly bool _hasAnimationsEnabledChanged;
#endif
	private bool _disposed;

	private readonly DesktopFlyoutLayoutPanel _hostContainer;
	private readonly DesktopFlyoutIslandCollection _islands;
	private Grid? RootGrid;

	internal DesktopFlyoutPresenter Presenter { get; }

	/// <summary>
	/// Gets the current lifecycle phase of the flyout.
	/// </summary>
	/// <value>The current opening, open, closing, or closed state.</value>
	/// <remarks>
	/// Unlike <see cref="IsOpen"/>, this property also distinguishes transitions in progress.
	/// </remarks>
	public DesktopFlyoutTransitionState TransitionState { get; private set; } = DesktopFlyoutTransitionState.Closed;

	/// <summary>Occurs when the flyout lifecycle state changes.</summary>
	public event EventHandler? TransitionStateChanged;

	/// <summary>Gets the directly supplied island definitions, UI elements, or data items.</summary>
	/// <remarks>Mutation is prohibited while IslandsSource is non-null.</remarks>
	public IList<object> Islands => _islands;

#if UWP
	internal bool IsHostBackdropBrushEnabled => _host?.IsHostBackdropBrushEnabled == true;
#endif

	/// <summary>Initializes a flyout without creating a native window.</summary>
	public DesktopFlyout()
	{
		_islands = new DesktopFlyoutIslandCollection(this);
		Presenter = new DesktopFlyoutPresenter(this);
		_hostContainer = new DesktopFlyoutLayoutPanel(Presenter);
		_hostContainer.ManipulationStarting += HostContainer_ManipulationStarting;
		_hostContainer.ManipulationStarted += HostContainer_ManipulationStarted;
		_hostContainer.ManipulationDelta += HostContainer_ManipulationDelta;
		_hostContainer.ManipulationCompleted += HostContainer_ManipulationCompleted;
		_hostContainer.PointerPressed += HostContainer_PointerPressed;
		_hostContainer.PointerReleased += HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost += HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled += HostContainer_PointerCanceled;

#if !HAS_UNO
		_hostCanvas = new Canvas { FlowDirection = FlowDirection.LeftToRight };
		_hostCanvas.Children.Add(_hostContainer);

#endif
		Presenter.KeyDown += Presenter_KeyDown;
		Presenter.TemplateChanged += Presenter_TemplateChanged;
		Presenter.LayoutInvalidated += Presenter_LayoutInvalidated;

#if (UWP || WASDK) && !HAS_UNO
		_uiSettings = new UISettings();
		_systemAnimationsEnabled = _uiSettings.AnimationsEnabled;
		_hasAnimationsEnabledChanged = ApiInformation.IsEventPresent("Windows.UI.ViewManagement.UISettings", "AnimationsEnabledChanged");
		if (_hasAnimationsEnabledChanged)
		{
			_uiSettings.AnimationsEnabledChanged += UISettings_AnimationsEnabledChanged;
		}
#endif
	}

	private void EnsureHost()
	{
		if (_host is not null)
		{
			return;
		}

		try
		{
			_hostContainer.AttachContent();
			_host = new XamlIslandHostWindow();
#if !HAS_UNO
			_host.SetContent(_hostCanvas);
			_host.CloseRequested += HostWindow_CloseRequested;
			_host.DisplayAreaChanged += HostWindow_DisplayAreaChanged;
#else
			_host.SetContent(_hostContainer);
#endif
			_ = _host.UpdateWindowVisibility(false);
			_host.WindowInactivated += HostWindow_Inactivated;
			_host.SystemSettingsChanged += HostWindow_SystemSettingsChanged;

			Presenter.ApplyTemplate();
			Presenter_TemplateChanged(Presenter, EventArgs.Empty);
			Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
		}
		catch
		{
			DisposeHost();
			_hostContainer.DetachContent();
			throw;
		}
	}

	private void DisposeHost()
	{
		if (_host is not { } host)
		{
			return;
		}

		_host = null;
		host.WindowInactivated -= HostWindow_Inactivated;
		host.SystemSettingsChanged -= HostWindow_SystemSettingsChanged;
#if !HAS_UNO
		host.CloseRequested -= HostWindow_CloseRequested;
		host.DisplayAreaChanged -= HostWindow_DisplayAreaChanged;
#endif
		host.Dispose();
	}

#if !HAS_UNO
	private void HostWindow_CloseRequested(object? sender, EventArgs e)
	{
		if (_disposed || !ReferenceEquals(sender, _host))
		{
			return;
		}

		if (!RecoverDestroyedHost())
		{
			Hide();
		}
	}

	private bool RecoverDestroyedHost()
	{
		if (_host is not { IsReady: false })
		{
			return false;
		}

		var version = _transitionVersion;
		try
		{
			DisposeHost();
			_hostContainer.DetachContent();
		}
		finally
		{
			AbortTransition(version);
		}
		return true;
	}
#endif

	private void DetachRootHandlers()
	{
		RootGrid?.GettingFocus -= RootGrid_GettingFocus;
		RootGrid?.GotFocus -= RootGrid_FocusChanged;
		RootGrid?.LostFocus -= RootGrid_FocusChanged;
		RootGrid?.PointerEntered -= RootGrid_PointerEntered;
		RootGrid?.PointerExited -= RootGrid_PointerExited;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		CancelOpenFlyoutLayoutUpdate();
		StopTransitionAnimation();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		ReleaseSwipeDismissMouseCapture();
		SetOpenTransform();
		_isPopupAnimationPlaying = false;
		_closeAfterOpen = null;
		StopEnvironmentMonitoring();
		_requestedPosition = null;
		StopAutoCloseTimer();
		StopRestoreActivationTimer();
#if !HAS_UNO
		ReleaseTaskbarFlyoutVisibilityLease();
#endif
		RestoreFocusSuppression();

#if (UWP || WASDK) && !HAS_UNO
		if (_hasAnimationsEnabledChanged)
		{
			_uiSettings.AnimationsEnabledChanged -= UISettings_AnimationsEnabledChanged;
		}
#endif
		DetachRootHandlers();
		_hostContainer.ManipulationStarting -= HostContainer_ManipulationStarting;
		_hostContainer.ManipulationStarted -= HostContainer_ManipulationStarted;
		_hostContainer.ManipulationDelta -= HostContainer_ManipulationDelta;
		_hostContainer.ManipulationCompleted -= HostContainer_ManipulationCompleted;
		_hostContainer.PointerPressed -= HostContainer_PointerPressed;
		_hostContainer.PointerReleased -= HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost -= HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled -= HostContainer_PointerCanceled;
		Presenter.KeyDown -= Presenter_KeyDown;
		Presenter.TemplateChanged -= Presenter_TemplateChanged;
		Presenter.LayoutInvalidated -= Presenter_LayoutInvalidated;
		Presenter.ReleasePresentationResources();
		_hostContainer.DetachContent();
		Presenter.ClearItems();

		if (_isFocusManagerGettingFocusSubscribed)
		{
			FocusManager.GettingFocus -= FocusManager_GettingFocus;
			_isFocusManagerGettingFocusSubscribed = false;
		}
		DisposeHost();
		RootGrid = null;
		IsOpen = false;
		_showAfterClose = false;
		_showAfterClosePosition = null;
		SetTransitionState(DesktopFlyoutTransitionState.Closed);

		GC.SuppressFinalize(this);
	}
}
