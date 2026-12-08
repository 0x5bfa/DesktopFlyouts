// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Collections.ObjectModel;

namespace DesktopFlyouts.SampleApp.Shared;

public sealed class SampleIslandData
{
	public string Title { get; set; } = string.Empty;
	public string Detail { get; set; } = string.Empty;
	public double Progress { get; set; }
}

#if !HAS_UNO
[WinRT.GeneratedWinRTExposedType]
#endif
public sealed partial class SampleIslandDataSource : ObservableCollection<SampleIslandData>
{
	private int _nextTransfer = 1;

	public SampleIslandDataSource()
	{
		Add(new() { Title = "Project archive.zip", Detail = "Uploading · 64 MB of 100 MB", Progress = 64 });
		Add(new() { Title = "Camera uploads", Detail = "Paused · 6 of 20 photos", Progress = 30 });
		Add(new() { Title = "Design assets", Detail = "Complete · 12 MB", Progress = 100 });
	}

	internal void AddTransfer()
	{
		Add(new()
		{
			Title = $"Project export {_nextTransfer++}.zip",
			Detail = "Queued · waiting to upload",
		});
	}

	internal void ClearCompleted()
	{
		for (var index = Count - 1; index >= 0; index--)
		{
			if (this[index].Progress == 100)
			{
				RemoveAt(index);
			}
		}
	}
}
