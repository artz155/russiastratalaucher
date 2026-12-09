# Архитектура

## Компоненты

```mermaid
flowchart LR
  U[Пользователь] --> W[Windows: PolyStrata.exe<br/>WinForms]
  U --> L[Linux: браузер<br/>127.0.0.1:8099]
  L --> WEB[webui/launcher.py<br/>Python stdlib]
  W --> CFG[(config/active.json)]
  WEB --> CFG
  CFG --> SRV[serve/server.py<br/>PolyStrata API]
  SRV -->|stdin/stdout| ENG[strata-poly.exe<br/>CUDA/HIP]
  ENG -->|/metrics /health| SRV
  SRV -->|OpenAI/Anthropic| CLIENT[Клиенты, Linger, Claude Code]
  W -->|/health /metrics /api/requests| SRV
  WEB -->|/health /metrics /api/requests| SRV
```

## Слои

| Слой | Файл | Ответственность |
|---|---|---|
| UI Windows | `src/*.cs` | настройки, мониторинг, логи, API Monitor |
| UI Linux | `webui/launcher.py`, `ui.html` | то же в браузере |
| Логика настроек | `src/Settings.cs`, `webui/launcher.py` | профили, `launcher.json`, аргументы |
| Запуск процесса | `src/ServerRunner.cs`, `webui/launcher.py` | `server.py`, stdout/stderr, Job Object, kill tree |
| Конфиг | `config/active.json` | `exe`, `args`, `parallel`, `api_monitor` и т. д. |
| Сервер | PolyStrata `serve/server.py` | OpenAI/Anthropic API, очередь, метрики |
| Движок | `engine-poly/strata-poly.exe` | модель, эксперты, KV, PLE, MTP |

## Почему два UI

WinForms-EXE не работает в Linux. Чтобы не тащить Wine/Mono, для Linux сделан
локальный веб-лаунчер на стандартной библиотеке Python. Оба UI используют **один**
`config/launcher.json` и профили, поэтому настройки переносимы.

## Процессы и порты

- API: `http://127.0.0.1:8080/v1` (порт настраивается).
- Веб-UI Linux: `http://127.0.0.1:8099` (только локально).
- `PolyStrata.exe`/`launcher.py` запускают `python serve/server.py --engine strata ...`.
- `server.py` запускает `strata-poly.exe --serve`.
- Остановка: `taskkill /T` (Windows) или `killpg` (Linux); на Windows дополнительно
  Job Object убивает дерево при аварийном закрытии лаунчера.

## Хранение

```
config/launcher.json      настройки UI + EngineDir
config/active.json        то, что читает server.py
config/backups/           резервные копии active-*.json и profile-*.json
profiles/<имя>.json       полные профили
logs/server.log           stdout/stderr сервера + сообщения лаунчера
logs/engine.log           журнал движка
logs/selftest.txt         отчёт самотеста
```

Оригинальные конфиги PolyStrata (`terminal/strata-<model>.json`) не изменяются.
Веса GGUF только читаются.

## Поток данных настроек

1. UI собирает поля → `LauncherSettings`/dict.
2. Валидация и нормализация.
3. Построение аргументов (`ArgBuilder`/`build`).
4. Запись `config/active.json` (с backup).
5. Запуск `server.py --config active.json --port N`.
6. Мониторинг опрашивает `/health`, `/metrics`, `/api/requests`.

## Ограничения

- Windows-лаунчер: .NET Framework 4.8, C# 5.
- Веб-лаунчер: Python 3.9+, без сторонних пакетов.
- Один сервер на порт; параллельные запросы задаются в конфиге.
- BasinKV — одна последовательность, без `--kv`/`--kv-resident`.
