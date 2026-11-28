# Development of Desktop Flyouts

## Test on older Windows builds

[Windows 10 flyout research](windows-compatibility-research.md) compares API presence and
volume and network flyout hosting on builds 10240, 17763, and 18362.

### Run the C# CoreWindow sample

Set `DesktopFlyouts.SampleApp.UwpCoreWindow` as the startup project in Visual
Studio and choose `Debug|x64`. Start `msvsmon.exe` with Windows Authentication
in the guest. Select the **Windows 10 1507** or **Windows 10 1809** launch profile
and press F5. Visual Studio builds on the host and launches the output on the
selected VM under the managed .NET Framework debugger.

The launch profiles use `V:` on both machines to reach the same build output.
In the Windows session running Visual Studio on the host, run `subst V: D:\`.
In the Windows session running `msvsmon.exe` on the guest, run
`net use V: "\\vmware-host\Shared Folders\D" /persistent:yes` to map the
read-only VMware share. Use the same sign-in and elevation level as the
corresponding debugger. Recreate the host's `subst` mapping after signing out.
The EXE, configuration file, library DLL, and compiled `App.xbf`, `Flyout.xbf`, and
`Themes\Generic.xbf` resources are available
at `V:\source\DesktopFlyouts\samples\DesktopFlyouts.SampleApp.UwpCoreWindow\bin\x64\Debug\net46`
after each build.

Build the sample with Visual Studio MSBuild and the Windows SDK XAML compiler.
The sample retains its Win32 `Program.Main` entry point. It gives
`XamlApplication.Start` a factory that returns the `App` instance, calls
`App.Start` after the CoreWindow host is ready, and runs the returned scope.
`App.Start` creates the `DesktopFlyout` and its compiled `FlyoutContent` on the
host's STA, adds the content as an island, and registers the tray icon. Keep the
XBF files beside the executable when deploying it. Left-click the notification
icon to show the flyout; right-click it to exit.
With desktop transparency enabled, the popup applies blur inside the flyout's
window bounds. During a slide, the host sizes its HWND to the visible portion
of the flyout and moves the full-size CoreWindow child within it. The single
sample island fills the configured flyout height.

### Run the 1507 Win32 popup sample

Set `DesktopFlyouts.SampleApp.UwpCoreWindow1507` as the startup project and choose
`Debug|x64`. With `msvsmon.exe` running in the 10240 guest, use the
**Remote Windows Debugger** and set its deployment directory and remote command.
The solution enables deployment for this configuration. Visual Studio deploys
the EXE and [`Flyout.xaml`](../samples/DesktopFlyouts.SampleApp.UwpCoreWindow1507/Flyout.xaml)
to the same guest directory. The sample reads the XAML file beside the EXE at startup.
For manual testing, the project's `x64/Debug/` folder contains both files.

Open the notification area overflow if the sample icon is hidden. Left-click
the icon to toggle the popup, click **Dismiss** or press Escape to close it,
and right-click the icon to exit the sample. With desktop transparency
enabled, the popup requests DWM blur-behind and draws a translucent system
XAML background over it. Try it over a patterned window or wallpaper to
check the effect. During the slide, the popup's outer HWND stays inside
the monitor work area and clips the full-size XAML child. It reads the slide
and opacity timings for the 1507 tray storyboards from the active theme.
The debugger output reports which tracks came from the theme. If a track
is unavailable, the sample uses its own timing. XAML content fades while
the DWM backdrop slides.

The debugger output records hosted CoreWindow creation, XAML initialization,
the background transparency and blur HRESULTs, and `Hosted XAML Loaded`.
Startup uses the legacy presenter initialization path if CoreWindow hosting
initialization leaves no XAML application. The error dialog includes the
HRESULTs from both startup paths so they can be captured without a debugger.

### Build the 1507 native UWP probe

Open `DesktopFlyouts.slnx` and select `Debug|x64` or `Release|x64` to build
`DesktopFlyouts.SampleApp.Uwp1507`. Install **C++ Universal Windows Platform tools
(Latest MSVC)** in Visual Studio Installer on the development host. The sample uses the
v145 C++ toolset and Windows SDK 10.0.26100.0. Its manifest targets build 10240. To build
the unsigned AppX from a Visual Studio developer shell, run:

```powershell
msbuild samples/DesktopFlyouts.SampleApp.Uwp1507/DesktopFlyouts.SampleApp.Uwp1507.vcxproj /t:Pack1507 /p:Configuration=Release /p:Platform=x64 /p:AppxBundle=Never
```

The unsigned AppX and its executable are in
`samples/DesktopFlyouts.SampleApp.Uwp1507/x64/Release/`. Sign the AppX with a certificate
matching its manifest publisher before installing it in the guest.

In the 1507 guest, check that the main window displays **System XAML in the main view**.
Select **Create secondary XAML view** to create a `CoreApplicationView`, set the new
view's `Window.Content` on its dispatcher, and call `Window.Activate()`. The log
records the main and secondary view IDs, UI thread IDs, CoreWindow HWNDs, `Loaded`
events, first nonzero layout sizes, and HRESULTs. The same entries go to the debugger.

On build 10240, both views reported `Loaded` and a nonzero layout size. The secondary
view had its own UI thread and CoreWindow HWND, and both events arrived before
standalone presentation was requested. The guest subsequently accepted the
standalone presentation request.

Select **Show prepared view** to try public standalone presentation and verify the
secondary XAML visually. Windows may defer layout until the view is presented. Use
**Close secondary view** in that view to repeat the test.

**Run DWM flyout probe** exercises the separate
[`TrayFlyoutView.cpp`](../src/DesktopFlyouts.Uwp1507/TrayFlyoutView.cpp) path for taskbar-edge
placement and the build 10240 DWM transition exports. It uses the monitor work area to
identify a single reserved edge. This probe reports an error if
Windows wraps the view in a separate application frame. The shell presents its tray
views through its internal `IViewWrapper`. The debugger output identifies the
window operation that returned an error and its HRESULT.

### Remote debug the 1507 native UWP sample

Set `DesktopFlyouts.SampleApp.Uwp1507` as the startup project and choose `Debug|x64`.
The project's native UWP **Remote Machine** configuration points to
`10.100.40.0:4026` and uses Windows Authentication. With `msvsmon.exe` running and
development deployment enabled on the 1507 guest, press F5 to deploy and debug
the sample. Change the endpoint under **Configuration Properties > Debugging** if
the guest address differs.

### Local VMware lab

The VMware Workstation lab on the Windows development host uses `D:\vms\ISO` for installation media and `D:\vms\Machines` for VM files. Run one guest at a time. The host runs Visual Studio and builds the app. The guest receives the build output and any dependencies needed for that test.

| Windows version | Build | Guest name | VMnet1 address | Remote debugger | Snapshot with Remote Tools |
| --- | --- | --- | --- | --- | --- |
| Windows 10 1507 | `10240.16384` | `WIN10-10240` | `10.100.40.0/16` | `win10-10240:4026` | `01 - Debug Ready` |
| Windows 10 1809 | `17763.1` | `WIN10-17763` | `10.100.69.99/16` | `win10-17763:4026` | `01 - Ready` |
| Windows 10 1903 | `18362.30` | `WIN10-18362` | `10.100.71.186/16` | `win10-18362:4026` | `01 - Debug Ready` |

All three guests are x64 Windows 10 Pro. Check the project's minimum OS version, package manifest, and runtime requirements before choosing a guest. Use 10240 for software that targets 1507. Keep the project's supported OS settings when testing compatibility.

### Create a VM

1. Verify the architecture, edition, build, and servicing revision of the installation image with `Get-WindowsImage`. For an ISO, mount it on the host and inspect `sources\install.wim` or `sources\install.esd`. Check the image contents even if the filename says `x64`.
2. For an ISO install, use **Custom (Advanced)** in Workstation and choose **I will install the operating system later**. Select Windows 10 x64, name the VM `WIN10-<build>`, and configure one socket with four cores, 8 GiB RAM, and a growable SATA disk. A single 60 GiB virtual disk is a suitable default. Use UEFI for a new ISO install and enable 3D acceleration if supported. Attach the ISO and install Windows with a local account such as `developer`.
3. For a headless install from an ESD, create and mount a new staging disk on the host, then apply the desired image to its Windows partition with `DISM /Apply-Image`. Create boot files with `BCDBoot` for the selected firmware and configure OOBE with an answer file. The BIOS path also uses `bootsect /nt60 <staging-system-drive>: /mbr`, targeting only the mounted staging disk. Detach the staging disk before conversion. The conversion used a fixed VHD as staging, excluded the VHD footer, described the remaining sectors as a VMware flat extent, and ran `vmware-vdiskmanager -r <flat-descriptor.vmdk> -t 0 <guest.vmdk>` to create the growable disk. The 1903 VM was built this way from Pro image index 9 in `Windows10-1903-x64.esd`, using a BIOS/MBR SATA disk. Its ESD SHA-1 is `A7D24D7A7D015D2FA858702C679EC47C9C5C6A6F`.
4. After OOBE, shut down and take `00 - Vanilla` before installing VMware Tools or application dependencies. Use this name only for a baseline captured at that point.
5. Install compatible VMware Tools, restart, and verify that Tools is running. The existing guests use VMware Tools 13.1.5. If editing a VMX directly, back it up and shut the guest down first.

Keep the guests offline during setup and testing. Leave Windows Update and the image's servicing revision untouched.

### Configure networking and file transfer

- Use **VMnet1** for the guest's only network adapter. VMnet1 is host-only with DHCP disabled, subnet `10.100.0.0/16`, and host address `10.100.0.1`. Keep NAT and bridged adapters disconnected from these guests.
- Use the low 16 bits of the build number as the final two IP octets. For example, `17763 = 69 × 256 + 99` gives `10.100.69.99`. Check address availability before assigning a new address. For additional guests on the same build, record an explicit unused address.
- In the guest, identify its VMware adapter with `Get-NetAdapter`. Set the static IPv4 address with `New-NetIPAddress -InterfaceAlias <adapter> -IPAddress <guest-ip> -PrefixLength 16`. Remove obsolete addresses, default routes, and custom DNS servers from that adapter. Set the computer name to `WIN10-<build>` and restart if the name changed.
- Add the matching name and address to the host's `%SystemRoot%\System32\drivers\etc\hosts` file, preserving unrelated entries. Use the hostname for debugging. Confirm the guest's address with `vmrun getGuestIPAddress` and check name resolution on the host.
- Configure the VMware shared folder `D` as read-only, backed by the local lab's `D:\`. In the guest it appears at `\\vmware-host\Shared Folders\D`. Build on the host, then copy only the artifacts needed for a test to a guest-local directory. A small file copy followed by a hash comparison verifies the transfer.

### Automate the lab from the host

Use VMware's CLI and guest operations for headless work. These are the basic inventory and power commands in host PowerShell.

```powershell
$vmrun = 'C:\Program Files\VMware\VMware Workstation\vmrun.exe'
$vmx = 'D:\vms\Machines\Win10-17763\Win10-17763.vmx'

& $vmrun -T ws listHostNetworks
& $vmrun -T ws list
& $vmrun -T ws listSnapshots $vmx showTree
& $vmrun -T ws start $vmx nogui
& $vmrun -T ws checkToolsState $vmx
& $vmrun -T ws getGuestIPAddress $vmx
& $vmrun -T ws stop $vmx soft
```

Guest commands and VIX file transfers require working VMware Tools and valid guest credentials. For this lab, the host reads the local account with `Import-Clixml` from `%LOCALAPPDATA%\VmLab-<build>.credential.xml` and passes it to `VixVM_LoginInGuest` through Workstation's `vix.dll` in-process. If credentials need to be re-created, the operator can pipe `Get-Credential` to `Export-Clixml` under the same Windows account on the host. Windows protects the credential with DPAPI. Keep credential files outside the repo and shared drive, and keep passwords out of command-line arguments and logs.

Run guest configuration in Windows PowerShell with the required administrator rights. Check the guest's OS build, computer name, and target adapter before changing settings. Guest operations can run outside the interactive desktop, so use a logged-on guest session for an explicitly requested UI test. Follow the build and test guidance in `AGENTS.md`.

### Configure Remote Tools and capture the ready snapshot

1. Reuse matching Remote Tools already installed in the guest, or copy the full `Common7\IDE\Remote Debugger` directory from the host Visual Studio installation. The lab uses VS 2026 Remote Tools 18.12, with the x64 monitor and its x86 companion. Check the monitor's version and Microsoft signature or match it against the verified host copy.
2. Configure `msvsmon.exe` for Windows Authentication on TCP 4026 and allow the designated guest account. Register an interactive scheduled task to start it when that account logs on. Scope the guest's inbound TCP 4026 rule to the monitor and host `10.100.0.1`. Use the same scope for TCP 4025 if debugging x86 processes through the x64 monitor. Keep Windows Firewall enabled.
3. Enable trusted-package sideloading where required. Keep application dependencies out of the baseline and install them as part of testing. The 1903 guest uses the `AllowAllTrustedApps` policy for signed test packages.
4. Verify the monitor starts, owns the listener, and accepts TCP connections from the host. The listener can belong to a child `msvsmon.exe` process. Check the scheduled task and its logon trigger. Only run a Visual Studio attach test when the user requests it, and report separately whether the attach succeeded. The initial lab setup verified TCP on all three guests and a Windows-authenticated native attach on 17763.
5. Shut down gracefully, then use `vmrun -T ws snapshot <VMX> "01 - Debug Ready"` unless the VM's agreed ready snapshot uses another name. Confirm the resulting tree with `vmrun listSnapshots <VMX> showTree`. Preserve `00 - Vanilla` and any existing ready snapshot unless the user has approved replacing it. On 10240 and 18362, the older `01 - Ready` predates Remote Tools.

For project builds, use the Visual Studio MSBuild commands in `AGENTS.md`. When testing a packaged app, check the signing certificate and package dependencies before registering it in the guest. For the Windows test apps, let Microsoft.Testing.Platform handle deployment as described in that file.
