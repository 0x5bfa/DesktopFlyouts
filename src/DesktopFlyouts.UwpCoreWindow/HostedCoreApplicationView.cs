// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.Runtime.InteropServices;
using Windows.ApplicationModel.Core;
using Windows.UI.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using static DesktopFlyouts.CoreWindowNative;

namespace DesktopFlyouts;

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class HostedCoreApplicationView : IHostedCoreApplicationView, IHostedCoreApplicationView2, ICustomQueryInterface, IDisposable
{
	private CoreWindow? _core;
	private CoreApplicationView? _system;

	internal HostedCoreApplicationView(CoreWindow core, CoreApplicationView? system)
	{
		_core = core;
		_system = system;
	}

	public void Dispose()
	{
		_core = null;
		_system = null;
	}

	internal IntPtr GetViewInterface()
	{
		return Marshal.GetComInterfaceForObject(this, typeof(IHostedCoreApplicationView), CustomQueryInterfaceMode.Ignore);
	}

	public CustomQueryInterfaceResult GetInterface(ref Guid iid, out IntPtr value)
	{
		value = IntPtr.Zero;
		if (iid == new Guid("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90"))
		{
			value = GetViewInterface();
			return CustomQueryInterfaceResult.Handled;
		}
		if (iid == typeof(IHostedCoreApplicationView).GUID || iid == typeof(IHostedCoreApplicationView2).GUID ||
			iid == new Guid("00000000-0000-0000-C000-000000000046") || iid == new Guid("00000003-0000-0000-C000-000000000046"))
		{
			return CustomQueryInterfaceResult.NotHandled;
		}
		if (_system is null) return CustomQueryInterfaceResult.NotHandled;
		IntPtr unknown = Marshal.GetIUnknownForObject(_system);
		try
		{
			return Marshal.QueryInterface(unknown, ref iid, out value) >= 0
				? CustomQueryInterfaceResult.Handled : CustomQueryInterfaceResult.NotHandled;
		}
		finally { Marshal.Release(unknown); }
	}

	public int GetIids(out uint count, out Guid[] values) { count = 0; values = Array.Empty<Guid>(); return 0; }
	public int GetRuntimeClassName(out string? name) { name = null; return 0; }
	public int GetTrustLevel(out int trust) { trust = 0; return 0; }
	public int GetCoreWindow(out object core)
	{
		if (_core is null)
		{
			core = null!;
			return HRESULT.E_POINTER.Value;
		}
		core = _core;
		return 0;
	}
	public int AddActivated(object handler, out long token) { token = 1; return 0; }
	public int RemoveActivated(long token)
	{
		return 0;
	}

	public int GetIsMain(out byte value) { value = 1; return 0; }
	public int GetIsHosted(out byte value) { value = 0; return 0; }
	public int GetDispatcher(out object dispatcher)
	{
		if (_core is null)
		{
			dispatcher = null!;
			return HRESULT.E_POINTER.Value;
		}
		dispatcher = _core.Dispatcher;
		return 0;
	}
}
#endif
