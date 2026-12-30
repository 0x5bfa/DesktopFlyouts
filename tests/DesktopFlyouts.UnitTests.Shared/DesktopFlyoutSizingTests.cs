// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
#if UWP
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Media;
#else
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting.AppContainer;
#endif
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static DesktopFlyouts.UnitTests.FlyoutTestHelpers;

namespace DesktopFlyouts.UnitTests;

[TestClass]
[DoNotParallelize]
public sealed partial class DesktopFlyoutSizingTests
{
	[UITestMethod]
	public void Public_definitions_are_nonvisual_and_creation_is_host_free()
	{
		using var flyout = CreateFlyout();
		Assert.IsFalse(typeof(UIElement).IsAssignableFrom(typeof(DesktopFlyout)));
		Assert.IsFalse(typeof(UIElement).IsAssignableFrom(typeof(DesktopFlyoutIsland)));
		Assert.IsNull(typeof(DesktopFlyout).GetField("_host", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(flyout));
		foreach (var name in new[] { "Style", "Template", "Background", "BorderBrush", "BorderThickness", "CornerRadius", "Margin", "Shadow", "FlyoutPresenterStyle", "IslandContainerStyle", "PlacementMargin" })
		{
			Assert.IsNull(typeof(DesktopFlyout).GetProperty(name), $"Unexpected public chrome property: DesktopFlyout.{name}");
			Assert.IsNull(typeof(DesktopFlyoutIsland).GetProperty(name), $"Unexpected public chrome property: DesktopFlyoutIsland.{name}");
		}
	}

	[UITestMethod]
	public void Invalid_dimensions_and_sources_are_rejected_without_losing_previous_values()
	{
		using var flyout = CreateFlyout();
		Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => flyout.Width = -1);
		Assert.IsTrue(double.IsNaN(flyout.Width));
		Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => flyout.Height = double.PositiveInfinity);
		Assert.IsTrue(double.IsNaN(flyout.Height));
		Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => flyout.MinWidth = double.NaN);
		Assert.AreEqual(0, flyout.MinWidth);
		Assert.ThrowsExactly<ArgumentException>(() => flyout.IslandsSource = 123);
		Assert.IsNull(flyout.IslandsSource);
	}

	[UITestMethod]
	public async Task Dimensions_preserve_bindings_and_fixed_shadow_padding()
	{
		using var flyout = CreateFlyout();
		var source = new Border { Width = 240 };
		BindingOperations.SetBinding(flyout, DesktopFlyout.WidthProperty, new Binding
		{
			Source = source, Path = new PropertyPath(nameof(FrameworkElement.Width)), Mode = BindingMode.OneWay,
		});
		var binding = flyout.ReadLocalValue(DesktopFlyout.WidthProperty);
		flyout.Height = 120;
		await Open(flyout);
		var presenter = flyout.Presenter;
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(presenter);
		Assert.AreEqual(240, presenter.ActualWidth, 1);
		Assert.AreEqual(120, presenter.ActualHeight, 1);
		Assert.AreEqual(264, host.FrameBounds.Width, 2);
		Assert.AreEqual(144, host.FrameBounds.Height, 2);
		AssertBounds(host.ContentBounds, BoundsIn(presenter, host));
		Assert.AreEqual(12, host.ContentBounds.Left - host.FrameBounds.Left, 1);
		Assert.AreEqual(12, host.ContentBounds.Top - host.FrameBounds.Top, 1);
		var island = (FrameworkElement)presenter.ContainerFromIndex(0);
		var islandBounds = BoundsIn(island, host);
		Assert.AreEqual(host.ContentBounds.Left, islandBounds.Left, 1);
		Assert.AreEqual(host.ContentBounds.Top, islandBounds.Top, 1);
		Assert.AreEqual(presenter.ActualWidth, island.ActualWidth, 1);
		Assert.AreSame(binding, flyout.ReadLocalValue(DesktopFlyout.WidthProperty));
		source.Width = 360;
		await WaitUntil(() => Math.Abs(host.FrameBounds.Width - 384) <= 2);
		AssertBounds(host.ContentBounds, BoundsIn(presenter, host));
		Assert.AreEqual(360, presenter.ActualWidth, 1);
		Assert.AreEqual(360, island.ActualWidth, 1);
		Assert.AreSame(binding, flyout.ReadLocalValue(DesktopFlyout.WidthProperty));
		flyout.ClearValue(DesktopFlyout.WidthProperty);
		await WaitUntil(() => Math.Abs(presenter.ActualWidth - 82) <= 1);
	}

	[UITestMethod]
	public async Task Minimum_maximum_and_stretch_constraints_apply_without_rewriting_requests()
	{
		using var flyout = CreateFlyout();
		flyout.MinWidth = 200;
		flyout.MaxWidth = 300;
		flyout.Width = 800;
		await Open(flyout);
		Assert.AreEqual(300, Presenter(flyout).ActualWidth, 1);
		Assert.AreEqual(800, flyout.Width);
		flyout.Width = 100;
		await WaitUntil(() => Math.Abs(Presenter(flyout).ActualWidth - 200) <= 1);
		flyout.MaxHeight = 300;
		flyout.VerticalAlignment = VerticalAlignment.Stretch;
		await WaitUntil(() => Math.Abs(Presenter(flyout).ActualHeight - 300) <= 1);
		flyout.VerticalAlignment = VerticalAlignment.Top;
		await WaitUntil(() => Math.Abs(Presenter(flyout).ActualHeight - 62) <= 1);
	}

	[UITestMethod]
	[DataRow(DesktopFlyoutAnchorSide.Above, "en-US")]
	[DataRow(DesktopFlyoutAnchorSide.Below, "he-IL")]
	[DataRow(DesktopFlyoutAnchorSide.Left, "en-US")]
	[DataRow(DesktopFlyoutAnchorSide.Right, "en-US")]
	[DataRow(DesktopFlyoutAnchorSide.Left, "he-IL")]
	[DataRow(DesktopFlyoutAnchorSide.Right, "he-IL")]
	public async Task Stretched_islands_keep_their_anchor_as_items_are_removed(DesktopFlyoutAnchorSide side, string culture)
	{
		using var flyout = CreateFlyout();
		var isVertical = side is DesktopFlyoutAnchorSide.Above or DesktopFlyoutAnchorSide.Below;
		var rtl = CultureInfo.GetCultureInfo(culture).TextInfo.IsRightToLeft;
		var anchorAtLastItem = side == DesktopFlyoutAnchorSide.Above
			|| side == (rtl ? DesktopFlyoutAnchorSide.Right : DesktopFlyoutAnchorSide.Left);
		flyout.IslandsOrientation = isVertical ? Orientation.Vertical : Orientation.Horizontal;
		flyout.Islands.Add(new DesktopFlyoutIsland { Width = new GridLength(30), Height = new GridLength(40) });
		flyout.Islands.Add(new DesktopFlyoutIsland { Width = new GridLength(40), Height = new GridLength(30) });

		var area = WindowHelpers.GetFlyoutWorkAreaRect();
		var anchorX = area.X + (side is DesktopFlyoutAnchorSide.Left ? area.Width * 2 / 3 : area.Width / 3);
		ShowWithUICulture(flyout, DesktopFlyoutPosition.ForAnchor(new(anchorX, area.Y + area.Height / 2, 0, 0), side), culture);
		await WaitUntil(() => flyout.IsOpen);
		var presenter = flyout.Presenter;
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(presenter);
		var expectedContact = ContactEdge(host.ContentBounds);
		Assert.AreEqual(expectedContact, GetStackContact(), 2);
		var originalLength = isVertical ? presenter.ActualHeight : presenter.ActualWidth;

		if (isVertical)
		{
			flyout.VerticalAlignment = VerticalAlignment.Stretch;
		}
		else
		{
			flyout.HorizontalAlignment = HorizontalAlignment.Stretch;
		}

		await WaitUntil(() => (isVertical ? presenter.ActualHeight : presenter.ActualWidth) > originalLength + 24
			&& Math.Abs(GetStackContact() - expectedContact) <= 2);
		while (flyout.Islands.Count > 1)
		{
			flyout.Islands.RemoveAt(anchorAtLastItem ? flyout.Islands.Count - 1 : 0);
			await WaitUntil(() => presenter.Items.Count == flyout.Islands.Count
				&& Math.Abs(GetStackContact() - expectedContact) <= 2);
		}

		double GetStackContact()
		{
			var index = anchorAtLastItem ? presenter.Items.Count - 1 : 0;
			if (index < 0 || presenter.ContainerFromIndex(index) is not FrameworkElement island)
			{
				return double.NaN;
			}
			return ContactEdge(BoundsIn(island, host));
		}

		double ContactEdge(Windows.Foundation.Rect bounds)
		{
			return side switch
			{
				DesktopFlyoutAnchorSide.Above => bounds.Bottom,
				DesktopFlyoutAnchorSide.Below => bounds.Top,
				DesktopFlyoutAnchorSide.Left => bounds.Right,
				DesktopFlyoutAnchorSide.Right => bounds.Left,
				_ => throw new ArgumentOutOfRangeException(nameof(side)),
			};
		}
	}

	[UITestMethod]
	public async Task Auto_parent_is_not_stretched_by_island_stars()
	{
		using var flyout = CreateFlyout();
		var definition = (DesktopFlyoutIsland)flyout.Islands[0];
		definition.Height = new GridLength(1, GridUnitType.Star);
		definition.Width = new GridLength(1, GridUnitType.Star);
		await Open(flyout);
		Assert.AreEqual(82, Presenter(flyout).ActualWidth, 1);
		Assert.AreEqual(62, Presenter(flyout).ActualHeight, 1);
	}

	[UITestMethod]
	public async Task Source_changes_templates_and_return_to_direct_items_work_while_open()
	{
		using var flyout = CreateFlyout();
		var source = new StringCollection { "First", "Second" };
		flyout.IslandTemplate = Template("normal");
		flyout.IslandsSource = source;
		Assert.ThrowsExactly<InvalidOperationException>(() => flyout.Islands.Add("blocked"));
		Assert.ThrowsExactly<InvalidOperationException>(() => flyout.Islands.Clear());
		await Open(flyout);
		await WaitUntil(() => Find<TextBlock>(Presenter(flyout).ContainerFromIndex(0))?.Text == "First");
		source.Add("Third");
		await WaitUntil(() => Find<TextBlock>(Presenter(flyout).ContainerFromIndex(2))?.Text == "Third");
		Assert.AreEqual("Third", Find<TextBlock>(Presenter(flyout).ContainerFromIndex(2))?.Text);
		source.Move(2, 0);
		await WaitUntil(() => Find<TextBlock>(Presenter(flyout).ContainerFromIndex(0))?.Text == "Third");
		source.RemoveAt(1);
		await WaitUntil(() => Presenter(flyout).Items.Count == 2);
		flyout.IslandTemplate = null;
		flyout.IslandTemplateSelector = new LengthSelector { Short = Template("short"), Long = Template("long") };
		await WaitUntil(() => Equals(Find<TextBlock>(Presenter(flyout).ContainerFromIndex(1))?.Tag, "long"));
		flyout.IslandsSource = null;
		flyout.IslandTemplateSelector = null;
		await WaitUntil(() => Presenter(flyout).Items.Count == 1 && Find<Border>(Presenter(flyout).ContainerFromIndex(0)) is not null);
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = new TextBlock { Text = "Direct" } });
		await WaitUntil(() => Presenter(flyout).Items.Count == 2);
	}

	[UITestMethod]
	public async Task Application_resources_and_content_cannot_replace_the_outer_chrome()
	{
		const string key = "DesktopFlyoutIslandTemplate";
		var resources = Application.Current.Resources;
		var hadValue = resources.ContainsKey(key);
		var previous = hadValue ? resources[key] : null;
		var hadGridStyle = resources.ContainsKey(typeof(Grid));
		var previousGridStyle = hadGridStyle ? resources[typeof(Grid)] : null;
		resources[typeof(Grid)] = new Style(typeof(Grid))
		{
			Setters = { new Setter(FrameworkElement.MarginProperty, new Thickness(99)), new Setter(Grid.BorderThicknessProperty, new Thickness(99)) },
		};
		resources[key] = (ControlTemplate)XamlReader.Load("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContentControl'><Grid /></ControlTemplate>");
		try
		{
			using var flyout = CreateFlyout();
			flyout.Width = 240;
			((Border)((DesktopFlyoutIsland)flyout.Islands[0]).Content!).Background = new SolidColorBrush(Colors.Red);
			await Open(flyout);
			var container = (Control)Presenter(flyout).ContainerFromIndex(0);
			var chrome = Find<Grid>(container)!;
			Assert.AreEqual(new Thickness(1), chrome.BorderThickness);
			Assert.AreEqual(new CornerRadius(8), chrome.CornerRadius);
			Assert.IsNotNull(chrome.BorderBrush);
			if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
			{
				Assert.IsNotNull(chrome.Shadow);
			}

			Assert.AreEqual(new Thickness(0), container.Margin);
			Assert.AreEqual(240, container.ActualWidth, 1);
			Assert.AreEqual(240, Presenter(flyout).ActualWidth, 1);
		}
		finally
		{
			if (hadValue)
			{
				resources[key] = previous!;
			}
			else
			{
				resources.Remove(key);
			}

			if (hadGridStyle)
			{
				resources[typeof(Grid)] = previousGridStyle!;
			}
			else
			{
				resources.Remove(typeof(Grid));
			}
		}
	}

	[UITestMethod]
	[DataRow("en-US", FlowDirection.LeftToRight)]
	[DataRow("he-IL", FlowDirection.RightToLeft)]
	public async Task Island_weights_visibility_and_orientation_change_without_reopening(string culture, FlowDirection direction)
	{
		using var flyout = CreateFlyout();
		flyout.Width = 240;
		flyout.Height = 360;
		var first = (DesktopFlyoutIsland)flyout.Islands[0];
		first.Height = new GridLength(1, GridUnitType.Star);
		first.Width = new GridLength(1, GridUnitType.Star);
		var second = new DesktopFlyoutIsland { Height = new GridLength(2, GridUnitType.Star), Width = new GridLength(2, GridUnitType.Star) };
		flyout.Islands.Add(second);
		await Open(flyout, culture);
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(flyout.Presenter);
		var one = (FrameworkElement)flyout.Presenter.ContainerFromIndex(0);
		var two = (FrameworkElement)flyout.Presenter.ContainerFromIndex(1);
		Assert.AreEqual(one.ActualHeight * 2, two.ActualHeight, 1);
		Assert.AreEqual(240, one.ActualWidth, 1);
		Assert.AreEqual(240, two.ActualWidth, 1);
		Assert.AreEqual(360, one.ActualHeight + 12 + two.ActualHeight, 1);
		var upper = BoundsIn(one, host);
		var lower = BoundsIn(two, host);
		Assert.AreEqual(upper.Left, lower.Left, 1);
		Assert.AreEqual(12, lower.Top - upper.Bottom, 1);
		second.Visibility = Visibility.Collapsed;
		await WaitUntil(() => Math.Abs(one.ActualHeight - 360) <= 1);
		second.Visibility = Visibility.Visible;
		flyout.IslandsOrientation = Orientation.Horizontal;
		await WaitUntil(() => one.ActualWidth > 0 && two.ActualWidth > 0
			&& Math.Abs(one.ActualWidth * 2 - two.ActualWidth) <= 1
			&& Math.Abs(one.ActualWidth + 12 + two.ActualWidth - 240) <= 1);
		Assert.AreEqual(240, one.ActualWidth + 12 + two.ActualWidth, 1);
		Assert.AreEqual(360, one.ActualHeight, 1);
		Assert.AreEqual(360, two.ActualHeight, 1);
		var left = BoundsIn(direction == FlowDirection.LeftToRight ? one : two, host);
		var right = BoundsIn(direction == FlowDirection.LeftToRight ? two : one, host);
		Assert.AreEqual(host.ContentBounds.Left, left.Left, 1);
		Assert.AreEqual(host.ContentBounds.Right, right.Right, 1);
		Assert.AreEqual(12, right.Left - left.Right, 1);
		Assert.AreEqual(left.Top, right.Top, 1);
		Assert.AreEqual(DesktopFlyoutTransitionState.Open, flyout.TransitionState);
	}

	[UITestMethod]
	[DataRow("en-US", FlowDirection.LeftToRight)]
	[DataRow("he-IL", FlowDirection.RightToLeft)]
	public async Task Bounded_scroll_content_gets_a_finite_viewport(string culture, FlowDirection direction)
	{
		using var flyout = CreateFlyout();
		flyout.Width = 160;
		flyout.MaxHeight = 180;
		var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Border { Height = 1000 } };
		((DesktopFlyoutIsland)flyout.Islands[0]).Content = scroll;
		await Open(flyout, culture);
		await WaitUntil(() => scroll.IsLoaded);
		var itemsPresenter = Find<ItemsPresenter>(flyout.Presenter);
		Assert.IsNotNull(itemsPresenter);
		Assert.AreEqual("PART_ItemsPresenter", itemsPresenter.Name);
		Assert.AreEqual(direction, itemsPresenter.FlowDirection);
		Assert.AreEqual(direction, scroll.FlowDirection);
		Assert.IsTrue(flyout.Presenter.ActualHeight <= 181);
		Assert.IsTrue(scroll.ViewportHeight > 0 && scroll.ViewportHeight <= 181);
		Assert.IsTrue(scroll.ScrollableHeight > 0);
		scroll.ChangeView(null, 40, null, true);
		await WaitUntil(() => Math.Abs(scroll.VerticalOffset - 40) <= 1);
	}

	[UITestMethod]
	public async Task Large_requested_dimensions_keep_the_frame_bounded_and_clip_overflowing_items()
	{
		using var flyout = CreateFlyout();
		flyout.Width = 1_000_000;
		flyout.MaxHeight = 180;
		flyout.IslandTemplate = Template("overflow");
		var source = new StringCollection();
		for (var index = 0; index < 50; index++)
		{
			source.Add($"Item {index}");
		}

		flyout.IslandsSource = source;
		await Open(flyout, "he-IL");
		var presenter = flyout.Presenter;
		Assert.IsTrue(presenter.ActualWidth < 1_000_000);
		Assert.AreEqual(1_000_000, flyout.Width);
		Assert.IsTrue(presenter.ActualHeight <= 181);
		Assert.IsNull(Find<ScrollViewer>(presenter));
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(presenter);
		var last = (FrameworkElement)presenter.ContainerFromIndex(source.Count - 1);
		var text = Find<TextBlock>(last);
		Assert.IsNotNull(text);
		Assert.AreEqual(FlowDirection.RightToLeft, text.FlowDirection);
		Assert.IsTrue(BoundsIn(last, host).Bottom > host.ContentBounds.Bottom);
		AssertBounds(host.ContentBounds, BoundsIn(presenter, host));
		Assert.IsInstanceOfType<RectangleGeometry>(host.Clip);
		AssertBounds(host.FrameBounds, ((RectangleGeometry)host.Clip).Rect);
	}

	[UITestMethod]
	public async Task Opening_changes_and_reusing_detached_content_preserve_layout()
	{
		var definition = new DesktopFlyoutIsland { Content = new Border { Width = 80, Height = 60 } };
		using (var first = CreateFlyout())
		{
			first.Islands.Clear(); first.Islands.Add(definition);
			first.IsTransitionAnimationEnabled = true;
			first.Show(DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
			await Task.Delay(30);
			first.Width = 280;
			await WaitUntil(() => first.IsOpen && Math.Abs(Presenter(first).ActualWidth - 280) <= 1);
		}
		using var second = CreateFlyout();
		second.Islands.Clear(); second.Islands.Add(definition);
		await Open(second);
		Assert.AreEqual(82, Presenter(second).ActualWidth, 1);
	}

	[UITestMethod]
	public async Task Switching_templates_while_open_selects_the_correct_template_per_item()
	{
		using var flyout = CreateFlyout();
		flyout.IslandsSource = new StringCollection { "First", "Second" };
		var selector = new LengthSelector { Short = Template("short"), Long = Template("long") };
		flyout.IslandTemplate = selector.Short;
		await Open(flyout);
		object? Tag(int index) => Find<TextBlock>(flyout.Presenter.ContainerFromIndex(index))?.Tag;
		for (var i = 0; i < 8; i++)
		{
			await WaitUntil(() => Equals(Tag(0), "short") && Equals(Tag(1), "short"));
			flyout.IslandTemplate = null;
			flyout.IslandTemplateSelector = selector;
			await WaitUntil(() => Equals(Tag(0), "short") && Equals(Tag(1), "long"));
			var calls = selector.Calls;
			flyout.Width = 240 + 4 * i;
			await WaitUntil(() => Math.Abs(flyout.Presenter.ActualWidth - flyout.Width) <= 1);
			Assert.AreEqual(calls, selector.Calls, "Resizing should not reselect unchanged item templates.");
			flyout.IslandTemplateSelector = null;
			flyout.IslandTemplate = selector.Short;
		}
		await WaitUntil(() => Equals(Tag(0), "short") && Equals(Tag(1), "short"));
	}

	[UITestMethod]
	[DataRow("en-US")]
	[DataRow("he-IL")]
	public async Task Live_island_edits_repeatedly_redistribute_space_without_reopening(string culture)
	{
		using var flyout = CreateFlyout();
		var first = (DesktopFlyoutIsland)flyout.Islands[0];
		var second = new DesktopFlyoutIsland();
		first.Width = first.Height = second.Width = second.Height = new GridLength(1, GridUnitType.Star);
		flyout.Width = 240;
		flyout.Height = 180;
		var openings = 0;
		flyout.TransitionStateChanged += (_, _) =>
		{
			if (flyout.TransitionState == DesktopFlyoutTransitionState.Opening)
			{
				openings++;
			}
		};
		await Open(flyout, culture);
		var presenter = flyout.Presenter;
		var host = (DesktopFlyoutLayoutPanel)VisualTreeHelper.GetParent(presenter);
		for (var cycle = 0; cycle < 16; cycle++)
		{
			var horizontal = cycle % 2 == 0;
			flyout.IslandsOrientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
			var width = 240 + cycle * 4;
			var height = 180 + cycle * 2;
			flyout.Width = width;
			flyout.Height = height;
			var replacement = new TextBlock { Text = $"Cycle {cycle}" };
			second.Content = replacement;
			flyout.Islands.Add(second);
			bool FirstFillsViewport() => presenter.ContainerFromIndex(0) is FrameworkElement item &&
				Math.Abs(item.ActualWidth - width) <= 1 && Math.Abs(item.ActualHeight - height) <= 1;

			await WaitUntil(() => replacement.IsLoaded && presenter.ContainerFromIndex(1) is FrameworkElement item &&
				Math.Abs(item.ActualWidth - (horizontal ? (width - 12) / 2 : width)) <= 1 &&
				Math.Abs(item.ActualHeight - (horizontal ? height : (height - 12) / 2)) <= 1);
			var one = BoundsIn((FrameworkElement)presenter.ContainerFromIndex(0), host);
			var two = BoundsIn((FrameworkElement)presenter.ContainerFromIndex(1), host);
			var gap = !horizontal ? two.Top - one.Bottom :
				culture == "he-IL" ? one.Left - two.Right : two.Left - one.Right;
			Assert.AreEqual(12, gap, 1, $"Spacing or order on cycle {cycle}.");

			second.Visibility = Visibility.Collapsed;
			await WaitUntil(FirstFillsViewport);
			second.Content = new Border();
			second.Visibility = Visibility.Visible;
			await WaitUntil(() => !FirstFillsViewport() && !replacement.IsLoaded);
			flyout.Islands.RemoveAt(1);
			await WaitUntil(() => presenter.Items.Count == 1 && FirstFillsViewport());
			Assert.AreEqual(DesktopFlyoutTransitionState.Open, flyout.TransitionState);
			Assert.AreEqual(1, openings);
		}
	}

	private static DesktopFlyout CreateFlyout()
	{
		var flyout = new DesktopFlyout { IsTransitionAnimationEnabled = false, IsLightDismissEnabled = false, ActivationMode = TestActivationMode };
		flyout.Islands.Add(new DesktopFlyoutIsland { Content = new Border { Width = 80, Height = 60 } });
		return flyout;
	}

	private static ItemsControl Presenter(DesktopFlyout flyout)
	{
		return (ItemsControl)typeof(DesktopFlyout).GetProperty("Presenter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(flyout)!;
	}

	private static DataTemplate Template(string tag)
	{
		return (DataTemplate)XamlReader.Load($"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{{Binding}}' Tag='{tag}' Margin='16'/></DataTemplate>");
	}

	[WinRT.GeneratedWinRTExposedType]
	private sealed partial class StringCollection : ObservableCollection<string>
	{
	}

	private sealed partial class LengthSelector : DataTemplateSelector
	{
		public int Calls { get; private set; }
		public DataTemplate Short { get; set; } = null!;
		public DataTemplate Long { get; set; } = null!;
		protected override DataTemplate SelectTemplateCore(object item, DependencyObject container)
		{
			Calls++;
			return item is string { Length: > 5 } ? Long : Short;
		}
	}

	private static T? Find<T>(DependencyObject? element) where T : DependencyObject
	{
		if (element is null)
		{
			return null;
		}

		if (element is T found)
		{
			return found;
		}

		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
		{
			if (Find<T>(VisualTreeHelper.GetChild(element, i)) is T child)
			{
				return child;
			}
		}

		return null;
	}

	private static async Task Open(DesktopFlyout flyout, string? culture = null)
	{
		var position = DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight);
		if (culture is null)
		{
			flyout.Show(position);
		}
		else
		{
			ShowWithUICulture(flyout, position, culture);
		}
		await WaitUntil(() => flyout.IsOpen);
	}

	private static async Task WaitUntil(Func<bool> predicate)
	{
		var timeout = Stopwatch.StartNew();
		while (!predicate())
		{
			Assert.IsTrue(timeout.Elapsed < TimeSpan.FromSeconds(5), "The flyout did not converge to the expected layout.");
			await Task.Delay(10);
		}
	}
}
