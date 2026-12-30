// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP
using Windows.UI.Xaml;
#else
using Microsoft.UI.Xaml;
#endif

namespace DesktopFlyouts;

public sealed partial class ControlCenter : DesktopFlyout
{
	public ControlCenter() => InitializeComponent();

	private void Wifi_Click(object sender, RoutedEventArgs e)
	{
		QuickSettings.Visibility = Visibility.Collapsed;
		Networks.Visibility = Visibility.Visible;
		NetworkPicker.Focus(FocusState.Programmatic);
	}

	private void Back_Click(object sender, RoutedEventArgs e) => ShowControls();

	private void Network_Click(object sender, RoutedEventArgs e)
	{
		WifiButton.Content = $"Wi-Fi · {NetworkPicker.SelectedItem}";
		ShowControls();
	}

	private void ShowControls()
	{
		Networks.Visibility = Visibility.Collapsed;
		QuickSettings.Visibility = Visibility.Visible;
		WifiButton.Focus(FocusState.Programmatic);
	}
}
