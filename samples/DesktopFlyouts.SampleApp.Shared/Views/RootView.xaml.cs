// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts;

internal sealed partial class RootView : UserControl
{
	public RootView()
	{
#if UWP
		Resources = new SampleResources();
#endif
		InitializeComponent();
		InitializePlayground();
	}
}
