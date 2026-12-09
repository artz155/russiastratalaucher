# Changelog

Все заметные изменения проекта. Формат — [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/),
версии — [Semantic Versioning](https://semver.org/lang/ru/).

## [1.0.1] — 2026-12-09

### Добавлено

- Полное оформление GitHub: обложка, скриншоты Windows/Linux, бейджи, README с TOC.
- `CHANGELOG.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, `SUPPORT.md`.
- Шаблоны issue (bug/feature) и pull request.
- `docs/FAQ.md`, `docs/ARCHITECTURE.md`, `docs/TESTING.md`, `docs/ROADMAP.md`.
- GitHub Actions: релиз по тегу с автоматической сборкой и загрузкой пакетов.

### Исправлено

- Веб-лаунчер: размер модели в библиотеке теперь учитывает второй шард.
- Веб-лаунчер: футер без личного пути.
- Пакеты 1.0.1 пересобраны с обновлённой версией.

## [1.0.0] — 2026-12-09

### Добавлено

- Русскоязычный графический лаунчер для PolyStrata (Windows, WinForms, .NET Framework 4.8):
  тёмная тема, настройки, мониторинг, логи, API Monitor, профили, тест генерации.
- Кроссплатформенный веб-лаунчер для Linux (Python 3, stdlib, браузер).
- Полный набор настроек: модель, контекст 4K–1M, потоки CPU, PLE, BasinKV, квантизация KV,
  Cold LUT, кэш экспертов, резерв RAM/VRAM, пул VRAM, MTP, батч, параллельные запросы,
  порт API, API Monitor, доп. аргументы.
- Автоопределение CPU/RAM/GPU/VRAM/драйвера/диска и авто-рекомендации по железу
  (`tools/hardware-advisor.ps1`, `tools/hardware-advisor.py`, `docs/PRESETS.json`).
- Установщики Windows и Linux без прав администратора, ярлыки и удаление.
- Резервные копии `active.json` и профилей, защита от зависших процессов (Windows Job Object).
- Документация: `docs/PARAMETERS.md`, `docs/HARDWARE.md`, `docs/ENGINE-ENV.md`,
  `docs/FAQ.md`, `docs/ARCHITECTURE.md`, `docs/TESTING.md`.
- GitHub Actions: сборка Windows/Linux-пакетов и релиз по тегу.

### Проверено

- Загрузка Qwen4-35B-A3B UD-Q4_K_M (2 шарда): 11–22 с на RTX 4060 8 ГБ / 32 ГБ RAM.
- Генерация через `/v1/chat/completions`: 14–20 ток/с, MTP acceptance 55–70 %.
- Установка/удаление Windows в отдельной папке.
- Веб-лаунчер с mock-движком: запуск, метрики, логи, тест генерации.
- Linux-установщик: синтаксис и сухой прогон в Git Bash; полный прогон на Linux не выполнялся.

### Известные ограничения

- Windows-лаунчер требует .NET Framework 4.8 и не работает в Linux напрямую;
  для Linux используется веб-лаунчер.
- 8 ГБ VRAM — минимальная конфигурация; 12 ГБ+ рекомендуется.
- 512K контекст на 8 ГБ практичен только с BasinKV и квантизацией KV.
