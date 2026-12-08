// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Windows.UI.Core;
using Windows.UI.Xaml;

namespace DesktopFlyouts;

internal sealed class TrayIconManager : IDisposable
{
	internal static TrayIconManager Default { get; } = new();

	private SystemTrayIcon? _tray;
	private ControlCenter? _flyout;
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
			"DesktopFlyouts CoreWindow sample (right-click to exit)",
			trayId);

		_tray = tray;
		try
		{
			_flyout = new ControlCenter();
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
			flyout.Show(DesktopFlyoutPosition.ForTrayIcon(tray));
		}
	}

	private void TrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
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
