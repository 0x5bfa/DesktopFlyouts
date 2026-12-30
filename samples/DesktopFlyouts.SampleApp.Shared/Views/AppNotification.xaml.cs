// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;
using InfoBarSeverity = Microsoft.UI.Xaml.Controls.InfoBarSeverity;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
#endif
using Windows.System;
#if !HAS_UNO
using Windows.UI.ViewManagement;
#endif

namespace DesktopFlyouts;

public sealed partial class AppNotification : DesktopFlyout
{
	public AppNotification() : this(0) { }

	internal AppNotification(int severity)
	{
		InitializeComponent();
		IsSwipeToDismissEnabled = true;
		SwipeDismissThreshold = double.NaN;
#if HAS_UNO
		AutoCloseDelay = TimeSpan.FromSeconds(5);
#else
		AutoCloseDelay = TimeSpan.FromSeconds(new UISettings().MessageDuration);
#endif
		SetSeverity(severity);
	}

	internal void SetSeverity(int severity)
	{
		var result = severity switch
		{
			1 => (InfoBarSeverity.Warning, "Backup delayed", "The backup drive is unavailable.",
				"Last successful backup: yesterday at 18:30. The next attempt is scheduled for 19:00."),
			2 => (InfoBarSeverity.Error, "Backup failed", "The backup drive is full.",
				"Work files need 2.4 GB. The backup drive has 780 MB available."),
			_ => (InfoBarSeverity.Success, "Backup complete", "Work files are up to date.",
				"24 files (148 MB) were copied to the backup drive. No files were skipped."),
		};
		(BackupResult.Severity, BackupResult.Title, BackupResult.Message, Details.Text) = result;
	}

	private void BackupResult_Tapped(object sender, TappedRoutedEventArgs e)
	{
		e.Handled = true;
		HideAfterActivation();
	}

	private void Details_Click(object sender, RoutedEventArgs e)
	{
		var show = Details.Visibility == Visibility.Collapsed;
		Details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
		DetailsButton.Content = show ? "Hide details" : "View details";
	}

	private void Dismiss_Click(object sender, RoutedEventArgs e) => Hide();

	private void Notification_KeyUp(object sender, KeyRoutedEventArgs e)
	{
		if (e.Key == VirtualKey.Delete)
		{
			e.Handled = true;
			Hide();
		}
		else if (ReferenceEquals(e.OriginalSource, BackupResult) && e.Key is VirtualKey.Enter or VirtualKey.Space)
		{
			e.Handled = true;
			HideAfterActivation();
		}
	}
}
