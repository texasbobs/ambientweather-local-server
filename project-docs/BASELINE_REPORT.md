# Phase 0 baseline — original ALS .NET 6 solution

**2026-12-23 · Windows 10.0.26300 x64 · HEAD `49a4b48d7b3c8dd3ad03351ae761a6c1c5efc4a1`**

**Build reproduced. Test execution blocked before discovery.** Restore succeeded for all four projects in `src/AmbientWeatherLocalServer.sln`. The Debug build succeeded with one compiler warning after isolating an editor-specific MSBuild import. Windows Application Control prevented NUnit from loading the assembly. Zero tests executed. The Phase 0 test milestone remains open.

## Installation and isolation

The [official Microsoft PowerShell installer](https://dot.net/v1/dotnet-install.ps1) had a valid Microsoft Corporation Authenticode signature. It ran in a child PowerShell process with `-NoProfile -ExecutionPolicy Bypass` for the installer only. The SDK archive from builds.dotnet.microsoft.com was 265,214,223 bytes both remotely and locally. Installation exited 0 without warnings. The destination did not previously exist.

~~~powershell
$s = Join-Path $env:TEMP 'als-6.0.428-dotnet-install.ps1'
Invoke-WebRequest -UseBasicParsing https://dot.net/v1/dotnet-install.ps1 -OutFile $s
# Proceed only after checking the Microsoft signature
Get-AuthenticodeSignature $s
powershell.exe -NoProfile -ExecutionPolicy Bypass -File $s -Version 6.0.428 -Architecture x64 -InstallDir "$env:LOCALAPPDATA\dotnet6" -NoPath
~~~

| Verification | Result |
|---|---|
| Isolated host | `%LOCALAPPDATA%\dotnet6\dotnet.exe`, x64, 6.0.36, commit f1dd57165b |
| Isolated SDK | 6.0.428, commit ef6f5ce48c, RID win10-x64, MSBuild 17.3.4+a400405ba |
| Isolated runtimes | Microsoft.NETCore.App, Microsoft.AspNetCore.App and Microsoft.WindowsDesktop.App all 6.0.36 |
| Default host before and after | `C:\Program Files\dotnet\dotnet.exe` |
| System SDK inventory before and after | 10.0.405 only, confirmed as default with dotnet --version after installation |
| System runtime inventory before and after | Microsoft.AspNetCore.App 10.0.16, Microsoft.NETCore.App 6.0.11 and 10.0.16, Microsoft.WindowsDesktop.App 6.0.11 and 10.0.16 |
| PowerShell execution policy before and after | MachinePolicy, UserPolicy, Process, CurrentUser and LocalMachine all Undefined |
| SDK selection | Explicit isolated executable, no global.json or permanent PATH changes |

## Reproduction commands

The following PowerShell commands summarize the successful build environment and the attempted full test run. Settings were scoped to child processes. The first restore and first build initially inherited the two editor imports cleared below. No project or IDE configuration was edited.

~~~powershell
$env:DOTNET_ROOT = "$env:LOCALAPPDATA\dotnet6"
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_NOLOGO = '1'
$d = "$env:DOTNET_ROOT\dotnet.exe"
$s = 'src/AmbientWeatherLocalServer.sln'
& $d --info
& $d --version
$env:CustomAfterMicrosoftCommonCrossTargetingTargets = $null
$env:CustomAfterMicrosoftCommonTargets = $null
& $d restore $s
& $d build $s -c Debug --no-restore
& $d test $s -c Debug --no-build --no-restore --logger 'console;verbosity=detailed'
~~~

## Restore and build diagnostics

The initial restore exited 0 with no warnings or errors. Core, UnitTests and Common each reported 1.73 seconds and Api reported 2.8 seconds. Existing NuGet caches were retained. This was an in-place baseline, not a fresh-machine restore. WebUI is outside the solution.

The first build exited 1. VS Code C# Dev Kit 11.12.10 supplied an MSBuild task requiring System.Runtime 10.0.0.0. Clearing only the two inherited target imports for subsequent processes allowed the original .NET 6 build to run. Below are the command logs with local paths shortened.

~~~text
MSBuild version 17.3.4+a400405ba for .NET
%USERPROFILE%\.vscode\extensions\ms-dotnettools.csdevkit-11.12.10-win32-x64\dist\msbuild\Microsoft.NET.ProjectData.targets(312,5): error MSB4062: The "Microsoft.NET.ProjectData.Tasks.GetProjectDataCachePathTask" task could not be loaded from the assembly %USERPROFILE%\.vscode\extensions\ms-dotnettools.csdevkit-11.12.10-win32-x64\dist\msbuild\Microsoft.NET.ProjectData.Tasks.dll. Could not load file or assembly 'System.Runtime, Version=10.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a'. The system cannot find the file specified. Confirm that the <UsingTask> declaration is correct, that the assembly and all its dependencies are available, and that the task contains a public class that implements Microsoft.Build.Framework.ITask. [src\Common\Common.csproj]

Build FAILED.

%USERPROFILE%\.vscode\extensions\ms-dotnettools.csdevkit-11.12.10-win32-x64\dist\msbuild\Microsoft.NET.ProjectData.targets(312,5): error MSB4062: The "Microsoft.NET.ProjectData.Tasks.GetProjectDataCachePathTask" task could not be loaded from the assembly %USERPROFILE%\.vscode\extensions\ms-dotnettools.csdevkit-11.12.10-win32-x64\dist\msbuild\Microsoft.NET.ProjectData.Tasks.dll. Could not load file or assembly 'System.Runtime, Version=10.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a'. The system cannot find the file specified. Confirm that the <UsingTask> declaration is correct, that the assembly and all its dependencies are available, and that the task contains a public class that implements Microsoft.Build.Framework.ITask. [src\Common\Common.csproj]
    0 Warning(s)
    1 Error(s)

Time Elapsed 00:00:00.72
~~~

The repeated restore and build exited 0. The one unique warning is CS8629 at `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs:738`. The code checks SoilHum1 before reading SoilHum4.Value. The defect remains unchanged.

~~~text
Determining projects to restore...
  All projects are up-to-date for restore.
MSBuild version 17.3.4+a400405ba for .NET
  Common -> src\Common\bin\Debug\net6.0\Common.dll
src\Core\MetricsHandlers\PrometheusMetrics\PrometheusHandler.cs(738,10): warning CS8629: Nullable value type may be null. [src\Core\Core.csproj]
  Core -> src\Core\bin\Debug\net6.0\Core.dll
  UnitTests -> src\UnitTests\bin\Debug\net6.0\UnitTests.dll
  Api -> src\Api\bin\Debug\net6.0\Api.dll

Build succeeded.

src\Core\MetricsHandlers\PrometheusMetrics\PrometheusHandler.cs(738,10): warning CS8629: Nullable value type may be null. [src\Core\Core.csproj]
    1 Warning(s)
    0 Error(s)

Time Elapsed 00:00:04.34
~~~

## Test results

The unfiltered solution test command matched one assembly. Source inspection of `src/UnitTests/Common/ConfigurationTests.cs` indicates six ordinary tests and ten parameterized cases. This expected count of 16 was not verified by discovery. **Executed 0. No pass, failure or skip results were produced.** The command returned 0 despite an NUnit engine exception and FileLoadException 0x800711C7.

During the baseline run, Microsoft-Windows-CodeIntegrity/Operational events 3033 and 3077 confirmed that testhost.exe was prevented from loading UnitTests.dll under enterprise signing requirements. This is separate from PowerShell script execution policy. No application control settings were changed. Completion requires a policy-approved environment for running the built assembly. Rerun the unfiltered test command there and verify actual test counts.

~~~text
Test run for src\UnitTests\bin\Debug\net6.0\UnitTests.dll (.NETCoreApp,Version=v6.0)
Microsoft (R) Test Execution Command Line Tool Version 17.3.3 (x64)
Copyright (c) Microsoft Corporation.  All rights reserved.

Starting test execution, please wait...
A total of 1 test files matched the specified pattern.
src\UnitTests\bin\Debug\net6.0\UnitTests.dll
NUnit Adapter 4.2.0.0: Test execution started
Running all tests in src\UnitTests\bin\Debug\net6.0\UnitTests.dll
Exception NUnit.Engine.NUnitEngineException,    Exception thrown executing tests in src\UnitTests\bin\Debug\net6.0\UnitTests.dll
An exception occurred in the driver while loading tests.
   at NUnit.Engine.Runners.DirectTestRunner.LoadDriver(IFrameworkDriver driver, String testFile, TestPackage subPackage)
   at NUnit.Engine.Runners.DirectTestRunner.LoadPackage()
   at NUnit.Engine.Runners.DirectTestRunner.EnsurePackageIsLoaded()
   at NUnit.Engine.Runners.DirectTestRunner.Explore(TestFilter filter)
   at NUnit.Engine.Runners.MasterTestRunner.Explore(TestFilter filter)
   at NUnit.VisualStudio.TestAdapter.NUnitEngine.NUnitEngineAdapter.Explore(TestFilter filter) in D:\repos\NUnit\nunit3-vs-adapter\src\NUnitTestAdapter\NUnitEngine\NUnitEngineAdapter.cs:line 89
   at NUnit.VisualStudio.TestAdapter.NUnit3TestExecutor.RunAssembly(String assemblyPath, IGrouping`2 testCases, TestFilter filter) in D:\repos\NUnit\nunit3-vs-adapter\src\NUnitTestAdapter\NUnit3TestExecutor.cs:line 279
InnerException: System.IO.FileLoadException: Could not load file or assembly 'UnitTests, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'. An Application Control policy has blocked this file. (0x800711C7)
File name: 'UnitTests, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
   at System.Reflection.RuntimeAssembly.InternalLoad(ObjectHandleOnStack assemblyName, ObjectHandleOnStack requestingAssembly, StackCrawlMarkHandle stackMark, Boolean throwOnFileNotFound, ObjectHandleOnStack assemblyLoadContext, ObjectHandleOnStack retAssembly)
   at System.Reflection.RuntimeAssembly.InternalLoad(AssemblyName assemblyName, RuntimeAssembly requestingAssembly, StackCrawlMark& stackMark, Boolean throwOnFileNotFound, AssemblyLoadContext assemblyLoadContext)
   at System.Reflection.Assembly.Load(AssemblyName assemblyRef)
   at NUnit.Engine.Drivers.NUnitNetStandardDriver.Load(String testAssembly, IDictionary`2 settings)
   at NUnit.Engine.Runners.DirectTestRunner.LoadDriver(IFrameworkDriver driver, String testFile, TestPackage subPackage)
NUnit Adapter 4.2.0.0: Test execution complete
No test is available in src\UnitTests\bin\Debug\net6.0\UnitTests.dll. Make sure that test discoverer & executors are registered and platform & framework version settings are appropriate and try again.

Additionally, path to test adapters can be specified using /TestAdapterPath command. Example  /TestAdapterPath:<pathToCustomAdapters>.
~~~

## Dependency vulnerability inventory

The .NET 6 restore emitted no vulnerability warnings. The existing system SDK 10.0.405 was used solely for a separate NuGet advisory query against the restored net6.0 assets with restore disabled. The first query supplied the solution as a positional argument and exited 1 with “Unrecognized command or argument 'src/AmbientWeatherLocalServer.sln'.” The corrected query exited 0.

~~~powershell
& 'C:\Program Files\dotnet\dotnet.exe' package list --project $s --no-restore --vulnerable --include-transitive --format json
~~~

**Five distinct advisories affected six resolved package versions across all four solution projects.** Two advisories were High and three Moderate. Both instrumentation packages share one Moderate advisory. The table deduplicates project occurrences. These are package version matches, not evidence of exploitation. The query does not cover the unsupported runtime itself, WebUI, documentation or container dependencies.

| Package | Version | Severity | Advisory | Project exposure |
|---|---|---|---|---|
| OpenTelemetry.Exporter.Jaeger | 1.3.1 | Moderate | [GHSA-38h3-2333-qx47](https://github.com/advisories/GHSA-38h3-2333-qx47) | Api (direct), Common (direct), Core (transitive), UnitTests (transitive) |
| OpenTelemetry.Instrumentation.AspNetCore | 1.0.0-rc9 | Moderate | [GHSA-vh2m-22xx-q94f](https://github.com/advisories/GHSA-vh2m-22xx-q94f) | Api (direct), Common (direct), Core (transitive), UnitTests (transitive) |
| OpenTelemetry.Instrumentation.Http | 1.0.0-rc9 | Moderate | [GHSA-vh2m-22xx-q94f](https://github.com/advisories/GHSA-vh2m-22xx-q94f) | Api (direct), Common (direct), Core (transitive), UnitTests (transitive) |
| Newtonsoft.Json | 12.0.2 | High | [GHSA-5crp-9r3c-p9vr](https://github.com/advisories/GHSA-5crp-9r3c-p9vr) | Api (transitive), Common (transitive), Core (transitive), UnitTests (transitive) |
| OpenTelemetry.Api | 1.3.1 | Moderate | [GHSA-g94r-2vxg-569j](https://github.com/advisories/GHSA-g94r-2vxg-569j) | Api (transitive), Common (transitive), Core (transitive), UnitTests (transitive) |
| System.Text.Json | 6.0.6 | High | [GHSA-8g4q-xg66-9fp4](https://github.com/advisories/GHSA-8g4q-xg66-9fp4) | Api (transitive), Common (direct), Core (transitive), UnitTests (transitive) |

The linked advisories cover excessive memory use in Jaeger conversion and propagation header parsing, sensitive query parameter logging in instrumentation, exceptional-condition handling in Newtonsoft.Json and denial of service in System.Text.Json. No packages were upgraded or remediated.

## Repository integrity and scope

The tracked working tree and index matched HEAD. The four pre-existing untracked files were `AGENTS.md`, `CHANGELOG.md`, `project-docs/ROADMAP.md` and `project-docs/INITIAL_AUDIT.md`. The only new non-ignored repository file is `project-docs/BASELINE_REPORT.md`. Normal restore and compilation generated ignored build artifacts. No source, project definition, dependency declaration, framework target or workflow was changed. No commit or push was performed.


## Linux follow-up — 2026-12-23

**The original Debug build succeeded and all 16 NUnit cases passed on Ubuntu 22.04.5 LTS x64 under WSL 2.** This completes the original automated test run on Linux. The earlier Windows Application Control restriction remains unresolved on Windows. These tests cover configuration defaults and cloud settings validation. No station hardware, live API, ARM64 or container behavior was tested.

### Environment and source

- Retained SDK at `$HOME/.dotnet6`, installed as the ordinary Ubuntu user. The [Microsoft Linux x64 archive](https://builds.dotnet.microsoft.com/dotnet/Sdk/6.0.428/dotnet-sdk-6.0.428-linux-x64.tar.gz) passed SHA-512 verification against [Microsoft release metadata](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/6.0/releases.json) before extraction.
- Verified SDK 6.0.428 (ef6f5ce48c), MSBuild 17.3.4+a400405ba, host 6.0.36 (f1dd57165b), Microsoft.NETCore.App 6.0.36 and Microsoft.AspNetCore.App 6.0.36. RID was ubuntu.22.04-x64.
- Exported all 101 tracked files with git archive from Windows HEAD `49a4b48d7b3c8dd3ad03351ae761a6c1c5efc4a1` into `$HOME/als-phase0.sEd5Zfby/source`. Untracked Windows files and previous build outputs were excluded. The Linux CLI home, packages and test results were isolated in the parent workspace.

### Results and diagnostics

| Stage | Outcome |
|---|---|
| Restore | All four solution projects restored. Core and Common each took 6.07 s, Api 6.98 s and UnitTests 10.59 s. No warnings or errors. WebUI remains outside the solution. |
| Debug build | Succeeded in 3.76 s. One warning, zero errors. All four projects produced net6.0 assemblies. |
| Discovery | One UnitTests.dll, 16 distinct cases listed. NUnit independently reported 16 of 16 discovered. |
| Execution | VSTest 17.3.3 x64 and NUnit Adapter 4.2.0.0. Unfiltered run completed in 0.7127 s. No runner warnings or errors. |
| Independent check | All 16 names from discovery matched the TRX result names exactly. All 16 individual outcomes were Passed. |

| Test group | Discovered | Executed | Passed | Failed | Skipped |
|---|---:|---:|---:|---:|---:|
| AmbientWeatherSettings_IsValid | 10 | 10 | 10 | 0 | 0 |
| DefaultConfigInit (AmbientWeatherSettings, ApiSettings, App, Developer, Metrics, Traces) | 6 | 6 | 6 | 0 | 0 |
| **Total** | **16** | **16** | **16** | **0** | **0** |

The sole compiler diagnostic was `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs(738,10): warning CS8629: Nullable value type may be null.` This reproduces the Windows warning. No Linux-specific restore, build or test failures occurred. No new vulnerability scan was performed. The earlier package advisory inventory remains above.

A post-run tar comparison exited 1 on mode, UID and GID metadata differences from user-level extraction. A separate byte comparison against a fresh archive confirmed all 101 tracked files matched after testing. No permissions were changed to reconcile archive metadata.

### Reproduction in the retained Linux workspace

~~~bash
w=$HOME/als-phase0.sEd5Zfby
cd "$w/source"
export DOTNET_ROOT="$HOME/.dotnet6" DOTNET_MULTILEVEL_LOOKUP=0
export PATH="$DOTNET_ROOT:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="$w/cli" NUGET_PACKAGES="$w/packages"
s=src/AmbientWeatherLocalServer.sln
dotnet --version
dotnet restore "$s"
dotnet build "$s" -c Debug --no-restore
dotnet test "$s" -c Debug --no-build --no-restore --list-tests
dotnet test "$s" -c Debug --no-build --no-restore --results-directory "$w/results" --logger "trx;LogFilePrefix=rerun" --logger "console;verbosity=normal"
~~~

The original run used `LogFileName=baseline.trx`. The example uses a different prefix to preserve it. The workspace retains `restore.log`, `build.log`, `discovery.log`, `test.log` and `results/baseline.trx`.

The Windows tracked working tree and index matched HEAD. Only this pre-existing untracked report was updated in the Windows repository. The Linux run required no administrator privileges, security policy changes, Docker, dependency upgrades or framework changes.

## Phase 0 regression rerun — December 24, 2026

The retained Ubuntu workspace matched all 101 files exported at the audited HEAD. The .NET 6 incremental Debug build with --no-restore succeeded in 1.69 seconds with no new diagnostics. The earlier clean build warning remains relevant. The unfiltered solution test run with --no-build and --no-restore discovered 16 of 16 cases. TRX confirmed 16 executed, 16 passed, zero failed, skipped, aborted or timed out (0.6887 seconds). This configuration suite does not exercise the [hardware replay failure](WS5000_CAPTURE.md). The Windows restriction remains unchanged.
