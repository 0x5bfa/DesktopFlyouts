// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using DesktopFlyouts.SampleApp.Shared;

namespace DesktopFlyouts;

public sealed partial class DataTemplateFlyout : DesktopFlyout
{
	public DataTemplateFlyout() => InitializeComponent();

	internal void UpdateQueue(bool clearCompleted)
	{
		var queue = ((TransferIslandSource)IslandsSource!)[0];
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

[WinRT.GeneratedWinRTExposedType]
public sealed partial class TransferIslandSource : ObservableCollection<SampleIslandDataSource>
{
	public TransferIslandSource()
	{
		Add(new SampleIslandDataSource());
	}
}
