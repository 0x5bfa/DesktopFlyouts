// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts.SampleApp.Shared;

internal enum PlacementKind { WorkArea, Anchor, TrayIcon, TrayBounds }
internal enum ReadingOrder { System, LeftToRight, RightToLeft }
internal enum TransferTemplate { Detailed, Compact, CompactCompleted }
internal enum IslandContent { Original, Text, Slider, Switch }

internal sealed record IslandSettings(int Id, IslandContent Content, GridUnitType WidthUnit = GridUnitType.Auto,
	double Width = 1, GridUnitType HeightUnit = GridUnitType.Auto, double Height = 1, bool Visible = true)
{
	internal static IslandSettings Capture(DesktopFlyoutIsland item, int index) =>
		new(index, IslandContent.Original, item.Width.GridUnitType, item.Width.Value,
			item.Height.GridUnitType, item.Height.Value, item.Visibility == Visibility.Visible);
}

internal sealed record FlyoutSampleSettings
{
	public DesktopFlyoutSampleKind Kind { get; init; }
	public double Width { get; set; }
	public double Height { get; set; }
	public double MinWidth { get; set; }
	public double MaxWidth { get; set; }
	public double MinHeight { get; set; }
	public double MaxHeight { get; set; }
	public HorizontalAlignment HorizontalAlignment { get; set; }
	public VerticalAlignment VerticalAlignment { get; set; }
	public Orientation Orientation { get; set; }
	public List<IslandSettings> Islands { get; set; } = [];
	public ElementTheme Theme { get; set; }
	public ReadingOrder ReadingOrder { get; set; }
	public PlacementKind Placement { get; set; }
	public DesktopFlyoutWorkAreaPosition Position { get; set; }
	public DesktopFlyoutMonitorSelection Monitor { get; set; } = DesktopFlyoutMonitorSelection.Cursor;
	public DesktopFlyoutAnchorSide Side { get; set; }
	public DesktopFlyoutAnchorAlignment Alignment { get; set; } = DesktopFlyoutAnchorAlignment.Center;
	public int X { get; set; } = 480;
	public int Y { get; set; } = 420;
	public int AnchorWidth { get; set; } = 32;
	public int AnchorHeight { get; set; } = 32;
	public DesktopFlyoutPopupDirection Direction { get; set; }
	public DesktopFlyoutActivationMode Activation { get; set; }
	public bool Animate { get; set; }
	public bool LightDismiss { get; set; }
	public bool Swipe { get; set; }
	public double Threshold { get; set; }
	public double Delay { get; set; }
	public TransferTemplate Template { get; set; }
	public int Severity { get; set; }

	internal static FlyoutSampleSettings Capture(DesktopFlyoutSampleKind kind, DesktopFlyout flyout)
	{
		var placement = FlyoutSampleConfiguration.For(kind);
		return new()
		{
			Kind = kind, Position = placement.Position, Direction = placement.Direction,
			Width = flyout.Width, Height = flyout.Height,
			MinWidth = flyout.MinWidth, MinHeight = flyout.MinHeight,
			MaxWidth = flyout.MaxWidth, MaxHeight = flyout.MaxHeight,
			HorizontalAlignment = flyout.HorizontalAlignment, VerticalAlignment = flyout.VerticalAlignment,
			Orientation = flyout.IslandsOrientation,
			Islands = flyout.Islands.Cast<DesktopFlyoutIsland>().Select(IslandSettings.Capture).ToList(),
			Activation = flyout.ActivationMode, Animate = flyout.IsTransitionAnimationEnabled,
			LightDismiss = flyout.IsLightDismissEnabled, Swipe = flyout.IsSwipeToDismissEnabled,
			Threshold = flyout.SwipeDismissThreshold, Delay = flyout.AutoCloseDelay.TotalSeconds,
		};
	}

	internal DesktopFlyoutPosition CreatePosition(SystemTrayIcon icon) => Placement switch
	{
		PlacementKind.Anchor => DesktopFlyoutPosition.ForAnchor(new Rectangle(X, Y, AnchorWidth, AnchorHeight), Side, Alignment, Direction),
		PlacementKind.TrayIcon => DesktopFlyoutPosition.ForTrayIcon(icon),
		PlacementKind.TrayBounds => DesktopFlyoutPosition.FromTrayIconBounds(() => new Rectangle(X, Y, AnchorWidth, AnchorHeight)),
		_ => DesktopFlyoutPosition.InWorkArea(Position, Monitor, Direction),
	};

	private static bool InRange(double value) => value is >= 0 and <= 100000;

	private bool HasValidValues() =>
		Enum.IsDefined(Template) && Enum.IsDefined(Kind) && Enum.IsDefined(Placement) && Enum.IsDefined(Position) &&
		Enum.IsDefined(Alignment) && Enum.IsDefined(Side) && Enum.IsDefined(Monitor) &&
		Enum.IsDefined(Theme) && Enum.IsDefined(ReadingOrder) && Enum.IsDefined(Direction) &&
		Enum.IsDefined(Orientation) && Enum.IsDefined(Activation) && Enum.IsDefined(HorizontalAlignment) &&
		Enum.IsDefined(VerticalAlignment) && Severity is >= 0 and <= 2 &&
		(InRange(Width) || double.IsNaN(Width)) && (InRange(Height) || double.IsNaN(Height)) &&
		InRange(MinWidth) && InRange(MinHeight) && (InRange(MaxWidth) || double.IsPositiveInfinity(MaxWidth)) &&
		(InRange(MaxHeight) || double.IsPositiveInfinity(MaxHeight)) && InRange(Delay) &&
		(InRange(Threshold) || double.IsNaN(Threshold)) && InRange(AnchorWidth) && InRange(AnchorHeight) &&
		X is >= -100000 and <= 100000 && Y is >= -100000 and <= 100000;

	private static string PresetPath => Path.Combine(Environment.GetFolderPath(
		Environment.SpecialFolder.LocalApplicationData), "DesktopFlyouts", "playground.json");

	internal void Save()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(PresetPath)!);
		File.WriteAllText(PresetPath, JsonSerializer.Serialize(this, PresetJson.Default.FlyoutSampleSettings));
	}

	internal static FlyoutSampleSettings Load() => Parse(File.ReadAllText(PresetPath));

	internal static FlyoutSampleSettings Parse(string json)
	{
		var settings = JsonSerializer.Deserialize(json, PresetJson.Default.FlyoutSampleSettings);
		if (settings is null || !settings.HasValidValues() || settings.Islands is null ||
			settings.Islands.Any(i => i is null || !Enum.IsDefined(i.WidthUnit) || !Enum.IsDefined(i.HeightUnit) ||
				!Enum.IsDefined(i.Content) || !InRange(i.Width) || !InRange(i.Height) || i.Id is < 0 or int.MaxValue) ||
			settings.Islands.Select(i => i.Id).Distinct().Count() != settings.Islands.Count)
		{
			throw new InvalidDataException("Invalid playground preset.");
		}
		return settings;
	}
}

[JsonSourceGenerationOptions(WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
	UseStringEnumConverter = true)]
[JsonSerializable(typeof(FlyoutSampleSettings))]
internal partial class PresetJson : JsonSerializerContext;
