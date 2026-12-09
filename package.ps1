param(
    [string]$Version = "1.0.1"
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$dist = Join-Path $root "dist"
$exe = Join-Path $root "PolyStrata.exe"
if (-not (Test-Path $exe)) { throw "Сначала соберите PolyStrata.exe (build.ps1)." }

# LF line endings for Linux scripts (CRLF breaks bash).
$scripts = @(
    (Join-Path $root "installer\linux\install.sh"),
    (Join-Path $root "installer\linux\uninstall.sh"),
    (Join-Path $root "webui\launcher.py")
)
foreach ($p in $scripts) {
    if (Test-Path $p) {
        $text = [System.IO.File]::ReadAllText($p).Replace("`r`n", "`n").Replace("`r", "`n")
        [System.IO.File]::WriteAllText($p, $text, (New-Object System.Text.UTF8Encoding($false)))
    }
}

New-Item -ItemType Directory -Force $dist | Out-Null

# ---------------------------------------------------------------- Windows
$winName = "PolyStrata-Launcher-$Version-win-x64"
$winStage = Join-Path $dist $winName
if (Test-Path $winStage) { Remove-Item $winStage -Recurse -Force }
New-Item -ItemType Directory -Force $winStage | Out-Null
Copy-Item $exe (Join-Path $winStage "PolyStrata.exe")
foreach ($item in @("README.md", "NOTICE.md", "LICENSE", "build.ps1")) {
    Copy-Item (Join-Path $root $item) (Join-Path $winStage $item) -Force
}
foreach ($dir in @("webui", "docs", "tools", "installer")) {
    Copy-Item (Join-Path $root $dir) (Join-Path $winStage $dir) -Recurse -Force
}
$winZip = Join-Path $dist ($winName + ".zip")
if (Test-Path $winZip) { Remove-Item $winZip -Force }
Compress-Archive -Path (Join-Path $winStage "*") -DestinationPath $winZip -CompressionLevel Optimal
Write-Host ("Windows: " + $winZip)

# ---------------------------------------------------------------- Linux
$linName = "PolyStrata-Launcher-$Version-linux-x86_64"
$linStage = Join-Path $dist $linName
if (Test-Path $linStage) { Remove-Item $linStage -Recurse -Force }
New-Item -ItemType Directory -Force $linStage | Out-Null
foreach ($item in @("README.md", "NOTICE.md", "LICENSE")) {
    Copy-Item (Join-Path $root $item) (Join-Path $linStage $item) -Force
}
foreach ($dir in @("webui", "docs", "tools")) {
    Copy-Item (Join-Path $root $dir) (Join-Path $linStage $dir) -Recurse -Force
}
New-Item -ItemType Directory -Force (Join-Path $linStage "installer") | Out-Null
Copy-Item (Join-Path $root "installer\linux") (Join-Path $linStage "installer\linux") -Recurse -Force
Copy-Item (Join-Path $root "installer\README.md") (Join-Path $linStage "installer\README.md") -Force

$tar = Join-Path $dist ($linName + ".tar.gz")
if (Test-Path $tar) { Remove-Item $tar -Force }
Push-Location $dist
& tar -czf $tar $linName
Pop-Location
if ($LASTEXITCODE -ne 0) { throw "tar failed" }
Write-Host ("Linux: " + $tar)

# ---------------------------------------------------------------- checksums
$sums = Join-Path $dist "SHA256SUMS.txt"
$rows = @()
foreach ($f in @($winZip, $tar)) {
    $h = (Get-FileHash $f -Algorithm SHA256).Hash.ToLower()
    $rows += ($h + "  " + [System.IO.Path]::GetFileName($f))
}
[System.IO.File]::WriteAllText($sums, ($rows -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host ("SHA256: " + $sums)
Get-ChildItem $dist -File | Select-Object Name, @{n = "MB"; e = { [Math]::Round($_.Length / 1MB, 2) } } | Format-Table -AutoSize
