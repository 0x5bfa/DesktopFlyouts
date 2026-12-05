// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Diagnostics;
using System.Numerics;

namespace DesktopFlyouts;

internal sealed class CoreWindowHwndSlideAnimation : IFlyoutAnimation
{
	private readonly CoreWindowHostWindow _host;
	private readonly Stopwatch _clock = new();
	private readonly TimeSpan _duration;
	private readonly Vector2 _controlPoint1, _controlPoint2;
	private readonly Action<double> _applyProgress;
	private bool _started, _disposed;

	internal CoreWindowHwndSlideAnimation(CoreWindowHostWindow host, TimeSpan duration,
		Vector2 controlPoint1, Vector2 controlPoint2, Action<double> applyProgress)
	{
		_host = host;
		_duration = duration;
		_controlPoint1 = controlPoint1;
		_controlPoint2 = controlPoint2;
		_applyProgress = applyProgress;
	}

	public event EventHandler? Completed;

	public void Start()
	{
		if (_disposed || _started) return;
		_started = true;
		if (!_host.TryStartSlideTimer(OnTick))
		{
			Complete();
			return;
		}
		_clock.Start();
	}

	private void OnTick()
	{
		if (_disposed) return;
		var progress = _clock.Elapsed.TotalMilliseconds / _duration.TotalMilliseconds;
		if (progress < 1)
		{
			_applyProgress(Ease(progress));
			return;
		}

		_host.StopSlideTimer();
		_clock.Stop();
		Complete();
	}

	private void Complete()
	{
		_applyProgress(1);
		if (!_disposed) Completed?.Invoke(this, EventArgs.Empty);
	}

	private double Ease(double progress)
	{
		// Find the point on the composition easing curve whose X coordinate is elapsed time.
		double low = 0, high = 1;
		for (var iteration = 0; iteration < 14; iteration++)
		{
			var t = (low + high) / 2;
			if (Cubic(t, _controlPoint1.X, _controlPoint2.X) < progress)
				low = t;
			else
				high = t;
		}

		return Cubic((low + high) / 2, _controlPoint1.Y, _controlPoint2.Y);
	}

	private static double Cubic(double t, double first, double second)
	{
		var rest = 1 - t;
		return 3 * rest * rest * t * first + 3 * rest * t * t * second + t * t * t;
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;
		if (_clock.IsRunning) _host.StopSlideTimer();
	}
}
