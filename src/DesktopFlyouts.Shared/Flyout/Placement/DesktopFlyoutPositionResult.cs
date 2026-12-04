// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System.Drawing;

namespace DesktopFlyouts;

internal readonly struct DesktopFlyoutPositionResult
{
	internal DesktopFlyoutPositionResult(Rectangle bounds, DesktopFlyoutPopupDirection transitionDirection)
	{
		Bounds = bounds;
		TransitionDirection = transitionDirection;
	}

	internal Rectangle Bounds { get; }
	internal DesktopFlyoutPopupDirection TransitionDirection { get; }
}
