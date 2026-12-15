$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = Join-Path $PSScriptRoot "AcerRgbController.exe"
$manifest = Join-Path $PSScriptRoot "app.manifest"
$icon = Join-Path $PSScriptRoot "app.ico"

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:x64 `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/out:$out" `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Management.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.Windows.Forms.dll `
    (Join-Path $PSScriptRoot "Program.cs") `
    (Join-Path $PSScriptRoot "ClevoWmi.cs") `
    (Join-Path $PSScriptRoot "AppConfig.cs") `
    (Join-Path $PSScriptRoot "StartupManager.cs") `
    (Join-Path $PSScriptRoot "AnimationEngine.cs") `
    (Join-Path $PSScriptRoot "MainForm.cs")

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built: $out"
