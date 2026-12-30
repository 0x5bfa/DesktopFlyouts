// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts;

public sealed partial class MainDesktopMenuFlyout : DesktopMenuFlyout
{
	public MainDesktopMenuFlyout()
	{
		InitializeComponent();
#if UWP
		ExitItem.Click += (_, _) => App.ExitApplication();
#elif HAS_UNO
		SettingsIcon.Glyph = "\uE713";
		DevicesIcon.Glyph = "\uE703";
		ExitIcon.Glyph = "\uE7E8";
#endif
	}
}
