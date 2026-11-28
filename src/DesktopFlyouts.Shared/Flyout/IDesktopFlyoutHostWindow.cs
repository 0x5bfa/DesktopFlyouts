// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Drawing;
using System.Threading.Tasks;
#if UWP_CORE_WINDOW
using RectInt32 = DesktopFlyouts.CoreWindowRect;
#else
using Windows.Graphics;
#endif

#if UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
#elif WASDK
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
#endif

namespace DesktopFlyouts;

internal interface IDesktopFlyoutHostWindow : IDisposable
{
	bool IsReady { get; }
	double XamlIslandRasterizationScale { get; }
#if UWP
	bool IsHostBackdropBrushEnabled { get; }
#endif
	event EventHandler? WindowInactivated;
	event EventHandler? SystemSettingsChanged;
	#if !HAS_UNO
	event EventHandler? DisplayAreaChanged;
	#endif
	void SetContent(UIElement content);
	void PreserveActivationState();
	void RestoreActivationState();
	void MoveAndResize(RectInt32 rect, bool activate = true);
	void Maximize(Rectangle workArea, bool activate = true);
	void SetHWndRectRegion(RectInt32 rect);
	Task UpdateWindowVisibility(bool isVisible, bool activate = true);
	void SetActivationMode(DesktopFlyoutActivationMode activationMode);
	bool TryPreTranslateMessage(nint message);
	bool NavigateFocus(XamlSourceFocusNavigationReason reason = XamlSourceFocusNavigationReason.Programmatic);
}
