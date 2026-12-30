// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using DesktopFlyouts.SampleApp.Shared;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;
using Expander = Microsoft.UI.Xaml.Controls.Expander;
using NumberBox = Microsoft.UI.Xaml.Controls.NumberBox;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
#endif

namespace DesktopFlyouts;

internal sealed partial class RootView
{
	private sealed record Field(string Name, FrameworkElement View, Func<bool>? Modified, Action? Reset, Button? ResetButton);

	private sealed record Group(string Name, Expander View, StackPanel Body, Button Reset)
	{
		internal List<Field> Fields { get; } = [];
	}

	private Group Section(string title)
	{
		var body = new StackPanel { Spacing = 12 };
		var view = new Expander
		{
			Header = title, Content = body,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			HorizontalContentAlignment = HorizontalAlignment.Stretch,
			IsExpanded = _expanded.Contains(title),
		};
		view.Expanding += (_, _) => { if (!Filtering) _expanded.Add(title); };
		view.Collapsed += (_, _) => { if (!Filtering) _expanded.Remove(title); };
		var reset = ButtonFor("Reset section", () =>
		{
			foreach (var field in _groups.First(g => g.View == view).Fields)
			{
				field.Reset?.Invoke();
			}
			ApplySettings();
			BuildEditors();
		});
		reset.HorizontalAlignment = HorizontalAlignment.Right;
		body.Children.Add(reset);
		var group = new Group(title, view, body, reset);
		_groups.Add(group);
		return group;
	}

	private bool Filtering => !string.IsNullOrWhiteSpace(Search.Text) || ModifiedOnly.IsChecked == true;

	private void Filter()
	{
		var query = Search.Text.Trim();
		var found = false;
		foreach (var group in _groups)
		{
			var visible = false;
			var changed = false;
			foreach (var field in group.Fields)
			{
				var modified = field.Modified?.Invoke() == true;
				var match = (ModifiedOnly.IsChecked != true || modified) &&
					(group.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
					field.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
				visible |= match;
				changed |= modified;
				field.View.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
				if (field.ResetButton is not null)
				{
					field.ResetButton.IsEnabled = modified;
				}
			}
			group.Reset.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
			group.View.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
			group.View.IsExpanded = Filtering || _expanded.Contains(group.Name);
			found |= visible;
		}
		NoMatches.Visibility = found ? Visibility.Collapsed : Visibility.Visible;
	}

	private Button ButtonFor(string text, Action click)
	{
		var button = new Button { Content = text };
		button.Click += (_, _) => Run(click);
		return button;
	}

	private void Row(Group group, string name, FrameworkElement editor, Func<bool>? modified = null,
		Action? reset = null, bool fullWidth = false)
	{
		var grid = new Grid { ColumnSpacing = 8 };
		grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new() { Width = new GridLength(1.2, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
		if (fullWidth)
		{
			Grid.SetColumnSpan(editor, 2);
		}
		else
		{
			grid.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center,
				TextWrapping = TextWrapping.Wrap });
			Grid.SetColumn(editor, 1);
			AutomationProperties.SetName(editor, name);
		}
		grid.Children.Add(editor);
		Button? button = null;
		if (reset is not null)
		{
			button = ButtonFor("↺", () =>
			{
				reset();
				ApplySettings();
				BuildEditors();
			});
			AutomationProperties.SetName(button, "Reset " + name);
			ToolTipService.SetToolTip(button, "Reset " + name);
			Grid.SetColumn(button, 2);
			grid.Children.Add(button);
		}
		group.Body.Children.Insert(group.Fields.Count, grid);
		group.Fields.Add(new Field(name, grid, modified, reset, button));
	}

	private void Property<T>(Group group, string name, Func<FlyoutSampleSettings, T> get,
		Action<FlyoutSampleSettings, T> set, Func<Action<T>, FrameworkElement> create, bool rebuild = false)
	{
		var editor = create(value =>
		{
			set(Values, value);
			ApplySettings();
			if (rebuild)
			{
				BuildEditors();
			}
		});
		Row(group, name, editor, () => !EqualityComparer<T>.Default.Equals(get(Values), get(Defaults)),
			() => set(Values, get(Defaults)));
	}

	private static ComboBox Combo(string name, string[] labels, int selected, Action<int> changed)
	{
		var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = labels, SelectedIndex = selected };
		AutomationProperties.SetName(combo, name);
		combo.SelectionChanged += (_, _) =>
		{
			if (combo.SelectedIndex >= 0)
			{
				changed(combo.SelectedIndex);
			}
		};
		return combo;
	}

	private void Choice<T>(Group group, string name, Func<FlyoutSampleSettings, T> get,
		Action<FlyoutSampleSettings, T> set, bool rebuild = false) where T : struct, Enum
	{
		var options = Enum.GetValues<T>();
		Property(group, name, get, set, change =>
			Combo(name, Enum.GetNames<T>(), Array.IndexOf(options, get(Values)), i => change(options[i])), rebuild);
	}

	private void Toggle(Group group, string name, Func<FlyoutSampleSettings, bool> get, Action<FlyoutSampleSettings, bool> set)
	{
		Property(group, name, get, set, change =>
		{
			var toggle = new ToggleSwitch { IsOn = get(Values), HorizontalAlignment = HorizontalAlignment.Right };
			toggle.Toggled += (_, _) => change(toggle.IsOn);
			return toggle;
		});
	}

	private void Number(Group group, string name, Func<FlyoutSampleSettings, double> get,
		Action<FlyoutSampleSettings, double> set, string? blank = null, bool slider = false, double minimum = 0, bool integer = false)
	{
		Property(group, name, get, set, change =>
		{
			var value = get(Values);
			var empty = blank switch { "Unlimited" => double.PositiveInfinity, null => 0, _ => double.NaN };
			var number = new NumberBox
			{
				Minimum = minimum, Maximum = 100000, PlaceholderText = blank ?? "0",
				Value = double.IsFinite(value) ? value : double.NaN,
			};
			AutomationProperties.SetName(number, name);
			Slider? range = null;
			var syncing = false;
			number.ValueChanged += (_, args) =>
			{
				if (syncing)
				{
					return;
				}
				syncing = true;
				var next = double.IsNaN(args.NewValue) ? empty : args.NewValue;
				if (integer)
				{
					next = Math.Truncate(next);
				}
				number.Value = double.IsFinite(next) ? next : double.NaN;
				if (range != null)
				{
					range.Value = double.IsFinite(next) ? Math.Min(range.Maximum, next) : 0;
				}
				syncing = false;
				change(next);
			};
			if (!slider)
			{
				return number;
			}

			var panel = new StackPanel { Spacing = 4 };
			var line = new Grid { ColumnSpacing = 4 };
			line.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
			line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
			line.Children.Add(number);
			var auto = ButtonFor("Auto", () => number.Value = double.NaN);
			Grid.SetColumn(auto, 1);
			line.Children.Add(auto);
			panel.Children.Add(line);
			range = new Slider { Maximum = 1920, StepFrequency = 1, Value = double.IsFinite(value) ? Math.Min(1920, value) : 0 };
			AutomationProperties.SetName(range, name + " in DIPs");
			range.ValueChanged += (_, args) =>
			{
				if (!syncing)
				{
					number.Value = args.NewValue;
				}
			};
			panel.Children.Add(range);
			return panel;
		});
	}

	private void BuildIslandEditors()
	{
		var group = Section("Islands");
		Choice(group, "IslandsOrientation", s => s.Orientation, (s, v) => s.Orientation = v);
		if (_preview.Flyout is DataTemplateFlyout queue)
		{
			void Update(bool clear)
			{
				queue.UpdateQueue(clear);
				UpdateStatus();
			}
			Choice(group, "Island template", s => s.Template, (s, v) => s.Template = v);
			Row(group, "IslandsSource", ButtonFor("Add transfer", () => Update(false)));
			Row(group, "Transfer queue", ButtonFor("Clear completed", () => Update(true)));
			return;
		}

		var items = Values.Islands;
		void Refresh()
		{
			_preview.UpdateIslands();
			BuildEditors();
		}
		var add = ButtonFor("Add island", () =>
		{
			var next = Math.Max(Defaults.Islands.Count, items.Count == 0 ? 0 : items.Max(i => i.Id) + 1);
			items.Add(new(next, IslandContent.Text));
			Refresh();
		});
		Row(group, "Island collection", add, () => !items.SequenceEqual(Defaults.Islands), () =>
		{
			Values.Islands = [.. Defaults.Islands];
			_preview.UpdateIslands();
		});

		for (var i = 0; i < items.Count; i++)
		{
			var index = i;
			var item = items[i];
			void Edit(IslandSettings next)
			{
				items[index] = next;
				_preview.UpdateIslands();
				Filter();
			}
			void Move(int target)
			{
				(items[index], items[target]) = (items[target], items[index]);
				Refresh();
			}

			var panel = new StackPanel { Spacing = 8 };
			var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
			actions.Children.Add(new TextBlock { Text = $"Island {index + 1}", VerticalAlignment = VerticalAlignment.Center });
			var up = ButtonFor("↑", () => Move(index - 1));
			up.IsEnabled = index > 0;
			AutomationProperties.SetName(up, "Move up");
			var down = ButtonFor("↓", () => Move(index + 1));
			down.IsEnabled = index < items.Count - 1;
			AutomationProperties.SetName(down, "Move down");
			actions.Children.Add(up);
			actions.Children.Add(down);
			actions.Children.Add(ButtonFor("Remove", () => { items.RemoveAt(index); Refresh(); }));
			panel.Children.Add(actions);
			var visible = new CheckBox { Content = "Visible", IsChecked = item.Visible };
			visible.Click += (_, _) => Edit(items[index] with { Visible = visible.IsChecked == true });
			panel.Children.Add(visible);
			var choices = Enum.GetValues<IslandContent>().Where(c => c != IslandContent.Original || item.Id < Defaults.Islands.Count).ToArray();
			panel.Children.Add(Combo("Island content", choices.Select(c => c.ToString()).ToArray(),
				Array.IndexOf(choices, item.Content), n => Edit(items[index] with { Content = choices[n] })));
			panel.Children.Add(Length("Width", item.WidthUnit, item.Width,
				(unit, length) => Edit(items[index] with { WidthUnit = unit, Width = length })));
			panel.Children.Add(Length("Height", item.HeightUnit, item.Height,
				(unit, length) => Edit(items[index] with { HeightUnit = unit, Height = length })));
			Row(group, $"Island {index + 1} Width Height Content Visibility", panel,
				() => index >= Defaults.Islands.Count || items[index] != Defaults.Islands[index], fullWidth: true);
		}
	}

	private static Grid Length(string name, GridUnitType unit, double value, Action<GridUnitType, double> set)
	{
		var grid = new Grid { ColumnSpacing = 8 };
		grid.ColumnDefinitions.Add(new() { Width = new GridLength(60) });
		grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
		grid.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
		var number = new NumberBox { Minimum = 0, Maximum = 100000, Value = value, IsEnabled = unit != GridUnitType.Auto };
		AutomationProperties.SetName(number, name);
		var units = Enum.GetValues<GridUnitType>();
		var mode = Combo(name + " unit", Enum.GetNames<GridUnitType>(), Array.IndexOf(units, unit), i =>
		{
			unit = units[i];
			number.IsEnabled = unit != GridUnitType.Auto;
			set(unit, number.Value);
		});
		number.ValueChanged += (_, args) =>
		{
			if (double.IsNaN(args.NewValue)) number.Value = 1;
			else set(unit, args.NewValue);
		};
		Grid.SetColumn(mode, 1);
		Grid.SetColumn(number, 2);
		grid.Children.Add(mode);
		grid.Children.Add(number);
		return grid;
	}
}
