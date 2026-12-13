# Windows 10 flyout research

## API presence

The lab guests are x64 Windows 10 Pro. The 1507 and 1809 revisions are
`10240.16384` and `17763.1`. The 1903 guest is `18362.30`, with
`18362.1` versions of the analyzed shell binaries. Addresses below are
IDA image virtual addresses for those file versions. REKit holds the
matching binaries and `.i64` databases under
`windows/10.0.10240.16384`, `windows/10.0.17763.1`, and
`windows/10.0.18362.1`. The guest setup is in the
[VM lab guide](development.md).

| API or evidence | 1507 · 10240 | 1809 · 17763 | 1903 · 18362 |
| --- | --- | --- | --- |
| `CoreApplication.CreateNewView` and `CoreWindow` | Shell call sites confirmed | Shell call sites confirmed | Shell call sites confirmed |
| `DesktopWindowXamlSource`, `WindowsXamlManager` | Metadata absent. Both activations returned `0x80040154`. | Metadata present. Preview hosting. | Metadata present. Documented hosting release. |
| `IDesktopWindowXamlSourceNative` | IID absent from the XAML DLL | IID at `0x180e23800` | IID at `0x180e61fb0` |
| `IDesktopWindowXamlSourceNative2` | IID absent from the XAML DLL | IID absent. Remote debugging reported an unsupported interface. | IID at `0x180e760c8`. Documented minimum is 18362. |
| `Windows.UI.dll` ordinal 1500, private CoreWindow factory | `0x18000b0c0` | `0x1800133d0` | `0x180018b30` |
| `CreateXamlUIPresenter`, private XAML export | `0x180558520` | Outside the export comparison | `0x1804ba070` |
| `IFrameworkApplicationStaticsPrivate`, XamlHostingKit IID | XAML DLL match at `0x180ae9a08` | Outside the IID comparison | XAML DLL match at `0x180dae9c8` |
| `XamlRoot`, `ThemeShadow` | Metadata absent | Metadata absent | Metadata present |
| `UIElement.Translation` | Below the API floor | Documented API available | Documented API available |
| `Windows.System.DispatcherQueue` | Below the API floor | Documented API available | Documented API available |
| `Windows.UI.Composition.Compositor` | Metadata present | Metadata present | Metadata present |
| `GetDpiForWindow` | Export absent | Export present | Export present |
| `GetDpiForMonitor`, `WM_DPICHANGED` | Available | Available | Available |

Metadata, an IID byte match, and successful interface negotiation are different
levels of evidence. The x64 native probe ran in a noninteractive session.
On 1809 and 1903 it exited with `0xC000027B` during
`WindowsXamlManager` initialization, before querying the interfaces
or attaching an HWND. The 1809 Native2 failure was observed separately
during remote debugging. The probe source and logs are under
`REKit/temp/desktopflyouts-historical`.
[Microsoft's 1809 XAML Islands preview](https://blogs.windows.com/windowsdeveloper/2018/11/02/xaml-islands-a-deep-dive-part-1/)
· [System XAML hosting API](https://learn.microsoft.com/en-us/windows/uwp/xaml-islands/using-the-xaml-hosting-api)
· [Native2 requirements](https://learn.microsoft.com/en-us/windows/win32/api/windows.ui.xaml.hosting.desktopwindowxamlsource/nn-windows-ui-xaml-hosting-desktopwindowxamlsource-idesktopwindowxamlsourcenative2)
· [Translation requirements](https://learn.microsoft.com/en-us/uwp/api/windows.ui.xaml.uielement.translation)
· [DispatcherQueue requirements](https://learn.microsoft.com/en-us/uwp/api/windows.system.dispatcherqueue)
· [GetDpiForWindow requirements](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getdpiforwindow)

## Windows 10 build 1507

### Native UWP probe results

On build 10240, the native UWP probe reported a `Loaded` event and a nonzero layout
size for both the main and secondary XAML views. The secondary view had its own UI
thread and CoreWindow HWND. Its content had loaded and acquired a layout size before
the probe requested standalone presentation. Windows accepted the presentation
request.

### What sound and network do

The shipping shell splits each flyout into a **tray-side command**, a
**view manager**, and **XAML content created on the destination view's
thread**. That split is the useful model for DesktopFlyouts. In the 1507
guest, `MtcUvc.dll` and `NetworkUX.dll` are in
`Windows\SystemApps\ShellExperienceHost_cw5n1h2txyewy`. Its manifest
registers `MtcUvc.App` and `NetworkUX.App` in their respective DLLs.

```mermaid
flowchart LR
    Volume["SndVolSSO · icon selection"]
    Network["pnidui · mini-flyout branch"]
    Manager["twinui · experience manager"]
    View["ShellExperienceHost · CoreApplicationView"]
    Page["MtcUvc or NetworkUX · system XAML"]
    Volume --> Manager
    Network --> Manager
    Manager -->|launch and present| View
    View -->|initialize on view thread| Page
    Manager -->|light dismiss| Destroy["Hide and destroy view"]
```

1. **Volume input.** `SndVolSSO.dll` handles `NIN_SELECT` and
   `NIN_KEYSELECT` in `CAppWindow::OnShellIconNotification`.
   The call goes through `LaunchSndVolFlyoutAt` and `LaunchSndVol`.
   With the modern-volume setting enabled, `LaunchMtcUvc` requests
   `Windows.Internal.ShellExperience.MtcUvc` from the Immersive Shell
   service provider and queries `ITrayMtcUvcFlyoutExperienceManager`.
   It passes placement information derived from the monitor and its
   work area. `LaunchSndVol` also contains a legacy `SndVol.exe` branch.
2. **Network input.** `pnidui.dll` routes the mini-flyout branch of
   `CPniMainDlg::_ShowFlyout` to `_ShowMiniFlyout`. It requests
   `Windows.Internal.ShellExperience.NetworkFlyout`, queries
   `INetworkFlyoutExperienceManager`, reads the monitor geometry, and
   passes a placement argument. The dispatcher also contains paths for
   other network UI.
3. **The manager launches a view.** Both experience managers initialize
   `CBaseTrayFlyoutExperienceManager` using the requested experience
   ID. Its initialization references the packaged
   `Microsoft.Windows.ShellExperienceHost_cw5n1h2txyewy!App`.
   `ShowFlyout` calls `CSingleViewShellExperience::Show`.
   The single-view code launches a missing view and can stash a pending
   show while `WaitForWindowReadyForPresentation` is in progress.
   ShellExperienceHost's `LaunchExperience` obtains the current
   `CoreApplicationView` and has a `CoreApplication::CreateNewView`
   branch. The host's `LoadExperience` wrappers obtain WinRT factories
   for the component classes registered in its manifest.
4. **Content runs on the view's thread.** In `MtcUvc.dll`,
   `IHostedExperience::OnLaunchedAsync` obtains that thread's
   `CoreWindow` and dispatcher. `StaticOnLaunched` loads the app,
   style, brush, and template resources and initializes the content
   against system XAML `Window::Current`. `NetworkUX.dll` uses the same
   system window, sets up a `Frame`, navigates to `NetworkUX.MainPage`,
   subscribes to `CoreWindow.Closed`, and calls `Window.Activate`.
   Both have a `NotifyWindowName` notification to the shell. A local
   host can use its own readiness signal and accessible title.
5. **Placement, visibility, and shutdown.** The 1507
   `PositionFlyoutCore` works from a placement rectangle and measured
   size. Its geometry has taskbar-edge and UI-language branches.
   `ShowFlyout` checks that more than 100 ms have elapsed since a stored
   debounce timestamp before starting another show. In 1903 symbols
   identify the equivalent field as the dismiss time. After showing, the
   1507 manager registers its view HWND with the light-dismiss provider.
   When hidden it unregisters. Both explicit hide and light dismiss
   call `DestroyView`, which first hides a live view and then runs the
   destroy path. A no-view branch also updates pending state. The outer
   transition goes through the shell's DWM helper on cloak and uncloak.

| 1507 binary | Verified entry points |
| --- | --- |
| `SndVolSSO.dll` | `OnShellIconNotification` `0x180005740`, `LaunchSndVol` `0x180008830`, `LaunchMtcUvc` `0x1800085cc` |
| `pnidui.dll` | `_ShowFlyout` `0x18001d684`, `_ShowMiniFlyout` `0x18001d898` |
| `twinui.dll` | Volume manager init `0x18029533c`, network manager init `0x18028e7ec`, base manager init `0x180298d0c`, show `0x180299024`, `ShowViewAsync` `0x180063f6c`, placement `0x180298b08` |
| `twinui.dll` | Register at view shown `0x1802987b0`, provider registration helper `0x180021934`, unregister at view hidden `0x180298530`, hide `0x180297ed8`, dismiss `0x180297f50`, destroy `0x180283b20`, DWM helper `0x18003bdb8` |
| `ShellExperienceHost.exe` | `LaunchExperience` `0x140009750`, `CreateNewView` wrapper `0x140031fa0`, volume factory `0x14009bfb0`, network factory `0x14009c0a4` |
| `MtcUvc.dll` | `LoadExperience` `0x180001648`, hosted launch `0x1800015a8`, XAML initialization `0x1800019f0` |
| `NetworkUX.dll` | XAML initialization `0x180012ac8`, `MainPage::OnLoaded` `0x18001f968` |

The addresses describe the captured images and the branches available to the
shell. The live shell's feature configuration, timings, and window tree
were outside this static analysis. In particular, the shell light-dismiss
provider receives a view HWND, flags, a callback and a registration
cookie. The exact outside-input routing behind that provider remains open.

### Window creation call chain

The diagrams cover the new-view branch of the 1507 desktop volume and
network flyouts on x64 build `10.0.10240.16384`. A solid arrow shows a
call, return, or branch identified in the captured binaries. A dashed
arrow shows an asynchronous handoff or a connection whose intermediate
calls are outside the trace. A conditional branch in these diagrams
describes what the binary can do. Selecting the branch taken on a live
tray click requires a runtime trace.

#### Tray command to destination view

```mermaid
flowchart TB
    snd["SndVolSSO.dll<br/>CAppWindow::OnShellIconNotification<br/>NIN_SELECT or NIN_KEYSELECT"]
    sndLaunch["LaunchSndVolFlyoutAt → LaunchSndVol → LaunchMtcUvc<br/>Query ITrayMtcUvcFlyoutExperienceManager"]
    net["pnidui.dll<br/>CPniMainDlg::_ShowFlyout → _ShowMiniFlyout<br/>Query INetworkFlyoutExperienceManager"]
    manager["twinui.dll<br/>CBaseTrayFlyoutExperienceManager::ShowFlyout<br/>Use tray placement and the configured experience ID"]
    single["CSingleViewShellExperience::Show"]
    launch["CSingleViewShellExperience::Launch / LaunchCore"]
    activate["ActivateApplicationForExperienceWithPropertySet<br/>Target the ShellExperienceHost package"]
    host["ShellExperienceHost.exe<br/>App::OnLaunched reads the experience ID"]
    experience["LoadExperience<br/>Register XAML metadata and obtain MtcUvc.App or NetworkUX.App"]
    launchView["App::LaunchExperience"]
    viewChoice{"Select the destination CoreApplicationView"}
    current["CoreApplication::GetCurrentView"]
    create["CoreApplication::CreateNewView<br/>New-view branch"]
    dispatcher["Destination view Dispatcher<br/>CoreDispatcher::RunAsync"]
    beforeXaml["Hosted experience launch callback on the destination UI thread<br/>Obtain system XAML Window::Current before assigning flyout content"]

    snd --> sndLaunch --> manager
    net --> manager
    manager --> single
    single -. missing view .-> launch
    launch --> activate
    activate -. packaged experience activation .-> host
    host --> experience --> launchView --> viewChoice
    viewChoice -->|current view selected| current --> dispatcher
    viewChoice -->|new view selected| create --> dispatcher
    dispatcher -. hosted launch callback .-> beforeXaml
```

#### Activation request and experience selection

1. `CSingleViewShellExperience::LaunchCore` calls
   `ActivateApplicationForExperienceWithPropertySet` in `twinui.dll`.
   The tray managers target the app
   `Microsoft.Windows.ShellExperienceHost_cw5n1h2txyewy!App`. The experience
   ID selects a feature inside that app. Volume uses
   `Windows.Internal.ShellExperience.MtcUvc` and network uses
   `Windows.Internal.ShellExperience.NetworkFlyout`.
2. The helper sets `AllowWindowReuse` and adds `ExperienceId` to the WinRT
   property set. `InsertExperienceIdAndSerialize` uses
   `RoCreatePropertySetSerializer` to turn it into a buffer. The helper
   sets that buffer on `ApplicationActivationManagerShim` and requests
   the `Windows.Launch` contract through `IApplicationActivationManagerPriv`.
   The request also carries a `CImmersiveWindowFactory` for window creation.
3. `ShellExperienceHost::App::OnLaunched` reads
   `LaunchActivatedEventArgs.Arguments`. It compares the text before the
   first space, or the whole string if there is no space, with known
   experience IDs. The volume and network branches directly select the
   `MtcUvc::App::LoadExperience` and `NetworkUX::App::LoadExperience`
   factories, respectively.
4. On first load, the host registers the selected component's
   `IXamlMetadataProvider` with `AddOtherProvider`, then obtains and retains
   its `IHostedExperience`. The metadata provider lets the XAML parser
   resolve the component's custom types and properties. The package
   manifest registers the WinRT classes and their implementing DLLs.
5. `LaunchExperience` selects a `CoreApplicationView` and queues the launch
   callback on its dispatcher. On the new-view branch, the host's C++/CX
   wrapper resolves the `CoreApplication` activation factory and calls
   `CreateNewView`. The hosted component gets the system XAML
   `Window::Current` for the destination thread and builds the content there.

The static trace covers both ends of the activation request. The broker's
handoff from the serialized `ExperienceId` to the launch argument string
and acceptance of this private request from an ordinary desktop process
remain unverified.
[CoreApplication.CreateNewView](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.core.coreapplication.createnewview)

Additional REKit evidence includes `activation-arguments.json`,
`twinui-appcore-proxy.json`, and `host-onlaunched.json` under
`temp/shell-experience-activation-10240`, and `twinui-fields.json` and
`host-delimiter.json` under `temp/shell-experience-activation-fields-10240`.

#### New view to native HWND

```mermaid
flowchart TB
    subgraph appcore["twinapi.appcore.dll · view and dispatcher"]
        statics["CoreApplicationFactory::CreateNewViewFromMainView<br/>CoreApplication::CreateNewViewFromMainView"]
        internal["CoreApplication::CreateNewViewInternal<br/>CreateNewView on CoreApplicationViewAgileContainer"]
        thread["Allocate and initialize the agile container<br/>RuntimeClassInitialize calls SHCreateThread with a startup callback and thread procedure"]
        framework["CoreApplicationView::CreateAndInitializeFrameworkView<br/>IFrameworkViewSource::CreateView or activation by class name<br/>IFrameworkView::Initialize"]
        factoryChoice{"Select a factory using the main view"}
        duplicate["CoreUIComponents.dll<br/>CoreUICreateDuplicateWindowFactory → CoreUICreateICoreWindowFactory"]
        classic["CImmersiveWindowFactoryBase::s_CreateDuplicatingImmersiveWindowFactory<br/>Query main ICoreWindowInterop for HWND and read window metadata"]
        setup["CoreApplicationView::SetWindowAndGetDispatcher"]
        bindChoice{"Framework exposes ISetWindowWithWindowFactory?"}
        specialized["Pass the factory to the specialized framework interface<br/>Framework supplies the ICoreWindow"]
        ordinary["Call ICoreWindowFactory::CreateCoreWindow"]
        indirect["Other factory implementation<br/>Concrete create method outside the trace"]
        bind["IFrameworkView::SetWindow with the returned ICoreWindow"]
        proxy["CImmersiveWindowFactoryProxy::CreateCoreWindow<br/>Pass window type, title and bounds to the native creation helper"]
        dispatcher["InitializeSpecializedFrameworkViews<br/>Read CoreWindow.Dispatcher when a CoreWindow is available"]
        mapping["AddWindowThreadMapping<br/>AddDispatcherMapping for the CoreWindow HWND when available"]
    end

    subgraph winui["Windows.UI.dll · verified native creation route"]
        ordinal["PrivateCreateCoreWindow · ordinal 1500<br/>Returns the requested WinRT interface through an out pointer"]
        server["Allocate WindowServer<br/>WindowServer::RuntimeClassInitialize"]
        createHwnd["WindowServer::CreateNewWindow<br/>RegisterClassExW for Windows.UI.Core.CoreWindow if needed<br/>CreateWindowInBandEx allocates the HWND"]
        hwnd["Store the HWND in WindowServer and return the CoreWindow object"]
        ordinal --> server --> createHwnd --> hwnd
    end

    statics --> internal --> thread
    thread -. view-thread startup .-> framework
    thread --> factoryChoice
    factoryChoice -->|CoreUI factory branch| duplicate --> setup
    factoryChoice -->|duplicating immersive factory branch| classic --> setup
    framework -. initialized framework view .-> setup
    setup --> bindChoice
    bindChoice -->|yes| specialized --> dispatcher
    bindChoice -->|no| ordinary
    ordinary -->|factory method resolves to this proxy| proxy
    ordinary -->|other factory target| indirect
    proxy -->|LoadLibraryExW and GetProcAddress for ordinal 1500| ordinal
    hwnd -->|return ICoreWindow to the factory caller| bind
    indirect -. on success .-> bind
    bind --> dispatcher --> mapping
```

`CoreApplicationViewAgileContainer::CreateNewView` obtains the
`ICoreWindowFactory` and calls into the new view to bind its window. The
direct factory branch calls `IFrameworkView::SetWindow` after the
`ICoreWindow` returns. The specialized branch passes the factory to the
framework itself. The REKit trace follows the proxy branch through
`PrivateCreateCoreWindow` to the HWND allocation, with a null parent in
that call. The concrete create method selected for the CoreUI factory
and the live volume and network branch choices remain unverified.

#### Associate the HWND with the shell view

This is the shell's view-registration flow. Window creation and view
registration arrive through separate paths, so the diagram shows
their association by view ID without imposing an order on the
notifications or the component's `Window::Current` call.

```mermaid
flowchart TB
    id["twinapi.appcore.dll<br/>CImmersiveWindowFactoryBase::SetViewId stores the ID<br/>SetAppWindow writes Microsoft.Windows.WindowFactory.ViewId when set"]
    view["twinui.appcore.dll<br/>ViewEventDispatcher::ViewCreated<br/>Look up the view instance or initialize a UAPViewWrapper"]
    window["ViewEventDispatcher::_HandleWindowCreated<br/>GetPropW reads the ViewId from the HWND"]
    lookup["_HandleWindowCreatedForExistingView<br/>Match the view and pass the HWND to the wrapper"]
    other["_HandleWindowCreatedWithNoView<br/>Separate registration path for an eligible window without a view ID"]
    wrapper["ViewWrapperBase::WindowCreated<br/>Record the client HWND in WindowReadyState and apply pending placement"]
    consume["CSingleViewShellExperience::OnViewCreatedBase<br/>Keep the IViewWrapper and wait for client-window readiness when required"]

    id -. HWND property available .-> window
    window -->|view ID found| lookup
    window -->|eligible HWND has no view ID| other
    view -. view-instance lookup .-> lookup
    lookup --> wrapper
    wrapper -. associated client window .-> consume
```

`IViewWrapper` manages the shell's registered view. Native HWND
allocation occurs in the window-creation path above. Presentation can
wait for client-window readiness after the HWND has been associated.
That signal has a separate meaning from the component's XAML `Loaded`
event.

| Module | REKit evidence under `temp/shell-flyouts-legacy` |
| --- | --- |
| `twinui.dll` | `10240-twinui.dll-hostedLaunch.json`, `10240-twinui.dll-exactViewLifecycle.json` |
| `ShellExperienceHost.exe` | `10240-ShellExperienceHost.exe-exactHostActivation.json` |
| `twinapi.appcore.dll` | `10240-twinapi.appcore.dll-exactAppModel.json`, `10240-twinapi.appcore.dll-exactCoreFactory.json`, `10240-twinapi.appcore.dll-exactLegacyFactory.json`, `10240-twinapi.appcore.dll-exactCoreCreate.json`, `10240-twinapi.appcore.dll-exactViewIdAssociation.json` |
| `CoreUIComponents.dll`, `Windows.UI.dll` | `10240-CoreUIComponents.dll-exactDuplicateFactory.json`, `10240-Windows.UI.dll-exactCoreWindow.json`, `10240-Windows.UI.dll-exactWindowServerConstructor.json`, `10240-Windows.UI.dll-exactHwndCreation.json` |
| `twinui.appcore.dll` | `10240-twinui.appcore.dll-exactPresentation.json`, `10240-twinui.appcore.dll-exactViewPublish.json`, `10240-twinui.appcore.dll-exactWindowRegistration.json` |
| `MtcUvc.dll`, `NetworkUX.dll` | `10240-MtcUvc.dll-uwp1507.json`, `10240-NetworkUX.dll-uwp1507.json` |

### Opening, replacing, and overlaying a system flyout

- **Open a built-in flyout.** The 1507 ShellExperienceHost manifest
  registers the `ms-actioncenter:` protocol. Its `OnActivated` handler
  handles this scheme and calls `LaunchActionCenter`. Volume and network
  follow the private activation route above. A regular desktop caller
  has yet to be tested against that route on 1507.
- **Replace the flyout behind a built-in tray icon.** For the volume and
  network IDs, the host picks the factory compiled into its launch
  handler. The window factory governs the window created for the
  experience. The selected component supplies its XAML. The inspected
  path exposes no hook for registering another factory or supplying XAML
  from the caller.
- **Show a custom flyout at the same taskbar edge.** DesktopFlyouts can own
  the tray icon, popup HWND, and XAML content. Its CoreWindow backend
  creates a hosted CoreWindow inside that popup. The native UWP probe
  confirmed that an app's own secondary view can load custom XAML and
  be presented on 1507. The shell uses `IViewWrapper` for tray placement
  and light dismiss.
  [CoreWindow host](../src/DesktopFlyouts.Uwp/Hosting/CoreWindow/CoreWindowHostWindow.cs)
  · [UWP sample setup](development.md#run-the-uwp-sample)
- **Overlap an open system flyout.** An app-owned popup can be positioned
  over the same screen area. Whether an ordinary `HWND_TOPMOST` popup
  stays in front of the system flyout on 1507 remains unverified.

### Animation and transparency

The 1507 desktop volume and network flyouts combine a DWM window
transition, a DWM background effect, and a system XAML background brush.

**Outer movement and fade.** In `twinui.dll`, `OnViewUncloaking`
(`0x1802988c0`) and `OnViewCloaking` (`0x180298290`) choose
a target for the taskbar edge. The transition helper (`0x18003bdb8`)
calls `dwmapi.dll` ordinals 145 and 141. The 10240 symbols identify
them as `DwmpBeginTransitionRequestWithGUID` and
`DwmpTransitionWindowWithRects`. The latter passes the view HWND and
target to `SetWindowCompositionTransition`.

The volume and network managers both construct the base tray manager
through `0x18029762c`. It supplies storyboard IDs 56 for show and 57
for hide. The begin call receives `GUID_NULL`. The tray manager
passes four null source and destination rectangles and a fifth clip
rectangle. `PositionFlyoutCore` stores the inner taskbar boundary
in the corresponding side of that clip rectangle. For a bottom taskbar,
it writes `taskbar.top` to the bottom edge. In x64 build 10240.16384,
`uDWM.dll!CTransitionVisualController::CreateAnimationComponent`
(`0x18000dbc8`) requires a non-empty rectangle to select explicit clipping.

| Taskbar edge | Show target | Hide target |
| --- | --- | --- |
| Left | `0x0220004e` | `0x2200004d` |
| Top | `0x02200050` | `0x2200004f` |
| Right | `0x0220004d` | `0x2200004e` |
| Bottom | `0x0220004f` | `0x22000050` |

`CSingleViewShellExperience` calls the wrapper's cloak setter after
the transition is armed. `OnViewShown` and `OnViewHidden` end their
respective requests through ordinal 140 (`DwmpEndTransitionRequest`).

In `uDWM.dll`, `CFlyoutPopup::_WindowEnumCallback` (`0x1800048b0`)
builds the start and end rectangles and the visual alpha endpoints.
`GetPopupOffsetForTarget` (`0x180004c10`) scales a base distance of
80 units for the tray targets 77 through 80. For a bottom taskbar,
the open starts below the final rectangle and fades from 0 to 1.
The close moves back toward the taskbar and fades from 1 to 0.
The DWM storyboard also adds a blur-behind component when available.
`CLauncherLaunch::GetPVLTarget` and `CLauncherDismiss::GetPVLTarget`
map the four taskbar-edge targets to theme target 7. The animation
engine reads the translation and opacity transforms for storyboards
56 and 57 from the `Animations` theme class and reads the curves
from `TimingFunction`. The transforms supply their own start times
and durations. The default theme's numerical values remain unverified
on the 10240 guest. XAML styles and templates can animate content independently.
The volume template, for example, animates mute glyph opacity.

**Blur and tint.** Before presentation, the base manager's
`SetBorderAccent` (`0x180298f50`) reads `EnableTransparency` and
selects accent state 3 when enabled. It passes flags for the relevant
edges to the single-view code (`0x180065808`), which applies
`SetWindowCompositionAttribute` with attribute 19
(`WCA_ACCENT_POLICY`) to the view HWND. In `uDWM.dll`,
`CAccent::UpdateAccentPolicy` (`0x180036bac`) creates a
`CAccentBlurBehind` object for that state.

The root volume panel and the network grid both use a
`BackgroundBrush` theme resource, verified in their XBFs. The
respective theme refresh functions (`MtcUvc.dll!0x180050ad8` and
`NetworkUX.dll!0x1800a36ec`) apply a themed or accent color and set
the background `SolidColorBrush.Opacity` to `0.8` when transparency
is enabled and high contrast is off. The other path sets `1.0`.
The translucent brush provides the tint over the compositor's
blurred backdrop. The foreground controls have their own opacity
and the DWM fade applies to the whole transitioning visual.

The XBFs came from the 1507 ShellExperienceHost `resources.pri`.
Extracted resources and IDA query results are in
`REKit/temp/shell-flyouts-legacy`. The exact `dwmapi.dll` and
`uDWM.dll` binaries and their `.i64` files are in
`REKit/windows/10.0.10240.16384`.

### Choose the artifact and content contract first

For a tray popup with system XAML on 1507, start with a **native x64 Win32
executable embedding system XAML through a hosted CoreWindow**. Use
XamlHostingKit as the implementation candidate. Its native host supplies
the outer HWND, the hosted CoreWindow, a XAML `IFrameworkView`, and the
dispatcher. DesktopFlyouts supplies the tray callback, flyout policy and
content. The shell's packaged experience IDs, private light-dismiss
service, window bands and DWM transition ordinals belong to its own
activation and presentation infrastructure. Implement the equivalent
responsibilities inside the app.

The current UWP library targets .NET 10 and the sample manifest uses
`Windows.FullTrustApplication`. The host needs to start on 10240
**before** any XAML branch can run. The .NET 10 support matrix excludes
1507, WinUI 2.8 requires 1809, and packaged desktop app support began
in 1607. A lower `MinVersion` leaves those requirements in place.
XamlHostingKit's native project declares 10240. Its current managed
sample uses .NET 10. Use a native
executable with only inbox XAML for the first milestone, and test it
unpackaged. Audit the executable and all DLL imports, CRT deployment,
and WinRT activations on the guest. A later managed release requires its
own 10240-capable build, runtime, and packaging test. Treat it as a
separate legacy target until that test passes.
[UWP library project](../src/DesktopFlyouts.Uwp/DesktopFlyouts.Uwp.csproj)
· [CoreWindow sample manifest](../samples/DesktopFlyouts.SampleApp.UwpCoreWindow/Package.appxmanifest)
· [.NET 10 support matrix](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md#windows)
· [WinUI 2.8 requirements](https://learn.microsoft.com/en-us/windows/uwp/get-started/winui2/release-notes/winui-2.8)
· [Packaged desktop app requirements](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-prepare)
· [XamlHostingKit revision](https://github.com/COM-plicated/XamlHostingKit/tree/8da2477b0cd11367f945187a396c1c21928ec2dc)

A normal UWP app can use `CoreApplication.CreateNewView` to create
another app view and present it through the documented UWP view switcher.
The shell uses its experience infrastructure to make the view behave
like a tray flyout. For the DesktopFlyouts tray scenario, own a native
popup and host the XAML inside it. If an AppContainer-only application is
a requirement, qualify its app-view experience separately.
[UWP multiple views](https://learn.microsoft.com/en-us/windows/uwp/ui-input/show-multiple-views)

Use a **content factory or a data contract** for the legacy backend.
The shell creates its controls on the destination view's dispatcher.
`XamlApplication.CreateWindow` likewise creates a separate STA. A
caller-created `UIElement`, `MenuFlyoutItemBase`, or `DataTemplate`
belongs to its original XAML thread. Create thread-affine XAML objects
inside the destination view's content factory. Pass plain data such as
strings, state, sizes and command IDs. Deliver actions
back to the caller's dispatcher. If retaining an API that accepts
already-instantiated XAML is mandatory, the caller and flyout must share
a compatible XAML thread. That requires a different host design than
the per-view XamlHostingKit path.
[DesktopFlyout content entry](../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.cs)
· [Island presenter](../src/DesktopFlyouts.Shared/FlyoutIsland/DesktopFlyoutIslandPresenter.cs)
· [Menu item API](../src/DesktopFlyouts.Shared/MenuFlyout/DesktopMenuFlyout.cs)

### Bring up the XAML host on 10240

1. **Start one XAML application.** Pin a XamlHostingKit revision and
   build an x64 native host. Use `XamlApplication.Start` once on its
   bootstrap GUI thread. It creates a main host and enters the framework
   loop. Signal bootstrap readiness from the application's `OnLaunched`
   override and keep the main host alive while secondary flyouts come
   and go. For the first test, disable the kit's optional WebView and
   smooth-resize paths before calling `Start`. The default overload
   attempts `resources.pri` next to the executable. Begin with controls
   constructed in code, and test an explicit PRI as a separate step.
   In the inspected revision, the older-system branch uses the private
   ASTA setup from `combase.dll` ordinal 100, applies an app-compat
   resource switch, and tries
   `IFrameworkApplicationStaticsPrivate::StartInCoreWindowHostingMode`.
   It can fall back to `CreateXamlUIPresenter` when the application and
   XAML core have not initialized. Record the actual branch, HRESULT,
   thread ID, and whether `Application::Current` was created.
   [XamlApplication.cpp](https://github.com/COM-plicated/XamlHostingKit/blob/8da2477b0cd11367f945187a396c1c21928ec2dc/XamlHostingKit/XamlApplication.cpp)
2. **Create a secondary view for the first flyout.** In the host, call
   `XamlApplication.CreateWindow(options, callback)` after bootstrap
   readiness with an initially hidden popup. Queue the request so the
   tray message handler returns while view creation is in flight. The kit
   starts an STA, creates the outer HWND, then calls
   the ten-argument CoreWindow export at ordinal 1500 with
   `IMMERSIVE_HOSTED` and the parent HWND. The captured x64 routine has
   ten arguments and writes the final out pointer. That verifies the
   expected argument count on x64. The return values and resulting
   HWND tree still need a run of the prototype. The kit obtains
   `ICoreWindowInterop::get_WindowHandle`, creates and initializes an
   `IFrameworkView`, calls `SetWindow(coreWindow)`, and obtains
   `Window::Current`. Its code then parents and sizes the CoreWindow
   HWND inside the outer popup. Log both HWNDs, their thread IDs,
   parentage and client bounds. Gate use of the returned child on
   successful initialization.
   [XamlWindow.cpp](https://github.com/COM-plicated/XamlHostingKit/blob/8da2477b0cd11367f945187a396c1c21928ec2dc/XamlHostingKit/XamlWindow.cpp)
   · [Private export signatures](https://github.com/COM-plicated/XamlHostingKit/blob/8da2477b0cd11367f945187a396c1c21928ec2dc/XamlHostingKit/Helpers.h)
3. **Create and measure the first content locally.** In the creation
   callback on the flyout STA, construct a solid `Grid`, `TextBlock`
   and `Button`. Set them as `XamlWindow.Content` on that thread.
   Measure under the monitor's available space and wait for a usable
   size. Record root-loaded and first-layout events. If the hidden
   mode delays them, perform an initial measure explicitly, and
   distinguish content ready, HWND visible, and first frame in the
   logs. Verify the button action is delivered and that the view
   closes. Use the view's `CoreDispatcher` for later updates.
4. **Verify close before adding project features.** Check the pinned
   kit's close path before using it as `DestroyView`. At `8da2477`,
   `XamlWindow::Close` calls Win32 `CloseWindow`, which minimizes.
   Implement an acknowledged close on the owning thread, for example
   by posting `WM_CLOSE` and ensuring the WndProc reaches destruction.
   The kit handles `WM_DESTROY`, exits its framework loop, and
   removes the view. Clear the content and disconnect handlers on
   the owning thread. Keep lock acquisition and thread joins outside
   callbacks that might need those same locks. Review the separate
   static branch's close fixes before selecting it.
   [Win32 CloseWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-closewindow)
   · [XamlHostingKit static branch snapshot](https://github.com/COM-plicated/XamlHostingKit/tree/44a3184)
   · [Static branch close deadlock fix](https://github.com/COM-plicated/XamlHostingKit/commit/56b2698)

### Implement the flyout manager

Keep one serialized controller on the tray thread. Make its state changes
explicit. Each open gets a generation so a callback from an earlier view
cannot show or close a newer one. Treat XAML initialization, layout, HWND
operations, and view cleanup as work for the flyout dispatcher.

| State or event | Implementation |
| --- | --- |
| `Closed` → show request | Copy a plain request with the tray item, source, model, and anchor. Create the view asynchronously. Before showing it, consume the latest request for this generation. |
| `Creating` or `Measuring` → another request | Coalesce requests for the same surface and update the desired anchor. If dismissed, mark that generation canceled and close the view when its creation callback arrives. |
| Content ready → `Visible` | Apply the measured size and position, show the outer HWND, and focus the first interactive control for keyboard invocation. Register dismissal only for the active generation. |
| `Visible` → Escape, focus loss, or explicit close | Resolve nested menus first. Queue one dismissal on the controller. Capture its reason, revoke input handlers, and close the view on its owner thread. |
| `Dismissing` → show request | Store the latest pending request, and start it after destruction is acknowledged. Test the shell's 100 ms dismiss debounce for duplicate activations of the same source. |
| Destruction acknowledged | Drop dispatcher and window references, clear visibility, and process any pending request. The persistent application host continues pumping messages. |

An example message flow for the first prototype uses XamlHostingKit's
creation callback to find the window that belongs to that thread.
`PostReady` and `PostClosed` below are application controller messages.

```text
Tray: receive selection → save generation and plain request → queue CreateWindow
Flyout STA: XamlWindow.Current → build controls → set Content → measure → PostReady
Tray: accept only the current generation → queue placement and show on the flyout STA
Flyout STA: place and show → monitor activation, XAML input, and owned menus
Tray: receive dismissal → mark the generation closing → queue acknowledged close
Flyout STA: unsubscribe, clear content, destroy the HWND → PostClosed
```

**Tray and layout.** Use the project's existing tray registration and
callback model. Obtain the rectangle for the registered icon with
`Shell_NotifyIconGetRect`. Fall back to the invocation point or a
known taskbar work-area edge if the icon has no usable rectangle.
Select the anchor monitor, convert XAML desired size from DIPs to
physical pixels once, and place against the taskbar edge with the
taskbar or anchor rectangle as an exclusion rectangle. Clamp to the
monitor's work area and test negative coordinates. Use
`CalculatePopupWindowPosition` or an equivalent explicit position
calculation. Size the outer HWND and then its XAML child client area.
The kit's `WindowCreationOptions` dimensions go directly to
`CreateWindowExW`. Its `Move` and `Resize` methods apply a DPI scale,
so keep track of which boundary receives DIPs and which receives
pixels. On 10240 use a compatible initial DPI source and handle
`WM_DPICHANGED`. The kit falls back to `GetDpiForMonitor`.
Validate it under the declared DPI awareness, with the message's DPI
and suggested rectangle authoritative on monitor changes.
[Tray integration](../src/DesktopFlyouts.Shared/Tray/SystemTrayIcon.cs)
· [Existing placement](../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.Layout.cs)
· [Shell_NotifyIconGetRect](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shell_notifyicongetrect)
· [CalculatePopupWindowPosition](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-calculatepopupwindowposition)
· [GetDpiForMonitor and DPI awareness](https://learn.microsoft.com/en-us/windows/win32/api/shellscalingapi/nf-shellscalingapi-getdpiformonitor)

**Input and dismissal.** Start with an interactive popup. Native
`WS_POPUP`, `WS_EX_TOOLWINDOW`, and a hidden initial state provide
the outer window. Show it only in response to the tray gesture.
Handle Escape through the XAML/CoreWindow input path and observe
deactivation on the top-level HWND. Defer the deactivation decision
and check whether focus moved to the flyout's CoreWindow child, a
submenu, or a different app. On Escape, restore the saved foreground
window or keyboard focus if it still belongs to the original target
and the flyout owns the transition. On an outside click, leave focus
with the selected target. A passive no-activate popup needs an
explicit dismissal strategy, because focus loss alone cannot close it.
XamlHostingKit's current `Show` explicitly activates windows. Use a
separate show operation if adding a no-activate mode. Test Tab, arrows,
Escape, access keys, mouse and touch, and text-input/IME before
treating the popup as a general XAML surface.

**Rendering.** Begin with a solid, inbox XAML template. Drop
`ThemeShadow` and `UIElement.Shadow` from the 1507 XAML and code path,
and use the owned root and visual ancestry for focus checks where
newer code uses `XamlRoot`. Keep unavailable types out of all resources
loaded on 10240, including compiled XBF dictionaries. Use a supported
`RenderTransform` or
omit animation for the first milestone. The 1507 shell's direct DWM
transition path explains its animation ownership. Implement any
eventual motion with compatible APIs on the app's own HWND or XAML.
Keep visual availability independent of the input and teardown path.
[UWP template](../src/DesktopFlyouts.Uwp/Themes/DesktopFlyouts.xaml)
· [Presenter](../src/DesktopFlyouts.Shared/FlyoutIsland/DesktopFlyoutIslandPresenter.cs)
· [Focus tracking](../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.Focus.cs)
· [Transitions](../src/DesktopFlyouts.Shared/Flyout/DesktopFlyout.Transitions.cs)

### Development checkpoints

| Checkpoint | Evidence required before moving on |
| --- | --- |
| 1. Native bootstrap | A native executable starts in a logged-on x64 10240 session, logs which XamlHostingKit initialization path ran, and can show a single inbox button inside the hosted CoreWindow. Exercise explicit close and cold reopen before adding the tray. |
| 2. Shell-style lifecycle | A tray click and a keyboard invoke each create, place, and close the view. Test Escape, outside click, quick re-open, dismissal during creation, and a second view while the main host remains alive. Verify no old HWND, event subscription, or STA survives its generation. |
| 3. Real content and resources | Render a minimal volume-style slider and network-style list using original app content. Test DPI changes, all supported taskbar edges, multi-monitor, high contrast, keyboard traversal and UI Automation. Add one packaged or external resource dictionary and verify resolution before using application-wide PRI or compiled XAML. |
| 4. Delivery | Pick the legacy API and toolchain. On a clean 10240 snapshot verify native loader dependencies, install/start or unpack/start, resource lookup, package identity if applicable, and 32-bit behavior if x86 is offered. Keep these results separate from the existing modern UWP package's startup. |

Start by debugging the native executable from the host using the existing
remote tools. The installed guest does not need Visual Studio. Current
evidence establishes the shell design and the private ABI markers. The
native XamlHostingKit prototype, lifetime tests, and a release artifact
still need to pass these checkpoints.
[VM lab guide](development.md)

## Windows 10 build 1809

The x64 17763.1 shell still routes desktop volume and network into
`twinui.dll`, then loads `MtcUvc.App` and `NetworkUX.App` through
ShellExperienceHost. Their native UI DLLs are now in
`Windows\ShellExperiences`. In `twinui.dll`, the base manager's show,
placement and dismiss routines are at `0x180202ad8`,
`0x180202100` and `0x180201110`. It records the tray item rectangle,
derives placement from its monitor, and still destroys the view on
dismiss. Its hidden callback adds a focus-update path before it
unregisters the light-dismiss handler.

### Animation and transparency

The outer transition matches the 1507 path. The tray manager sends
the same edge-specific targets to DWM. The 17763.1
`uDWM.dll` `CFlyoutPopup::_WindowEnumCallback` (`0x180005ad0`)
sets the same start and end alpha values.
`GetPopupOffsetForTarget` (`0x180009b20`) retains the scaled
80-unit offsets for the tray targets. The default theme's `Animations` class,
target 7, gives a 500 ms show slide and 167 ms hide slide, both using the
cubic Bézier `(0.1, 0.9, 0.2, 1)`. The opacity tracks last 110 ms and 83 ms
respectively and use `(0, 0, 0.58, 1)`.

In x64 build 17763.1, `twinui.dll!CBaseTrayFlyoutExperienceManager::RecalculateClipRect`
(`0x1802022bc`) starts with the monitor work area and can tighten its bottom
edge. `CExperienceManagerAnimationHelper::BeginWindowAnimation`
(`0x18020accc`) passes the clip rectangle to DWM.
`uDWM.dll!CTransitionVisualController::CreateAnimationComponent`
(`0x18002f8e0`) selects explicit clipping only when `IsRectEmpty` returns false.
`CTransitionVisualController::_UpdateClipping` (`0x18002e804`) applies that
desktop-coordinate rectangle to the animation visual. The separate component
created by `CreateBlurBehindAnimationComponent` (`0x180005e3c`) gets its own
clip and does not copy the supplied rectangle. Its source,
`CAccent::GetAccentBlurBehindBrush` (`0x180085ad0`), only returns a brush
for accent state 3.

The background uses a different combination. In `twinui.dll`,
`SetBorderAccent` (`0x1802028a4`) passes accent state **5** on
show and **0** on hide. The desktop view's `ShowBorder`
(`0x18020aac0`) applies it through `WCA_ACCENT_POLICY`.
State 5 selects the `AcrylicHostBackdrop` path in
`uDWM.dll` (`CAccent::UpdateAccentPolicy`, `0x180028c60`).
`OnViewUncloaking` (`0x180201eb0`) and `OnViewCloaking` (`0x180201600`)
apply the accent change after arming DWM and before the view changes cloak state.

The `MtcUvcView` and `NetworkUX.MainPage` XBFs define
`NoAcrylic`, `NormalAcrylic`, and `AccentAcrylic` states. The latter
two set the root background to an `AcrylicBrush` whose
`BackgroundSource` is `Backdrop`. Their shared dictionaries specify
`TintOpacity` of **0.75** for normal Acrylic and **0.8** for accent
Acrylic. High contrast defines solid substitutes. The UI DLLs also
retain the solid `BackgroundBrush` refresh path with opacity
`0.8` or `1.0` (`MtcUvc.dll!0x180019110`,
`NetworkUX.dll!0x18006eb2c`). Those values belong to the solid
brush's opacity. Acrylic uses the tint values declared in XAML.
MrmLib extracted the XBFs from the guest's neutral `Windows.UI.ShellCommon.pri`
and XbfKit decoded the view and resource dictionaries. The root views contain
no work-area clip or storyboard for the whole flyout.
[Acrylic background sources](https://learn.microsoft.com/en-us/uwp/api/windows.ui.xaml.media.acrylicbackgroundsource)
· [Acrylic tint opacity](https://learn.microsoft.com/en-us/uwp/api/windows.ui.xaml.media.acrylicbrush.tintopacity)

DesktopFlyouts hosts CoreWindow as a child of a desktop HWND. The stock flyout's
top-level view HWND belongs to ShellExperienceHost. `GetWindowBand` reported
`ZBID_DESKTOP` for `Shell_TrayWnd` on both the 17763.1 guest and 26300.10075 host.

DesktopFlyouts passes the display work area to DWM on x64 1507 and 1809.
The earlier 1809 fallback kept both HWNDs at the resolved flyout bounds and
used the XAML root's translation and opacity curves. The layout panel's
stationary rectangle clipped the translating content and its `AcrylicBrush`.
That animated fallback has been removed: CoreWindow opening and closing now
use the native DWM request, and visibility changes immediately if DWM is
unavailable or rejects it. Swipe motion remains a separate XAML Storyboard.

For an **experimental UWP** path on 1809, try the preview system
island with Native1 for `AttachToWindow` and `get_WindowHandle`.
Query Native2 independently for optional pretranslation, handle
`E_NOINTERFACE`, and use the ordinary dispatch path when it is missing.
Apply the change to the library and its sample host. Gate
`XamlRoot` and build the 1809 template without `ThemeShadow`
or direct reads of `UIElement.Shadow`. Validate Native1 attachment,
packaged startup and keyboard focus on a logged-on session.
The WinUI flavor's Windows App SDK floor is 1809.
[UWP host implementation](../src/DesktopFlyouts.Shared/Hosting/XamlIslandHostWindow.cs)
· [UWP sample host](../samples/DesktopFlyouts.SampleApp.Uwp/Views/MainWindow.cs)
· [Windows App SDK supported OS versions](https://learn.microsoft.com/en-us/windows/apps/get-started/versioning-overview)

## Windows 10 build 1903

The x64 18362.1 shell keeps the desktop volume and network path.
`twinui.dll` uses show `0x18021588c`, placement `0x180214ec0`
and dismiss `0x180213e60`. Placement includes monitor DPI scaling
and a branch that uses the Immersive Window Manager. The dismiss
path destroys the view and can restore foreground focus to the
tray on the relevant monitor. ShellExperienceHost's launch routine
at `0x1400054c0` still has a `CoreApplication.CreateNewView` branch.

### Animation and transparency

The outer transition retains the same edge targets, fade endpoints,
and scaled 80-unit offsets as 1809. In `uDWM.dll`, the corresponding
`CFlyoutPopup` methods are at `0x180002410` and `0x180004240`.
The DWM calls still go through `DwmpBeginTransitionRequestWithGUID`
and `DwmpTransitionWindowWithRects`. The observed call sites
establish the geometry and alpha endpoints. Timing and easing remain
unverified.

The HWND side still selects accent state **5** on show and **0** on
hide. In `twinui.dll`, the relevant functions are
`SetBorderAccent` (`0x180215664`) and the desktop view's
`ShowBorder` (`0x18021dc10`). In `uDWM.dll`,
`CAccent::UpdateAccentPolicy` (`0x180028660`) still has the
`AcrylicHostBackdrop` branch. The accent-state arguments for 1809
and 1903 were verified in x64 disassembly, where the value is held
in a register across the edge-flag helper.

Both views keep the normal and accent Acrylic states and add
`LightThemeEnabledNormalAcrylic`. The neutral guest PRI's
shared dictionaries give this additional brush `TintOpacity`
of **0.85** in the dark resource dictionary and **0.853** in the
light dictionary. They still use `BackgroundSource=Backdrop`.
The ordinary solid-brush refresh code remains present in both DLLs
(`MtcUvc.dll!0x180004cac`, `NetworkUX.dll!0x180007d3c`).
This comparison establishes the available material states through code
and resources. The guest configuration and GPU-dependent fallback were
outside the static check.

1903 is the **public system XAML Island baseline for UWP**. It is the
first documented version for Native2 and supplies `XamlRoot` and
`ThemeShadow`. Validate the project through its normal package and
message loop in a logged-on session. A public API or IID in the OS
establishes the feature floor. The runtime, framework dependencies,
and package install/start need their own test on this exact guest.
[System XAML hosting API](https://learn.microsoft.com/en-us/windows/uwp/xaml-islands/using-the-xaml-hosting-api)
· [Native2 requirements](https://learn.microsoft.com/en-us/windows/win32/api/windows.ui.xaml.hosting.desktopwindowxamlsource/nn-windows-ui-xaml-hosting-desktopwindowxamlsource-idesktopwindowxamlsourcenative2)
