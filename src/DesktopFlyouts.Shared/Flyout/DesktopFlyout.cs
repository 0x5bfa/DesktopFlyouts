// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
#if !HAS_UNO
using System.Runtime.Versioning;
#endif

#if UWP
using Windows.Foundation.Metadata;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
	private IDesktopFlyoutHostWindow? _host;
#if UWP
	[SupportedOSPlatformGuard("windows10.0.22000")]
	internal static bool UsesXamlIslands { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
	internal bool UsesCoreWindow
	{
		get
		{
			return !UsesXamlIslands;
		}
	}
#else
	internal bool UsesCoreWindow
	{
		get
		{
			return false;
		}
	}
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

	private readonly DesktopFlyoutLayoutPanel _layoutPanel;
	private readonly DesktopFlyoutIslandCollection _islands;
	private Grid? _presenterRootGrid;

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

	/// <summary>Occurs when the flyout surface is clicked or tapped with <see cref="IsClickable"/> enabled.</summary>
	public event EventHandler? Click;

	/// <summary>Gets the directly supplied island definitions, UI elements, or data items.</summary>
	/// <remarks>Mutation is prohibited while IslandsSource is non-null. CoreWindow supports at most one island.</remarks>
	public IList<object> Islands
	{
		get
		{
			return _islands;
		}
	}

	internal void CheckIslandCount(int count)
	{
		if (UsesCoreWindow && count > 1)
		{
			throw new NotSupportedException("CoreWindow flyouts support at most one island.");
		}
	}

#if UWP
	internal bool IsHostBackdropBrushEnabled
	{
		get
		{
			return _host?.IsHostBackdropBrushEnabled == true;
		}
	}
#endif

	/// <summary>Initializes a flyout without creating a native window.</summary>
	public DesktopFlyout()
	{
		_islands = new DesktopFlyoutIslandCollection(this);
		Presenter = new DesktopFlyoutPresenter(this);
		_layoutPanel = new DesktopFlyoutLayoutPanel(Presenter);
		AttachSwipeDismissHandlers();

#if !HAS_UNO
		if (!UsesCoreWindow)
		{
			_hostCanvas = new Canvas();
			_hostCanvas.Children.Add(_layoutPanel);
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

		_layoutPanel.AttachContent();
		try
		{
#if UWP
			if (UsesXamlIslands)
			{
				_host = new XamlIslandHostWindow();
			}
			else
			{
				_host = CoreWindowHostWindow.CreateFlyoutHost();
			}
#else
			_host = new XamlIslandHostWindow();
#endif
#if !HAS_UNO
			_host.SetContent((UIElement?)_hostCanvas ?? _layoutPanel);
#else
			_host.SetContent(_layoutPanel);
#endif
		}
		catch
		{
			_host?.Dispose();
			_host = null;
			_layoutPanel.DetachContent();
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

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		ObserveCoreWindowIslandsSource(null);
		CancelQueuedOpenLayoutUpdate();
		StopTransitionAnimation();
		StopSwipeDismissRestoreAnimation();
		_isSwipeDismissDragging = false;
		ReleaseSwipeDismissPointerCapture();
		if (UsesCoreWindow)
		{
			_ = _host?.UpdateWindowVisibility(false);
		}
		SetOpenTransform();
		_isTransitionInProgress = false;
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
		DetachPresenterRootHandlers();
		DetachSwipeDismissHandlers();
		Presenter.TemplateChanged -= Presenter_TemplateChanged;
		Presenter.LayoutInvalidated -= Presenter_LayoutInvalidated;
		Presenter.ReleasePresentationResources();
		_layoutPanel.DetachContent();
		Presenter.ClearItems();

		DetachFocusManagerHandler();
		_host?.Dispose();
		_host = null;
		_presenterRootGrid = null;
		IsOpen = false;
		_showAfterClose = false;
		_showAfterClosePosition = null;
		SetTransitionState(DesktopFlyoutTransitionState.Closed);

		GC.SuppressFinalize(this);
	}

	private void HostWindow_SystemSettingsChanged(object? sender, EventArgs e)
	{
		if (_disposed)
		{
			return;
		}

#if (UWP || WASDK) && !HAS_UNO
		_systemAnimationsEnabled = _uiSettings.AnimationsEnabled;
#endif
		Presenter.UpdateFlyoutTheme(forceBackdropUpdate: true);
	}

#if (UWP || WASDK) && !HAS_UNO
	private void UISettings_AnimationsEnabledChanged(UISettings sender, UISettingsAnimationsEnabledChangedEventArgs args)
	{
		void UpdateSystemAnimationsEnabled()
		{
			if (!_disposed)
			{
				_systemAnimationsEnabled = sender.AnimationsEnabled;
			}
		}

#if UWP
		_ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateSystemAnimationsEnabled);
#elif WASDK
		DispatcherQueue.TryEnqueue(UpdateSystemAnimationsEnabled);
#endif
	}
#endif
}
