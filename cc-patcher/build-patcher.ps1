$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$repoRoot = Split-Path -Parent $PSScriptRoot
$patcherOut = Join-Path $repoRoot "ControlCenterPatcher.exe"
$runnerOut = Join-Path $repoRoot "AcerLedRunner.exe"
$icon = Join-Path $repoRoot "app.ico"

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:x64 `
    "/win32icon:$icon" `
    "/out:$runnerOut" `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    (Join-Path $PSScriptRoot "AcerLedRunner.cs")

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built: $runnerOut"

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:x64 `
    "/win32icon:$icon" `
    "/out:$patcherOut" `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    (Join-Path $PSScriptRoot "Program.cs") `
    (Join-Path $PSScriptRoot "KbledPatch.cs") `
    (Join-Path $PSScriptRoot "PatchManager.cs") `
    (Join-Path $PSScriptRoot "MainForm.cs")

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built: $patcherOut"
