// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts.SampleApp.Shared;

// The preset, its XAML elements and the editor all live on the application's XAML thread.
internal sealed class PlaygroundPreview : IDisposable
{
	private readonly Dictionary<int, DesktopFlyoutIsland> _definitions = [];
	private readonly List<FrameworkElement> _originals = [];
	private readonly Dictionary<int, IslandContent> _contents = [];
	private DesktopFlyoutIslandsPanel? _panel;
	private int _severity;

	internal DesktopFlyout Flyout { get; }
	internal FlyoutSampleSettings Defaults { get; }
	internal FlyoutSampleSettings Settings { get; private set; }
	internal event Action? StatusChanged;

	internal PlaygroundPreview(DesktopFlyoutSampleKind kind)
	{
		Flyout = kind switch
		{
			DesktopFlyoutSampleKind.StartMenu => new StartMenu(),
			DesktopFlyoutSampleKind.Widgets => new Widgets(),
			DesktopFlyoutSampleKind.NotificationCenter => new NotificationCenter(),
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => new DesktopSwitchIndicator(),
			DesktopFlyoutSampleKind.AppNotification => new AppNotification(),
			DesktopFlyoutSampleKind.DataTemplate => new DataTemplateFlyout(),
			_ => new ControlCenter(),
		};

		Flyout.IsLightDismissEnabled = kind is not (DesktopFlyoutSampleKind.AppNotification or
			DesktopFlyoutSampleKind.DataTemplate or DesktopFlyoutSampleKind.DesktopSwitchIndicator);
		if (kind == DesktopFlyoutSampleKind.AppNotification)
		{
			Flyout.ActivationMode = DesktopFlyoutActivationMode.NoActivateOnOpen;
		}
		if (kind == DesktopFlyoutSampleKind.DesktopSwitchIndicator)
		{
#if UWP
			Flyout.ActivationMode = DesktopFlyoutActivationMode.NoActivateOnOpen;
#else
			Flyout.ActivationMode = DesktopFlyoutActivationMode.NeverActivate;
#endif
			Flyout.AutoCloseDelay = TimeSpan.FromSeconds(1.5);
		}

		foreach (DesktopFlyoutIsland island in Flyout.Islands)
		{
			var element = (FrameworkElement)island.Content!;
			element.Loaded += OnContentLoaded;
			_definitions.Add(_originals.Count, island);
			_contents.Add(_originals.Count, IslandContent.Original);
			_originals.Add(element);
		}
		if (Flyout is DataTemplateFlyout queue)
		{
			queue.ItemLoaded += OnContentLoaded;
		}
		Defaults = FlyoutSampleSettings.Capture(kind, Flyout);
		Settings = Defaults with { Islands = [.. Defaults.Islands] };
		Flyout.TransitionStateChanged += OnTransition;
	}

	internal void Restore(FlyoutSampleSettings saved)
	{
		if ((Flyout.IslandsSource is not null && saved.Islands.Count != 0) ||
			saved.Islands.Any(i => i.Content == IslandContent.Original && i.Id >= _originals.Count))
		{
			throw new System.IO.InvalidDataException("The saved islands do not match this preset.");
		}
		Settings = saved;
		UpdateIslands();
	}

	internal void Apply(bool keepOpen)
	{
		var s = Settings;
		Flyout.Width = s.Width;
		Flyout.Height = s.Height;
		Flyout.MinWidth = s.MinWidth;
		Flyout.MinHeight = s.MinHeight;
		Flyout.MaxWidth = s.MaxWidth;
		Flyout.MaxHeight = s.MaxHeight;
		Flyout.HorizontalAlignment = s.HorizontalAlignment;
		Flyout.VerticalAlignment = s.VerticalAlignment;
		Flyout.IslandsOrientation = s.Orientation;
		Flyout.IsTransitionAnimationEnabled = s.Animate;
		Flyout.IsLightDismissEnabled = !keepOpen && s.LightDismiss;
		Flyout.ActivationMode = s.Activation;
		Flyout.IsSwipeToDismissEnabled = s.Swipe;
		Flyout.SwipeDismissThreshold = s.Threshold;
		Flyout.AutoCloseDelay = keepOpen ? TimeSpan.Zero : TimeSpan.FromSeconds(s.Delay);
		if (Flyout is DataTemplateFlyout queue)
		{
			queue.SetTemplate(s.Template);
		}
		if (Flyout is AppNotification notification && _severity != s.Severity)
		{
			notification.SetSeverity(s.Severity);
			_severity = s.Severity;
		}
		if (_panel is not null && _panel.RequestedTheme != s.Theme)
		{
			_panel.RequestedTheme = s.Theme;
		}
	}

	internal void UpdateIslands()
	{
		if (Flyout.IslandsSource is not null)
		{
			return;
		}

		var items = Flyout.Islands;
		var desired = Settings.Islands;
		foreach (var id in _definitions.Keys.Where(id => desired.All(i => i.Id != id)).ToArray())
		{
			items.Remove(_definitions[id]);
			_definitions.Remove(id);
			_contents.Remove(id);
		}

		for (var index = 0; index < desired.Count; index++)
		{
			var spec = desired[index];
			if (!_definitions.TryGetValue(spec.Id, out var island))
			{
				island = new();
				_definitions.Add(spec.Id, island);
			}
			if (!_contents.TryGetValue(spec.Id, out var content) || content != spec.Content)
			{
				FrameworkElement element = spec.Content switch
				{
					IslandContent.Original => _originals[spec.Id],
					IslandContent.Slider => new Slider { Header = "Volume", Value = 50 },
					IslandContent.Switch => new ToggleSwitch { Header = "Focus mode" },
					_ => new TextBlock { Text = "Sample island", FontSize = 20 },
				};
				if (spec.Content != IslandContent.Original)
				{
					element.Margin = new Thickness(20);
					element.Loaded += OnContentLoaded;
				}
				island.Content = element;
				_contents[spec.Id] = spec.Content;
			}
			island.Width = new GridLength(spec.Width, spec.WidthUnit);
			island.Height = new GridLength(spec.Height, spec.HeightUnit);
			island.Visibility = spec.Visible ? Visibility.Visible : Visibility.Collapsed;

			var current = items.IndexOf(island);
			if (current != index)
			{
				if (current >= 0)
				{
					items.RemoveAt(current);
				}
				items.Insert(index, island);
			}
		}
		StatusChanged?.Invoke();
	}

	internal bool Show(DesktopFlyoutPosition position)
	{
		// The library samples CurrentUICulture synchronously at the start of an opening.
		var original = CultureInfo.CurrentUICulture;
		try
		{
			CultureInfo.CurrentUICulture = Settings.ReadingOrder switch
			{
				ReadingOrder.RightToLeft => CultureInfo.GetCultureInfo("ar-SA"),
				ReadingOrder.LeftToRight => CultureInfo.GetCultureInfo("en-US"),
				_ => original,
			};
			return Flyout.TryShow(position);
		}
		finally
		{
			CultureInfo.CurrentUICulture = original;
		}
	}

	private void OnContentLoaded(object sender, RoutedEventArgs args)
	{
		for (DependencyObject? node = (DependencyObject)sender; node != null; node = VisualTreeHelper.GetParent(node))
		{
			if (node is DesktopFlyoutIslandsPanel panel)
			{
				if (_panel != panel)
				{
					_panel?.SizeChanged -= OnPanelSizeChanged;
					_panel = panel;
					panel.RequestedTheme = Settings.Theme;
					panel.SizeChanged += OnPanelSizeChanged;
				}
				StatusChanged?.Invoke();
				break;
			}
		}
	}

	private void OnPanelSizeChanged(object sender, SizeChangedEventArgs args) => StatusChanged?.Invoke();
	private void OnTransition(object? sender, EventArgs args) => StatusChanged?.Invoke();

	internal string Status
	{
		get
		{
			var count = Flyout.IslandsSource is SampleIslandDataSource queue
				? queue.Count : Settings.Islands.Count(i => i.Visible);
			var size = _panel is not null && Flyout.IsOpen && count > 0
				? $"   ·   {_panel.ActualWidth:0.#} × {_panel.ActualHeight:0.#} DIP   ·   {_panel.XamlRoot?.RasterizationScale:P0}   ·   {(_panel.FlowDirection == FlowDirection.RightToLeft ? "RTL" : "LTR")}"
				: "";
			return $"{Flyout.TransitionState}{size}   ·   {count} visible island{(count == 1 ? "" : "s")}";
		}
	}

	public void Dispose()
	{
		Flyout.TransitionStateChanged -= OnTransition;
		_panel?.SizeChanged -= OnPanelSizeChanged;
		foreach (var element in _originals)
		{
			element.Loaded -= OnContentLoaded;
		}
		if (Flyout is DataTemplateFlyout queue)
		{
			queue.ItemLoaded -= OnContentLoaded;
		}
		Flyout.Dispose();
	}
}
