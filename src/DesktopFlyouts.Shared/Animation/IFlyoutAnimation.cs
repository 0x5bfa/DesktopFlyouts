// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;

namespace DesktopFlyouts;

internal interface IFlyoutAnimation : IDisposable
{
	event EventHandler? Completed;
	void Start();
}
