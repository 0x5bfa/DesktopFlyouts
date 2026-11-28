// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.Drawing;
using Windows.UI.Xaml;

namespace DesktopFlyouts.SampleApp;

public sealed partial class App : Application, IDisposable
{
	private DesktopFlyout? _flyout;
	private SystemTrayIcon? _tray;
	private bool _disposed;

	public App()
	{
		InitializeComponent();
	}

	internal void Start()
	{
		// Create the visual tree on the hosted CoreWindow's STA after XAML startup.
		var flyout = new DesktopFlyout { Width = 360, Height = 160 };
		_flyout = flyout;
		var content = new FlyoutContent();
		content.DismissRequested += (_, _) => flyout.Hide();
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = content, Height = new GridLength(1, GridUnitType.Star) });

		var tray = new SystemTrayIcon(
			SystemIcons.Application.Handle,
			"DesktopFlyouts CoreWindow (right-click to exit)",
			new Guid("607C8E53-1BF1-4EC2-8E65-724767C97619"));
		_tray = tray;
		tray.LeftClicked += (_, _) => flyout.Show(DesktopFlyoutPosition.ForTrayIcon(tray));
		tray.RightClicked += (_, _) => XamlApplication.Current?.Exit();
		tray.Show();
		Debug.WriteLine($"CoreWindow sample registered its tray icon ({tray.Id}).");
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;
		try
		{
			_flyout?.Dispose();
		}
		finally
		{
			_tray?.Dispose();
		}
	}
}
