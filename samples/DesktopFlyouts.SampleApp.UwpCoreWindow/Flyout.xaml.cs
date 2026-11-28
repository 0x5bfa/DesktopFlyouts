// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts.SampleApp;

public sealed partial class FlyoutContent : Grid
{
	internal event EventHandler? DismissRequested;

	public FlyoutContent()
	{
		InitializeComponent();

		DismissButton.Click += (_, _) => DismissRequested?.Invoke(this, EventArgs.Empty);
		Loaded += (_, _) => Debug.WriteLine("Hosted XAML Loaded");
	}
}
