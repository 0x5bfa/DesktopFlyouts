// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using DesktopFlyouts.SampleApp.Shared;

namespace DesktopFlyouts;

internal sealed class TrayIconManager : IDisposable
{
	internal static TrayIconManager Default { get; } = new();

	internal SystemTrayIcon Icon { get; private set; } = null!;
	internal MainDesktopMenuFlyout Menu { get; private set; } = null!;
	internal PlaygroundPreview? Preview { get; private set; }
	internal event EventHandler<string>? OperationFailed;
	private bool _disposed;

	private TrayIconManager() { }

	internal void Initialize(SystemTrayIcon trayIcon)
	{
		Menu = new MainDesktopMenuFlyout();
		Icon = trayIcon;
		Icon.Show();
		Icon.LeftClicked += OnLeftClick;
		Icon.RightClicked += OnRightClick;
	}

	internal PlaygroundPreview Select(DesktopFlyoutSampleKind kind, FlyoutSampleSettings? saved)
	{
		var next = new PlaygroundPreview(kind);
		try
		{
			if (saved is not null)
			{
				next.Restore(saved);
			}
		}
		catch
		{
			next.Dispose();
			throw;
		}
		Preview?.Dispose();
		Preview = next;
		return next;
	}

	private void OnLeftClick(object? sender, MouseEventReceivedEventArgs e) => Dispatch(() =>
	{
		if (Preview is not { } preview)
		{
			return;
		}

		if (preview.Flyout.TransitionState != DesktopFlyoutTransitionState.Closed)
		{
			preview.Flyout.Hide();
			return;
		}

		if (preview.Settings.Kind is DesktopFlyoutSampleKind.ControlCenter or DesktopFlyoutSampleKind.DataTemplate)
		{
			if (!preview.Show(DesktopFlyoutPosition.ForTrayIcon(Icon)))
			{
				var point = new System.Drawing.Rectangle((int)e.Point.X, (int)e.Point.Y, 0, 0);
				preview.Show(DesktopFlyoutPosition.ForAnchor(point, DesktopFlyoutAnchorSide.Above));
			}
			return;
		}
		preview.Show(preview.Settings.CreatePosition(Icon));
	});

	private void OnRightClick(object? sender, MouseEventReceivedEventArgs e) => Dispatch(() =>
	{
		if (Menu.IsOpen)
		{
			Menu.Hide();
		}
		Menu.Show(new(e.Point.X, e.Point.Y - 32));
	});

	private void Dispatch(Action action)
	{
		void Run()
		{
			if (_disposed)
			{
				return;
			}
			try
			{
				action();
			}
			catch (Exception error)
			{
				OperationFailed?.Invoke(this, error.Message);
			}
		}

#if UWP
		// Defer native tray callbacks until the current window message has returned.
		_ = Menu.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, Run);
#else
		Run();
#endif
	}

#if UWP
	internal bool TryPreTranslateMessage(nint message) =>
		Preview?.Flyout.TryPreTranslateMessage(message) == true || Menu.TryPreTranslateMessage(message);
#endif

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		Icon.LeftClicked -= OnLeftClick;
		Icon.RightClicked -= OnRightClick;
		Icon.Dispose();
		Preview?.Dispose();
		Menu.Dispose();
	}
}
