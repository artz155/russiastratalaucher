# PolyStrata Launcher 1.0.1

Русский графический лаунчер для локальных LLM на **PolyStrata**: Windows 10/11 и Linux,
NVIDIA CUDA 13 и AMD HIP, Qwen4-35B-A3B. Запускает оригинальный `serve/server.py` и
`strata-poly.exe` напрямую, без LM Studio.

## Установка

| ОС | Файл |
|---|---|
| Windows 10/11 x64 | `PolyStrata-Launcher-1.0.1-win-x64.zip` → `installer\windows\install.cmd` |
| Linux x86_64 | `PolyStrata-Launcher-1.0.1-linux-x86_64.tar.gz` → `bash installer/linux/install.sh` |
| Суммы | `SHA256SUMS.txt` |

Установщики не требуют прав администратора, находят PolyStrata и GGUF, создают ярлыки,
конфиг и показывают авто-рекомендации. Модели и веса не изменяются.

## Что нового в 1.0.1

- Полное оформление GitHub: обложка, скриншоты Windows/Linux, бейджи, README с TOC.
- `CHANGELOG`, `CONTRIBUTING`, `CODE_OF_CONDUCT`, `SECURITY`, `SUPPORT`.
- Шаблоны issue (bug/feature) и pull request.
- `docs/FAQ`, `docs/ARCHITECTURE`, `docs/TESTING`, `docs/ROADMAP`.
- GitHub Actions: сборка пакетов и релиз по тегу.
- Веб-лаунчер: размер модели с учётом второго шарда, чистый футер.

## Возможности

- Выбор модели, контекст 4K–1M, потоки CPU, батч, параллельные запросы.
- PLE: авто / RAM / `--ple-direct` (SSD).
- BasinKV, квантизация KV (`fp16`/`q8_0`/`q4_0`/`nvfp4`), Cold LUT.
- Кэш экспертов в RAM, резерв RAM/VRAM, динамический пул VRAM.
- MTP и окно, профиль экспертов, доп. аргументы.
- Мониторинг: tok/s, prefill, MTP acceptance, RAM, VRAM, SSD, контекст.
- Логи сервера/движка, API Monitor, тест генерации.
- Профили и резервные копии конфигов.
- Авто-рекомендации по железу и драйверам.

## Проверено

- Qwen4-35B-A3B UD-Q4_K_M, 2 шарда: загрузка 11–22 с.
- Генерация через API: 14–20 ток/с, MTP 55–70 % на RTX 4060 8 ГБ / i5-12400F / 32 ГБ.
- Windows-установщик и удаление; веб-лаунчер с mock-движком.
- Linux-установщик: синтаксис и сухой прогон в Git Bash; полный прогон на Linux не выполнялся.

## Требования

- NVIDIA RTX 20/30/40/50, 12 ГБ VRAM рекомендуется (8 ГБ работает медленно); AMD RX 7000/9000.
- Драйвер NVIDIA **580+** (CUDA 13) или AMD Adrenalin/amdgpu.
- RAM 16 ГБ минимум для Qwen4, 32 ГБ для Q4; диск ~70–80 ГБ + 6 ГБ.
- Windows: .NET Framework 4.8; Linux: Python 3.9+.

## Документация

- [Все параметры](https://github.com/artz155/russiastratalaucher/blob/main/docs/PARAMETERS.md)
- [Железо и драйверы](https://github.com/artz155/russiastratalaucher/blob/main/docs/HARDWARE.md)
- [FAQ](https://github.com/artz155/russiastratalaucher/blob/main/docs/FAQ.md)
- [Установка](https://github.com/artz155/russiastratalaucher/blob/main/installer/README.md)

**Лицензия:** MIT. PolyStrata — MIT, см. NOTICE.md.
