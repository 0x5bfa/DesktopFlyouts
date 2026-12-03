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

	private IDesktopFlyoutHostWindow? _host;
#if UWP
	internal bool UsesCoreWindow { get; } = XamlApplication.UsesCoreWindow;
#else
	internal bool UsesCoreWindow => false;
#endif
#if !HAS_UNO
	// Keep the native viewport monitor-sized; only content and the input region change.
	private readonly Canvas? _hostCanvas;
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
#if UWP
		if (UsesCoreWindow)
		{
			_hostContainer.PointerMoved += HostContainer_PointerMoved;
		}
#endif
#if UWP
		else
#endif
		{
			_hostContainer.ManipulationStarting += HostContainer_ManipulationStarting;
			_hostContainer.ManipulationStarted += HostContainer_ManipulationStarted;
			_hostContainer.ManipulationDelta += HostContainer_ManipulationDelta;
			_hostContainer.ManipulationCompleted += HostContainer_ManipulationCompleted;
		}
		_hostContainer.PointerPressed += HostContainer_PointerPressed;
		_hostContainer.PointerReleased += HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost += HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled += HostContainer_PointerCanceled;

#if !HAS_UNO
		if (!UsesCoreWindow)
		{
			_hostCanvas = new Canvas();
			_hostCanvas.Children.Add(_hostContainer);
		}
#endif
		Presenter.TemplateChanged += Presenter_TemplateChanged;
		Presenter.LayoutInvalidated += Presenter_LayoutInvalidated;

#if (UWP || WASDK) && !HAS_UNO
		_uiSettings = new UISettings();
		_systemAnimationsEnabled = _uiSettings.AnimationsEnabled;
		// The .NET Framework WinRT projection does not expose this event accessor.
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

		_hostContainer.AttachContent();
		try
		{
#if UWP
			_host = UsesCoreWindow ? CoreWindowHostWindow.CreateFlyoutHost() : new XamlIslandHostWindow();
#else
			_host = new XamlIslandHostWindow();
#endif
#if !HAS_UNO
			_host.SetContent((UIElement?)_hostCanvas ?? _hostContainer);
#else
			_host.SetContent(_hostContainer);
#endif
		}
		catch
		{
			_host?.Dispose();
			_host = null;
			_hostContainer.DetachContent();
			throw;
		}

		_ = _host.UpdateWindowVisibility(false);
		_host.WindowInactivated += HostWindow_Inactivated;
		_host.SystemSettingsChanged += HostWindow_SystemSettingsChanged;
#if !HAS_UNO
		_host.DisplayAreaChanged += HostWindow_DisplayAreaChanged;
#endif

		Presenter.ApplyTemplate();
		Presenter_TemplateChanged(Presenter, EventArgs.Empty);
		Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
	}

	private void DetachRootHandlers()
	{
#if UWP
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
#endif
		{
			RootGrid?.GettingFocus -= RootGrid_GettingFocus;
		}
		RootGrid?.GotFocus -= RootGrid_FocusChanged;
		RootGrid?.LostFocus -= RootGrid_FocusChanged;
		RootGrid?.PointerEntered -= RootGrid_PointerEntered;
		RootGrid?.KeyDown -= RootGrid_KeyDown;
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
		ReleaseSwipeDismissPointerCapture();
		if (UsesCoreWindow)
		{
			_ = _host?.UpdateWindowVisibility(false);
		}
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

		_host?.WindowInactivated -= HostWindow_Inactivated;
		_host?.SystemSettingsChanged -= HostWindow_SystemSettingsChanged;
#if !HAS_UNO
		_host?.DisplayAreaChanged -= HostWindow_DisplayAreaChanged;
#endif
#if (UWP || WASDK) && !HAS_UNO
		if (_hasAnimationsEnabledChanged)
		{
			_uiSettings.AnimationsEnabledChanged -= UISettings_AnimationsEnabledChanged;
		}
#endif
		DetachRootHandlers();
#if UWP
		if (UsesCoreWindow)
		{
			_hostContainer.PointerMoved -= HostContainer_PointerMoved;
		}
#endif
#if UWP
		else
#endif
		{
			_hostContainer.ManipulationStarting -= HostContainer_ManipulationStarting;
			_hostContainer.ManipulationStarted -= HostContainer_ManipulationStarted;
			_hostContainer.ManipulationDelta -= HostContainer_ManipulationDelta;
			_hostContainer.ManipulationCompleted -= HostContainer_ManipulationCompleted;
		}
		_hostContainer.PointerPressed -= HostContainer_PointerPressed;
		_hostContainer.PointerReleased -= HostContainer_PointerReleased;
		_hostContainer.PointerCaptureLost -= HostContainer_PointerCaptureLost;
		_hostContainer.PointerCanceled -= HostContainer_PointerCanceled;
		Presenter.TemplateChanged -= Presenter_TemplateChanged;
		Presenter.LayoutInvalidated -= Presenter_LayoutInvalidated;
		Presenter.ReleasePresentationResources();
		_hostContainer.DetachContent();
		Presenter.ClearItems();

		if (_isFocusManagerGettingFocusSubscribed
#if UWP
			&& OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134)
#endif
		)
		{
			FocusManager.GettingFocus -= FocusManager_GettingFocus;
			_isFocusManagerGettingFocusSubscribed = false;
		}
		_host?.Dispose();
		_host = null;
		RootGrid = null;
		IsOpen = false;
		_showAfterClose = false;
		_showAfterClosePosition = null;
		SetTransitionState(DesktopFlyoutTransitionState.Closed);

		GC.SuppressFinalize(this);
	}
}
