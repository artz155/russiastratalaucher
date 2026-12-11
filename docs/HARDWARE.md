# Авто-рекомендации по железу, драйверам и загрузкам

Документ описывает, как лаунчер/скрипт `tools/hardware-advisor.ps1` подбирает настройки
под конкретный ПК. Все пороги и цифры взяты из установленной документации PolyStrata
0.2.20-poly.12 (`docs/INSTALL.md`, `docs/models/qwen4.md`, `docs/BASINKV.md`,
`docs/Q8_KV.md`, `docs/BACKENDS.md`) и из реальных замеров на этом ПК.

---

## 1. Что определяется автоматически

| Что | Как определяется | Зачем |
|---|---|---|
| ОС и версия | `Environment.OSVersion` / `/etc/os-release` | Windows 10/11, Ubuntu/Debian |
| CPU, ядра, потоки | WMI `Win32_Processor` / `/proc/cpuinfo` | `--threads`, предупреждение об AVX2 |
| AVX2 | `IsProcessorFeaturePresent(PF_AVX2_INSTRUCTIONS_AVAILABLE)` | без AVX2 движок работает экспериментально/медленно |
| RAM всего/свободно | `GlobalMemoryStatusEx` / `/proc/meminfo` | выбор кванта, кэш экспертов, PLE |
| GPU, VRAM, драйвер | `nvidia-smi` (NVIDIA), `lspci`/registry (AMD) | выбор KV, пула VRAM, драйвера |
| Compute capability | `nvidia-smi --query-gpu=compute_cap` | `--kv nvfp4` требует SM80+ |
| Свободный диск | `DriveInfo` / `df` | модель + PLE + кэши |
| PolyStrata | наличие `terminal/engine-poly/strata-poly.exe` | что устанавливать |
| Модели | `*.gguf` в `C:\models` / `~/models` | выбор первого шарда |
| .NET Framework | реестр `NDP\v4\Full` Release | нужен для Windows-лаунчера |
| Python | `python3 --version` | нужен для Linux-лаунчера/сервера |

---

## 2. Общие требования PolyStrata (из `docs/INSTALL.md`)

| Компонент | Требование |
|---|---|
| GPU NVIDIA | RTX 20/30/40/50, **12 ГБ VRAM или больше**; 8 ГБ работает, но медленно |
| GPU AMD | RX 7900 XT/XTX, RX 9070/9070 XT, Radeon AI PRO R9700 (проверены); RX 7800/7700 XT, RX 9060 XT, RX 6800/6900 — по сообщениям; 12 ГБ+ |
| RAM | под выбранный размер; **64 ГБ** хватает для всех размеров; большая карта компенсирует мало RAM |
| CPU | x86-64 с AVX2 (Intel/AMD последних ~8 лет); AVX-512 (Ryzen 7000/9000) немного быстрее |
| Диск | ~70–80 ГБ под модель, ~6 ГБ под MTP, +1 ГБ с картинками; **NVMe SSD настоятельно рекомендуется** |
| ОС | Windows 10/11; Ubuntu 22.04/24.04, Debian 12/13 |
| Драйвер NVIDIA | **580 или новее** для CUDA 13; экспериментальный CUDA 12 — 528+ (Windows), 525+ (Linux) |
| Драйвер AMD | Linux: amdgpu в ядре (ROCm не нужен); Windows: актуальный Adrenalin |

> На старте ПК может «задумываться» на 1–3 минуты: PolyStrata загружает 35–55 ГБ в RAM
> и фиксирует часть под VRAM. Это нормально.

---

## 3. Qwen4-35B-A3B: выбор кванта по RAM

Данные из `docs/models/qwen4.md` (Unsloth Dynamic GGUF, два шарда; второй шард — PLE-таблица).

| Квант | Скачать, ГБ | Эксперты, ГБ | Плотные веса, ГБ | PLE, ГБ | Оценка RAM, ГБ |
|---|---:|---:|---:|---:|---:|
| **UD-IQ2_XS** | 24.5 | 10.18 | 2.27 | 11.52 | **16** |
| **UD-Q2_K_XL** | 27.7 | 13.27 | 2.39 | 11.52 | **20** |
| **UD-Q3_K_XL** | 30.9 | 16.14 | 2.72 | 11.52 | **24** |
| **UD-IQ4_XS** | 32.0 | 17.45 | 2.46 | 11.52 | **24** |
| **UD-Q4_K_XL / Q4_K_M** | ~36 | ~21.4 | ~2.7 | 11.52 | **32** |
| **UD-Q6_K_XL** | 52.2 | 26.42 | 3.10 | 21.76 | **40** |
| **UD-Q8_K_XL** | 62.3 | 34.23 | 4.58 | 21.76 | **48** |

Правило подбора:

1. RAM < 24 ГБ → `UD-IQ2_XS` или `UD-Q2_K_XL`.
2. RAM 24–31 ГБ → `UD-Q3_K_XL` / `UD-IQ4_XS`.
3. RAM 32–39 ГБ → `UD-Q4_K_XL` / `UD-Q4_K_M` (ваш случай).
4. RAM 40–47 ГБ → `UD-Q6_K_XL`.
5. RAM ≥ 48 ГБ → `UD-Q8_K_XL`; при 96 ГБ можно держать PLE в RAM и не использовать `--ple-direct`.

> Оценка RAM — ориентир, а не измеренный пик. На 32 ГБ с PLE-шардом 11.52 ГБ
> документация советует **не включать `--cold-lut` и `--lock-experts`**, чтобы PLE оставался
> в файловом кэше ОС.

---

## 4. Матрица рекомендаций по VRAM/RAM

### 4.1. 8 ГБ VRAM (RTX 4060, 5060, 3070 Laptop…)

| Параметр | Рекомендация |
|---|---|
| Контекст | **32K** для скорости; **128K** с `--vram-pool --kv q8_0`; **512K** с BasinKV (проверено на RTX 4060: 15,2 ток/с) |
| KV | `q8_0` (вдвое меньше VRAM); `nvfp4` для Qwen4 на RTX 40 — ещё меньше; `fp16` только для короткого контекста/максимального качества |
| Контекст в RAM | BasinKV: hot-slab + история в RAM; точный `--kv-resident 1` — медленнее (7,2 ток/с на 512K), без разрежения |
| BasinKV | для 128K+; `resident 2048` (или 768 на 512K), `cap 8`, `index quest`, `kv-quant int8`; для 512K можно `sphere` + `wht_int4` |
| Зрение | CPU-энкодер (`vision.gpu=false`), `mmproj-BF16.gguf`; не занимает VRAM, первый кадр 16–25 с |
| VRAM pool | **включить** (проверено в docs на 8 ГБ) |
| Резерв VRAM | 512–768 МБ; 1024 МБ, если рядом браузер/игра |
| RAM-эксперты | авто (свободная RAM − 4 ГБ); на 32 ГБ обычно 8–12 ГБ |
| PLE | `--ple-direct`, если RAM < размер модели + 8 ГБ; иначе RAM-режим быстрее для промптов |
| Потоки CPU | 70 % логических (для 6C/12T — 8; тестировать 6/8/10) |
| Prompt batch | 512–1024 |
| Параллельные запросы | **1** |
| MTP | включён, `--window 8`; при acceptance < 50 % попробовать `--window 4` |
| Cold LUT | для UD-Q4 — `--cold-q2-lut`; для UD-IQ2 — обычно не нужен; `--cold-lut` на 32 ГБ с Qwen4 не включать |
| Доп. флаги | `--tail-skip 4 --defer-rank 4`; для длинного промпта `--stage-ring 1 --stage-next 1` |
| Ожидаемо | UD-IQ2_XS: 65–85 ток/с (docs, RTX 5060 Laptop 8 ГБ); UD-Q4: 9–68 ток/с в зависимости от контекста и флагов; на RTX 4060 + 512K BasinKV — 15,2 ток/с, `--kv-resident 1` — 7,2 ток/с (замер этого ПК) |

### 4.2. 12–16 ГБ VRAM

| Параметр | Рекомендация |
|---|---|
| Контекст | 64K fp16 / 128K `q8_0`; 256K с BasinKV |
| KV | `q8_0` для 128K+; `nvfp4` на RTX 40/50 |
| BasinKV | при 128K+ и желании сохранить экспертов в VRAM |
| VRAM pool | включить |
| Резерв VRAM | 1024 МБ (2048 при играх) |
| RAM-эксперты | авто или явно 8–16 ГБ |
| Параллельные | 2 |
| Prompt batch | 1024–2048 |
| MTP | включён, окно 8 |

### 4.3. 16–24 ГБ VRAM

| Параметр | Рекомендация |
|---|---|
| Контекст | 128K fp16 / 256K `q8_0`; 512K с BasinKV |
| KV | `q8_0`/`nvfp4` для длинного контекста |
| BasinKV | только если нужен 256K+ или экстремальная экономия VRAM |
| VRAM pool | включить |
| Резерв VRAM | 1024–2048 МБ |
| Параллельные | 2–4 |
| Prompt batch | 2048 |
| RAM | 32–64 ГБ под Q4/Q6 |

### 4.4. 24–48+ ГБ VRAM

| Параметр | Рекомендация |
|---|---|
| Контекст | 256K fp16 / 512K `q8_0`; 1M только при достаточной RAM |
| KV | `fp16` до 256K, `q8_0` для 512K, `nvfp4` для Qwen4 |
| BasinKV | не нужен, если KV помещается; включать для 512K+ |
| VRAM pool | по желанию (может ухудшить сосуществование с другими программами) |
| Резерв VRAM | 1024–2048 МБ |
| Параллельные | 4–8 |
| RAM | 48–96 ГБ |
| Модель | Q6/Q8 при 64–96 ГБ RAM |

### 4.5. 96 ГБ RAM (будущий апгрейд)

Что изменится автоматически:

- `--ple-direct` можно **выключить**: PLE-таблица (11.52 ГБ у Q4) помещается в RAM, промпты читаются быстрее (docs: direct на PCIe 3.0 SSD был ~3.4× медленнее на промптах).
- `--ram-experts-mib` можно поднять до ~80 ГБ или `-1` (все эксперты в RAM) — меньше чтений с SSD.
- Контекст 512K–1M становится практичным (KV всё ещё в VRAM/RAM, смотреть по карте).
- Можно перейти на UD-Q6_K_XL (RAM floor 40) или UD-Q8_K_XL (48).
- `--cold-lut`/`--lock-experts` можно включить, если эксперты действительно живут в RAM.
- 8 ГБ VRAM всё ещё ограничивает: держите `--kv q8_0`/`nvfp4` и не рассчитывайте на 512K без BasinKV.

---

## 5. Драйверы и что скачивать

### 5.1. Обязательное

| Компонент | Где взять | Когда нужно |
|---|---|---|
| Драйвер NVIDIA **580+** | <https://www.nvidia.com/drivers> или NVIDIA App | CUDA 13-движок (по умолчанию) |
| Драйвер AMD Adrenalin | <https://www.amd.com/support> | Windows + AMD |
| PolyStrata | <https://github.com/simplexai-labs/PolyStrata> (zip: `/archive/refs/heads/main.zip`) | движок, сервер, setup |
| Модель Qwen4 | <https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF> (pinned commit из docs) | GGUF, два шарда |
| .NET Framework 4.8 | <https://dotnet.microsoft.com/download/dotnet-framework/net48> | Windows-лаунчер, если нет 4.8 (в Win10 1903+ есть) |

### 5.2. Опциональное

| Компонент | Где взять | Зачем |
|---|---|---|
| Vision `mmproj-BF16.gguf` (902.8 МБ) | тот же HF-репозиторий Qwen4 | чтение картинок |
| MTP `mtp-Qwen4-35B-A3B-Q8_0.gguf` (2.0 ГБ) | тот же HF | внешний MTP, если в GGUF нет встроенного |
| DFlash2 drafter (790 МБ) | <https://huggingface.co/RadixArk/Qwen4-35B-A3B-Dflash2> | альтернатива встроенному MTP |
| Linger (чат-клиент) | <https://github.com/simplexai-labs/linger> | удобный чат к API |
| Visual C++ Redistributable 2015–2022 | <https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist> | если движок не стартует из-за DLL |
| CUDA Toolkit | <https://developer.nvidia.com/cuda-downloads> | **только** для сборки движка `--build`; готовому движку не нужен |

### 5.3. Чего НЕ нужно

- **Не нужен LM Studio** и любой другой посредник.
- **Не нужен CUDA Toolkit** для готового `strata-poly.exe`: CUDA-библиотеки ставятся из pip в `.venv` (~0.4 ГБ).
- **Не нужен ROCm на Windows** для AMD: используется готовый HIP-движок.
- **Не нужно скачивать модель повторно**, если файлы уже есть: лаунчер только читает GGUF.

---

## 6. Как работает `tools/hardware-advisor.ps1`

```powershell
.\tools\hardware-advisor.ps1                 # человекочитаемый отчёт
.\tools\hardware-advisor.ps1 -Json           # JSON для интеграции
.\tools\hardware-advisor.ps1 -OutFile r.txt  # в файл
.\tools\hardware-advisor.ps1 -ModelRoot D:\models
```

Скрипт:

1. Определяет ОС, CPU/AVX2, RAM, GPU/VRAM/драйвер, compute capability, диск, наличие PolyStrata и моделей.
2. Проверяет драйвер: NVIDIA < 580 → предупреждение; AMD → рекомендация Adrenalin.
3. Подбирает квант по RAM и VRAM.
4. Считает контекст, KV, BasinKV, VRAM pool, резерв, RAM-эксперты, потоки, батч, параллельность, MTP, Cold LUT и доп. флаги.
5. Проверяет диск: модель + 8 ГБ запаса.
6. Печатает «что скачать» и «чего не делать».
7. Возвращает готовый набор для `launcher.json`/профиля.

Правила продублированы машинно-читаемо в [PRESETS.json](PRESETS.json).

---

## 7. Ожидаемая производительность (ориентиры)

| Железо | Квант | Контекст | Режим | Ток/с | Источник |
|---|---|---|---:|---:|---|
| RTX 5060 Laptop 8 ГБ, 32 ГБ RAM | UD-IQ2_XS | 8K | MTP | 65.7–68.2 | docs qwen4 |
| RTX 5060 Laptop 8 ГБ, 32 ГБ RAM | UD-IQ2_XS | 8K | `--vram-pool --kv q8_0 --expert-profile --tail-skip 4 --defer-rank 4` | **84.9** | docs qwen4 |
| RTX 5060 Laptop 8 ГБ, 32 ГБ RAM | UD-Q4_K_XL | 8K | `--cold-q2-lut --tail-skip 4 --defer-rank 4` | 60.3–68.2 | docs qwen4 |
| RTX 5060 Laptop 8 ГБ, 32 ГБ RAM | UD-Q4_K_XL | 256K | `--basinkv --vram-pool` | 9.5 | docs qwen4 |
| RTX 4090 D 24 ГБ | UD-Q4_K_XL | 8K | MTP | 245.4 | docs qwen4 |
| **RTX 4060 8 ГБ, i5-12400F, 32 ГБ** | **UD-Q4_K_M** | **512K** | **по умолчанию лаунчера** | **14–20** | **замер этого ПК** |

Разброс на 8 ГБ нормален: узкое место — пропускная способность VRAM/PCIe и чтение экспертов,
а не «плохой лаунчер». Для скорости на 8 ГБ используйте UD-IQ2_XS + флаги из таблицы;
для качества — UD-Q4_K_M + BasinKV для длинного контекста.

---

## 8. Частые проблемы и что делать

| Симптом | Причина | Решение |
|---|---|---|
| «Слишком медленно» | 8 ГБ VRAM, fp16 KV, 512K, без тюнинга | UD-IQ2_XS; `--kv q8_0`/`nvfp4`; `--vram-pool`; `--tail-skip 4 --defer-rank 4`; контекст 32K |
| OOM при длинном контексте | KV не помещается | BasinKV, `--kv q8_0`, меньше контекст, `--basinkv-kv-quant wht_int4` |
| ПК тормозит, RAM в нуле | кэш экспертов съел RAM | `--ram-experts-mib` меньше, резерв RAM больше, PLE direct, закрыть браузер |
| Промпты медленные | PLE direct на медленном SSD | при достаточной RAM выключить `--ple-direct` |
| Движок не стартует | драйвер < 580 / нет AVX2 / нет DLL | обновить драйвер, проверить AVX2, поставить VC++ |
| AMD-карта не видна | Windows без Adrenalin / Linux без amdgpu | поставить драйвер; проверить `lspci`/`nvidia-smi` |
| 96 ГБ RAM не используются | `--ram-experts-mib` ограничен | поднять значение или `-1`; выключить `--ple-direct` |
| Ошибка «no VRAM left» | резерв слишком велик для 8 ГБ | уменьшить `--vram-reserve-mib` до 256–512 |

---

## 9. Источники

- `docs/INSTALL.md` — требования, драйверы, диск, RAM.
- `docs/models/qwen4.md` — кванты, RAM floor, замеры 8 ГБ/24 ГБ, BasinKV.
- `docs/BASINKV.md` — ограничения и параметры BasinKV.
- `docs/Q8_KV.md`, `docs/NVFP4.md` — форматы KV.
- `docs/BACKENDS.md` — поддерживаемые карты и сборка.
- `docs/SETTINGS.md` — 371 переменная `STRATA_*`.
- Замеры этого ПК: RTX 4060 8 ГБ, i5-12400F, 32 ГБ DDR4, Windows 10, драйвер 621.01.
