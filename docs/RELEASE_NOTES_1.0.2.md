# PolyStrata Launcher 1.0.2

Русский графический лаунчер для локальных LLM на **PolyStrata**: Windows 10/11 и Linux,
NVIDIA CUDA 13 и AMD HIP, Qwen4-35B-A3B. Запускает оригинальный `serve/server.py` и
`strata-poly.exe` напрямую, без LM Studio.

## Установка

| ОС | Файл |
|---|---|
| Windows 10/11 x64 | `PolyStrata-Launcher-1.0.2-win-x64.zip` → `installer\windows\install.cmd` |
| Linux x86_64 | `PolyStrata-Launcher-1.0.2-linux-x86_64.tar.gz` → `bash installer/linux/install.sh` |
| Суммы | `SHA256SUMS.txt` |

Установщики не требуют прав администратора, находят PolyStrata и GGUF, создают ярлыки,
конфиг и показывают авто-рекомендации. Модели и веса не изменяются.

## Что нового в 1.0.2

### Модель видит картинки

- Секция `vision` в `active.json`, энкодер `strata-vision` и `mmproj-BF16.gguf`.
- Лаунчер сам находит `mmproj*.gguf` рядом с моделью.
- Выбор CPU/GPU-энкодера и лимита токенов картинки.
- На 8 ГБ рекомендуется CPU: энкодер не занимает VRAM, стартует с первой картинкой.
- В «Тесте генерации» появилось поле «Картинка»; API принимает OpenAI `image_url`
  и Anthropic image-блоки.
- Проверено на реальной модели: изображение с текстом **POLYSTRATA** распознано.

### Вызов инструментов (tools)

- OpenAI-совместимый `tools` / function calling без настройки движка.
- Кнопка «Тест инструментов» с демо `get_weather`.
- Ответ приходит как `finish_reason: "tool_calls"` и `message.tool_calls`.
- Проверено: `get_weather({"city":"Moscow"})`.

### Контекст в оперативной памяти

- Новый переключатель `--kv-resident 1`: KV почти целиком в RAM, VRAM свободна экспертам.
- BasinKV остаётся рекомендуемым режимом для 512K на 8 ГБ: hot-slab в VRAM, история в RAM.
- Замеры на RTX 4060 8 ГБ / 512K: BasinKV — **15,2 ток/с**, `--kv-resident 1` — 7,2 ток/с.
- Новый профиль по умолчанию включает BasinKV; режимы взаимоисключающие.

### Веб-лаунчер

- Те же поля зрения, контекста в RAM и инструментов.
- Загрузка картинки и кнопка «Тест инструментов».
- Исправлен запуск: форма больше не теряет `EngineDir`; настройки объединяются с текущими.

## Возможности

- Выбор модели, контекст 4K–1M, потоки CPU, батч, параллельные запросы.
- Контекст в RAM: BasinKV и точный `--kv-resident`.
- Зрение: `mmproj`, CPU/GPU-энкодер, картинки из UI и API.
- Инструменты: `tools`, function calling, демо `get_weather`.
- PLE: авто / RAM / `--ple-direct` (SSD).
- BasinKV, квантизация KV (`fp16`/`q8_0`/`q4_0`/`nvfp4`), Cold LUT.
- Кэш экспертов в RAM, резерв RAM/VRAM, динамический пул VRAM.
- MTP и окно, профиль экспертов, доп. аргументы.
- Мониторинг: tok/s, prefill, MTP acceptance, RAM, VRAM, SSD, контекст.
- Логи сервера/движка, API Monitor, тест генерации: текст, картинка, инструмент.
- Профили и резервные копии конфигов.
- Авто-рекомендации по железу и драйверам.

## Проверено

- Qwen4-35B-A3B UD-Q4_K_M, 2 шарда: загрузка 11–22 с.
- Генерация через API: 14–20 ток/с, MTP 55–70 % на RTX 4060 8 ГБ / i5-12400F / 32 ГБ.
- Контекст 512K с BasinKV: 15,2 ток/с; `--kv-resident 1`: 7,2 ток/с.
- Зрение: CPU-энкодер, картинка POLYSTRATA; инструмент `get_weather`.
- Windows-установщик и удаление; веб-лаунчер с реальной моделью и mock.
- Linux-установщик: синтаксис и сухой прогон в Git Bash; полный прогон на Linux не выполнялся.

## Ссылки

- Репозиторий: <https://github.com/artz155/russiastratalaucher>
- Документация: [`docs/`](https://github.com/artz155/russiastratalaucher/tree/main/docs)
- Параметры: [`docs/PARAMETERS.md`](https://github.com/artz155/russiastratalaucher/blob/main/docs/PARAMETERS.md)
- FAQ: [`docs/FAQ.md`](https://github.com/artz155/russiastratalaucher/blob/main/docs/FAQ.md)
