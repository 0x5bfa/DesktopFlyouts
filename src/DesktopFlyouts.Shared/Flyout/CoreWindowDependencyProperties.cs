// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP_CORE_WINDOW
using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace DesktopFlyouts;

public partial class DesktopFlyout
{
	public static readonly DependencyProperty IsOpenProperty = Register(nameof(IsOpen), typeof(bool), false);
	public bool IsOpen { get => (bool)GetValue(IsOpenProperty); private set => SetValue(IsOpenProperty, value); }

	public static readonly DependencyProperty IsTransitionAnimationEnabledProperty = Register(nameof(IsTransitionAnimationEnabled), typeof(bool), true);
	public bool IsTransitionAnimationEnabled { get => (bool)GetValue(IsTransitionAnimationEnabledProperty); set => SetValue(IsTransitionAnimationEnabledProperty, value); }

	public static readonly DependencyProperty IsSwipeToDismissEnabledProperty = Register(nameof(IsSwipeToDismissEnabled), typeof(bool), false,
		(d, e) => ((DesktopFlyout)d).OnIsSwipeToDismissEnabledPropertyChanged(e));
	public bool IsSwipeToDismissEnabled { get => (bool)GetValue(IsSwipeToDismissEnabledProperty); set => SetValue(IsSwipeToDismissEnabledProperty, value); }

	public static readonly DependencyProperty SwipeDismissThresholdProperty = Register(nameof(SwipeDismissThreshold), typeof(double), 80D);
	public double SwipeDismissThreshold { get => (double)GetValue(SwipeDismissThresholdProperty); set => SetValue(SwipeDismissThresholdProperty, value); }

	public static readonly DependencyProperty IsLightDismissEnabledProperty = Register(nameof(IsLightDismissEnabled), typeof(bool), true);
	public bool IsLightDismissEnabled { get => (bool)GetValue(IsLightDismissEnabledProperty); set => SetValue(IsLightDismissEnabledProperty, value); }

	public static readonly DependencyProperty ActivationModeProperty = Register(nameof(ActivationMode), typeof(DesktopFlyoutActivationMode), DesktopFlyoutActivationMode.Activate,
		(d, e) => ((DesktopFlyout)d).OnActivationModePropertyChanged(e));
	public DesktopFlyoutActivationMode ActivationMode { get => (DesktopFlyoutActivationMode)GetValue(ActivationModeProperty); set => SetValue(ActivationModeProperty, value); }

	public static readonly DependencyProperty AutoCloseDelayProperty = Register(nameof(AutoCloseDelay), typeof(TimeSpan), TimeSpan.Zero,
		(d, e) => ((DesktopFlyout)d).OnAutoCloseDelayPropertyChanged(e));
	public TimeSpan AutoCloseDelay { get => (TimeSpan)GetValue(AutoCloseDelayProperty); set => SetValue(AutoCloseDelayProperty, value); }

	public static readonly DependencyProperty IslandsSourceProperty = Register(nameof(IslandsSource), typeof(object), null,
		(d, e) => ((DesktopFlyout)d).OnIslandsSourcePropertyChanged(e));
	public object? IslandsSource { get => GetValue(IslandsSourceProperty); set => SetValue(IslandsSourceProperty, value); }

	public static readonly DependencyProperty IslandTemplateProperty = Register(nameof(IslandTemplate), typeof(DataTemplate), null,
		(d, e) => ((DesktopFlyout)d).OnIslandTemplatePropertyChanged(e));
	public DataTemplate? IslandTemplate { get => (DataTemplate?)GetValue(IslandTemplateProperty); set => SetValue(IslandTemplateProperty, value); }

	public static readonly DependencyProperty IslandTemplateSelectorProperty = Register(nameof(IslandTemplateSelector), typeof(DataTemplateSelector), null,
		(d, e) => ((DesktopFlyout)d).OnIslandTemplateSelectorPropertyChanged(e));
	public DataTemplateSelector? IslandTemplateSelector { get => (DataTemplateSelector?)GetValue(IslandTemplateSelectorProperty); set => SetValue(IslandTemplateSelectorProperty, value); }

	public static readonly DependencyProperty IslandsOrientationProperty = Register(nameof(IslandsOrientation), typeof(Orientation), Orientation.Vertical,
		(d, e) => ((DesktopFlyout)d).OnIslandsOrientationPropertyChanged(e));
	public Orientation IslandsOrientation { get => (Orientation)GetValue(IslandsOrientationProperty); set => SetValue(IslandsOrientationProperty, value); }

	public static readonly DependencyProperty WidthProperty = Register(nameof(Width), typeof(double), double.NaN,
		(d, e) => ((DesktopFlyout)d).OnWidthPropertyChanged(e));
	public double Width { get => (double)GetValue(WidthProperty); set => SetValue(WidthProperty, value); }

	public static readonly DependencyProperty HeightProperty = Register(nameof(Height), typeof(double), double.NaN,
		(d, e) => ((DesktopFlyout)d).OnHeightPropertyChanged(e));
	public double Height { get => (double)GetValue(HeightProperty); set => SetValue(HeightProperty, value); }

	public static readonly DependencyProperty MinWidthProperty = Register(nameof(MinWidth), typeof(double), 0D,
		(d, e) => ((DesktopFlyout)d).OnMinWidthPropertyChanged(e));
	public double MinWidth { get => (double)GetValue(MinWidthProperty); set => SetValue(MinWidthProperty, value); }

	public static readonly DependencyProperty MinHeightProperty = Register(nameof(MinHeight), typeof(double), 0D,
		(d, e) => ((DesktopFlyout)d).OnMinHeightPropertyChanged(e));
	public double MinHeight { get => (double)GetValue(MinHeightProperty); set => SetValue(MinHeightProperty, value); }

	public static readonly DependencyProperty MaxWidthProperty = Register(nameof(MaxWidth), typeof(double), double.PositiveInfinity,
		(d, e) => ((DesktopFlyout)d).OnMaxWidthPropertyChanged(e));
	public double MaxWidth { get => (double)GetValue(MaxWidthProperty); set => SetValue(MaxWidthProperty, value); }

	public static readonly DependencyProperty MaxHeightProperty = Register(nameof(MaxHeight), typeof(double), double.PositiveInfinity,
		(d, e) => ((DesktopFlyout)d).OnMaxHeightPropertyChanged(e));
	public double MaxHeight { get => (double)GetValue(MaxHeightProperty); set => SetValue(MaxHeightProperty, value); }

	public static readonly DependencyProperty HorizontalAlignmentProperty = Register(nameof(HorizontalAlignment), typeof(HorizontalAlignment), HorizontalAlignment.Left,
		(d, e) => ((DesktopFlyout)d).OnHorizontalAlignmentPropertyChanged(e));
	public HorizontalAlignment HorizontalAlignment { get => (HorizontalAlignment)GetValue(HorizontalAlignmentProperty); set => SetValue(HorizontalAlignmentProperty, value); }

	public static readonly DependencyProperty VerticalAlignmentProperty = Register(nameof(VerticalAlignment), typeof(VerticalAlignment), VerticalAlignment.Top,
		(d, e) => ((DesktopFlyout)d).OnVerticalAlignmentPropertyChanged(e));
	public VerticalAlignment VerticalAlignment { get => (VerticalAlignment)GetValue(VerticalAlignmentProperty); set => SetValue(VerticalAlignmentProperty, value); }

	private static DependencyProperty Register(string name, Type type, object? defaultValue, PropertyChangedCallback? changed = null)
	{
		return DependencyProperty.Register(name, type, typeof(DesktopFlyout), new PropertyMetadata(defaultValue, changed));
	}

	partial void OnActivationModePropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnAutoCloseDelayPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnIsSwipeToDismissEnabledPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnIslandsSourcePropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnIslandTemplatePropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnIslandTemplateSelectorPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnIslandsOrientationPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnWidthPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnHeightPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnMinWidthPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnMinHeightPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnMaxWidthPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnMaxHeightPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnHorizontalAlignmentPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnVerticalAlignmentPropertyChanged(DependencyPropertyChangedEventArgs e);
}

public partial class DesktopFlyoutIsland
{
	public static readonly DependencyProperty ContentProperty = Register(nameof(Content), typeof(object), null, OnIslandPropertyValueChanged);
	public object? Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value); }

	public static readonly DependencyProperty ContentTemplateProperty = Register(nameof(ContentTemplate), typeof(DataTemplate), null, OnIslandPropertyValueChanged);
	public DataTemplate? ContentTemplate { get => (DataTemplate?)GetValue(ContentTemplateProperty); set => SetValue(ContentTemplateProperty, value); }

	public static readonly DependencyProperty VisibilityProperty = Register(nameof(Visibility), typeof(Visibility), Visibility.Visible, OnIslandPropertyValueChanged);
	public Visibility Visibility { get => (Visibility)GetValue(VisibilityProperty); set => SetValue(VisibilityProperty, value); }

	public static readonly DependencyProperty WidthProperty = Register(nameof(Width), typeof(GridLength), GridLength.Auto, OnIslandPropertyValueChanged);
	public GridLength Width { get => (GridLength)GetValue(WidthProperty); set => SetValue(WidthProperty, value); }

	public static readonly DependencyProperty HeightProperty = Register(nameof(Height), typeof(GridLength), GridLength.Auto, OnIslandPropertyValueChanged);
	public GridLength Height { get => (GridLength)GetValue(HeightProperty); set => SetValue(HeightProperty, value); }

	private static DependencyProperty Register(string name, Type type, object? defaultValue, PropertyChangedCallback changed)
	{
		return DependencyProperty.Register(name, type, typeof(DesktopFlyoutIsland), new PropertyMetadata(defaultValue, changed));
	}

	private static void OnIslandPropertyValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var island = (DesktopFlyoutIsland)d;
		if (e.Property == ContentProperty) island.OnContentPropertyChanged(e);
		else if (e.Property == ContentTemplateProperty) island.OnContentTemplatePropertyChanged(e);
		else if (e.Property == VisibilityProperty) island.OnVisibilityPropertyChanged(e);
		else if (e.Property == WidthProperty) island.OnWidthPropertyChanged(e);
		else if (e.Property == HeightProperty) island.OnHeightPropertyChanged(e);
	}

	partial void OnContentPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnContentTemplatePropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnVisibilityPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnWidthPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnHeightPropertyChanged(DependencyPropertyChangedEventArgs e);
}

public partial class DesktopFlyoutIslandsPanel
{
	public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(
		nameof(Orientation), typeof(Orientation), typeof(DesktopFlyoutIslandsPanel), new PropertyMetadata(Orientation.Vertical, Changed));
	public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

	public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
		nameof(Spacing), typeof(double), typeof(DesktopFlyoutIslandsPanel), new PropertyMetadata(0D, Changed));
	public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

	private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var panel = (DesktopFlyoutIslandsPanel)d;
		if (e.Property == OrientationProperty) panel.OnOrientationPropertyChanged(e);
		else panel.OnSpacingPropertyChanged(e);
	}
	partial void OnOrientationPropertyChanged(DependencyPropertyChangedEventArgs e);
	partial void OnSpacingPropertyChanged(DependencyPropertyChangedEventArgs e);
}
#endif
