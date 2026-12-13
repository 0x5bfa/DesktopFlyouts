// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DesktopFlyouts.SampleApp.Shared;
using Windows.UI.Core;
using Windows.UI.Xaml;
using XamlHostingKit;

namespace DesktopFlyouts;

internal sealed class TrayIconManager : IDisposable
{
	internal static TrayIconManager Default { get; } = new();

	private SystemTrayIcon? _tray;
	private DesktopFlyout? _flyout;
	private DesktopFlyoutSampleKind _selectedExample = DesktopFlyoutSampleKind.StartMenu;
	private Window? _window;
	private CoreDispatcher? _dispatcher;
	private SettingsWindow? _settingsWindow;
	private int _notificationSeverity;

	private TrayIconManager() { }

	internal void Initialize()
	{
		if (_tray is not null)
		{
			return;
		}

		var executable = Environment.ProcessPath ?? AppContext.BaseDirectory;
		var identity = Encoding.UTF8.GetBytes($"DesktopFlyouts CoreWindow:{executable.ToUpperInvariant()}");
		var trayId = new Guid(SHA256.HashData(identity).AsSpan(0, 16));
		var tray = new SystemTrayIcon(
			Path.Combine(AppContext.BaseDirectory, "Assets", "Tray.ico"),
			"DesktopFlyouts CoreWindow sample (right-click for settings)",
			trayId);

		_tray = tray;
		try
		{
			_flyout = CreateFlyout(_selectedExample);
			tray.LeftClicked += TrayIcon_LeftClicked;
			tray.RightClicked += TrayIcon_RightClicked;
			_window = Window.Current;
			// XamlHostingKit captures the dispatcher directly from the hosted CoreWindow.
			_dispatcher = XamlWindow.Current.Dispatcher;
			_window.Closed += Window_Closed;
			tray.Show();
			Post(OpenSettings);
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	private void TrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		if (_tray is not { } tray)
		{
			return;
		}

		var position = _selectedExample is DesktopFlyoutSampleKind.StartMenu or DesktopFlyoutSampleKind.DesktopSwitchIndicator
			or DesktopFlyoutSampleKind.AppNotification or DesktopFlyoutSampleKind.NotificationCenter or DesktopFlyoutSampleKind.Widgets
			? FlyoutSampleConfiguration.For(_selectedExample).CreatePosition()
			: DesktopFlyoutPosition.ForTrayIcon(tray);
		Toggle(position);
	}

	private void TrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		Post(OpenSettings);
	}

	private void OpenSettings()
	{
		if (_tray is not { } tray)
		{
			return;
		}

		if (_settingsWindow is null)
		{
			_settingsWindow = new SettingsWindow(tray.IconPath, tray.Tooltip);
		}
		else
		{
			_settingsWindow.Show();
		}
	}

	internal void SwitchFlyout(DesktopFlyoutSampleKind example, FlyoutSampleSettings settings)
	{
		Post(() =>
		{
			if (example != _selectedExample)
			{
				var flyout = CreateFlyout(example);
				_flyout?.Dispose();
				_flyout = flyout;
				_selectedExample = example;
			}

			ApplySettings(settings);
		});
	}

	internal void UpdateSettings(FlyoutSampleSettings settings) => Post(() => ApplySettings(settings));

	private void ApplySettings(FlyoutSampleSettings settings)
	{
		if (_flyout is ControlCenter flyout)
		{
			settings.Apply(flyout);
		}
	}

	internal void ToggleFlyout(DesktopFlyoutPosition position, bool useTrayAnchor) => Post(() =>
	{
		if (useTrayAnchor && _tray is { } tray && tray.TryGetBounds(out _))
		{
			position = DesktopFlyoutPosition.ForTrayIcon(tray);
		}
		Toggle(position);
	});

	private void Toggle(DesktopFlyoutPosition position)
	{
		if (_flyout is not { } flyout)
		{
			return;
		}

		if (flyout.TransitionState is DesktopFlyoutTransitionState.Closed)
		{
			flyout.Show(position);
		}
		else
		{
			flyout.Hide();
		}
	}

	internal void SetNotificationSeverity(int severity) => Post(() =>
	{
		_notificationSeverity = severity;
		if (_flyout is AppNotification notification)
		{
			notification.SetSeverity(severity);
		}
	});

	internal void UpdateTransferQueue(bool clearCompleted) => Post(() =>
	{
		if (_flyout is DataTemplateFlyout transfers)
		{
			transfers.UpdateQueue(clearCompleted);
		}
	});

	internal void SetIcon(string iconPath) => Post(() => _tray?.SetIcon(iconPath));

	internal void SetTooltip(string tooltip) => Post(() => _tray!.Tooltip = tooltip);

	internal void RequestExit() => Post(() =>
	{
		_settingsWindow?.AllowClose();
		try
		{
			Dispose();
		}
		finally
		{
			XamlApplication.Close();
		}
	});

	private void Post(Action action)
	{
		// Only settings values cross threads. The tray icon and flyouts stay on the primary XAML thread.
		_ = _dispatcher?.RunAsync(CoreDispatcherPriority.Normal, () =>
		{
			if (_tray is null)
			{
				return;
			}

			try
			{
				action();
			}
			catch (Exception error)
			{
				Debug.WriteLine(error);
				_settingsWindow?.ShowError(error.Message);
			}
		});
	}

	private DesktopFlyout CreateFlyout(DesktopFlyoutSampleKind example)
	{
		DesktopFlyout flyout = example switch
		{
			DesktopFlyoutSampleKind.AppNotification => new AppNotification(_notificationSeverity),
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => new DesktopSwitchIndicator(),
			DesktopFlyoutSampleKind.NotificationCenter => new NotificationCenter(),
			DesktopFlyoutSampleKind.StartMenu => new StartMenu(),
			DesktopFlyoutSampleKind.Widgets => new Widgets(),
			DesktopFlyoutSampleKind.DataTemplate => new DataTemplateFlyout(),
			_ => new ControlCenter(),
		};

		flyout.IsLightDismissEnabled = example is not (DesktopFlyoutSampleKind.AppNotification
			or DesktopFlyoutSampleKind.DataTemplate or DesktopFlyoutSampleKind.DesktopSwitchIndicator);
		if (example is DesktopFlyoutSampleKind.AppNotification or DesktopFlyoutSampleKind.DesktopSwitchIndicator)
		{
			flyout.ActivationMode = DesktopFlyoutActivationMode.NoActivateOnOpen;
		}
		if (example is DesktopFlyoutSampleKind.DesktopSwitchIndicator)
		{
			flyout.AutoCloseDelay = TimeSpan.FromSeconds(1.5);
		}
		return flyout;
	}

	private void Window_Closed(object sender, CoreWindowEventArgs e)
	{
		Dispose();
	}

	public void Dispose()
	{
		_dispatcher = null;
		_settingsWindow?.Close();
		_settingsWindow = null;
		if (_window is not null)
		{
			_window.Closed -= Window_Closed;
			_window = null;
		}

		var tray = _tray;
		var flyout = _flyout;
		_tray = null;
		_flyout = null;

		if (tray is not null)
		{
			tray.LeftClicked -= TrayIcon_LeftClicked;
			tray.RightClicked -= TrayIcon_RightClicked;
		}

		try
		{
			flyout?.Dispose();
		}
		finally
		{
			tray?.Dispose();
		}
	}
}
