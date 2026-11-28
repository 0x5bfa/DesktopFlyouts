// Copyright (c) 0x5BFA. All rights reserved.
// Licensed under the MIT license.

#if UWP && UWP_CORE_WINDOW
using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.SystemInformation;
using Windows.Win32.System.WinRT;
using static DesktopFlyouts.CoreWindowNative;

namespace DesktopFlyouts;

/// <summary>Starts hosted system XAML and owns its CoreWindow host and WinRT apartment lifetime.</summary>
public sealed class XamlApplication : IDisposable
{
	private readonly CoreWindowHostWindow _host;
	private readonly Application _application;
	private readonly int _threadId = Thread.CurrentThread.ManagedThreadId;
	private bool _disposed;

	private XamlApplication(Application application, CoreWindowHostWindow host)
	{
		_application = application;
		_host = host;
	}

	/// <summary>Gets the active hosted XAML application scope.</summary>
	public static XamlApplication? Current { get; private set; }

	internal CoreWindowHostWindow Host => _host;

	/// <summary>Initializes WinRT and system XAML, invokes the application initializer, and creates its host.</summary>
	/// <param name="initializeApplication">Constructs the XAML application, which is obtained from <see cref="Application.Current"/>.</param>
	/// <returns>A disposable application scope that owns the hosted XAML lifetime.</returns>
	public static XamlApplication Start(Action initializeApplication)
	{
		if (initializeApplication is null) throw new ArgumentNullException(nameof(initializeApplication));
		return Start(() =>
		{
			initializeApplication();
			return Application.Current ?? throw new InvalidOperationException("The initializer did not create a XAML Application.");
		});
	}

	/// <summary>Starts hosted XAML and keeps the application returned by the factory alive until disposal.</summary>
	/// <param name="createApplication">Constructs and returns the XAML application, for example with <c>() => new App()</c>.</param>
	/// <returns>A disposable application scope that owns the hosted XAML lifetime.</returns>
	public static XamlApplication Start(Func<Application> createApplication)
	{
		if (createApplication is null) throw new ArgumentNullException(nameof(createApplication));
		if (Current is not null) throw new InvalidOperationException("A hosted XAML application is already running on this thread.");
		if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
		{
			throw new InvalidOperationException("Start the XAML application on an STA thread.");
		}
		// RtlGetVersion reports the actual build even when the caller has no compatibility manifest.
		unsafe
		{
			var version = new OSVERSIONINFOEXW { dwOSVersionInfoSize = (uint)sizeof(OSVERSIONINFOEXW) };
			if (RtlGetVersion(ref version) != 0 || version.dwBuildNumber < 10240 || version.dwBuildNumber > 17763 || IntPtr.Size != 8)
			{
				throw new PlatformNotSupportedException("The hosted CoreWindow backend requires x64 Windows 10 builds 10240 through 17763.");
			}
		}
		int initializeResult = PInvoke.RoInitialize(RO_INIT_TYPE.RO_INIT_SINGLETHREADED);
		if (initializeResult < 0)
		{
			throw new COMException($"Initialize WinRT on the STA thread failed (0x{initializeResult:X8}).", initializeResult);
		}

		try
		{
			CoSetASTATestMode(4);

			Application? application = null;
			ExceptionDispatchInfo? applicationError = null;
			var callback = new ApplicationInitializationCallback(_ =>
			{
				try
				{
					application = CreateApplication();
				}
				catch (Exception error)
				{
					applicationError = ExceptionDispatchInfo.Capture(error);
				}
			});

			const string applicationClassName = "Windows.UI.Xaml.Application";
			int result = WindowsCreateString(applicationClassName, (uint)applicationClassName.Length, out HSTRING applicationClass);
			if (result < 0)
			{
				throw new COMException($"Create WinRT class name failed (0x{result:X8}).", result);
			}

			try
			{
				Guid hostingStatics = typeof(IFrameworkApplicationStaticsPrivate).GUID;
				result = RoGetActivationFactory(applicationClass, ref hostingStatics, out object factory);
				if (result >= 0)
				{
					IFrameworkApplicationStaticsPrivate? statics = null;
					try
					{
						statics = (IFrameworkApplicationStaticsPrivate)factory;
						result = statics.StartInCoreWindowHostingMode(new HostingParameters { Transparent = 1 }, callback);
					}
					catch (COMException error) { result = error.ErrorCode; }
					catch (InvalidCastException error) { result = error.HResult; }
					finally
					{
						if (statics != null)
						{
							Marshal.ReleaseComObject(statics);
						}
						else if (Marshal.IsComObject(factory)) Marshal.ReleaseComObject(factory);
					}
				}
			}
			finally
			{
				WindowsDeleteString(applicationClass);
			}

			Debug.WriteLine($"CoreWindow hosting initialization: 0x{result:X8}");

			applicationError?.Throw();

			if (application != null)
			{
				return CreateScope(application);
			}
			try
			{
				application = Application.Current;
			}
			catch (COMException) { }

			if (application != null)
			{
				throw new InvalidOperationException("System XAML created an Application without invoking the requested initializer.");
			}

			result = CreateXamlUIPresenter(null, null);
			Debug.WriteLine($"CreateXamlUIPresenter: 0x{result:X8}");

			// On 10240, the XAML core is initialized before the presenter arguments are validated.
			if (result != HRESULT.E_POINTER.Value)
			{
				if (result < 0)
				{
					throw new COMException($"CreateXamlUIPresenter failed (0x{result:X8}).", result);
				}
			}

			return CreateScope(CreateApplication());
		}
		catch
		{
			PInvoke.RoUninitialize();
			throw;
		}

		Application CreateApplication() =>
			createApplication() ?? throw new InvalidOperationException("The application factory returned null.");
	}

	private static XamlApplication CreateScope(Application application)
	{
		try
		{
			var scope = new XamlApplication(application, CoreWindowHostWindow.CreateHost(application, 1, 1));
			Current = scope;
			return scope;
		}
		catch
		{
			if (application is IDisposable disposable) disposable.Dispose();
			throw;
		}
	}

	/// <summary>Runs the hosted XAML message loop on the owning STA.</summary>
	public void Run()
	{
		if (_disposed) throw new ObjectDisposedException(nameof(XamlApplication));
		_host.Run();
	}

	/// <summary>Exits the hosted message loop on the owning STA.</summary>
	public void Exit()
	{
		if (_disposed) return;
		_host.Exit();
	}

	/// <summary>Releases the hosted window, XAML view, and WinRT apartment on the owning STA.</summary>
	public void Dispose()
	{
		if (_threadId != Thread.CurrentThread.ManagedThreadId)
		{
			throw new InvalidOperationException("Dispose the XAML application on its owning STA thread.");
		}
		if (_disposed) return;

		_disposed = true;
		try
		{
			if (_application is IDisposable disposable) disposable.Dispose();
		}
		finally
		{
			try
			{
				_host.Dispose();
			}
			finally
			{
				Current = null;
				PInvoke.RoUninitialize();
			}
		}
	}
}
#endif
