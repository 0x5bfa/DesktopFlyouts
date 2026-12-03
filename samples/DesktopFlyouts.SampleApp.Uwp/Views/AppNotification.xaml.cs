// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.System;
using Windows.UI.ViewManagement;
using InfoBarSeverity = Microsoft.UI.Xaml.Controls.InfoBarSeverity;

namespace DesktopFlyouts;

public sealed partial class AppNotification : DesktopFlyout
{
	public AppNotification() : this(0) { }

	internal AppNotification(int severity)
	{
		InitializeComponent();
		IsSwipeToDismissEnabled = true;
		SwipeDismissThreshold = double.NaN;
		AutoCloseDelay = TimeSpan.FromSeconds(new UISettings().MessageDuration);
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

	private void BackupResult_Tapped(object sender, TappedRoutedEventArgs e) => ToggleDetails();

	private void Details_Click(object sender, RoutedEventArgs e) => ToggleDetails();

	private void ToggleDetails()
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
			ToggleDetails();
		}
	}
}
