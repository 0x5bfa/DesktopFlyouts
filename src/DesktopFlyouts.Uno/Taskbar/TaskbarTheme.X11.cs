// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

// Detects the desktop theme via D-Bus org.freedesktop.portal.Settings.
// https://flatpak.github.io/xdg-desktop-portal/docs/doc-org.freedesktop.portal.Settings.html

using Tmds.DBus.Protocol;
using DesktopFlyouts.DBus;

namespace DesktopFlyouts;

internal static class TaskbarTheme
{
	private const string Service = "org.freedesktop.portal.Desktop";
	private const string ObjectPath = "/org/freedesktop/portal/desktop";

	private static bool? _isLight;
	private static readonly object _lock = new();
	private static bool _initialized;

	internal static bool IsLight()
	{
		ThrowHelper.ThrowIfNotLinux();

		if (!_initialized)
		{
			_ = InitializeAsync().ConfigureAwait(false);
		}

		lock (_lock)
		{
			return _isLight ?? false;
		}
	}

	private static async Task InitializeAsync()
	{
		try
		{
			var sessionAddress = DBusAddress.Session;
			if (sessionAddress is null)
			{
				return;
			}

			var connection = new DBusConnection(sessionAddress);
			await connection.ConnectAsync();

			var desktopService = new DBusService(connection, Service);
			var settings = desktopService.CreateSettings(ObjectPath);

			var version = await settings.GetVersionAsync();
			if (version < 2)
			{
				return;
			}

			var result = await settings.ReadOneAsync("org.freedesktop.appearance", "color-scheme");
			var colorScheme = result.GetUInt32();
			// 0 = no preference, 1 = dark, 2 = light
			lock (_lock)
			{
				_isLight = colorScheme != 1;
				_initialized = true;
			}

			_ = settings.WatchSettingChangedAsync(tuple =>
			{
				if (tuple is { Namespace: "org.freedesktop.appearance", Key: "color-scheme" })
				{
					lock (_lock)
					{
						_isLight = tuple.Value.GetUInt32() != 1;
					}
				}
			});
		}
		catch
		{
			// D-Bus not available or portal not present; fall back to default (dark).
			lock (_lock)
			{
				_isLight = false;
				_initialized = true;
			}
		}
	}
}
