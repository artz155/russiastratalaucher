# PolyStrata Launcher

Русскоязычный лаунчер для **[PolyStrata](https://github.com/simplexai-labs/PolyStrata)** —
локального движка больших языковых моделей на NVIDIA CUDA 13 и AMD HIP.
Работает с оригинальным `strata-poly` **напрямую**, без LM Studio и других посредников.

- **Windows 10/11:** нативный графический EXE (WinForms, .NET Framework 4.8), тёмная тема.
- **Linux x86_64:** тот же лаунчер в виде локального веб-интерфейса (Python 3, без зависимостей,
  без root). Управляет тем же `config/launcher.json` и профилями.
- **AMD / NVIDIA:** автоопределение карты, драйвера, VRAM, RAM, CPU и диска; подсказки, что скачать.
- **Qwen4-35B-A3B:** два GGUF-шарда, PLE, MTP, BasinKV, квантизация KV, Cold LUT, кэш экспертов,
  пул VRAM, параллельные запросы, API Monitor, профили и резервные копии.

## Установка

Готовые пакеты собираются `package.ps1`:

| ОС | Файл | Установка |
|---|---|---|
| Windows x64 | `PolyStrata-Launcher-1.0.0-win-x64.zip` | распаковать, запустить `installer\windows\install.cmd` |
| Linux x86_64 | `PolyStrata-Launcher-1.0.0-linux-x86_64.tar.gz` | `tar -xzf … && bash installer/linux/install.sh` |

Подробно: [installer/README.md](installer/README.md). Установщики не требуют админа,
не скачивают модели заново и не меняют веса.

## Скриншоты и документация

- [docs/PARAMETERS.md](docs/PARAMETERS.md) — **все** параметры лаунчера, движка, сервера и JSON.
- [docs/HARDWARE.md](docs/HARDWARE.md) — авто-рекомендации, драйверы, что скачивать.
- [docs/PRESETS.json](docs/PRESETS.json) — пресеты по VRAM/RAM.
- [docs/ENGINE-ENV.md](docs/ENGINE-ENV.md) — 371 переменная `STRATA_*`.
- [docs/PUBLISHING.md](docs/PUBLISHING.md) — как выложить репозиторий на GitHub.

Авто-рекомендации по этому ПК:

```powershell
.\tools\hardware-advisor.ps1            # отчёт
.\tools\hardware-advisor.ps1 -Json      # JSON для интеграции
```

## Возможности

- Выбор модели из библиотеки (`C:\models` / `~/models`), авто-поиск первого шарда.
- Контекст 4K–1 048 576, потоки CPU, батч, параллельные запросы.
- PLE: авто / RAM / `--ple-direct` (SSD).
- BasinKV: hot-slab, cap, index, host KV; защита от несовместимости с `--kv`/`--kv-resident`.
- Квантизация KV: `fp16`, `q8_0`, `q4_0`, `nvfp4`.
- Cold LUT и 2-битный Cold LUT, кэш экспертов в RAM, резервы RAM/VRAM, пул VRAM.
- Профиль экспертов, MTP и окно, дополнительные аргументы движка.
- Запуск/остановка/перезапуск, завершение всего дерева процессов.
- Мониторинг: генерация, prefill, MTP acceptance, RAM, VRAM, SSD, контекст, очередь.
- Логи сервера и движка в реальном времени.
- API Monitor: последние запросы, промпты и ответы.
- Профили и резервные копии конфигураций (`config/backups/`).
- Итоговая команда запуска и открытие `config/active.json`.
- Реальный тест генерации из интерфейса.

## Как запускается модель

```
terminal\.venv\Scripts\python.exe terminal\serve\server.py --engine strata ^
  --config C:\polystrat\Launcher\config\active.json --port 8080
```

Сервер запускает `engine-poly\strata-poly.exe` с аргументами из `active.json`.
Итоговая команда и все аргументы всегда видны в интерфейсе. Подробная карта параметров —
в [docs/PARAMETERS.md](docs/PARAMETERS.md).

## Настройки по умолчанию

Импортирован рабочий профиль `backup-31tps.json`, изменено только требуемое:

- модель — первый шард `C:\models\SC117\...-00001-of-00002.gguf`;
- контекст `524288`, PLE Direct SSD, API Monitor включён, порт `8080`, параллельно `1`.

Остальное сохранено как в оригинале. «Импорт оригинала» восстанавливает набор.

## Требования

| | |
|---|---|
| ОС | Windows 10/11 x64; Linux x86_64 (Ubuntu 22.04/24.04, Debian 12/13) |
| GPU | NVIDIA RTX 20/30/40/50, **12 ГБ VRAM рекомендуется** (8 ГБ работает медленно); AMD RX 7000/9000 / R9700 |
| Драйвер | NVIDIA **580+** (CUDA 13), AMD Adrenalin / amdgpu |
| RAM | 16 ГБ минимум для Qwen4, 32 ГБ для Q4, 64 ГБ для всех размеров |
| Диск | ~70–80 ГБ модель + 6 ГБ MTP + 1 ГБ картинки; NVMe рекомендуется |
| CPU | x86-64 с AVX2 |
| Windows-лаунчер | .NET Framework 4.8 (в Windows 10 1903+ есть) |
| Linux-лаунчер | Python 3.9+ |

Драйвер — единственное, что ставится вручную. CUDA Toolkit для готового движка **не нужен**
(библиотеки идут из pip в `.venv`). LM Studio не нужен.

## Проверено

- Загрузка Qwen4-35B-A3B (UD-Q4_K_M, два шарда): 11–22 с.
- Реальная генерация через `/v1/chat/completions`: **14–20 ток/с** на RTX 4060 8 ГБ,
  i5-12400F, 32 ГБ, контекст 512K, профиль по умолчанию (MTP 55–70 %).
- Запуск/остановка/перезапуск, мониторинг, API Monitor, остановка во время загрузки.
- Windows-установщик и удаление (тест в отдельной папке).
- Linux-установщик: синтаксис и установка проверены в Git Bash; **полный прогон на Linux
  не выполнялся в этой среде** — проверьте `bash installer/linux/install.sh` на своей системе.
- Веб-лаунчер: запуск/остановка mock-движка, метрики, логи, тест генерации (без реальной модели).

## Сборка

```
build.ps1                 # PolyStrata.exe + ярлык
build.ps1 -SkipIcon       # без пересоздания иконки
package.ps1               # dist\...win-x64.zip и ...linux-x86_64.tar.gz
```

Компилятор: `csc.exe` из .NET Framework 4.8 (C# 5, WinForms). Исходники — `src/`.
Веб-лаунчер — `webui/launcher.py` + `webui/ui.html` (stdlib Python).

## Структура

```
src/            C# WinForms-лаунчер
webui/          кроссплатформенный веб-лаунчер (Windows/Linux)
installer/      установщики Windows и Linux
tools/          hardware-advisor.ps1, make-icon.ps1
docs/           параметры, железо, пресеты, публикация
config/         launcher.json, active.json, backups/
profiles/       профили
logs/           server.log, engine.log, selftest.txt
```

## Лицензия

Код лаунчера — MIT (`LICENSE`). Документация и названия параметров PolyStrata — MIT,
см. [NOTICE.md](NOTICE.md). Модели распространяются их авторами.
