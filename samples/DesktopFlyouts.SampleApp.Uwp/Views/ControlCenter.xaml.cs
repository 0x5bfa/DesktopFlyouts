// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

public sealed partial class ControlCenter : DesktopFlyout
{
	public ControlCenter() : this(buildFromCode: false) { }

	internal ControlCenter(bool buildFromCode)
	{
		if (!buildFromCode)
		{
			InitializeComponent();
			return;
		}

		Width = 360;
		WifiButton = new Button { Content = "Wi-Fi · Studio", Margin = new Thickness(0, 0, 0, 12) };
		WifiButton.Click += Wifi_Click;
		QuickSettings = new StackPanel();
		QuickSettings.Children.Add(WifiButton);
		QuickSettings.Children.Add(new ToggleSwitch { Header = "Bluetooth", IsOn = true, Margin = new Thickness(0, 0, 0, 12) });
		QuickSettings.Children.Add(new ToggleSwitch { Header = "Focus mode" });

		var back = new Button { Content = "Back to controls", Margin = new Thickness(0, 0, 0, 8) };
		back.Click += Back_Click;
		NetworkPicker = new ComboBox { Header = "Wi-Fi network", Margin = new Thickness(0, 0, 0, 8) };
		NetworkPicker.Items.Add("Studio");
		NetworkPicker.Items.Add("Studio Guest");
		NetworkPicker.Items.Add("Disconnected");
		NetworkPicker.SelectedIndex = 0;
		var apply = new Button { Content = "Apply" };
		apply.Click += Network_Click;
		Networks = new StackPanel { Visibility = Visibility.Collapsed };
		Networks.Children.Add(back);
		Networks.Children.Add(new TextBlock { Text = "Available networks", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
		Networks.Children.Add(NetworkPicker);
		Networks.Children.Add(apply);

		var controls = new StackPanel { Margin = new Thickness(20) };
		controls.Children.Add(new TextBlock { Text = "Control Center", FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
		controls.Children.Add(QuickSettings);
		controls.Children.Add(Networks);
		Islands.Add(new DesktopFlyoutIsland { Content = controls });

		var sliders = new StackPanel { Margin = new Thickness(20) };
		sliders.Children.Add(new Slider { Header = "Volume", Value = 46, Margin = new Thickness(0, 0, 0, 8) });
		sliders.Children.Add(new Slider { Header = "Brightness", Value = 72 });
		Islands.Add(new DesktopFlyoutIsland { Content = sliders });
	}

	private void Wifi_Click(object sender, RoutedEventArgs e)
	{
		QuickSettings.Visibility = Visibility.Collapsed;
		Networks.Visibility = Visibility.Visible;
		NetworkPicker.Focus(FocusState.Programmatic);
	}

	private void Back_Click(object sender, RoutedEventArgs e)
	{
		ShowControls();
	}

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
