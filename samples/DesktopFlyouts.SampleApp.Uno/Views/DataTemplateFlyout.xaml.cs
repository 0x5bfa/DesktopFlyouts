// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using DesktopFlyouts.SampleApp.Shared;

namespace DesktopFlyouts;

public sealed partial class DataTemplateFlyout : DesktopFlyout
{
	public DataTemplateFlyout() => InitializeComponent();

	internal void UpdateQueue(bool clearCompleted)
	{
		var queue = (SampleIslandDataSource)IslandsSource!;
		if (clearCompleted)
		{
			queue.ClearCompleted();
		}
		else if (queue.Count < 4)
		{
			queue.AddTransfer();
		}
	}
}
