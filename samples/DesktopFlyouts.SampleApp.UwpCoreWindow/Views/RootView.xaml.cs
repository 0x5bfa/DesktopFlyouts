// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Globalization;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

internal sealed partial class RootView : UserControl
{
	internal RootViewModel ViewModel { get; }

	internal RootView(string? iconPath, string? tooltip)
	{
		ViewModel = new RootViewModel(iconPath, tooltip);
		InitializeComponent();
		FlyoutWidthTextBox.Text = FormatNumber(ViewModel.FlyoutWidthValue);
		FlyoutHeightTextBox.Text = FormatNumber(ViewModel.FlyoutHeightValue);
		SwipeDismissThresholdTextBox.Text = FormatNumber(ViewModel.SwipeDismissThresholdValue);
		AutoCloseDelayTextBox.Text = FormatNumber(ViewModel.AutoCloseDelaySecondsValue);
	}

	private void NumericSetting_LostFocus(object sender, RoutedEventArgs e)
	{
		var textBox = (TextBox)sender;
		var minimum = ReferenceEquals(textBox, SwipeDismissThresholdTextBox) ? 1 : 0;
		double value;
		if (string.IsNullOrWhiteSpace(textBox.Text))
		{
			value = ReferenceEquals(textBox, SwipeDismissThresholdTextBox) ? 80
				: ReferenceEquals(textBox, AutoCloseDelayTextBox) ? 0 : double.NaN;
		}
		else if (!double.TryParse(textBox.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
			|| !double.IsFinite(value) || value < minimum)
		{
			ViewModel.ShowError($"Enter a number greater than or equal to {minimum}.");
			return;
		}

		if (ReferenceEquals(textBox, FlyoutWidthTextBox))
		{
			ViewModel.FlyoutWidthValue = value;
		}
		else if (ReferenceEquals(textBox, FlyoutHeightTextBox))
		{
			ViewModel.FlyoutHeightValue = value;
		}
		else if (ReferenceEquals(textBox, SwipeDismissThresholdTextBox))
		{
			ViewModel.SwipeDismissThresholdValue = value;
		}
		else
		{
			ViewModel.AutoCloseDelaySecondsValue = value;
		}

		textBox.Text = FormatNumber(value);
		ViewModel.HasError = false;
	}

	private static string FormatNumber(double value) =>
		double.IsNaN(value) ? string.Empty : value.ToString(CultureInfo.CurrentCulture);

	private Visibility ErrorVisibility(bool hasError) =>
		hasError ? Visibility.Visible : Visibility.Collapsed;

	private void Exit_Click(object sender, RoutedEventArgs e) => TrayIconManager.Default.RequestExit();
}
