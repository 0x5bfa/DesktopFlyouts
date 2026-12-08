# Development of Desktop Flyouts

See the [architecture decision records](adr/) for design decisions and their rationale.

## Source layout

`src/DesktopFlyouts.Shared` groups code by feature. `Flyout` contains the `DesktopFlyout`
partials. `DesktopFlyout.Transitions.cs` coordinates opening and closing, and
`DesktopFlyout.Animations.cs` defines how the flyout moves and fades. Sizing and layout
primitives live under `Flyout/Layout`, and positioning primitives live under `Flyout/Placement`.
Island and menu controls live in `FlyoutIsland` and `MenuFlyout`.

`Hosting` contains the host contract and Windows XAML Islands host. The UWP project adds
`Hosting/CoreWindow`, and the Uno project provides its X11 host under `Hosting`. Look in
`Tray` for tray icons, `Taskbar` for taskbar state and theme detection, and `Interop` for
native API bindings and window helpers. Backdrop implementations live in `Backdrops`, with
XAML resource dictionaries in each platform project's `Themes` folder.

`DesktopFlyouts.Shared.projitems` lists the shared source and generator inputs imported by
the three library projects. Update its paths when moving or adding shared files.

## Test on older Windows builds

[Windows 10 flyout research](windows-compatibility-research.md) compares API presence and
volume and network flyout hosting on builds 10240, 17763, and 18362.

### Run the UWP sample

The existing `DesktopFlyouts.SampleApp.Uwp` project is the WinUI 2.8 / XAML Islands sample for
Windows 11, with a minimum target of build 22000. Select it as the startup project, use x64, and
launch with **Local Machine (Packaged)** so the `Microsoft.UI.Xaml.2.8` framework dependency is
present.

For the legacy CoreWindow host, select `DesktopFlyouts.SampleApp.UwpCoreWindow` as the startup
project and choose `Debug|x64` with the **Windows 10 1507 (Unpackaged)** or **Windows 10 1809
(Unpackaged)** launch profile. This separate project targets 10.0.10240 and has no WinUI 2.8
reference. The XamlHostingKit settings window opens at startup. Use it to switch examples,
customize them, or exit. Left-click the tray icon to open or close the current example.
Closing the settings window leaves the tray icon running. Right-click the icon to reopen it.
The **Local Machine
(Unpackaged)** profile runs it on the host.

The 10.0.10240 target controls the Windows API surface used to compile the CoreWindow sample.
Its framework-dependent build requires the matching .NET Desktop Runtime installed in the guest.

Build with Visual Studio MSBuild so the UWP XAML compiler runs. When debugging remotely, make the
build output, native DLLs, and `resources.pri` available to the guest.

For remote debugging, start `msvsmon.exe` with Windows Authentication in the guest.
On the host, run `subst V: D:\` in the session running Visual Studio. In the guest debugger's
session, run `net use V: "\\vmware-host\Shared Folders\D" /persistent:yes` to map the same
repository. Choose the profile and press F5 after making the build output accessible to the
guest and installing the required .NET Desktop Runtime for framework-dependent builds.

If the 1809 guest reports `0xC0000006` when running from the VMware share, copy the
entire build output to `C:\Users\Public\Documents\DesktopFlyouts1809`
on both the host and guest. Visual Studio checks the host path before launching the
executable on the guest. Select **Windows 10 1809 (Unpackaged)** in the CoreWindow sample to
debug the guest's local copy. Copy the output to both machines again after each rebuild.

For an unpackaged x64 Native AOT publish of the sample:

```powershell
msbuild samples/DesktopFlyouts.SampleApp.UwpCoreWindow/DesktopFlyouts.SampleApp.UwpCoreWindow.csproj /restore /t:Publish /p:Configuration=Release /p:Platform=x64 /p:RuntimeIdentifier=win-x64 /p:SelfContained=true /p:WindowsPackageType=None /p:AppxBundle=Never
```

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
