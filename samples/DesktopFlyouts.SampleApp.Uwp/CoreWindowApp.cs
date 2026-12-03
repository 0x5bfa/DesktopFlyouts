// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.IO;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;

namespace DesktopFlyouts;

public sealed partial class CoreWindowApp : Application, IXamlMetadataProvider
{
	// Keep WinUI 2 metadata out of the older System XAML application's provider.
	private readonly DesktopFlyouts_Uwp_XamlTypeInfo.XamlMetaDataProvider _metadata = new();
	private DesktopFlyout? _flyout;
	private SystemTrayIcon? _tray;

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		var flyout = new DesktopFlyout { Width = 360, Height = 160 };
		_flyout = flyout;
		var dismiss = new Button { Content = "Dismiss", Margin = new Thickness(0, 12, 0, 0) };
		dismiss.Click += (_, _) => flyout.Hide();
		var content = new StackPanel { Margin = new Thickness(16) };
		content.Children.Add(new TextBlock { Text = "Desktop Flyouts on Windows 10", TextWrapping = TextWrapping.Wrap });
		content.Children.Add(dismiss);
		flyout.Islands.Add(new DesktopFlyoutIsland
		{
			Content = content,
			Height = new GridLength(1, GridUnitType.Star),
		});

		var tray = new SystemTrayIcon(
			Path.Combine(AppContext.BaseDirectory, "Assets", "Tray.ico"),
			"DesktopFlyouts CoreWindow (right-click to exit)",
			new Guid("607C8E53-1BF1-4EC2-8E65-724767C97619"));
		_tray = tray;
		tray.LeftClicked += (_, _) => flyout.Show(DesktopFlyoutPosition.ForTrayIcon(tray));
		tray.RightClicked += (_, _) =>
		{
			DisposeFlyout();
			XamlApplication.Exit();
		};

		Window.Current.Closed += (_, _) => DisposeFlyout();
		try
		{
			tray.Show();
		}
		catch
		{
			DisposeFlyout();
			throw;
		}
	}

	IXamlType IXamlMetadataProvider.GetXamlType(Type type) => _metadata.GetXamlType(type);

	IXamlType IXamlMetadataProvider.GetXamlType(string fullName) => _metadata.GetXamlType(fullName);

	XmlnsDefinition[] IXamlMetadataProvider.GetXmlnsDefinitions() => _metadata.GetXmlnsDefinitions();

	private void DisposeFlyout()
	{
		try
		{
			_flyout?.Dispose();
		}
		finally
		{
			_flyout = null;
			_tray?.Dispose();
			_tray = null;
		}
	}
}
