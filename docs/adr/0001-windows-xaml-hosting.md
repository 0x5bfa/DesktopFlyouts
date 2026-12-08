# 0001. Use CoreWindow on Windows 10 and XAML Islands on Windows 11

- Status: Accepted
- Decision date: 2026-12-03

## Context

DesktopFlyouts.Uwp covers Windows 10 1507 through 22H2 and Windows 11. Windows 10
1507 lacks the desktop XAML Islands APIs. Windows 10 1809 offered a preview, and
1903 was the first documented release. Covering 1507 therefore requires a
hosting path that can initialize System XAML without the desktop Islands APIs.

## Decision

Ship both hosting backends in the .NET 10 `DesktopFlyouts.Uwp` package. Use
XamlHostingKit's CoreWindow host for desktop flyouts on Windows 10 and the
desktop XAML Islands backend on Windows 11. Keep one library project and
package, with separate sample hosts for CoreWindow and XAML Islands so each
sample can target its supported Windows generation and dependencies.

Use one hosting path across the Windows 10 support range. This makes the
startup sequence consistent and avoids a second Windows 10 compatibility
boundary at build 18362. On Windows 11, the existing XAML Islands path uses the
documented desktop hosting APIs.

## Alternatives considered

- **Use XAML Islands starting with Windows 10 1903.** This would use documented
  APIs on more releases. It would also introduce a second startup path within
  Windows 10 while retaining CoreWindow for earlier releases.
- **Ship CoreWindow in a separate package.** This would give each backend its
  own package and dependencies. A unified package keeps the common flyout API
  and gives consumers targeting both generations a single package reference.

## Consequences

- The library selects the flyout backend from the running OS build. Applications
  targeting Windows 10 start the system XAML application through
  `XamlHostingKit.XamlApplication`; the Windows 11 sample starts the desktop
  XAML Islands host.
- The CoreWindow path relies on private System XAML APIs through XamlHostingKit.
  Its compatibility needs to be tested on the Windows builds it targets. The
  two backends require separate runtime checks even though they ship together.
- Windows 10 1507 deployments use unpackaged output with `resources.pri` beside
  the executable. Framework-dependent builds require the matching .NET Desktop
  Runtime; Native AOT publishing produces self-contained output.

## References

- [Windows 10 flyout research](../windows-compatibility-research.md)
- [UWP sample and VM setup](../development.md#test-on-older-windows-builds)
- [CoreWindow sample project](../../samples/DesktopFlyouts.SampleApp.UwpCoreWindow/)
- [XAML Islands sample startup](../../samples/DesktopFlyouts.SampleApp.Uwp/Program.cs)
