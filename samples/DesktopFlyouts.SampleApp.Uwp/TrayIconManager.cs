// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using DesktopFlyouts.SampleApp.Shared;

namespace DesktopFlyouts;

internal sealed class TrayIconManager
{
	internal static TrayIconManager Default { get; } = new();

	internal SystemTrayIcon? SystemTrayIcon { get; private set; }
	internal event EventHandler<string>? OperationFailed;

	private SampleFlyoutWindow<DesktopFlyout>? _flyout;
	private SampleFlyoutWindow<DesktopMenuFlyout>? _menu;
	private DesktopFlyoutSampleKind _selectedExample;
	private Task _operations = Task.CompletedTask;
	private int _notificationSeverity;
	private bool _closing;

	private TrayIconManager() { }

	[SupportedOSPlatform("windows10.0.17763")]
	internal void Initialize(SystemTrayIcon trayIcon)
	{
		SystemTrayIcon = trayIcon;
		trayIcon.LeftClicked += TrayIcon_LeftClicked;
		trayIcon.RightClicked += TrayIcon_RightClicked;
		trayIcon.Show();

		QueueOperation(async () => _menu = await SampleFlyoutWindow<DesktopMenuFlyout>.CreateAsync(() => new MainDesktopMenuFlyout()));
	}

	internal void SwitchFlyout(DesktopFlyoutSampleKind example, FlyoutSampleSettings settings)
	{
		QueueOperation(async () =>
		{
			if (_flyout is not null && _selectedExample == example)
			{
				if (example is DesktopFlyoutSampleKind.ControlCenter)
				{
					await _flyout.InvokeAsync(settings.Apply);
				}

				return;
			}

			var old = _flyout;
			_flyout = null;
			if (old is not null)
			{
				await old.DisposeAsync();
			}

			_flyout = await SampleFlyoutWindow<DesktopFlyout>.CreateAsync(() =>
			{
				var flyout = CreateFlyout(example);
				if (example is DesktopFlyoutSampleKind.ControlCenter)
				{
					settings.Apply(flyout);
				}

				return flyout;
			});
			_selectedExample = example;
		});
	}

	internal void UpdateSettings(FlyoutSampleSettings settings)
	{
		QueueOperation(async () =>
		{
			if (_flyout is not null && _selectedExample is DesktopFlyoutSampleKind.ControlCenter)
			{
				await _flyout.InvokeAsync(settings.Apply);
			}
		});
	}

	internal void ToggleFlyout(DesktopFlyoutPosition position)
	{
		QueueOperation(async () =>
		{
			if (_flyout is not null)
			{
				await _flyout.InvokeAsync(flyout => Toggle(flyout, position));
			}
		});
	}

    [SupportedOSPlatform("windows10.0.17763")]
    internal bool TryPreTranslateMessage(nint message)
    {
        return (_flyout?.TryPreTranslateMessage(message) ?? false) ||
        (_menu?.TryPreTranslateMessage(message) ?? false);
    }

	internal static void Toggle(DesktopFlyout flyout, DesktopFlyoutPosition position)
	{
		if (flyout.TransitionState is not DesktopFlyoutTransitionState.Closed)
		{
			flyout.Hide();
		}
		else
		{
			flyout.Show(position);
		}
	}

	private void TrayIcon_LeftClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		var position = SystemTrayIcon?.TryGetBounds(out _) == true
			? DesktopFlyoutPosition.ForTrayIcon(SystemTrayIcon)
			: DesktopFlyoutPosition.ForAnchor(
				new System.Drawing.Rectangle(e.Point, System.Drawing.Size.Empty), DesktopFlyoutAnchorSide.Above);
		QueueOperation(async () =>
		{
			if (_flyout is not null)
			{
				var requestedPosition = _selectedExample is DesktopFlyoutSampleKind.StartMenu or DesktopFlyoutSampleKind.DesktopSwitchIndicator
					or DesktopFlyoutSampleKind.AppNotification or DesktopFlyoutSampleKind.NotificationCenter or DesktopFlyoutSampleKind.Widgets
					? FlyoutSampleConfiguration.For(_selectedExample).CreatePosition() : position;
				await _flyout.InvokeAsync(flyout => Toggle(flyout, requestedPosition));
			}
		});
	}

	[SupportedOSPlatform("windows10.0.17763")]
	private void TrayIcon_RightClicked(object? sender, MouseEventReceivedEventArgs e)
	{
		var point = new System.Drawing.Point(e.Point.X, e.Point.Y - 32);
		QueueOperation(async () =>
		{
			if (_menu is not null)
			{
				await _menu.InvokeAsync(menu =>
				{
					if (menu.IsOpen)
					{
						menu.Hide();
					}

					menu.Show(point);
				});
			}
		});
	}

	private void QueueOperation(Func<Task> operation)
	{
		if (!_closing)
		{
			_operations = RunOperationAsync(_operations, operation);
		}
	}

	private async Task RunOperationAsync(Task previous, Func<Task> operation)
	{
		await previous;
		if (_closing)
		{
			return;
		}

		try
		{
			await operation();
		}
		catch (Exception exception)
		{
			OperationFailed?.Invoke(this, exception.Message);
		}
	}

	[SupportedOSPlatform("windows10.0.17763")]
	internal async Task ShutdownAsync()
	{
		_closing = true;
		if (SystemTrayIcon is not null)
		{
			SystemTrayIcon.LeftClicked -= TrayIcon_LeftClicked;
			SystemTrayIcon.RightClicked -= TrayIcon_RightClicked;
			SystemTrayIcon.Dispose();
			SystemTrayIcon = null;
		}

		await _operations;
		try
		{
			if (_flyout is not null)
			{
				await _flyout.DisposeAsync();
			}
		}
		finally
		{
			if (_menu is not null)
			{
				await _menu.DisposeAsync();
			}

			_flyout = null;
			_menu = null;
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
			// Avoid the NeverActivate input hooks for this sample on UWP.
			DesktopFlyoutSampleKind.DesktopSwitchIndicator => DesktopFlyoutActivationMode.NoActivateOnOpen,
			_ => DesktopFlyoutActivationMode.Activate,
		};
		if (example is DesktopFlyoutSampleKind.DesktopSwitchIndicator)
		{
			content.AutoCloseDelay = TimeSpan.FromSeconds(1.5);
		}
		return content;
	}

	internal void SetNotificationSeverity(int severity)
	{
		QueueOperation(async () =>
		{
			_notificationSeverity = severity;
			if (_flyout is not null && _selectedExample == DesktopFlyoutSampleKind.AppNotification)
			{
				await _flyout.InvokeAsync(flyout => ((AppNotification)flyout).SetSeverity(severity));
			}
		});
	}

	internal void UpdateTransferQueue(bool clearCompleted)
	{
		QueueOperation(async () =>
		{
			if (_flyout is not null && _selectedExample == DesktopFlyoutSampleKind.DataTemplate)
			{
				await _flyout.InvokeAsync(flyout => ((DataTemplateFlyout)flyout).UpdateQueue(clearCompleted));
			}
		});
	}
}
