// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using XamlHostingKit;

namespace DesktopFlyouts;

internal sealed class SettingsWindow
{
	private readonly XamlWindow _window;
	private readonly CoreDispatcher _dispatcher;
	private readonly string? _iconPath;
	private readonly string? _tooltip;
	private volatile bool _closing;
	private RootView? _view;

	internal SettingsWindow(string? iconPath, string? tooltip)
	{
		_iconPath = iconPath;
		_tooltip = tooltip;
		_window = XamlApplication.CreateNewWindow(new WindowCreationOptions
		{
			Title = "DesktopFlyouts sample settings",
			Styles = WindowStyles.OverlappedWindow | WindowStyles.ClipChildren,
		}, _ =>
		{
			// XHK runs the initialization callback on the new window's XAML thread.
			var window = XamlWindow.Current;
			if (_closing)
			{
				return;
			}

			window.Closing += Window_Closing;
			window.Resize(580, 720);
			ShowOnWindowThread(window);
		});
		_dispatcher = _window.Dispatcher;
	}

	internal void Show()
	{
		_ = _dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => ShowOnWindowThread(_window));
	}

	private void ShowOnWindowThread(XamlWindow window)
	{
		if (_closing)
		{
			return;
		}

		if (_view is null)
		{
			try
			{
				var view = new RootView(_iconPath, _tooltip);
				window.Content = view;
				_view = view;
			}
			catch (Exception error)
			{
				Debug.WriteLine(error);
				window.Content = new TextBlock
				{
					Margin = new Thickness(24),
					Text = $"Could not load the sample settings.\n{error.Message}",
					TextWrapping = TextWrapping.Wrap,
				};
			}
		}
		window.Show();
	}

	internal void ShowError(string message)
	{
		_ = _dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => _view?.ViewModel.ShowError(message));
	}

	private void Window_Closing(XamlWindow sender, WindowClosingEventArgs args)
	{
		if (!_closing)
		{
			args.Cancel = true;
			sender.Hide();
		}
	}

	internal void Close()
	{
		if (_closing)
		{
			return;
		}

		AllowClose();
		_window.Close();
	}

	internal void AllowClose() => _closing = true;
}
