// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;

namespace DesktopFlyouts;

internal sealed class PopupAnimation
{
	internal Track Slide, Opacity;
	internal ulong Duration => Math.Max(Slide.End, Opacity.End);

	internal struct Track
	{
		internal uint Delay, Duration;
		internal double X0, Y0, X1, Y1;
		internal ulong End => (ulong)Delay + Duration;

		internal Track(uint delay, uint duration, double x0 = 0, double y0 = 0, double x1 = 1, double y1 = 1)
		{
			Delay = delay;
			Duration = duration;
			X0 = x0;
			Y0 = y0;
			X1 = x1;
			Y1 = y1;
		}

		internal double Progress(ulong elapsed)
		{
			if (elapsed >= End)
			{
				return 1;
			}

			if (elapsed <= Delay)
			{
				return 0;
			}

			double time = (double)(elapsed - Delay) / Duration;
			if (X0 == Y0 && X1 == Y1)
			{
				return time;
			}

			double low = 0, high = 1;
			for (int iteration = 0; iteration < 16; iteration++)
			{
				double t = (low + high) / 2;
				if (Coordinate(t, X0, X1) < time)
				{
					low = t;
				}
				else
				{
					high = t;
				}
			}
			return Coordinate((low + high) / 2, Y0, Y1);
		}

		private static double Coordinate(double time, double start, double end)
		{
			double remaining = 1 - time;
			return (3 * remaining * remaining * start + 3 * remaining * time * end + time * time) * time;
		}
	}

	internal static unsafe PopupAnimation Read(bool show)
	{
		var animation = new PopupAnimation
		{
			Slide = show ? new Track(0, 160, 0.1, 0.9, 0.2, 1) : new Track(0, 160, 0.4, 0, 1, 1),
			Opacity = new Track(0, 160),
		};
		HTHEME transforms = PInvoke.OpenThemeData(HWND.Null, "Animations");
		HTHEME timings = PInvoke.OpenThemeData(HWND.Null, "TimingFunction");
		try
		{
			int storyboard = show ? 56 : 57;
			const int trayTarget = 7;
			uint count, written;
			if (transforms.IsNull || timings.IsNull ||
				PInvoke.GetThemeAnimationProperty(transforms, storyboard, trayTarget, TA_PROPERTY.TAP_TRANSFORMCOUNT,
					&count, sizeof(uint), &written).Failed || written != sizeof(uint))
			{
				Debug.WriteLine("Tray animation theme unavailable. Using fallback tracks.");
				return animation;
			}

			bool slideFound = false, opacityFound = false;
			for (uint index = 0; index < count; index++)
			{
				// All transform variants fit in TA_TRANSFORM_CLIP, including its header.
				TA_TRANSFORM_CLIP data = default;
				if (PInvoke.GetThemeAnimationTransform(transforms, storyboard, trayTarget, index,
					&data.header, (uint)sizeof(TA_TRANSFORM_CLIP), &written).Failed || written < sizeof(TA_TRANSFORM))
				{
					continue;
				}
				TA_TRANSFORM transform = data.header;
				if (transform.eTransformType != TA_TRANSFORM_TYPE.TATT_TRANSLATE_2D &&
					transform.eTransformType != TA_TRANSFORM_TYPE.TATT_OPACITY)
				{
					continue;
				}

				var track = new Track(transform.dwStartTime, transform.dwDurationTime);
				if (transform.dwTimingFunctionId != 0)
				{
					TA_CUBIC_BEZIER timing = default;
					if (PInvoke.GetThemeTimingFunction(timings, unchecked((int)transform.dwTimingFunctionId),
						&timing.header, (uint)sizeof(TA_CUBIC_BEZIER), &written).Failed)
					{
						continue;
					}

					if (written >= sizeof(TA_CUBIC_BEZIER) && timing.header.eTimingFunctionType == TA_TIMINGFUNCTION_TYPE.TTFT_CUBIC_BEZIER)
					{
						track = new Track(transform.dwStartTime, transform.dwDurationTime, timing.rX0, timing.rY0, timing.rX1, timing.rY1);
					}
				}
				if (!slideFound && transform.eTransformType == TA_TRANSFORM_TYPE.TATT_TRANSLATE_2D)
				{
					animation.Slide = track;
					slideFound = true;
				}
				else if (!opacityFound && transform.eTransformType == TA_TRANSFORM_TYPE.TATT_OPACITY)
				{
					animation.Opacity = track;
					opacityFound = true;
				}
			}
			if (!slideFound && opacityFound)
			{
				animation.Slide.Delay = animation.Opacity.Delay;
				animation.Slide.Duration = animation.Opacity.Duration;
			}
			Debug.WriteLine($"Tray theme tracks: slide={slideFound}, opacity={opacityFound}");
			return animation;
		}
		finally
		{
			if (!timings.IsNull)
			{
				PInvoke.CloseThemeData(timings);
			}

			if (!transforms.IsNull)
			{
				PInvoke.CloseThemeData(transforms);
			}
		}
	}
}
