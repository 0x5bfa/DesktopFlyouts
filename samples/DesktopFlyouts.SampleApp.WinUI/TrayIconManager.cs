// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using DesktopFlyouts.SampleApp.Shared;
using Windows.Foundation;

namespace DesktopFlyouts;

internal partial class TrayIconManager : IDisposable
{
	private static readonly Lazy<TrayIconManager> _default = new(() => new TrayIconManager());
	internal static TrayIconManager Default => _default.Value;

	internal SystemTrayIcon? SystemTrayIcon { get; set; }
	internal DesktopFlyout? Flyout { get; set; }
	internal DesktopMenuFlyout? DesktopMenuFlyout { get; set; }
	internal DesktopFlyoutSampleKind SelectedFlyoutExample { get; private set; } = DesktopFlyoutSampleKind.StartMenu;

	private int _notificationSeverity;
	private bool _disposed;

	private TrayIconManager() { }

	internal void Initialize(SystemTrayIcon trayIcon)
	{
		Flyout = CreateFlyout(SelectedFlyoutExample);
		DesktopMenuFlyout = new MainDesktopMenuFlyout();

		SystemTrayIcon = trayIcon;
		SystemTrayIcon.Show();
		SystemTrayIcon.LeftClicked += SystemTrayIcon_LeftClicked;
		SystemTrayIcon.RightClicked += SystemTrayIcon_RightClicked;
	}

	internal void SwitchFlyout(DesktopFlyoutSampleKind example, FlyoutSampleSettings settings)
	{
		if (_disposed || (Flyout is not null && SelectedFlyoutExample == example))
		{
			return;
		}

		var oldFlyout = Flyout;
		var newFlyout = CreateFlyout(example);
		if (newFlyout is ControlCenter)
		{
			settings.Apply(newFlyout);
		}

		Flyout = newFlyout;
		SelectedFlyoutExample = example;
		oldFlyout?.Dispose();
	}

	internal void UpdateSettings(FlyoutSampleSettings settings)
	{
		if (Flyout is ControlCenter controlCenter)
		{
			settings.Apply(controlCenter);
		}
	}

	private DesktopFlyout CreateFlyout(DesktopFlyoutSampleKind example)
	{
		DesktopFlyout content = example switch
		{
			DesktopFlyoutSampleKind.AppNotification => new AppNotification(_notificationSeverity),
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => new DesktopSwitchIndicator(),
			DesktopFlyoutSampleKind.NotificationCenter => new NotificationCenter(),
			DesktopFlyoutSampleKind.StartMenu => new StartMenu(),
			DesktopFlyoutSampleKind.Widgets => new Widgets(),
			DesktopFlyoutSampleKind.DataTemplate => new DataTemplateFlyout(),
			_ => new ControlCenter(),
		};

		content.IsLightDismissEnabled = example is not (DesktopFlyoutSampleKind.AppNotification or DesktopFlyoutSampleKind.DataTemplate or DesktopFlyoutSampleKind.DesktopSwitchIndicator);
		content.ActivationMode = example switch
		{
			DesktopFlyoutSampleKind.AppNotification => DesktopFlyoutActivationMode.NoActivateOnOpen,
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => DesktopFlyoutActivationMode.NeverActivate,
			_ => DesktopFlyoutActivationMode.Activate,
		};
		content.IsSwipeToDismissEnabled = example is DesktopFlyoutSampleKind.AppNotification;
		content.AutoCloseDelay = example is DesktopFlyoutSampleKind.DesktopSwitchIndicator ? TimeSpan.FromSeconds(1.5) : TimeSpan.Zero;
		return content;
	}

	internal void ToggleFlyout(DesktopFlyoutPosition? position = null)
	{
		if (Flyout is null)
		{
			return;
		}

		if (Flyout.TransitionState is
			DesktopFlyoutTransitionState.Open or
			DesktopFlyoutTransitionState.Opening or
			DesktopFlyoutTransitionState.Closing)
		{
			Flyout.Hide();
		}
		else
		{
			Flyout.Show(position ?? DesktopFlyoutPosition.InWorkArea(DesktopFlyoutWorkAreaPosition.BottomRight));
		}
	}

	private void SystemTrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		if (Flyout is null)
		{
			return;
		}

		if (Flyout.TransitionState is
			DesktopFlyoutTransitionState.Open or
			DesktopFlyoutTransitionState.Opening or
			DesktopFlyoutTransitionState.Closing)
		{
			Flyout.Hide();
		}
		else if (SelectedFlyoutExample is DesktopFlyoutSampleKind.StartMenu or DesktopFlyoutSampleKind.DesktopSwitchIndicator
			or DesktopFlyoutSampleKind.NotificationCenter or DesktopFlyoutSampleKind.Widgets)
		{
			Flyout.Show(FlyoutSampleConfiguration.For(SelectedFlyoutExample).CreatePosition());
		}
		else if (SystemTrayIcon?.TryGetBounds(out _) == true)
		{
			Flyout.Show(DesktopFlyoutPosition.ForTrayIcon(SystemTrayIcon));
		}
		else
		{
			var anchor = new System.Drawing.Rectangle((int)e.Point.X, (int)e.Point.Y, 0, 0);
			Flyout.Show(DesktopFlyoutPosition.ForAnchor(anchor, DesktopFlyoutAnchorSide.Above));
		}
	}

	private void SystemTrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		if (DesktopMenuFlyout is null)
		{
			return;
		}

		if (DesktopMenuFlyout.IsOpen)
		{
			DesktopMenuFlyout.Hide();
		}

		DesktopMenuFlyout.Show(new(e.Point.X, e.Point.Y - 32));
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;

		SystemTrayIcon?.LeftClicked -= SystemTrayIcon_LeftClicked;
		SystemTrayIcon?.RightClicked -= SystemTrayIcon_RightClicked;
		SystemTrayIcon?.Dispose();
		Flyout?.Dispose();
		DesktopMenuFlyout?.Dispose();

		SystemTrayIcon = null;
		Flyout = null;
		DesktopMenuFlyout = null;

		GC.SuppressFinalize(this);
	}

	internal void SetNotificationSeverity(int severity)
	{
		_notificationSeverity = severity;
		if (Flyout is AppNotification notification)
		{
			notification.SetSeverity(severity);
		}
	}

	internal void UpdateTransferQueue(bool clearCompleted)
	{
		if (Flyout is DataTemplateFlyout queue)
		{
			queue.UpdateQueue(clearCompleted);
		}
	}
}
