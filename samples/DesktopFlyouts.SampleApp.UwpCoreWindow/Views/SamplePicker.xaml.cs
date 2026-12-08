// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using DesktopFlyouts.SampleApp.Shared;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

public sealed partial class SamplePicker : DesktopFlyout
{
	internal event Action<DesktopFlyoutSampleKind>? ExampleSelected;
	internal event Action? ExitRequested;

	public SamplePicker()
	{
		InitializeComponent();
	}

	private void Example_Click(object sender, RoutedEventArgs e)
	{
		var example = Enum.Parse<DesktopFlyoutSampleKind>((string)((Button)sender).Tag);
		ExampleSelected?.Invoke(example);
	}

	private void Exit_Click(object sender, RoutedEventArgs e)
	{
		ExitRequested?.Invoke();
	}
}
