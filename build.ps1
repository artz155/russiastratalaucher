param(
    [switch]$SkipIcon
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { throw "csc.exe not found: $csc" }

$icon = Join-Path $root "assets\app.ico"
if (!$SkipIcon -or !(Test-Path $icon)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\make-icon.ps1") -Out $icon
    if ($LASTEXITCODE -ne 0) { throw "icon build failed" }
}

$sources = Get-ChildItem (Join-Path $root "src") -Filter *.cs | Sort-Object Name | ForEach-Object { $_.FullName }
Write-Host ("Compiling {0} source files" -f $sources.Count)
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:$icon `
    /out:"$root\PolyStrata.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll /r:System.Management.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Write-Host "Built: $root\PolyStrata.exe"

$shortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "PolyStrata.lnk"
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut($shortcut)
$sc.TargetPath = Join-Path $root "PolyStrata.exe"
$sc.WorkingDirectory = $root
$sc.IconLocation = "$root\PolyStrata.exe,0"
$sc.Description = "PolyStrata graphical launcher"
$sc.WindowStyle = 1
$sc.Save()
Write-Host "Shortcut: $shortcut"
