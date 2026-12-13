// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

public sealed partial class NotificationCenter : DesktopFlyout
{
	public NotificationCenter()
	{
		InitializeComponent();
		AddGroup("Calendar", ("Design review", "Starts in 15 minutes"), ("Project check-in", "Today at 14:30"));
		AddGroup("Files", ("Shared folder updated", "Maya added two files"), ("Export ready", "Design assets.zip is available"));
		AddGroup("Reminders", ("Review the draft", "Due this afternoon"), ("Send feedback", "Due tomorrow"));
	}

	private void AddGroup(string app, params (string Title, string Detail)[] messages)
	{
		var group = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
		group.Children.Add(new TextBlock { Text = app, FontSize = 16 });
		foreach (var message in messages)
		{
			var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
			row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
			row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });

			var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
			text.Children.Add(new TextBlock { Text = message.Title, TextWrapping = TextWrapping.Wrap });
			text.Children.Add(new TextBlock { Text = message.Detail, TextWrapping = TextWrapping.Wrap, Opacity = 0.72 });
			row.Children.Add(text);

			var dismiss = new Button { Content = "Dismiss" };
			Grid.SetColumn(dismiss, 1);
			row.Children.Add(dismiss);
			dismiss.Click += (_, _) =>
			{
				group.Children.Remove(row);
				if (group.Children.Count == 1)
				{
					Inbox.Children.Remove(group);
				}

				UpdateEmptyState();
			};
			group.Children.Add(row);
		}
		Inbox.Children.Add(group);
	}

	private void Clear_Click(object sender, RoutedEventArgs e)
	{
		Inbox.Children.Clear();
		UpdateEmptyState();
	}

	private void UpdateEmptyState()
	{
		if (Inbox.Children.Count == 0)
		{
			ClearButton.IsEnabled = false;
			Inbox.Children.Add(new TextBlock { Text = "You're all caught up." });
		}
	}
}
