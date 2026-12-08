// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Markup;

namespace DesktopFlyouts;

public sealed partial class App : Application, IXamlMetadataProvider
{
	private IXamlMetadataProvider? _metadata;
	private ControlCenter? _flyout;
	private SystemTrayIcon? _tray;

	internal App()
	{
		InitializeComponent();
	}

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		if (_tray is not null)
		{
			return;
		}

		var flyout = new ControlCenter();
		_flyout = flyout;

		var executable = Environment.ProcessPath ?? AppContext.BaseDirectory;
		var identity = Encoding.UTF8.GetBytes($"DesktopFlyouts CoreWindow:{executable.ToUpperInvariant()}");
		var trayId = new Guid(SHA256.HashData(identity).AsSpan(0, 16));
		var tray = new SystemTrayIcon(
			Path.Combine(AppContext.BaseDirectory, "Assets", "Tray.ico"),
			"DesktopFlyouts CoreWindow sample (right-click to exit)",
			trayId);
		_tray = tray;
		tray.LeftClicked += (_, _) =>
		{
			if (flyout.TransitionState is not DesktopFlyoutTransitionState.Closed)
			{
				flyout.Hide();
			}
			else
			{
				flyout.Show(DesktopFlyoutPosition.ForTrayIcon(tray));
			}
		};

		tray.RightClicked += (_, _) =>
		{
			DisposeFlyout();
			XamlHostingKit.XamlApplication.Close();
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

	IXamlType IXamlMetadataProvider.GetXamlType(Type type)
	{
		return Metadata.GetXamlType(type);
	}

	IXamlType IXamlMetadataProvider.GetXamlType(string fullName)
	{
		return Metadata.GetXamlType(fullName);
	}

	XmlnsDefinition[] IXamlMetadataProvider.GetXmlnsDefinitions()
	{
		return Metadata.GetXmlnsDefinitions();
	}

	private IXamlMetadataProvider Metadata
	{
		get
		{
			return _metadata ??= new DesktopFlyouts_Uwp_XamlTypeInfo.XamlMetaDataProvider();
		}
	}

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
