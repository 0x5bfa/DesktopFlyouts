// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if !HAS_UNO

using Microsoft.Win32;

namespace DesktopFlyouts;

internal static class TaskbarTheme
{
	private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

	internal static bool IsLight()
	{
		using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
		var value = key?.GetValue("SystemUsesLightTheme");
		return value is int v && v != 0;
	}

	internal static bool UsesAccentColor()
	{
		using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
		var value = key?.GetValue("ColorPrevalence");
		return value is int v && v != 0;
	}

#if UWP
	internal static bool IsTransparencyEnabled()
	{
		using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
		return key?.GetValue("EnableTransparency") is not 0;
	}
#endif
}
#endif
