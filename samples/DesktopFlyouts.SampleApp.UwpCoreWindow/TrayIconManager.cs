// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DesktopFlyouts.SampleApp.Shared;
using Windows.UI.Core;
using Windows.UI.Xaml;

namespace DesktopFlyouts;

internal sealed class TrayIconManager : IDisposable
{
	internal static TrayIconManager Default { get; } = new();

	private SystemTrayIcon? _tray;
	private DesktopFlyout? _flyout;
	private DesktopFlyoutSampleKind _selectedExample = DesktopFlyoutSampleKind.StartMenu;
	private Window? _window;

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
			"DesktopFlyouts CoreWindow sample (right-click for examples)",
			trayId);

		_tray = tray;
		try
		{
			_flyout = CreateFlyout(_selectedExample);
			tray.LeftClicked += TrayIcon_LeftClicked;
			tray.RightClicked += TrayIcon_RightClicked;
			_window = Window.Current;
			_window.Closed += Window_Closed;
			tray.Show();
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	private void TrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		if (_flyout is SamplePicker)
		{
			ReplaceFlyout(CreateFlyout(_selectedExample));
		}

		if (_flyout is not { } flyout || _tray is not { } tray)
		{
			return;
		}

		if (flyout.TransitionState is not DesktopFlyoutTransitionState.Closed)
		{
			flyout.Hide();
		}
		else
		{
			ShowFlyout(flyout, tray);
		}
	}

	private void TrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		if (_tray is not { } tray)
		{
			return;
		}

		if (_flyout is SamplePicker { TransitionState: not DesktopFlyoutTransitionState.Closed } picker)
		{
			picker.Hide();
			return;
		}

		var menu = new SamplePicker();
		menu.ExampleSelected += Menu_ExampleSelected;
		menu.ExitRequested += Menu_ExitRequested;
		ReplaceFlyout(menu);
		menu.Show(DesktopFlyoutPosition.ForTrayIcon(tray));
	}

	private void Menu_ExampleSelected(DesktopFlyoutSampleKind example)
	{
		var picker = _flyout;
		_ = _window?.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
		{
			if (!ReferenceEquals(_flyout, picker) || _tray is not { } tray)
			{
				return;
			}

			var flyout = CreateFlyout(example);
			_selectedExample = example;
			ReplaceFlyout(flyout);
			ShowFlyout(flyout, tray);
		});
	}

	private void Menu_ExitRequested()
	{
		_ = _window?.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, Exit);
	}

	private void Exit()
	{
		try
		{
			Dispose();
		}
		finally
		{
			XamlHostingKit.XamlApplication.Close();
		}
	}

	private void ReplaceFlyout(DesktopFlyout flyout)
	{
		_flyout?.Dispose();
		_flyout = flyout;
	}

	private void ShowFlyout(DesktopFlyout flyout, SystemTrayIcon tray)
	{
		var position = _selectedExample is DesktopFlyoutSampleKind.StartMenu or DesktopFlyoutSampleKind.DesktopSwitchIndicator
			or DesktopFlyoutSampleKind.AppNotification or DesktopFlyoutSampleKind.NotificationCenter or DesktopFlyoutSampleKind.Widgets
			? FlyoutSampleConfiguration.For(_selectedExample).CreatePosition()
			: DesktopFlyoutPosition.ForTrayIcon(tray);
		flyout.Show(position);
	}

	private static DesktopFlyout CreateFlyout(DesktopFlyoutSampleKind example)
	{
		DesktopFlyout flyout = example switch
		{
			DesktopFlyoutSampleKind.AppNotification => new AppNotification(),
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
