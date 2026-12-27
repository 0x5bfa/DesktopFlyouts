// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using Windows.Foundation;

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
#endif

namespace DesktopFlyouts;

/// <summary>Measures against the work area and arranges the presenter in host coordinates.</summary>
internal sealed partial class DesktopFlyoutLayoutPanel(DesktopFlyoutPresenter flyout) : Panel
{
	private Size _availableSize;

	// Both rectangles are relative to the host in DIPs. Only the frame includes the shadow.
	internal Rect FrameBounds { get; private set; }
	internal Rect ContentBounds { get; private set; }

	internal void AttachContent()
	{
		if (VisualTreeHelper.GetParent(flyout) is not null)
		{
			throw new InvalidOperationException("The flyout already has a visual parent.");
		}
		Children.Add(flyout);
	}

	internal void DetachContent()
	{
		Children.Clear();
	}

	internal void SetPlacement(DesktopFlyoutHostLayout layout)
	{
		var frame = layout.DipRegion;
		var content = layout.DipContent;
		var frameBounds = new Rect(frame.X, frame.Y, frame.Width, frame.Height);
		if (FrameBounds != frameBounds)
		{
			FrameBounds = frameBounds;
			Clip = new RectangleGeometry { Rect = frameBounds };
		}
		ContentBounds = new(content.X, content.Y, content.Width, content.Height);
		InvalidateArrange();
	}

	internal void MeasureFlyout(Size workArea)
	{
		_availableSize = workArea;
		InvalidateMeasure();
		Measure(workArea);
	}

	protected override Size MeasureOverride(Size availableSize)
	{
		flyout.SetViewportLimit(_availableSize);
		flyout.Measure(_availableSize);
		var width = DesktopFlyoutSizeResolver.ResolveLength(_availableSize.Width, flyout.DesiredSize.Width,
			double.IsNaN(flyout.Width) && flyout.HorizontalAlignment is HorizontalAlignment.Stretch,
			flyout.MinWidth, flyout.MaxWidth, flyout.Margin.Left + flyout.Margin.Right);
		var height = DesktopFlyoutSizeResolver.ResolveLength(_availableSize.Height, flyout.DesiredSize.Height,
			double.IsNaN(flyout.Height) && flyout.VerticalAlignment is VerticalAlignment.Stretch,
			flyout.MinHeight, flyout.MaxHeight, flyout.Margin.Top + flyout.Margin.Bottom);
		return new(width, height);
	}

	protected override Size ArrangeOverride(Size finalSize)
	{
		flyout.Arrange(ContentBounds);
		return finalSize;
	}
}
