<p align="center">
  <img src="webui/icon.svg" width="96" alt="PolyStrata Launcher">
</p>

<h1 align="center">PolyStrata Launcher</h1>

<p align="center">
  <b>Русский графический лаунчер для локальных LLM на PolyStrata</b><br>
  Windows 10/11 · Linux · NVIDIA CUDA 13 · AMD HIP · Qwen4-35B-A3B
</p>

<p align="center">
  <a href="https://github.com/artz155/russiastratalaucher/actions/workflows/build.yml">
    <img src="https://github.com/artz155/russiastratalaucher/actions/workflows/build.yml/badge.svg" alt="build">
  </a>
  <img src="https://img.shields.io/badge/version-1.0.2-4f8cff?style=flat-square" alt="version">
  <img src="https://img.shields.io/badge/license-MIT-3dd68c?style=flat-square" alt="license">
  <img src="https://img.shields.io/badge/platform-Windows%20%7C%20Linux-4f8cff?style=flat-square" alt="platform">
  <img src="https://img.shields.io/badge/PolyStrata-0.2.20--poly.12-a78bfa?style=flat-square" alt="PolyStrata">
  <a href="https://github.com/artz155/russiastratalaucher/stargazers">
    <img src="https://img.shields.io/github/stars/artz155/russiastratalaucher?style=flat-square" alt="stars">
  </a>
</p>

<p align="center">
  <img src="docs/screenshots/windows-monitor.png" width="86%" alt="Мониторинг PolyStrata Launcher">
</p>

**PolyStrata Launcher** запускает оригинальный движок
[PolyStrata](https://github.com/simplexai-labs/PolyStrata) напрямую — без LM Studio,
Wine и других посредников. Даёт тёмный русский интерфейс, полный набор параметров,
реальный мониторинг и профили для разных задач и железа.

- **Windows** — нативный EXE (WinForms, .NET Framework 4.8).
- **Linux** — тот же лаунчер как локальный веб-интерфейс (Python 3, stdlib, браузер).
- **AMD/NVIDIA** — автоопределение карты, драйвера, VRAM, RAM и диска.

---

## Содержание

- [Возможности](#возможности)
- [Скриншоты](#скриншоты)
- [Установка](#установка)
- [Быстрый старт](#быстрый-старт)
- [Требования](#требования)
- [Как это работает](#как-это-работает)
- [Авто-рекомендации](#авто-рекомендации)
- [Документация](#документация)
- [Проверено](#проверено)
- [Сборка](#сборка)
- [Структура](#структура)
- [Участие](#участие)
- [Лицензия](#лицензия)

---

## Возможности

| Настройки и движок | Интерфейс и эксплуатация |
|---|---|
| Выбор модели из библиотеки, авто-поиск первого шарда | Тёмная русская тема, 4 вкладки |
| Контекст 4K–1 048 576, потоки CPU, батч, параллельные запросы | Мониторинг: tok/s, prefill, MTP acceptance, RAM, VRAM, SSD, контекст |
| PLE: авто / RAM / `--ple-direct` (SSD) | Логи сервера и движка в реальном времени |
| Контекст в RAM: BasinKV (hot-slab + история) или точный `--kv-resident` | API Monitor: последние запросы, промпты и ответы |
| BasinKV: hot-slab, cap, index, host KV | Тест генерации: текст, картинка и вызов инструмента |
| Квантизация KV: `fp16`, `q8_0`, `q4_0`, `nvfp4` | Зрение: `mmproj`, CPU/GPU-энкодер, картинки из интерфейса и API |
| Cold LUT и 2-битный Cold LUT | Инструменты: OpenAI `tools` / function calling, демо `get_weather` |
| Кэш экспертов в RAM, резерв RAM/VRAM, пул VRAM | Профили и резервные копии конфигов |
| Профиль экспертов, MTP и окно, доп. аргументы | Итоговая команда запуска и `active.json` |
| Совместимость с `--kv`/`--kv-resident` при BasinKV | Запуск/остановка/перезапуск, kill tree, Job Object |
|  | Авто-рекомендации и пресеты по железу |

---

## Скриншоты

<table>
  <tr>
    <td width="50%"><a href="docs/screenshots/windows-settings.png"><img src="docs/screenshots/windows-settings.png" alt="Настройки Windows"></a></td>
    <td width="50%"><a href="docs/screenshots/windows-monitor.png"><img src="docs/screenshots/windows-monitor.png" alt="Мониторинг Windows"></a></td>
  </tr>
  <tr>
    <td align="center"><sub>Windows: все настройки и итоговая команда</sub></td>
    <td align="center"><sub>Windows: мониторинг 20,6 ток/с, MTP 66,7 %</sub></td>
  </tr>
</table>

<p align="center">
  <a href="docs/screenshots/windows-vision.png"><img src="docs/screenshots/windows-vision.png" width="86%" alt="Windows: контекст в RAM, зрение и инструменты"></a>
</p>

<p align="center"><sub>Windows: контекст в RAM, чтение картинок и тест инструментов</sub></p>

<p align="center">
  <a href="docs/screenshots/webui-monitor.jpg"><img src="docs/screenshots/webui-monitor.jpg" width="72%" alt="Веб-лаунчер: мониторинг"></a>
</p>

<p align="center"><sub>Linux: тот же лаунчер в браузере (локально, 127.0.0.1:8099) · <a href="docs/screenshots/webui-settings.jpg">скриншот настроек</a></sub></p>

---

## Установка

Готовые пакеты — на странице [Releases](https://github.com/artz155/russiastratalaucher/releases/latest):

| ОС | Пакет | Установка |
|---|---|---|
| **Windows 10/11 x64** | [`PolyStrata-Launcher-1.0.2-win-x64.zip`](https://github.com/artz155/russiastratalaucher/releases/download/v1.0.2/PolyStrata-Launcher-1.0.2-win-x64.zip) | распаковать → `installer\windows\install.cmd` |
| **Linux x86_64** | [`PolyStrata-Launcher-1.0.2-linux-x86_64.tar.gz`](https://github.com/artz155/russiastratalaucher/releases/download/v1.0.2/PolyStrata-Launcher-1.0.2-linux-x86_64.tar.gz) | `tar -xzf …` → `bash installer/linux/install.sh` |
| Контрольные суммы | [`SHA256SUMS.txt`](https://github.com/artz155/russiastratalaucher/releases/download/v1.0.2/SHA256SUMS.txt) | `sha256sum -c` / `Get-FileHash` |

Установщики **не требуют прав администратора**, не скачивают модели заново и не меняют
веса. Они находят PolyStrata и GGUF, создают `config/launcher.json`, ярлыки,
запись в «Программы и компоненты» (Windows) и показывают авто-рекомендации.

Подробно: [installer/README.md](installer/README.md).

---

## Быстрый старт

### Windows

1. Скачайте `PolyStrata-Launcher-1.0.2-win-x64.zip` и распакуйте.
2. Запустите `installer\windows\install.cmd`.
3. Откройте ярлык **PolyStrata** на рабочем столе.
4. «Проверить пути» → «Запустить». API: `http://127.0.0.1:8080/v1`.

### Linux

```bash
tar -xzf PolyStrata-Launcher-1.0.2-linux-x86_64.tar.gz
cd PolyStrata-Launcher-1.0.2-linux-x86_64
bash installer/linux/install.sh
```

Установщик создаст `~/.local/bin/polystrata-launcher` и ярлык в меню приложений.
Откройте `http://127.0.0.1:8099/`, настройте и запустите модель.

Если PolyStrata ещё не установлена:

```bash
git clone https://github.com/simplexai-labs/PolyStrata.git ~/polystrata
cd ~/polystrata && ./setup.sh
```

---

## Требования

| | |
|---|---|
| ОС | Windows 10/11 x64; Linux x86_64 (Ubuntu 22.04/24.04, Debian 12/13) |
| GPU | NVIDIA RTX 20/30/40/50, **12 ГБ VRAM рекомендуется** (8 ГБ работает, но медленно); AMD RX 7000/9000 / R9700 |
| Драйвер | NVIDIA **580+** (CUDA 13) — [nvidia.com/drivers](https://www.nvidia.com/drivers); AMD Adrenalin / amdgpu |
| RAM | 16 ГБ минимум для Qwen4; 32 ГБ для Q4; 64 ГБ — все размеры |
| Диск | ~70–80 ГБ модель + 6 ГБ MTP + 1 ГБ картинки; NVMe рекомендуется |
| CPU | x86-64 с AVX2 |
| Windows-лаунчер | .NET Framework 4.8 (в Windows 10 1903+ есть) |
| Linux-лаунчер | Python 3.9+ |

CUDA Toolkit для готового движка **не нужен**: библиотеки идут из pip в `.venv`
PolyStrata. LM Studio не нужен.

---

## Как это работает

```mermaid
flowchart LR
  UI[Windows EXE / Linux Web UI] --> CFG[config/active.json]
  CFG --> SRV[serve/server.py]
  SRV -->|stdin/stdout| ENG[strata-poly.exe<br/>CUDA/HIP]
  UI -->|/health /metrics /api/requests| SRV
  SRV --> API[OpenAI / Anthropic API]
```

Лаунчер формирует аргументы, пишет `config/active.json` с резервной копией и запускает
штатный `serve/server.py`. Сервер запускает `strata-poly.exe` и поднимает
`http://127.0.0.1:8080/v1`. Подробно — [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

**Ничего не патчится:** оригинальные конфиги PolyStrata и GGUF-веса не изменяются.

---

## Авто-рекомендации

```powershell
.\tools\hardware-advisor.ps1          # Windows
python3 tools/hardware-advisor.py     # Linux / Windows
```

Скрипт определяет CPU/AVX2, RAM, GPU/VRAM/драйвер/compute, диск, PolyStrata и модели,
проверяет NVIDIA 580+, подбирает квант, контекст, KV, BasinKV, пул/резерв VRAM, потоки,
батч, MTP, Cold LUT и доп. флаги. Есть `-Json`/`--json`.

Для **RTX 4060 8 ГБ + 32 ГБ RAM** рекомендуется:

| Параметр | Значение |
|---|---|
| Квант | `UD-Q4_K_M` (ваш) или `UD-IQ2_XS` для скорости |
| Контекст | 32K; 128K с `--vram-pool --kv q8_0`; 256K только с BasinKV |
| KV | `nvfp4` (Qwen4, SM80+) или `q8_0` |
| BasinKV | для 128K+ (quest/int8; для 256K — sphere/wht_int4) |
| VRAM pool | включить, резерв 512 МБ |
| RAM-эксперты | авто; PLE `--ple-direct` |
| Доп. | `--tail-skip 4 --defer-rank 4`, `--cold-q2-lut` для UD-Q4 |
| 96 ГБ RAM | PLE в RAM, `--ram-experts-mib -1`, можно Q6/Q8 |

Машинно-читаемые пресеты: [docs/PRESETS.json](docs/PRESETS.json).

---

## Документация

| Документ | О чём |
|---|---|
| [docs/PARAMETERS.md](docs/PARAMETERS.md) | **все** настройки лаунчера, флаги движка и сервера, ключи JSON, эндпоинты, несовместимости |
| [docs/HARDWARE.md](docs/HARDWARE.md) | драйверы, что скачивать, выбор кванта/контекста/KV, скорость, проблемы |
| [docs/ENGINE-ENV.md](docs/ENGINE-ENV.md) | 371 переменная `STRATA_*` |
| [docs/FAQ.md](docs/FAQ.md) | частые вопросы |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | компоненты, процессы, хранение |
| [docs/TESTING.md](docs/TESTING.md) | матрица проверок и ограничения |
| [docs/ROADMAP.md](docs/ROADMAP.md) | планы |
| [docs/PUBLISHING.md](docs/PUBLISHING.md) | как выложить/обновить репозиторий |
| [installer/README.md](installer/README.md) | установка Windows/Linux |

---

## Проверено

| Проверка | Результат |
|---|---|
| Загрузка Qwen4-35B-A3B UD-Q4_K_M (2 шарда) | 11–22 с |
| Генерация `/v1/chat/completions` | **14–20 ток/с**, MTP 55–70 % (RTX 4060 8 ГБ, i5-12400F, 32 ГБ) |
| Контекст 512K в RAM | BasinKV: **15,2 ток/с**; точный `--kv-resident 1`: 7,2 ток/с |
| Зрение (mmproj-BF16, CPU) | OK: картинка с текстом **POLYSTRATA** распознана; 16–25 с на первый кадр |
| Вызов инструментов (`tools`) | OK: `finish_reason=tool_calls`, `get_weather({"city":"Moscow"})` |
| Запуск/остановка/перезапуск | OK, процессы завершаются |
| Windows-установщик и удаление | OK (тест в отдельной папке) |
| Веб-лаунчер | OK с реальной моделью и mock: старт, метрики, логи, тест, картинка, tools |
| Linux-установщик | `bash -n` + сухой прогон в Git Bash; **полный прогон на Linux не выполнялся** |
| GitHub Actions | сборка пакетов успешна |

Подробности и что не проверено — [docs/TESTING.md](docs/TESTING.md).

---

## Сборка

```powershell
.\build.ps1            # PolyStrata.exe + ярлык
.\build.ps1 -SkipIcon  # без пересоздания иконки
.\package.ps1          # dist\...win-x64.zip и ...linux-x86_64.tar.gz
```

Компилятор — `csc.exe` из .NET Framework 4.8 (C# 5, WinForms).
Веб-лаунчер — Python 3 stdlib.

---

## Структура

```
src/            C# WinForms-лаунчер
webui/          кроссплатформенный веб-лаунчер
installer/      установщики Windows и Linux
tools/          hardware-advisor.ps1/.py, make-icon.ps1
docs/           параметры, железо, FAQ, архитектура, тесты
release/        ссылка на готовые пакеты (сами файлы — в GitHub Releases)
.github/        Actions, шаблоны issue/PR
config/         launcher.json, active.json, backups/ (не в git)
profiles/       профили (не в git)
logs/           журналы (не в git)
```

---

## Участие

- [CONTRIBUTING.md](CONTRIBUTING.md) — как собрать и что проверить.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) — кодекс поведения.
- [SECURITY.md](SECURITY.md) — приватное сообщение об уязвимостях.
- [SUPPORT.md](SUPPORT.md) — что приложить к обращению.
- Issues: [bug](https://github.com/artz155/russiastratalaucher/issues/new?template=bug_report.yml) ·
  [feature](https://github.com/artz155/russiastratalaucher/issues/new?template=feature_request.yml)

---

## Лицензия

Код лаунчера — **MIT** ([LICENSE](LICENSE)). Документация и названия параметров
PolyStrata — MIT, см. [NOTICE.md](NOTICE.md). Модели распространяются их авторами.
