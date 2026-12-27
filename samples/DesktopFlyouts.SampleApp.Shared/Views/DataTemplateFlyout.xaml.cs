// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using DesktopFlyouts.SampleApp.Shared;
#if UWP
using Windows.UI.Xaml;
#else
using Microsoft.UI.Xaml;
#endif

namespace DesktopFlyouts;

public sealed partial class DataTemplateFlyout : DesktopFlyout
{
	public DataTemplateFlyout() => InitializeComponent();

	internal event RoutedEventHandler? ItemLoaded;

	private void OnItemLoaded(object sender, RoutedEventArgs args) => ItemLoaded?.Invoke(sender, args);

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
