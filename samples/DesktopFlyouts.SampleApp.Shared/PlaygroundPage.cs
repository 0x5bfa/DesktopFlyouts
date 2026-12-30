// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using DesktopFlyouts.SampleApp.Shared;
using Windows.ApplicationModel.DataTransfer;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts;

internal sealed partial class RootView
{
	private static readonly (DesktopFlyoutSampleKind Kind, string Name)[] Examples =
	[
		(DesktopFlyoutSampleKind.StartMenu, "Start Menu"),
		(DesktopFlyoutSampleKind.ControlCenter, "Control Center"),
		(DesktopFlyoutSampleKind.NotificationCenter, "Notification Center"),
		(DesktopFlyoutSampleKind.Widgets, "Widgets"),
		(DesktopFlyoutSampleKind.AppNotification, "App Notification"),
		(DesktopFlyoutSampleKind.DesktopSwitchIndicator, "Desktop Switch Indicator"),
		(DesktopFlyoutSampleKind.DataTemplate, "Transfer Queue"),
	];

	private static TrayIconManager Manager => TrayIconManager.Default;
	private PlaygroundPreview _preview = null!;
	private FlyoutSampleSettings Values => _preview.Settings;
	private FlyoutSampleSettings Defaults => _preview.Defaults;
	private bool _selecting;
	private readonly List<Group> _groups = [];
	private readonly HashSet<string> _expanded = ["Layout"];
	private string _iconPath = "";
	private readonly Queue<string> _events = [];
	private TextBlock? _history;
	private string? _lastStatus;

	private void InitializePlayground()
	{
		Manager.OperationFailed += (_, message) => Notify(message);
		Presets.ItemsSource = Examples.Select(example => example.Name).ToArray();
		Presets.SelectionChanged += (_, _) =>
		{
			if (!_selecting && Presets.SelectedIndex >= 0)
			{
				Run(() => SelectPreset(Examples[Presets.SelectedIndex].Kind));
			}
		};
		ShowPreview.Click += (_, _) => Run(() =>
		{
			if (!_preview.Show(Values.CreatePosition(Manager.Icon)))
			{
				Notify("Unable to open. Check the tray icon bounds or choose WorkArea.");
			}
		});
		HidePreview.Click += (_, _) => _preview.Flyout.Hide();
		ResetPreset.Click += (_, _) => Run(() => SelectPreset(Values.Kind));
		SavePreset.Click += (_, _) => Run(() =>
		{
			Values.Save();
			Notify("Saved the current settings to playground.json.");
		});
		LoadPreset.Click += (_, _) => Run(() =>
		{
			var saved = FlyoutSampleSettings.Load();
			SelectPreset(saved.Kind, saved);
		});
		KeepOpen.Checked += (_, _) => ApplySettings();
		KeepOpen.Unchecked += (_, _) => ApplySettings();
		Search.TextChanged += (_, _) => Filter();
		ModifiedOnly.Checked += (_, _) => Filter();
		ModifiedOnly.Unchecked += (_, _) => Filter();
		ViewCode.Click += (_, _) =>
		{
			CodePane.Visibility = Visibility.Visible;
			UpdateCode();
			CodeLanguage.Focus(FocusState.Programmatic);
		};
		CodeLanguage.SelectionChanged += (_, _) => UpdateCode();
		CopyCode.Click += (_, _) =>
		{
			try
			{
				var data = new DataPackage();
				data.SetText(Snippet.Text);
				Clipboard.SetContent(data);
				CodeHint.Text = "Copied to the clipboard.";
			}
			catch (Exception)
			{
				Snippet.Focus(FocusState.Programmatic);
				Snippet.SelectAll();
				CodeHint.Text = "Clipboard unavailable. Press Ctrl+C to copy the selected text.";
			}
		};
		CloseCode.Click += (_, _) =>
		{
			CodePane.Visibility = Visibility.Collapsed;
			ViewCode.Focus(FocusState.Programmatic);
		};
		SelectPreset(DesktopFlyoutSampleKind.StartMenu);
	}

	private void UpdateCode()
	{
		CodeHint.Text = "Layout and behavior with placeholder content. Preview overrides are excluded.";
		Snippet.Text = CodeLanguage.SelectedIndex == 1 ? PlaygroundCode.CSharp(Values) : PlaygroundCode.Xaml(Values);
	}

	private void SelectPreset(DesktopFlyoutSampleKind kind, FlyoutSampleSettings? saved = null)
	{
		var next = Manager.Select(kind, saved);
		if (_preview is not null)
		{
			_preview.StatusChanged -= UpdateStatus;
		}
		_events.Clear();
		_lastStatus = null;
		_preview = next;
		_preview.StatusChanged += UpdateStatus;
		_selecting = true;
		Presets.SelectedIndex = Array.FindIndex(Examples, example => example.Kind == kind);
		_selecting = false;
		Search.Text = "";
		ModifiedOnly.IsChecked = false;
		ApplySettings();
		BuildEditors();
		Scroller.ChangeView(null, 0, null, true);
	}

	private void ApplySettings()
	{
		_preview.Apply(KeepOpen.IsChecked == true);
		UpdateStatus();
		Filter();
	}

	private void UpdateStatus()
	{
		var status = _preview.Status;
		if (_lastStatus != status)
		{
			_lastStatus = status;
			LiveStatus.Text = status;
			if (_events.Count == 12)
			{
				_events.Dequeue();
			}
			_events.Enqueue($"{DateTime.Now:HH:mm:ss.fff}   {status}");
			UpdateHistory();
		}
		ShowPreview.IsEnabled = _preview.Flyout.TransitionState == DesktopFlyoutTransitionState.Closed;
		HidePreview.IsEnabled = !ShowPreview.IsEnabled;
	}

	private void UpdateHistory()
	{
		if (_history is not null)
		{
			_history.Text = string.Join(Environment.NewLine, _events.Reverse());
		}
	}

	private void Notify(string message)
	{
		Notice.Text = message;
		Notice.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
	}

	private void Run(Action action)
	{
		Notify("");
		try
		{
			action();
		}
		catch (Exception error)
		{
			Notify(error.Message);
		}
	}

	private void BuildEditors()
	{
		_groups.Clear();

		var layout = Section("Layout");
		Number(layout, "Width", s => s.Width, (s, v) => s.Width = v, "Auto", slider: true);
		Number(layout, "Height", s => s.Height, (s, v) => s.Height = v, "Auto", slider: true);
		Number(layout, "MinWidth", s => s.MinWidth, (s, v) => s.MinWidth = v);
		Number(layout, "MaxWidth", s => s.MaxWidth, (s, v) => s.MaxWidth = v, "Unlimited");
		Number(layout, "MinHeight", s => s.MinHeight, (s, v) => s.MinHeight = v);
		Number(layout, "MaxHeight", s => s.MaxHeight, (s, v) => s.MaxHeight = v, "Unlimited");
		Choice(layout, "HorizontalAlignment", s => s.HorizontalAlignment, (s, v) => s.HorizontalAlignment = v);
		Choice(layout, "VerticalAlignment", s => s.VerticalAlignment, (s, v) => s.VerticalAlignment = v);

		BuildIslandEditors();

		var placement = Section("Placement · next open");
		Choice(placement, "Position request", s => s.Placement, (s, v) => s.Placement = v, rebuild: true);
		if (Values.Placement == PlacementKind.WorkArea)
		{
			Choice(placement, "Work area position", s => s.Position, (s, v) => s.Position = v);
			Choice(placement, "Monitor", s => s.Monitor, (s, v) => s.Monitor = v);
		}
		if (Values.Placement is PlacementKind.Anchor or PlacementKind.TrayBounds)
		{
			Number(placement, "X (px)", s => s.X, (s, v) => s.X = (int)v, minimum: -100000, integer: true);
			Number(placement, "Y (px)", s => s.Y, (s, v) => s.Y = (int)v, minimum: -100000, integer: true);
			Number(placement, "Anchor width (px)", s => s.AnchorWidth, (s, v) => s.AnchorWidth = (int)v, integer: true);
			Number(placement, "Anchor height (px)", s => s.AnchorHeight, (s, v) => s.AnchorHeight = (int)v, integer: true);
		}
		if (Values.Placement == PlacementKind.Anchor)
		{
			Choice(placement, "Anchor side", s => s.Side, (s, v) => s.Side = v);
			Choice(placement, "Anchor alignment", s => s.Alignment, (s, v) => s.Alignment = v);
		}

		var appearance = Section("Appearance");
		Choice(appearance, "Island theme", s => s.Theme, (s, v) => s.Theme = v);
		Choice(appearance, "FlowDirection · next open", s => s.ReadingOrder, (s, v) => s.ReadingOrder = v);
		if (Values.Kind == DesktopFlyoutSampleKind.AppNotification)
		{
			Property(appearance, "Notification severity", s => s.Severity, (s, v) => s.Severity = v,
				change => Combo("Severity", ["Success", "Warning", "Error"], Values.Severity, change));
		}

		var transitions = Section("Transitions");
		Toggle(transitions, "IsTransitionAnimationEnabled", s => s.Animate, (s, v) => s.Animate = v);
		if (Values.Placement is PlacementKind.WorkArea or PlacementKind.Anchor)
		{
			Choice(transitions, "PopupDirection · next open", s => s.Direction, (s, v) => s.Direction = v);
		}
		Row(transitions, "Activation exit", ButtonFor("HideAfterActivation", () => _preview.Flyout.HideAfterActivation()));

		var behavior = Section("Behavior");
		Row(behavior, "Keep open", new TextBlock
		{
			Text = "Turn off Keep open to test light dismiss and auto close.",
			Opacity = 0.75, TextWrapping = TextWrapping.Wrap,
		}, fullWidth: true);
		Choice(behavior, "ActivationMode", s => s.Activation, (s, v) => s.Activation = v);
		Toggle(behavior, "IsLightDismissEnabled", s => s.LightDismiss, (s, v) => s.LightDismiss = v);
		Number(behavior, "AutoCloseDelay (seconds)", s => s.Delay, (s, v) => s.Delay = v);
		Toggle(behavior, "IsSwipeToDismissEnabled", s => s.Swipe, (s, v) => s.Swipe = v);
		Number(behavior, "SwipeDismissThreshold", s => s.Threshold, (s, v) => s.Threshold = v, "Half");
		BuildTrayEditors();

		var diagnostics = Section("Diagnostics");
		_history = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
		UpdateHistory();
		Row(diagnostics, "TransitionState size history", _history, fullWidth: true);
		Row(diagnostics, "Recent changes", ButtonFor("Clear history", () =>
		{
			_events.Clear();
			UpdateHistory();
		}));
		Filter();

		// Replace the editor tree in one operation. Clearing a live collection during
		// a ComboBox selection change can crash UWP XAML.
		var sections = new StackPanel { Spacing = 8 };
		foreach (var group in _groups)
		{
			sections.Children.Add(group.View);
		}
		SectionHost.Child = sections;
	}

	private void BuildTrayEditors()
	{
		var tray = Section("Tray icon and menu");
		var tooltip = new TextBox { Text = Manager.Icon.Tooltip, MaxLength = 127 };
		tooltip.TextChanged += (_, _) => Run(() => Manager.Icon.Tooltip = tooltip.Text);
		Row(tray, "Tooltip", tooltip);
		var path = new TextBox { Text = _iconPath, PlaceholderText = "Icon path" };
		path.TextChanged += (_, _) => _iconPath = path.Text;
		Row(tray, "Icon path", path);
		Row(tray, "Update icon", ButtonFor("Apply icon", () =>
		{
			if (!System.IO.File.Exists(_iconPath))
			{
				Notify("Choose an existing icon file.");
				return;
			}
			Manager.Icon.SetIcon(_iconPath);
		}));
		Row(tray, "Menu at anchor X, Y", ButtonFor("Show menu", () => Manager.Menu.Show(new(Values.X, Values.Y))));
	}
}
