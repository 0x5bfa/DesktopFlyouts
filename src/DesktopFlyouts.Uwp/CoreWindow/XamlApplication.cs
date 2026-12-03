// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.UI.Xaml;
using Windows.Win32;
using XamlHostingKit;

namespace DesktopFlyouts;

/// <summary>Runs a desktop system XAML application in XamlHostingKit's CoreWindow host.</summary>
public static class XamlApplication
{
	[ThreadStatic]
	private static ResourceDictionary? _flyoutResources;
	[ThreadStatic]
	private static bool _usesCoreWindow;

	internal static bool UsesCoreWindow => _usesCoreWindow;
	internal static ResourceDictionary FlyoutResources => _flyoutResources ??= new()
	{
		Source = new Uri("ms-appx:///DesktopFlyouts.Uwp/Themes/CoreWindowFlyout.xaml"),
	};

	/// <summary>Initializes system XAML and runs its message loop on the calling STA.</summary>
	/// <param name="initializeApplication">Constructs the application's XAML Application instance.</param>
	/// <remarks>Create the flyout in the application's <c>OnLaunched</c> override, after the window is ready.</remarks>
	public static void Start(ApplicationInitializationCallback initializeApplication)
	{
		ArgumentNullException.ThrowIfNull(initializeApplication);
		if (_usesCoreWindow)
		{
			throw new InvalidOperationException("The CoreWindow host is already running on this thread.");
		}

		_usesCoreWindow = true;
		try
		{
			XamlConfig.EnableSmoothResize = false;
			XamlHostingKit.XamlApplication.Start(initializeApplication);
		}
		finally
		{
			_flyoutResources = null;
			_usesCoreWindow = false;
		}
	}

	/// <summary>Requests that the hosted XAML application close its main window.</summary>
	public static void Exit()
	{
		if (_usesCoreWindow)
		{
			var window = XamlHostingKit.XamlApplication.MainWindow;
			PInvoke.PostMessage(CoreWindowHostWindow.GetWindowHandle(window), PInvoke.WM_CLOSE, default, default);
		}
	}
}
