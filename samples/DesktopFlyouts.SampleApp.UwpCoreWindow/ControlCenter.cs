// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

internal sealed class ControlCenter : DesktopFlyout
{
	internal ControlCenter()
	{
		Width = 360;
		Islands.Add(new DesktopFlyoutIsland { Content = new ControlCenterView() });
	}
}

internal sealed partial class ControlCenterView : UserControl
{
	internal ControlCenterView()
	{
		var button = new Button { Content = "Click me" };
		button.Click += (_, _) => button.Content = "CoreWindow is working";
		Content = button;
	}
}
