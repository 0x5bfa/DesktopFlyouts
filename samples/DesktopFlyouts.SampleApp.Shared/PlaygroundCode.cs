// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace DesktopFlyouts.SampleApp.Shared;

internal static class PlaygroundCode
{
	private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

	private static string Length(GridUnitType unit, double value) => unit switch
	{
		GridUnitType.Auto => "Auto",
		GridUnitType.Star => Number(value) + "*",
		_ => Number(value),
	};

	private static IEnumerable<(string Name, string Xaml, string Code)> Properties(FlyoutSampleSettings s)
	{
		if (double.IsFinite(s.Width)) yield return ("Width", Number(s.Width), Number(s.Width));
		if (double.IsFinite(s.Height)) yield return ("Height", Number(s.Height), Number(s.Height));
		if (s.MinWidth > 0) yield return ("MinWidth", Number(s.MinWidth), Number(s.MinWidth));
		if (s.MinHeight > 0) yield return ("MinHeight", Number(s.MinHeight), Number(s.MinHeight));
		if (double.IsFinite(s.MaxWidth)) yield return ("MaxWidth", Number(s.MaxWidth), Number(s.MaxWidth));
		if (double.IsFinite(s.MaxHeight)) yield return ("MaxHeight", Number(s.MaxHeight), Number(s.MaxHeight));
		yield return ("HorizontalAlignment", $"{s.HorizontalAlignment}", $"HorizontalAlignment.{s.HorizontalAlignment}");
		yield return ("VerticalAlignment", $"{s.VerticalAlignment}", $"VerticalAlignment.{s.VerticalAlignment}");
		yield return ("IslandsOrientation", $"{s.Orientation}", $"Orientation.{s.Orientation}");
		yield return ("ActivationMode", $"{s.Activation}", $"DesktopFlyoutActivationMode.{s.Activation}");
		yield return ("IsTransitionAnimationEnabled", $"{s.Animate}", s.Animate ? "true" : "false");
		yield return ("IsLightDismissEnabled", $"{s.LightDismiss}", s.LightDismiss ? "true" : "false");
		yield return ("IsSwipeToDismissEnabled", $"{s.Swipe}", s.Swipe ? "true" : "false");
		yield return ("SwipeDismissThreshold", Number(s.Threshold), double.IsNaN(s.Threshold) ? "double.NaN" : Number(s.Threshold));
		yield return ("AutoCloseDelay", TimeSpan.FromSeconds(s.Delay).ToString("c"), $"TimeSpan.FromSeconds({Number(s.Delay)})");
	}

	internal static string Xaml(FlyoutSampleSettings s)
	{
		var b = new StringBuilder("<df:DesktopFlyout xmlns:df=\"using:DesktopFlyouts\"");
		foreach (var (name, value, _) in Properties(s))
		{
			b.AppendLine().Append($"    {name}=\"{value}\"");
		}
		b.AppendLine(">");
		if (s.Kind == DesktopFlyoutSampleKind.DataTemplate)
		{
			b.AppendLine("    <!-- Supply IslandsSource and IslandTemplate for the transfer queue. -->");
		}
		foreach (var item in s.Islands)
		{
			b.AppendLine($"    <df:DesktopFlyoutIsland Width=\"{Length(item.WidthUnit, item.Width)}\" Height=\"{Length(item.HeightUnit, item.Height)}\" Visibility=\"{(item.Visible ? "Visible" : "Collapsed")}\">");
			b.AppendLine(item.Content switch
			{
				IslandContent.Slider => "        <Slider Margin=\"20\" Header=\"Volume\" Value=\"50\" />",
				IslandContent.Switch => "        <ToggleSwitch Margin=\"20\" Header=\"Focus mode\" />",
				_ => "        <TextBlock Margin=\"20\" Text=\"Sample island\" FontSize=\"20\" />",
			});
			b.AppendLine("    </df:DesktopFlyoutIsland>");
		}
		return b.Append("</df:DesktopFlyout>").ToString();
	}

	internal static string CSharp(FlyoutSampleSettings s)
	{
		var b = new StringBuilder("var flyout = new DesktopFlyout\n{\n");
		foreach (var (name, _, code) in Properties(s))
		{
			b.AppendLine($"    {name} = {code},");
		}
		b.AppendLine("};");
		if (s.Kind == DesktopFlyoutSampleKind.DataTemplate)
		{
			b.AppendLine("// Set flyout.IslandsSource and flyout.IslandTemplate here.");
		}
		foreach (var item in s.Islands)
		{
			b.AppendLine("flyout.Islands.Add(new DesktopFlyoutIsland");
			b.AppendLine("{");
			b.AppendLine($"    Width = new GridLength({Number(item.Width)}, GridUnitType.{item.WidthUnit}),");
			b.AppendLine($"    Height = new GridLength({Number(item.Height)}, GridUnitType.{item.HeightUnit}),");
			b.AppendLine($"    Visibility = Visibility.{(item.Visible ? "Visible" : "Collapsed")},");
			b.AppendLine(item.Content switch
			{
				IslandContent.Slider => "    Content = new Slider { Margin = new Thickness(20), Header = \"Volume\", Value = 50 },",
				IslandContent.Switch => "    Content = new ToggleSwitch { Margin = new Thickness(20), Header = \"Focus mode\" },",
				_ => "    Content = new TextBlock { Margin = new Thickness(20), Text = \"Sample island\", FontSize = 20 },",
			});
			b.AppendLine("});");
		}
		var anchor = $"new System.Drawing.Rectangle({s.X}, {s.Y}, {s.AnchorWidth}, {s.AnchorHeight})";
		var position = s.Placement switch
		{
			PlacementKind.Anchor => $"ForAnchor({anchor}, DesktopFlyoutAnchorSide.{s.Side}, DesktopFlyoutAnchorAlignment.{s.Alignment}, DesktopFlyoutPopupDirection.{s.Direction})",
			PlacementKind.TrayIcon => "ForTrayIcon(trayIcon)",
			PlacementKind.TrayBounds => $"FromTrayIconBounds(() => {anchor})",
			_ => $"InWorkArea(DesktopFlyoutWorkAreaPosition.{s.Position}, DesktopFlyoutMonitorSelection.{s.Monitor}, DesktopFlyoutPopupDirection.{s.Direction})",
		};
		return b.Append($"flyout.Show(DesktopFlyoutPosition.{position});").ToString();
	}
}
