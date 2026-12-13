# AGENTS.md

DesktopFlyouts provides lightweight desktop flyouts, menu flyouts, and tray icon integration for
Windows App SDK / WinUI 3, UWP / WinUI 2, and Uno Platform on Linux / X11.

- Start with `git status --short --branch` to understand the current branch and uncommitted changes.
- Most runtime behavior lives in `src/DesktopFlyouts.Shared` behind `#if WASDK`, `#if UWP`, and `#if HAS_UNO`. Keep all branches building when changing shared files.
- Uno defines both `WASDK` and `HAS_UNO`; use `WASDK && !HAS_UNO` for Windows App SDK-specific code.
- Follow `.editorconfig`: UTF-8, CRLF, a final newline, spaces, and 4-space indentation. `.gitattributes` enforces `text=auto eol=crlf`. Preserve existing indentation in project files.
- Follow existing code patterns and dependency property generation conventions. Avoid broad refactors when fixing focused behavior.
- Do not edit generated `bin`, `obj`, or `Generated Files` output.
- Keep usage documentation in `docs/README.md` and the detailed public API reference in `docs/api-reference.md`. Update affected examples, signatures, defaults, platform availability, and links when APIs or behavior change.
- Update `CHANGE_LOG.md` when a change affects public APIs, runtime behavior, platform support, or other notable user-facing functionality or documentation. Add entries under `Unreleased` until the next release is tagged; keep existing release sections tied to their tags.
- Describe breaking changes and their migration steps in the changelog. Keep release history and migration notes out of the usage guide and API reference; those documents should describe the current API.
- Build the libraries and their samples one command at a time, and inspect each result before continuing. Shared runtime changes require checking all three library flavors. Use `/p:AppxBundle=Never` to avoid unnecessary Windows app bundle generation.
- Use Visual Studio's MSBuild for UWP sample projects so the XAML compiler runs correctly; `dotnet msbuild` may leave `InitializeComponent` ungenerated.
- WinUI and UWP builds require Windows; skip them on other platforms. Uno / X11 runtime validation requires Linux. Report checks that could not be run and why.
- For historical Windows testing, see the [VMware lab guide](docs/development.md). Use VMware CLI and guest operations for automation, and confirm the guest build and snapshot before running tests.
- Do not launch sample apps or other UI applications, including the WinUI and UWP test apps, unless the user explicitly requests it. Validate with builds and non-UI checks by default.
- If an explicitly requested launch involves the packaged WinUI sample, register its generated `AppxManifest.xml` and launch through `shell:AppsFolder`, rather than running its executable directly. Stop running samples before rebuilding only if their output files are locked.
- `NETSDK1057` preview SDK messages can appear on this machine. Treat them as environment notices unless accompanied by a build failure.
- Both Windows test apps use `MSTest.Sdk` and Microsoft.Testing.Platform (MTP), selected in `global.json`. Build each with Visual Studio's MSBuild: `msbuild tests/DesktopFlyouts.UnitTests.<Flavor>/DesktopFlyouts.UnitTests.<Flavor>.csproj /restore /p:Configuration=Release /p:Platform=x64 /p:AppxBundle=Never /p:AppxPackageSigningEnabled=false`.
- Only when the user explicitly requests UI test execution on an interactive Windows desktop, run WinUI with `dotnet test --project tests/DesktopFlyouts.UnitTests.WinUI/DesktopFlyouts.UnitTests.WinUI.csproj -c Release -p:Platform=x64 --no-build --report-trx`. The modern .NET 10 UWP project runs in AppContainer, which native `dotnet test` does not support; run it from a non-elevated shell with `msbuild tests/DesktopFlyouts.UnitTests.Uwp/DesktopFlyouts.UnitTests.Uwp.csproj /t:InvokeTestingPlatform /p:Configuration=Release /p:Platform=x64 /p:TestingPlatformCommandLineArguments=--report-trx`. Both packaged hosts require Developer Mode or a suitable sideloading policy. MTP owns deployment; do not invoke VSTest or run the packaged executable directly.
- Before finishing, run `git diff --check` and verify that changed text files use CRLF.
- Build release packages with `msbuild .nuget/DesktopFlyoutsPack.proj /t:Pack /p:Configuration=Release`, not an architecture-specific `dotnet pack`. Set `PackageOutputPath` to choose the output directory and `PackageVersion` to override the version. `Flavor` selects `All` (default), `WinUI`, `Uwp`, or `Uno`. WinUI/UWP require Visual Studio MSBuild and contain AnyCPU references plus x86/x64/ARM64 runtime implementations. Uno is AnyCPU and can be packed with `dotnet msbuild .nuget/DesktopFlyoutsPack.proj /t:Pack /p:Flavor=Uno`. Shared Windows packing rules are scoped to the two libraries in `Directory.Build.targets`.
- Validate local packages with `./.nuget/Test-Packages.ps1 -PackageDirectory <feed> -PackageVersion <version>`. It checks PE architectures and builds sample consumers using the local packages without launching them. Use a unique prerelease version for validation to avoid reusing the NuGet cache. ARM64 UI tests require an ARM64 Windows runner; `Directory.Build.props` disables Native AOT for x86.
- Summarize the changes, validation results, and any remaining risks or limitations.
