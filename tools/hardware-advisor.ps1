param(
    [string]$ModelRoot = "",
    [switch]$Json,
    [string]$OutFile = ""
)

$ErrorActionPreference = "SilentlyContinue"
$lines = New-Object System.Collections.Generic.List[string]

function Add-Line([string]$text) { $lines.Add($text) }
function Add-Section([string]$text) { Add-Line ""; Add-Line ("=== " + $text + " ===") }

# ---------------------------------------------------------------- platform
$isWindows = ([Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT)
if ($ModelRoot -eq "") {
    if ($isWindows) { $ModelRoot = "C:\models" } else { $ModelRoot = (Join-Path $HOME "models") }
}

$osName = [Environment]::OSVersion.VersionString
if (!$isWindows -and (Test-Path "/etc/os-release")) {
    $osr = Get-Content "/etc/os-release"
    $pretty = ($osr | Where-Object { $_ -like "PRETTY_NAME=*" } | Select-Object -First 1)
    if ($pretty) { $osName = $pretty -replace '^PRETTY_NAME="?', '' -replace '"$', '' }
}

# ---------------------------------------------------------------- memory / cpu
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class HwProbe {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public class MEMORYSTATUSEX {
        public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);
    [DllImport("kernel32.dll")]
    public static extern bool IsProcessorFeaturePresent(uint feature);
    public static bool Avx2() { return IsProcessorFeaturePresent(40); }
}
"@

$ramTotalGb = 0.0
$ramFreeGb = 0.0
$avx2 = $null
if ($isWindows) {
    $m = New-Object HwProbe+MEMORYSTATUSEX
    if ([HwProbe]::GlobalMemoryStatusEx($m)) {
        $ramTotalGb = [Math]::Round($m.ullTotalPhys / 1GB, 1)
        $ramFreeGb = [Math]::Round($m.ullAvailPhys / 1GB, 1)
    }
    $avx2 = [HwProbe]::Avx2()
} else {
    $mem = Get-Content "/proc/meminfo"
    $mt = ($mem | Where-Object { $_ -like "MemTotal:*" } | Select-Object -First 1)
    $ma = ($mem | Where-Object { $_ -like "MemAvailable:*" } | Select-Object -First 1)
    if ($mt) { $ramTotalGb = [Math]::Round(($mt -replace '[^0-9]', '') / 1MB, 1) }
    if ($ma) { $ramFreeGb = [Math]::Round(($ma -replace '[^0-9]', '') / 1MB, 1) }
    $avx2 = ((Get-Content "/proc/cpuinfo" -Raw) -match " avx2 ")
}

$cpuName = "неизвестно"
$cores = 0
$logical = 0
if ($isWindows) {
    $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
    if ($cpu) {
        $cpuName = $cpu.Name.Trim()
        $cores = [int]$cpu.NumberOfCores
        $logical = [int]$cpu.NumberOfLogicalProcessors
    }
} else {
    $cpuName = ((Get-Content "/proc/cpuinfo" | Where-Object { $_ -like "model name*" } | Select-Object -First 1) -replace "^model name\s*:\s*", "")
    $logical = (Get-Content "/proc/cpuinfo" | Where-Object { $_ -like "processor*" }).Count
    $cores = $logical
}
if ($logical -le 0) { $logical = [Environment]::ProcessorCount }
if ($cores -le 0) { $cores = [Math]::Max(1, [int]($logical / 2)) }

# ---------------------------------------------------------------- gpu
$gpuVendor = "none"
$gpuName = "не обнаружена"
$vramGb = 0.0
$driver = ""
$compute = ""
$smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if ($smi) {
    $q = & nvidia-smi --query-gpu=name,memory.total,driver_version,compute_cap --format=csv,noheader,nounits 2>$null
    if ($q) {
        $parts = ($q | Select-Object -First 1).Split(",") | ForEach-Object { $_.Trim() }
        if ($parts.Count -ge 2) {
            $gpuVendor = "nvidia"
            $gpuName = $parts[0]
            $vramGb = [Math]::Round([double]$parts[1] / 1024.0, 1)
            if ($parts.Count -ge 3) { $driver = $parts[2] }
            if ($parts.Count -ge 4) { $compute = $parts[3] }
        }
    }
}
if ($gpuVendor -eq "none" -and $isWindows) {
    $vc = Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch "Microsoft|Basic" } | Select-Object -First 1
    if ($vc) {
        $gpuName = $vc.Name
        if ($vc.Name -match "NVIDIA") { $gpuVendor = "nvidia" }
        elseif ($vc.Name -match "AMD|Radeon") { $gpuVendor = "amd" }
        if ($vc.AdapterRAM -and $vc.AdapterRAM -gt 0) { $vramGb = [Math]::Round($vc.AdapterRAM / 1GB, 1) }
        $driver = $vc.DriverVersion
    }
}
if ($gpuVendor -eq "none" -and !$isWindows -and (Get-Command lspci -ErrorAction SilentlyContinue)) {
    $vga = & lspci 2>$null | Where-Object { $_ -match "VGA|3D|Display" } | Select-Object -First 1
    if ($vga) {
        $gpuName = $vga
        if ($vga -match "NVIDIA") { $gpuVendor = "nvidia" }
        elseif ($vga -match "AMD|ATI|Radeon") { $gpuVendor = "amd" }
    }
}

# ---------------------------------------------------------------- engine / models / disk
$engineCandidates = @()
if ($isWindows) {
    $engineCandidates += "C:\polystrat\stable\PolyStrata-0.2.20-poly.12\terminal"
    $engineCandidates += (Get-ChildItem "C:\polystrat\stable" -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName "terminal" })
} else {
    $engineCandidates += (Join-Path $HOME "polystrata/terminal")
    $engineCandidates += "/opt/polystrata/terminal"
}
$engineDir = ""
foreach ($c in $engineCandidates) {
    if ($c -and (Test-Path (Join-Path $c "engine-poly/strata-poly.exe"))) { $engineDir = $c; break }
    if ($c -and (Test-Path (Join-Path $c "engine-poly/strata-poly"))) { $engineDir = $c; break }
}

$models = @()
if (Test-Path $ModelRoot) {
    $models = Get-ChildItem $ModelRoot -Recurse -Filter *.gguf -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notmatch "^mmproj" } |
        Where-Object { $_.Name -notmatch "-of-" -or $_.Name -match "-00001-of-" }
}
$modelName = ""
$modelSizeGb = 0.0
$preferredModel = $null
if ($models.Count -gt 0) {
    $preferredModel = $models | Where-Object { $_.Name -match "UD-Q4_K_M-00001-of-00002" } | Select-Object -First 1
    if (!$preferredModel) { $preferredModel = $models | Sort-Object Length -Descending | Select-Object -First 1 }
    $modelName = $preferredModel.Name
    $modelSizeGb = [Math]::Round($preferredModel.Length / 1GB, 1)
    if ($preferredModel.Name -match "00001-of-00002") {
        $second = Join-Path $preferredModel.DirectoryName ($preferredModel.Name -replace "00001-of-00002", "00002-of-00002")
        if (Test-Path $second) { $modelSizeGb = [Math]::Round(($preferredModel.Length + (Get-Item $second).Length) / 1GB, 1) }
    }
    $q4 = $models | Where-Object { $_.Name -match "UD-Q4_K_M-00001-of-00002" } | Select-Object -First 1
    if ($q4) {
        $modelSizeGb = [Math]::Round($q4.Length / 1GB, 1)
        if ($q4.Name -match "00001-of-00002") {
            $second = Join-Path $q4.DirectoryName ($q4.Name -replace "00001-of-00002", "00002-of-00002")
            if (Test-Path $second) { $modelSizeGb = [Math]::Round(($q4.Length + (Get-Item $second).Length) / 1GB, 1) }
        }
    }
}

$diskFreeGb = 0.0
if ($isWindows) {
    $root = [System.IO.Path]::GetPathRoot($ModelRoot)
    if (!$root) { $root = "C:\" }
    $diskFreeGb = [Math]::Round((Get-PSDrive -Name $root.Substring(0,1) -ErrorAction SilentlyContinue).Free / 1GB, 1)
} else {
    $diskFreeGb = [Math]::Round((Get-PSDrive -Name "/" -ErrorAction SilentlyContinue).Free / 1GB, 1)
    if ($diskFreeGb -le 0) {
        $df = & df -BG $ModelRoot 2>$null | Select-Object -Last 1
        if ($df) { $diskFreeGb = [double](($df -split '\s+')[3] -replace 'G', '') }
    }
}

$dotnet48 = $false
if ($isWindows) {
    $rel = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" -ErrorAction SilentlyContinue).Release
    if ($rel -and $rel -ge 528040) { $dotnet48 = $true }
}
$pythonOk = $false
if (Get-Command python3 -ErrorAction SilentlyContinue) { $pythonOk = $true }
if (!$pythonOk -and (Get-Command python -ErrorAction SilentlyContinue)) { $pythonOk = $true }

# ---------------------------------------------------------------- recommendations
$arch = "unknown"
if ($modelName -match "Qwen4|qwen4") { $arch = "qwen4" }

$preferredQuant = ""
$quantReason = ""
if ($arch -eq "qwen4") {
    if ($ramTotalGb -lt 24) { $preferredQuant = "UD-IQ2_XS"; $quantReason = "RAM меньше 24 ГБ: минимальный квант с оценкой RAM 16 ГБ." }
    elseif ($ramTotalGb -lt 31.5) { $preferredQuant = "UD-Q2_K_XL / UD-Q3_K_XL"; $quantReason = "RAM 24-31 ГБ: кванты с оценкой 20-24 ГБ." }
    elseif ($ramTotalGb -lt 39.5) { $preferredQuant = "UD-Q4_K_XL / UD-Q4_K_M"; $quantReason = "RAM 32-39 ГБ: Q4 с оценкой 32 ГБ." }
    elseif ($ramTotalGb -lt 47.5) { $preferredQuant = "UD-Q6_K_XL"; $quantReason = "RAM 40-47 ГБ: Q6 с оценкой 40 ГБ." }
    else { $preferredQuant = "UD-Q8_K_XL"; $quantReason = "RAM 48+ ГБ: Q8 с оценкой 48 ГБ; можно Q6 для скорости." }
}

$context = 32768
if ($vramGb -ge 11) { $context = 131072 }
if ($vramGb -ge 15) { $context = 262144 }
if ($vramGb -ge 23) { $context = 524288 }
if ($vramGb -lt 11 -and $ramTotalGb -ge 48) { $context = 65536 }

$kv = "fp16"
$kvReason = "fp16 — максимальное качество KV."
if ($vramGb -lt 17) { $kv = "q8_0"; $kvReason = "q8_0 вдвое уменьшает KV VRAM; на 8-16 ГБ это важно." }
if ($arch -eq "qwen4" -and $gpuVendor -eq "nvidia" -and $compute -match "^[89]\." ) { $kv = "nvfp4"; $kvReason = "nvfp4 на Qwen4/CUDA SM80+ экономит ещё больше KV VRAM." }

$basin = ($context -ge 131072 -and $vramGb -le 12) -or ($context -ge 262144 -and $vramGb -lt 23)
$basinQuant = "int8"
$basinIndex = "quest"
if ($context -ge 262144) { $basinQuant = "wht_int4"; $basinIndex = "sphere" }

$vramPool = ($vramGb -ge 7 -and $vramGb -le 24)
$vramReserve = 512
if ($vramGb -ge 11) { $vramReserve = 1024 }
if ($vramGb -ge 17) { $vramReserve = 2048 }

$pleMode = "ram"
$pleReason = "PLE-таблица помещается в RAM — промпты читаются быстрее."
if ($modelSizeGb -gt 0 -and ($ramFreeGb -lt ($modelSizeGb + 8))) {
    $pleMode = "direct"
    $pleReason = "свободной RAM меньше размера модели + 8 ГБ: --ple-direct читает PLE с SSD, не занимая RAM."
} elseif ($ramTotalGb -le 40 -and $arch -eq "qwen4") {
    $pleMode = "direct"
    $pleReason = "на 32 ГБ PLE-шард Qwen4 (11.5 ГБ) лучше не поднимать в RAM: --ple-direct."
}

$ramExpertsAuto = $true
$ramExpertsMib = -1
if ($ramTotalGb -ge 64) { $ramExpertsAuto = $false; $ramExpertsMib = -1 }

$threads = [Math]::Max(1, [int][Math]::Floor($logical * 0.7))
$promptBatch = 1024
if ($vramGb -le 10) { $promptBatch = 512 }
if ($vramGb -ge 17) { $promptBatch = 2048 }
$parallel = 1
if ($vramGb -ge 11) { $parallel = 2 }
if ($vramGb -ge 23) { $parallel = 4 }

$coldLut = $false
$coldQ2 = $false
if ($vramGb -le 10 -and $arch -eq "qwen4" -and $preferredQuant -match "Q4|Q6|Q8") { $coldQ2 = $true }
if ($ramTotalGb -ge 64 -and $vramGb -le 10) { $coldLut = $true; $coldQ2 = $false }

$extra = @()
if ($vramGb -le 10 -and $gpuVendor -eq "nvidia") { $extra += @("--tail-skip", "4", "--defer-rank", "4") }

$expect = "зависит от кванта и контекста"
if ($vramGb -le 10 -and $preferredQuant -match "IQ2") { $expect = "50-85 ток/с (8 ГБ, docs)" }
if ($vramGb -le 10 -and $preferredQuant -match "Q4") { $expect = "10-68 ток/с (8 ГБ, docs; 14-20 на 512K без тюнинга)" }
if ($vramGb -ge 11 -and $vramGb -lt 17) { $expect = "40-110 ток/с" }
if ($vramGb -ge 17 -and $vramGb -lt 23) { $expect = "80-150 ток/с" }
if ($vramGb -ge 23) { $expect = "200-300 ток/с (24 ГБ, docs)" }
if ($gpuVendor -eq "amd") { $expect = "60-110 ток/с (16 ГБ, docs/community)" }

# ---------------------------------------------------------------- report
Add-Line "PolyStrata — авто-рекомендации по железу"
Add-Line ("ОС: " + $osName)
Add-Line ("CPU: " + $cpuName + " · " + $cores + " ядер / " + $logical + " потоков · AVX2: " + $(if ($avx2 -eq $true) { "да" } elseif ($avx2 -eq $false) { "НЕТ" } else { "неизвестно" }))
Add-Line ("RAM: " + $ramTotalGb + " ГБ всего, " + $ramFreeGb + " ГБ свободно")
Add-Line ("GPU: " + $gpuName + " · " + $vramGb + " ГБ VRAM · драйвер " + $(if ($driver) { $driver } else { "неизвестен" }) + $(if ($compute) { " · compute " + $compute } else { "" }))
Add-Line ("Диск модели: " + $ModelRoot + " · свободно " + $diskFreeGb + " ГБ")
Add-Line ("Движок: " + $(if ($engineDir) { $engineDir } else { "не найден (нужна установка PolyStrata)" }))
Add-Line ("Модель: " + $(if ($modelName) { $modelName + " (" + $modelSizeGb + " ГБ)" } else { "не найдена в " + $ModelRoot }))
Add-Line (".NET Framework 4.8: " + $(if ($isWindows) { if ($dotnet48) { "есть" } else { "НЕТ" } } else { "не требуется для web-версии" }))
Add-Line ("Python: " + $(if ($pythonOk) { "есть" } else { "не найден" }))

Add-Section "Вердикт"
if ($gpuVendor -eq "none") {
    Add-Line "GPU не обнаружена. Qwen4 требует NVIDIA CUDA 13 или AMD HIP; на CPU запуск не поддерживается этой сборкой."
} elseif ($vramGb -lt 8) {
    Add-Line "Меньше 8 ГБ VRAM: запуск возможен только экспериментально и очень медленно. Рекомендуется 12 ГБ+."
} elseif ($vramGb -le 10) {
    Add-Line "8 ГБ VRAM: минимально достаточная конфигурация. Работает, но медленно; 12 ГБ+ рекомендуется."
} elseif ($vramGb -lt 16) {
    Add-Line "12-15 ГБ VRAM: хорошая конфигурация для Qwen4 Q4 при 64-128K."
} else {
    Add-Line "16+ ГБ VRAM: Qwen4 Q4/Q6 работает комфортно; длинный контекст реален."
}
Add-Line ("Квант: " + $preferredQuant + " — " + $quantReason)
Add-Line ("Ожидаемая скорость: " + $expect)

Add-Section "Рекомендуемые настройки"
Add-Line ("Контекст: " + $context + " токенов")
Add-Line ("KV: " + $kv + " — " + $kvReason)
Add-Line ("BasinKV: " + $(if ($basin) { "включить (resident 2048, cap 8, " + $basinIndex + ", " + $basinQuant + ")" } else { "не нужен для этого контекста" }))
Add-Line ("PLE: " + $pleMode + " — " + $pleReason)
Add-Line ("RAM-эксперты: " + $(if ($ramExpertsAuto) { "авто (свободная RAM - 4 ГБ)" } else { "-1 (все в RAM)" }))
Add-Line ("VRAM pool: " + $(if ($vramPool) { "включить" } else { "не требуется" }) + " · резерв VRAM " + $vramReserve + " МБ")
Add-Line ("Потоки CPU: " + $threads + " (70% от " + $logical + "; проверить 6/8/10/12)")
Add-Line ("Prompt batch: " + $promptBatch + " · параллельные запросы: " + $parallel)
Add-Line ("MTP: включить, окно 8; при acceptance <50% попробовать 4")
Add-Line ("Cold LUT: " + $(if ($coldQ2) { "--cold-q2-lut" } elseif ($coldLut) { "--cold-lut" } else { "не включать" }))
if ($extra.Count -gt 0) { Add-Line ("Доп. аргументы: " + ($extra -join " ")) }
Add-Line ("Готовый профиль: docs/PRESETS.json, правило по VRAM/RAM; скопировать значения в лаунчер.")

Add-Section "Драйверы"
if ($gpuVendor -eq "nvidia") {
    $major = 0
    if ($driver -match "^(\d+)") { $major = [int]$Matches[1] }
    if ($major -ge 580) {
        Add-Line ("Драйвер NVIDIA " + $driver + ": подходит для CUDA 13 (требуется 580+).")
    } else {
        Add-Line ("Драйвер NVIDIA " + $driver + ": НИЖЕ 580. Обновите с https://www.nvidia.com/drivers или через NVIDIA App.")
    }
    if ($vramGb -ge 8) { Add-Line "RTX 20/30/40/50 поддерживаются готовым движком; старые карты — экспериментально." }
} elseif ($gpuVendor -eq "amd") {
    if ($isWindows) { Add-Line "AMD Windows: установите актуальный AMD Software: Adrenalin — https://www.amd.com/support. ROCm не нужен." }
    else { Add-Line "AMD Linux: нужен amdgpu в ядре (обычно уже есть); ROCm для готового HIP-движка не требуется." }
} else {
    Add-Line "Драйвер NVIDIA 580+ (CUDA 13) или AMD Adrenalin — в зависимости от карты."
}

Add-Section "Что скачать"
Add-Line "1. PolyStrata: https://github.com/simplexai-labs/PolyStrata (zip: /archive/refs/heads/main.zip)"
Add-Line "2. Модель Qwen4: https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF (нужен первый шард -00001-of-00002.gguf; второй рядом)"
Add-Line "3. .NET Framework 4.8 (Windows, если нет): https://dotnet.microsoft.com/download/dotnet-framework/net48"
Add-Line "4. Опционально: mmproj-BF16.gguf (902 МБ, картинки), DFlash2 (790 МБ), Linger (чат)"
Add-Line "НЕ нужны: LM Studio, CUDA Toolkit (для готового движка), ROCm на Windows."
Add-Line ("Диск: нужно ~" + [Math]::Round($modelSizeGb + 8, 1) + " ГБ (модель + 8 ГБ запаса), свободно " + $diskFreeGb + " ГБ.")

Add-Section "Проверки"
if ($avx2 -eq $false) { Add-Line "ВНИМАНИЕ: CPU без AVX2 — движок работает экспериментально и медленно." }
if ($isWindows -and !$dotnet48) { Add-Line "ВНИМАНИЕ: .NET Framework 4.8 не найден — Windows-лаунчер не запустится." }
if (!$engineDir) { Add-Line "ВНИМАНИЕ: PolyStrata не найден — сначала установите её (START-HERE.bat / setup.sh)." }
if ($models.Count -eq 0) { Add-Line "ВНИМАНИЕ: в " + $ModelRoot + " нет GGUF — укажите -ModelRoot." }
if ($modelSizeGb -gt 0 -and $diskFreeGb -lt ($modelSizeGb + 8)) { Add-Line "ВНИМАНИЕ: мало свободного места на диске." }
if ($ramTotalGb -lt 16) { Add-Line "ВНИМАНИЕ: RAM меньше 16 ГБ — Qwen4 может не загрузиться." }
if ($basin -and $parallel -gt 1) { Add-Line "ВНИМАНИЕ: BasinKV несовместим с параллельными запросами — оставьте 1." }
if ($basin) { Add-Line "Помните: BasinKV нельзя сочетать с --kv и --kv-resident." }
if ($arch -eq "qwen4" -and $ramTotalGb -le 40) { Add-Line "На 32 ГБ не включайте --cold-lut и --lock-experts: PLE-шард должен остаться в файловом кэше." }

Add-Line ""
Add-Line "Источники: docs/INSTALL.md, docs/models/qwen4.md, docs/BASINKV.md установленной PolyStrata 0.2.20-poly.12."

$text = ($lines -join [Environment]::NewLine)
if ($OutFile -ne "") {
    [System.IO.File]::WriteAllText($OutFile, $text, (New-Object System.Text.UTF8Encoding($false)))
}

if ($Json) {
    $obj = [ordered]@{
        os = $osName
        is_windows = $isWindows
        cpu = $cpuName
        cores = $cores
        logical = $logical
        avx2 = $avx2
        ram_total_gb = $ramTotalGb
        ram_free_gb = $ramFreeGb
        gpu_vendor = $gpuVendor
        gpu = $gpuName
        vram_gb = $vramGb
        driver = $driver
        compute = $compute
        disk_free_gb = $diskFreeGb
        engine_dir = $engineDir
        model = $modelName
        model_size_gb = $modelSizeGb
        arch = $arch
        recommended_quant = $preferredQuant
        context = $context
        kv = $kv
        basinkv = $basin
        basinkv_index = $basinIndex
        basinkv_kv_quant = $basinQuant
        ple = $pleMode
        ram_experts_auto = $ramExpertsAuto
        ram_experts_mib = $ramExpertsMib
        vram_pool = $vramPool
        vram_reserve_mib = $vramReserve
        threads = $threads
        prompt_batch = $promptBatch
        parallel = $parallel
        mtp = $true
        window = 8
        cold_lut = $coldLut
        cold_q2_lut = $coldQ2
        extra_args = $extra
        expect_tok_s = $expect
        checks = $lines
    }
    $obj | ConvertTo-Json -Depth 5
} else {
    $text
}
