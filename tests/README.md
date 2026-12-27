# Windows UI tests

WinUI and UWP compile the same test cases from `DesktopFlyouts.UnitTests.Shared`.
The UWP project also tests its WinRT collection interfaces and Win2D effects.
Both apps use MSTest and Microsoft.Testing.Platform on an interactive desktop.

The UWP package uses a full-trust XAML Islands host like the UWP sample.
It initializes an empty XAML source before the first control, runs UI tests
on the XAML dispatcher, and keeps dynamic code disabled for the ABI tests.
Passive flyouts use `NoActivateOnOpen` on UWP because `NeverActivate` can
terminate the process in InputHost.dll. Tests that need focus request activation.

## Checking resize jitter on Windows

The default tests on both platforms check the host HWND and the island's XAML bounds on
`CompositionTarget.Rendered`. For a second check against the composed desktop,
enable the optional pixel tests on an unlocked, interactive Windows desktop.
Keep the bottom-right corner of the primary work area unobstructed during the run.
Use a non-elevated Visual Studio Developer PowerShell with Developer Mode or
the required sideloading policy enabled.

```powershell
$project = "tests/DesktopFlyouts.UnitTests.WinUI/DesktopFlyouts.UnitTests.WinUI.csproj"
msbuild $project /restore /p:Configuration=Release /p:Platform=x64 /p:AppxBundle=Never /p:AppxPackageSigningEnabled=false /p:EnableDesktopCaptureTests=true
dotnet test --project $project -c Release -p:Platform=x64 -p:EnableDesktopCaptureTests=true --no-build --report-trx --filter "FullyQualifiedName~Desktop_pixels_keep"

$project = "tests/DesktopFlyouts.UnitTests.Uwp/DesktopFlyouts.UnitTests.Uwp.csproj"
msbuild $project /restore /p:Configuration=Release /p:Platform=x64 /p:AppxBundle=Never /p:AppxPackageSigningEnabled=false /p:EnableDesktopCaptureTests=true
msbuild $project /t:InvokeTestingPlatform /p:Configuration=Release /p:Platform=x64 /p:EnableDesktopCaptureTests=true "/p:TestingPlatformCommandLineArguments=--report-trx --filter FullyQualifiedName~Desktop_pixels_keep"
```

The opt-in build includes `System.Drawing.Common` in the test app only. Rebuild
without the property to restore the default suite before using `--no-build` again.

The LTR and RTL tests resize a green marker inside a flyout. A background thread
waits for DWM, reads the 280 × 200 DIP test area in screen pixels, and measures
two lines through the marker. The next resize starts only when the requested
size is visible. The marker's right and bottom edges must stay fixed to the pixel.
Only measurements are logged to the TRX report. No images are saved.

Missing or obscured markers and nonconsecutive DWM refresh counts fail the
check. Retry on an idle desktop if capture was interrupted. Screen sampling
cannot guarantee that every transient XAML change reaches the display or is
sampled. Run both checks when diagnosing a single-frame jump.
