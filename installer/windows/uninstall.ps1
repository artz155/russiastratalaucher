param(
    [string]$InstallDir = "",
    [switch]$Quiet,
    [switch]$KeepConfig
)
$ErrorActionPreference = "SilentlyContinue"
if (-not $InstallDir) { $InstallDir = $PSScriptRoot }
if (-not (Test-Path $InstallDir)) { Write-Host "Папка не найдена: $InstallDir"; exit 1 }
if (-not $Quiet) {
    $answer = Read-Host ("Удалить PolyStrata Launcher из `"" + $InstallDir + "`"? Модели и PolyStrata не затрагиваются. [y/N]")
    if ($answer -notmatch "^[Yy]") { Write-Host "Отменено."; exit 0 }
}
Get-Process PolyStrata -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600
$ws = New-Object -ComObject WScript.Shell
foreach ($p in @(
    (Join-Path ([Environment]::GetFolderPath("Desktop")) "PolyStrata.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "PolyStrata\PolyStrata.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "PolyStrata\Удалить PolyStrata.lnk")
)) { if (Test-Path $p) { Remove-Item $p -Force } }
$startMenu = Join-Path ([Environment]::GetFolderPath("Programs")) "PolyStrata"
if ((Test-Path $startMenu) -and -not (Get-ChildItem $startMenu -Force)) { Remove-Item $startMenu -Force }
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PolyStrataLauncher" -Recurse -Force
if ($KeepConfig) {
    Get-ChildItem $InstallDir -Force | Where-Object { $_.Name -notin @("config", "profiles") } | Remove-Item -Recurse -Force
    Write-Host "Удалено, конфигурация сохранена в $InstallDir."
} else {
    Remove-Item $InstallDir -Recurse -Force
    Write-Host "PolyStrata Launcher удалён."
}
