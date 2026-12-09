# FAQ

## Установка

### Нужен ли LM Studio?

Нет. Лаунчер запускает оригинальный `serve/server.py` PolyStrata и `strata-poly.exe`
напрямую. LM Studio и другие посредники не используются.

### Нужен ли CUDA Toolkit?

Для готового `strata-poly.exe` — нет. CUDA-библиотеки лежат в `.venv` PolyStrata
(пакет `nvidia-cu13`, ~0.4 ГБ). Toolkit нужен только для сборки движка `--build`.

### Какие драйверы?

- NVIDIA: **580+** для CUDA 13 (проверено на 621.01).
- AMD: актуальный Adrenalin на Windows; на Linux — amdgpu в ядре, ROCm не нужен.
- Ссылки: <https://www.nvidia.com/drivers>, <https://www.amd.com/support>.

### Где взять модель?

Официальный источник Qwen4: <https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF>.
Нужен первый шард `…-00001-of-00002.gguf`; второй положите рядом.
Свои GGUF (например, abliterated) — из их репозиториев; лаунчер не качает модели.

### Лаунчер не находит PolyStrata

Укажите папку `terminal` в `config/launcher.json` (`EngineDir`) или в настройках.
Официальная установка: `START-HERE.bat` (Windows) / `./setup.sh` (Linux).

## Работа

### Почему скорость ниже 31,7 ток/с?

31,7 ток/с — замер старой модели/конфига. Новая abliterated UD-модель на 8 ГБ VRAM
даёт 14–20 ток/с при 512K без тюнинга. Для скорости: `UD-IQ2_XS`, `--kv q8_0`/`nvfp4`,
`--vram-pool`, `--tail-skip 4 --defer-rank 4`, контекст 32K.

### Какой контекст выбрать?

- 8 ГБ VRAM: 32K для скорости; 128K с `--vram-pool --kv q8_0`; 256K только с BasinKV.
- 12–16 ГБ: 128K.
- 16–24 ГБ: 256K с BasinKV или `q8_0`.
- 24+ ГБ: 256K–512K.
Лаунчер позволяет до 1 048 576, но это не значит, что карта это выдержит.

### BasinKV несовместим с KV?

Да. BasinKV нельзя сочетать с `--kv`, `--kv-resident`, `--kv-whole` и параллельными
запросами (`--batch > 0`). Лаунчер отключает квантизацию KV при включении BasinKV.

### Почему `--ple-direct` то быстрее, то медленнее?

`--ple-direct` читает PLE с SSD и экономит RAM, но на медленном SSD промпты могут
читаться в ~3 раза медленнее. Если RAM хватает (96 ГБ), выключите direct — PLE
останется в RAM. На 32 ГБ с Qwen4 direct обычно полезен.

### Что такое Cold LUT и когда включать?

`--cold-lut` / `--cold-q2-lut` перепаковывают «холодных» экспертов в T-MAC LUT.
На 8 ГБ и UD-Q4 документация советует `--cold-q2-lut`; на 32 ГБ с PLE-шардом Qwen4
`--cold-lut` и `--lock-experts` лучше не включать.

### Как понять, что модель загрузилась?

Индикатор «Работает», `http://127.0.0.1:8080/health` → `"loaded": true`,
в логах `ready: http://127.0.0.1:8080/v1`.

### API не отвечает

Проверьте порт, процесс `python`/`strata-poly`, лог. Если порт занят — смените его.
Для сети задайте `host` и `api_key`; по умолчанию только 127.0.0.1.

## Linux

### Есть ли GUI?

Да, локальный веб-лаунчер (Python 3 + браузер). WinForms-EXE — только Windows.
Веб-лаунчер читает те же `config/launcher.json` и профили.

### Нужен ли root?

Нет. Установка в `~/.local/share`, команда в `~/.local/bin`, ярлык в
`~/.local/share/applications`.

### Python 3 нет

`sudo apt install python3` (Debian/Ubuntu), `sudo dnf install python3` (Fedora),
`sudo pacman -S python` (Arch), или `install.sh --install-deps`.

### Полный прогон на Linux не тестировался?

В этой среде — нет. Скрипт проверен синтаксически и сухим прогоном в Git Bash.
Если что-то не так — приложите вывод установщика в issue.

## Безопасность

### Лаунчер отправляет данные наружу?

Нет. Только локальные процессы и API на 127.0.0.1. Модели не скачиваются без
действия пользователя. Секреты не коммитьте (`config/`, `logs/` в `.gitignore`).
