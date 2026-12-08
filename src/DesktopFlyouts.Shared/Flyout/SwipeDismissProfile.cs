// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

namespace DesktopFlyouts;

internal enum SwipeDismissRestore
{
	Slide,
	Linear,
	Rebound,
}

internal readonly record struct SwipeDismissProfile(
	double ThresholdRatio, double ThresholdOpacity, double? ExitPadding, SwipeDismissRestore Restore)
{
	internal static SwipeDismissProfile Default { get; } = new(0.5, 0.99, null, SwipeDismissRestore.Slide);

	internal static SwipeDismissProfile ForWindowsBuild(int build)
	{
		return build switch
		{
			>= 10240 and < 17763 => new(0.2, 0.5, 35, SwipeDismissRestore.Linear),
			>= 17763 and < 22000 => new(0.2, 0.5, 35, SwipeDismissRestore.Rebound),
			_ => Default,
		};
	}

	internal double GetEndOffset(double closedOffset, double size)
	{
		if (closedOffset == 0 || ExitPadding is not double padding)
		{
			return closedOffset;
		}

		return Math.CopySign(Math.Max(Math.Abs(closedOffset), size + padding), closedOffset);
	}

	internal double GetThreshold(double configuredThreshold, double size, double endOffset)
	{
		var threshold = double.IsFinite(configuredThreshold) ? configuredThreshold : size * ThresholdRatio;
		return Math.Max(1, Math.Min(threshold, Math.Abs(endOffset)));
	}

	internal TimeSpan GetRestoreDuration(double offset, bool isVertical)
	{
		return Restore switch
		{
			SwipeDismissRestore.Linear => GetLinearDuration(offset, 0),
			SwipeDismissRestore.Rebound => TimeSpan.FromMilliseconds(210),
			_ => TimeSpan.FromMilliseconds(isVertical ? 267 : 167),
		};
	}

	internal static double ClampOffset(double translation, double endOffset)
	{
		return Math.Clamp(translation, Math.Min(0, endOffset), Math.Max(0, endOffset));
	}

	internal static TimeSpan GetLinearDuration(double from, double to)
	{
		// One DIP takes 0.4 ms, quantized to 0.1 ms timeline ticks.
		var ticks = Math.Abs((long)(to * 4) - (long)(from * 4)) * 1000;
		return TimeSpan.FromTicks(Math.Max(TimeSpan.TicksPerMillisecond, ticks));
	}
}
