// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace DesktopFlyouts;

public sealed partial class StartMenu : DesktopFlyout
{
	private static readonly (string Name, string Content)[] Apps =
	[
		("Notes", "Team notes: confirm the review date and share the draft with the team."),
		("Calendar", "Today: 10:00 design review, 14:30 project check-in."),
		("Files", "Workspace: Design brief.txt, Meeting notes.txt, and Project archive.zip."),
	];

	private static readonly (string Name, string Content)[] Files =
	[
		("Design brief.txt", "Build a compact desktop panel that opens next to its trigger."),
		("Meeting notes.txt", "Next steps: review the prototype and record feedback by Friday."),
	];

	public StartMenu()
	{
		InitializeComponent();
		UpdateResults();
	}

	private void Search_Changed(object sender, TextChangedEventArgs e)
	{
		if (Recent is not null)
		{
			UpdateResults();
		}
	}

	private void UpdateResults()
	{
		var query = SearchBox.Text.Trim();
		Fill(Pinned, Apps, query, [Symbol.Edit, Symbol.Calendar, Symbol.Folder]);
		Fill(Recent, Files, query);
		PinnedEmpty.Visibility = Pinned.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
		RecentEmpty.Visibility = Recent.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	private void Fill(StackPanel panel, (string Name, string Content)[] items, string query, Symbol[]? icons = null)
	{
		panel.Children.Clear();
		for (var index = 0; index < items.Length; index++)
		{
			var item = items[index];
			if (!item.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			var button = new Button { Content = item.Name };
			if (icons is not null)
			{
				var tile = new StackPanel { Spacing = 6 };
				tile.Children.Add(new SymbolIcon(icons[index]));
				tile.Children.Add(new TextBlock { Text = item.Name, HorizontalAlignment = HorizontalAlignment.Center });
				button.Content = tile;
				button.MinWidth = 88;
				button.MinHeight = 60;
				AutomationProperties.SetName(button, item.Name);
			}
			else
			{
				button.HorizontalAlignment = HorizontalAlignment.Stretch;
				button.HorizontalContentAlignment = HorizontalAlignment.Left;
			}
			button.Click += (_, _) =>
			{
				OpenedItem.Text = item.Name;
				Preview.Text = item.Content;
				OpenedItem.Visibility = Preview.Visibility = Visibility.Visible;
			};
			panel.Children.Add(button);
		}
	}
}
