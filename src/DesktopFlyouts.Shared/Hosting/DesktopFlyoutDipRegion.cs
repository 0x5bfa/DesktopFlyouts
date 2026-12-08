// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

namespace DesktopFlyouts;

internal readonly struct DesktopFlyoutDipRegion
{
	internal DesktopFlyoutDipRegion(double x, double y, double width, double height)
	{
		X = x;
		Y = y;
		Width = width;
		Height = height;
	}

	internal double X { get; }
	internal double Y { get; }
	internal double Width { get; }
	internal double Height { get; }
}
