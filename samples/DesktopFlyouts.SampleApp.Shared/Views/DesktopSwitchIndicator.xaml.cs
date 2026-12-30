// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts;

public sealed partial class DesktopSwitchIndicator : DesktopFlyout
{
	private static readonly string[] Names = ["Desktop 1", "Desktop 2", "Desktop 3"];
	private int _nextDesktop;

	public DesktopSwitchIndicator()
	{
		InitializeComponent();
		TransitionStateChanged += (_, _) =>
		{
			if (TransitionState == DesktopFlyoutTransitionState.Opening)
			{
				DesktopNameTextBlock.Text = Names[_nextDesktop];
				_nextDesktop = (_nextDesktop + 1) % Names.Length;
			}
		};
	}
}
