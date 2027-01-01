$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = Join-Path $PSScriptRoot "AcerRgbController.exe"
$manifest = Join-Path $PSScriptRoot "app.manifest"
$icon = Join-Path $PSScriptRoot "app.ico"
$clevoMof = Join-Path $PSScriptRoot "assets\clevomof.dll"
$versionFile = Join-Path $PSScriptRoot "version.txt"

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
$description = $meta["DESCRIPTION"].Replace('"', '\"')
$copyright = $meta["COPYRIGHT"].Replace('"', '\"')

$asmInfoTmp = Join-Path $env:TEMP ("AcerRgbController_AssemblyInfo_" + [Guid]::NewGuid().ToString("N") + ".cs")

try {
    @"
using System.Reflection;

[assembly: AssemblyTitle("$description")]
[assembly: AssemblyDescription("$description")]
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyCopyright("$copyright")]
[assembly: AssemblyVersion("$fileVersion")]
[assembly: AssemblyFileVersion("$fileVersion")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $asmInfoTmp -Encoding UTF8

    & $csc `
        /nologo `
        /target:winexe `
        /optimize+ `
        /platform:x64 `
        "/win32manifest:$manifest" `
        "/win32icon:$icon" `
        "/resource:$clevoMof,clevomof.dll" `
        "/out:$out" `
        /reference:System.dll `
        /reference:System.Core.dll `
        /reference:System.Drawing.dll `
        /reference:System.Management.dll `
        /reference:System.Web.Extensions.dll `
        /reference:System.Windows.Forms.dll `
        $asmInfoTmp `
        (Join-Path $PSScriptRoot "Program.cs") `
        (Join-Path $PSScriptRoot "ClevoWmi.cs") `
        (Join-Path $PSScriptRoot "ClevoMofInstaller.cs") `
        (Join-Path $PSScriptRoot "AppConfig.cs") `
        (Join-Path $PSScriptRoot "StartupManager.cs") `
        (Join-Path $PSScriptRoot "AnimationEngine.cs") `
        (Join-Path $PSScriptRoot "MainForm.cs")

    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Built: $out (v$version)"
}
finally {
    if (Test-Path $asmInfoTmp) {
        Remove-Item $asmInfoTmp -Force -ErrorAction SilentlyContinue
    }
}
