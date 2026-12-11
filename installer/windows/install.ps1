param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\PolyStrata Launcher",
    [string]$EngineDir = "",
    [string]$SourceDir = "",
    [switch]$NoShortcuts,
    [switch]$NoRegistry,
    [switch]$NoLaunch,
    [switch]$Force,
    [switch]$OpenPolyStrata
)
$ErrorActionPreference = "Stop"
$appName = "PolyStrata Launcher"
$version = "1.0.2"

function Write-Step([string]$t) { Write-Host ""; Write-Host ("== " + $t + " ==") -ForegroundColor Cyan }
function Write-Ok([string]$t) { Write-Host ("  OK  " + $t) -ForegroundColor Green }
function Write-Warn([string]$t) { Write-Host ("  !   " + $t) -ForegroundColor Yellow }
function Write-Err([string]$t) { Write-Host ("  x   " + $t) -ForegroundColor Red }

if (-not $SourceDir) {
    $SourceDir = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
}
$exe = Join-Path $SourceDir "PolyStrata.exe"
if (-not (Test-Path $exe)) {
    Write-Err "Не найден PolyStrata.exe рядом с installer. Соберите build.ps1 или распакуйте пакет целиком."
    exit 1
}
if (-not [Environment]::Is64BitOperatingSystem) {
    Write-Err "Нужна 64-битная Windows."
    exit 1
}

Write-Step "Проверка системы"
$os = Get-CimInstance Win32_OperatingSystem
Write-Ok ("Windows: " + $os.Caption + " " + $os.Version)
$rel = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" -ErrorAction SilentlyContinue).Release
if ($rel -and $rel -ge 528040) {
    Write-Ok ".NET Framework 4.8: установлен"
} else {
    Write-Warn ".NET Framework 4.8 не найден. Скачайте: https://dotnet.microsoft.com/download/dotnet-framework/net48"
}

$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
$ramGb = [Math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)
Write-Ok ("CPU: " + $cpu.Name.Trim() + " · " + $cpu.NumberOfCores + "/" + $cpu.NumberOfLogicalProcessors + " · RAM " + $ramGb + " ГБ")

$smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
$gpuVendor = "none"
if ($smi) {
    $q = & nvidia-smi --query-gpu=name,memory.total,driver_version --format=csv,noheader,nounits 2>$null | Select-Object -First 1
    if ($q) {
        $gpuVendor = "nvidia"
        $parts = $q.Split(",") | ForEach-Object { $_.Trim() }
        $major = 0
        if ($parts.Count -ge 3 -and $parts[2] -match "^(\d+)") { $major = [int]$Matches[1] }
        if ($major -ge 580) {
            Write-Ok ("GPU: " + $parts[0] + " · " + $parts[1] + " МБ · драйвер " + $parts[2] + " (CUDA 13: да)")
        } else {
            Write-Warn ("GPU: " + $parts[0] + " · драйвер " + $parts[2] + " — нужен 580+. Обновите: https://www.nvidia.com/drivers")
        }
    }
}
if ($gpuVendor -eq "none") {
    $vc = Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch "Microsoft|Basic" } | Select-Object -First 1
    if ($vc) {
        Write-Ok ("GPU: " + $vc.Name + " · драйвер " + $vc.DriverVersion)
        if ($vc.Name -match "AMD|Radeon") {
            Write-Warn "AMD: нужен актуальный AMD Software: Adrenalin — https://www.amd.com/support"
        } elseif ($vc.Name -match "NVIDIA") {
            Write-Warn "NVIDIA: нужен драйвер 580+ (CUDA 13)."
        }
    } else {
        Write-Warn "GPU не обнаружена. Qwen4 требует NVIDIA CUDA 13 или AMD HIP."
    }
}

Write-Step "Поиск PolyStrata"
$candidates = @()
if ($EngineDir) { $candidates += $EngineDir }
if ($env:POLYSTRATA_ENGINE) { $candidates += $env:POLYSTRATA_ENGINE }
$candidates += "C:\polystrat\stable\PolyStrata-0.2.20-poly.12\terminal"
$stable = "C:\polystrat\stable"
if (Test-Path $stable) {
    $candidates += Get-ChildItem $stable -Directory | Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName "terminal" }
}
$foundEngine = ""
foreach ($c in $candidates) {
    if ($c -and (Test-Path (Join-Path $c "engine-poly\strata-poly.exe"))) { $foundEngine = $c; break }
}
if ($foundEngine) {
    Write-Ok ("Движок: " + $foundEngine)
} else {
    Write-Warn "PolyStrata не найдена. Лаунчер установится, но модель не запустится, пока вы не установите PolyStrata."
    Write-Warn "Официальная установка: https://github.com/simplexai-labs/PolyStrata (START-HERE.bat)."
    if ($OpenPolyStrata) { Start-Process "https://github.com/simplexai-labs/PolyStrata" }
}

$modelDir = "C:\models"
$modelPath = ""
if (Test-Path $modelDir) {
    $models = Get-ChildItem $modelDir -Recurse -Filter *.gguf -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notmatch "^mmproj" } |
        Where-Object { $_.Name -notmatch "-of-" -or $_.Name -match "-00001-of-" }
    $preferred = $models | Where-Object { $_.Name -match "UD-Q4_K_M-00001-of-00002" } | Select-Object -First 1
    if (-not $preferred) { $preferred = $models | Sort-Object Length -Descending | Select-Object -First 1 }
    if ($preferred) { $modelPath = $preferred.FullName }
}
if ($modelPath) { Write-Ok ("Модель: " + $modelPath) } else { Write-Warn "В C:\models не найдено GGUF — выберите модель в лаунчере." }

Write-Step "Установка файлов"
if ((Test-Path $InstallDir) -and -not $Force) {
    $answer = Read-Host ("Папка уже существует: " + $InstallDir + ". Перезаписать? [y/N]")
    if ($answer -notmatch "^[Yy]") { Write-Warn "Отменено."; exit 0 }
}
New-Item -ItemType Directory -Force $InstallDir | Out-Null
Copy-Item $exe (Join-Path $InstallDir "PolyStrata.exe") -Force
foreach ($item in @("webui", "docs", "tools", "README.md", "build.ps1", "LICENSE", "NOTICE.md")) {
    $srcItem = Join-Path $SourceDir $item
    if (Test-Path $srcItem) {
        $dstItem = Join-Path $InstallDir $item
        if (Test-Path $dstItem) { Remove-Item $dstItem -Recurse -Force }
        Copy-Item $srcItem $dstItem -Recurse -Force
    }
}
Copy-Item (Join-Path $PSScriptRoot "uninstall.ps1") (Join-Path $InstallDir "uninstall.ps1") -Force
Copy-Item (Join-Path $PSScriptRoot "uninstall.cmd") (Join-Path $InstallDir "uninstall.cmd") -Force
foreach ($d in @("config", "profiles", "logs", "config\backups")) {
    New-Item -ItemType Directory -Force (Join-Path $InstallDir $d) | Out-Null
}

$configPath = Join-Path $InstallDir "config\launcher.json"
if (-not (Test-Path $configPath) -or $Force) {
    $expert = "C:\polystrat\PolyStrata-main\PolyStrata-data\packs\qwen4-qwen4-35b-a3b-q4_k_m\expert-profile.txt"
    if (-not (Test-Path $expert)) { $expert = "" }
    $display = ""
    if ($modelPath) { $display = [System.IO.Path]::GetFileName($modelPath).Replace(".gguf", "") -replace "-00001-of-.*", "" }
    $mmproj = ""
    if ($modelPath) {
        $dir = Split-Path $modelPath -Parent
        if (Test-Path $dir) {
            $files = @(Get-ChildItem $dir -Filter "mmproj*.gguf" -ErrorAction SilentlyContinue)
            if ($files.Count -gt 0) {
                $bf = $files | Where-Object { $_.Name -match "BF16" } | Select-Object -First 1
                $mmproj = if ($bf) { $bf.FullName } else { $files[0].FullName }
            }
        }
    }
    $cfg = [ordered]@{
        Version = 1
        EngineDir = $foundEngine
        ModelPath = $modelPath
        DisplayName = $display
        Context = 524288
        Threads = 0
        PleMode = "direct"
        KvQuant = "fp16"
        KvResident = $false
        BasinEnabled = $true
        BasinResident = 2048
        BasinCap = 8
        BasinIndex = "quest"
        BasinKvQuant = "int8"
        ColdLut = $false
        ColdQ2Lut = $false
        RamExpertsAuto = $true
        RamExpertsMib = -1
        VramPool = $false
        VramReserveMib = 0
        RamReserveMib = 0
        ExpertProfile = $expert
        VisionEnabled = [bool]$mmproj
        VisionMmproj = $mmproj
        VisionDevice = "cpu"
        VisionMaxTokens = 0
        Mtp = $true
        Window = 8
        PromptBatch = 1024
        Parallel = 1
        Port = 8080
        ApiMonitor = $true
        ExtraArgs = ""
        LastProfile = "Стандартный"
    }
    [System.IO.File]::WriteAllText($configPath, ($cfg | ConvertTo-Json -Depth 4), (New-Object System.Text.UTF8Encoding($false)))
    Write-Ok "Конфигурация создана: $configPath"
} else {
    Write-Ok "Существующая конфигурация сохранена: $configPath"
}

if (-not $NoShortcuts) {
    Write-Step "Ярлыки"
    $ws = New-Object -ComObject WScript.Shell
    $target = Join-Path $InstallDir "PolyStrata.exe"
    $desktop = [Environment]::GetFolderPath("Desktop")
    $lnk = $ws.CreateShortcut((Join-Path $desktop "PolyStrata.lnk"))
    $lnk.TargetPath = $target
    $lnk.WorkingDirectory = $InstallDir
    $lnk.IconLocation = "$target,0"
    $lnk.Description = "PolyStrata — графический лаунчер"
    $lnk.Save()
    Write-Ok ("Рабочий стол: " + (Join-Path $desktop "PolyStrata.lnk"))
    $startMenu = Join-Path ([Environment]::GetFolderPath("Programs")) "PolyStrata"
    New-Item -ItemType Directory -Force $startMenu | Out-Null
    $lnk2 = $ws.CreateShortcut((Join-Path $startMenu "PolyStrata.lnk"))
    $lnk2.TargetPath = $target
    $lnk2.WorkingDirectory = $InstallDir
    $lnk2.IconLocation = "$target,0"
    $lnk2.Description = "PolyStrata — графический лаунчер"
    $lnk2.Save()
    $lnk3 = $ws.CreateShortcut((Join-Path $startMenu "Удалить PolyStrata.lnk"))
    $lnk3.TargetPath = "powershell.exe"
    $lnk3.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$InstallDir\uninstall.ps1`""
    $lnk3.WorkingDirectory = $InstallDir
    $lnk3.Save()
    Write-Ok ("Меню «Пуск»: " + $startMenu)
}

if (-not $NoRegistry) {
    Write-Step "Запись в «Программы и компоненты»"
    $key = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PolyStrataLauncher"
    New-Item -Path $key -Force | Out-Null
    Set-ItemProperty $key "DisplayName" $appName
    Set-ItemProperty $key "DisplayVersion" $version
    Set-ItemProperty $key "Publisher" "PolyStrata Launcher"
    Set-ItemProperty $key "InstallLocation" $InstallDir
    Set-ItemProperty $key "DisplayIcon" (Join-Path $InstallDir "PolyStrata.exe")
    Set-ItemProperty $key "UninstallString" ("powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"" + (Join-Path $InstallDir "uninstall.ps1") + "`"")
    Set-ItemProperty $key "NoModify" 1 -Type DWord
    Set-ItemProperty $key "NoRepair" 1 -Type DWord
    Write-Ok "Добавлено в список установленных программ (HKCU)."
}

Write-Step "Авто-рекомендации"
$advisor = Join-Path $InstallDir "tools\hardware-advisor.ps1"
if (Test-Path $advisor) {
    $recPath = Join-Path $InstallDir "config\recommendations.txt"
    $rec = & powershell -NoProfile -ExecutionPolicy Bypass -File $advisor -ModelRoot "C:\models" -OutFile $recPath
    $rec | Select-Object -First 22 | ForEach-Object { Write-Host ("  " + $_) }
    Write-Ok ("Полный отчёт: " + $recPath)
}

Write-Step "Готово"
Write-Host ("  Установлено в: " + $InstallDir)
Write-Host "  Запуск: ярлык PolyStrata на рабочем столе или в меню «Пуск»."
if (-not $foundEngine) { Write-Warn "Не забудьте установить PolyStrata и указать папку движка в настройках лаунчера." }
if (-not $NoLaunch) { Start-Process (Join-Path $InstallDir "PolyStrata.exe") }