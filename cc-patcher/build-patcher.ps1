$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$repoRoot = Split-Path -Parent $PSScriptRoot
$patcherOut = Join-Path $repoRoot "ControlCenterPatcher.exe"
$runnerTmp = Join-Path $env:TEMP ("AcerLedRunner_" + [Guid]::NewGuid().ToString("N") + ".exe")
$runnerAsmTmp = Join-Path $env:TEMP ("AcerLedRunner_AssemblyInfo_" + [Guid]::NewGuid().ToString("N") + ".cs")
$patcherAsmTmp = Join-Path $env:TEMP ("ControlCenterPatcher_AssemblyInfo_" + [Guid]::NewGuid().ToString("N") + ".cs")
$icon = Join-Path $repoRoot "app.ico"
$versionFile = Join-Path $repoRoot "version.txt"

$meta = @{}
foreach ($line in Get-Content -Path $versionFile) {
    $trimmed = $line.Trim()
    if (-not $trimmed -or $trimmed.StartsWith("#")) { continue }
    $parts = $trimmed -split "=", 2
    if ($parts.Length -eq 2) {
        $meta[$parts[0].Trim()] = $parts[1].Trim()
    }
}

$version = $meta["VERSION"]
$fileVersion = if (($version -split "\.").Count -eq 3) { "$version.0" } else { $version }
$product = $meta["PRODUCT"].Replace('"', '\"')
$patcherDesc = $(if ($meta["PATCHER_DESCRIPTION"]) { $meta["PATCHER_DESCRIPTION"] } else { $meta["DESCRIPTION"] }).Replace('"', '\"')
$runnerDesc = $(if ($meta["RUNNER_DESCRIPTION"]) { $meta["RUNNER_DESCRIPTION"] } else { $meta["DESCRIPTION"] }).Replace('"', '\"')
$copyright = $meta["COPYRIGHT"].Replace('"', '\"')

try {
    @"
using System.Reflection;

[assembly: AssemblyTitle("$runnerDesc")]
[assembly: AssemblyDescription("$runnerDesc")]
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyCopyright("$copyright")]
[assembly: AssemblyVersion("$fileVersion")]
[assembly: AssemblyFileVersion("$fileVersion")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $runnerAsmTmp -Encoding UTF8

    @"
using System.Reflection;

[assembly: AssemblyTitle("$patcherDesc")]
[assembly: AssemblyDescription("$patcherDesc")]
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyCopyright("$copyright")]
[assembly: AssemblyVersion("$fileVersion")]
[assembly: AssemblyFileVersion("$fileVersion")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $patcherAsmTmp -Encoding UTF8

    & $csc `
        /nologo `
        /target:winexe `
        /optimize+ `
        /platform:x64 `
        "/win32icon:$icon" `
        "/out:$runnerTmp" `
        /reference:System.dll `
        /reference:System.Drawing.dll `
        /reference:System.Windows.Forms.dll `
        $runnerAsmTmp `
        (Join-Path $PSScriptRoot "AcerLedRunner.cs")

    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $csc `
        /nologo `
        /target:winexe `
        /optimize+ `
        /platform:x64 `
        "/win32icon:$icon" `
        "/resource:$runnerTmp,AcerLedRunner.exe" `
        "/out:$patcherOut" `
        /reference:System.dll `
        /reference:System.Core.dll `
        /reference:System.Drawing.dll `
        /reference:System.Windows.Forms.dll `
        $patcherAsmTmp `
        (Join-Path $PSScriptRoot "Program.cs") `
        (Join-Path $PSScriptRoot "KbledPatch.cs") `
        (Join-Path $PSScriptRoot "PatchManager.cs") `
        (Join-Path $PSScriptRoot "MainForm.cs")

    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Built: $patcherOut (v$version)"
}
finally {
    foreach ($tmp in @($runnerTmp, $runnerAsmTmp, $patcherAsmTmp)) {
        if (Test-Path $tmp) {
            Remove-Item $tmp -Force -ErrorAction SilentlyContinue
        }
    }
}
