// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts;

public sealed partial class DesktopSwitchIndicator : DesktopFlyout
{
	private static readonly string[] Names = ["Design", "Development", "Personal"];
	private int _nextDesktop;

	public DesktopSwitchIndicator()
	{
		InitializeComponent();
		TransitionStateChanged += (_, _) =>
		{
			if (TransitionState == DesktopFlyoutTransitionState.Opening)
			{
				DesktopName.Text = Names[_nextDesktop];
				_nextDesktop = (_nextDesktop + 1) % Names.Length;
			}
		};
	}
}
