# Полный справочник параметров PolyStrata Launcher

Документ описывает **все реально поддерживаемые** параметры установленной сборки
`PolyStrata 0.2.20-poly.12` (`strata-poly.exe`, `serve/server.py`) и настройки лаунчера.
Источники: `strata-poly.exe --help`, `python serve/server.py --help`, исходный код
`serve/server.py`, `serve/runconfig.py`, `strata_control/*`, локальные `docs/*.md`.
Параметры, которых нет в этой сборке, в документ не включены.

Обозначения: **По умолчанию** — значение, если параметр не задан. «—» — не задано/авто.
Технические сокращения MTP, PLE, BasinKV, GGUF, RAM, VRAM, SSD, KV, API оставлены как есть.

---

## 1. Где что настраивается

| Слой | Файл / место | Что задаёт |
|---|---|---|
| Графический лаунчер | `config/launcher.json` | настройки интерфейса и значения по умолчанию |
| Профили | `profiles/<имя>.json` | полный набор настроек, переключаемый в UI |
| Конфиг запуска | `config/active.json` | то, что читает `serve/server.py`: `exe`, `args`, `env`, порт и т. д. |
| Аргументы движка | `args` в `active.json` | флаги `strata-poly.exe` |
| Сервер API | `serve/server.py` + `active.json` | порт, хост, API-ключ, параллельность, мониторинг |
| Переменные движка | `env` в `active.json` или среда | тонкая настройка `STRATA_*` (371 переключатель, см. `ENGINE-ENV.md`) |
| Оригинальные конфиги PolyStrata | `terminal/strata-<model>.json` | не изменяются лаунчером |

---

## 2. Настройки лаунчера (графический интерфейс)

| Настройка в UI | Ключ `launcher.json` | По умолчанию | Куда попадает |
|---|---|---|---|
| Модель из библиотеки / файл GGUF | `ModelPath` | первый шард `…-00001-of-00002.gguf` из `C:\models` | `--model` |
| Отображаемое имя | `DisplayName` | имя файла без кванта | `display_name` |
| Контекст, токенов | `Context` | `524288` | `--max-context` |
| Потоки CPU | `Threads` | `0` (авто, 70 % логических) | `--threads` |
| PLE | `PleMode` | `direct` | `--ple-direct` |
| Квантизация KV | `KvQuant` | `fp16` | `--kv` |
| Контекст в RAM (`--kv-resident 1`) | `KvResident` | `false` | `--kv-resident 1` |
| BasinKV | `BasinEnabled` | `true` | `--basinkv` |
| BasinKV hot-slab | `BasinResident` | `2048` | `--basinkv-resident` |
| BasinKV cold blocks | `BasinCap` | `8` | `--basinkv-cap` |
| BasinKV index | `BasinIndex` | `quest` | `--basinkv-index` |
| BasinKV host KV | `BasinKvQuant` | `int8` | `--basinkv-kv-quant` |
| Cold LUT | `ColdLut` | `false` | `--cold-lut` |
| Cold LUT 2-бит | `ColdQ2Lut` | `false` | `--cold-q2-lut` |
| Кэш экспертов в RAM: авто | `RamExpertsAuto` | `true` | вычисляет `--ram-experts-mib` |
| Кэш экспертов в RAM, МБ | `RamExpertsMib` | `-1` | `--ram-experts-mib` |
| Динамический пул VRAM | `VramPool` | `false` | `--vram-pool` |
| Резерв VRAM, МБ | `VramReserveMib` | `0` (авто движка) | `--vram-reserve-mib` |
| Резерв RAM, МБ | `RamReserveMib` | `0` (авто движка) | влияет на авто-расчёт кэша экспертов |
| Профиль экспертов | `ExpertProfile` | профиль из комплекта Qwen4 | `--expert-profile` |
| Зрение | `VisionEnabled` | `true`, если рядом есть `mmproj*.gguf` | секция `vision` в `active.json` |
| Файл mmproj | `VisionMmproj` | `mmproj-BF16.gguf` рядом с моделью | `vision.mmproj` |
| Энкодер зрения | `VisionDevice` | `cpu` | `vision.gpu` (`true` для GPU) |
| Лимит токенов картинки | `VisionMaxTokens` | `0` (авто: CPU 300, GPU 1024) | `vision.max_tokens` |
| MTP | `Mtp` | `true` | `false` → `--no-draft` + `"mtp": false` |
| Окно MTP | `Window` | `8` | `--window` |
| Размер батча промпта | `PromptBatch` | `1024` | `--prompt-batch` |
| Параллельные запросы | `Parallel` | `1` | `"parallel"` сервера → `--batch` движка |
| Порт API | `Port` | `8080` | `--port` |
| API Monitor | `ApiMonitor` | `true` | `"api_monitor": true` |
| Доп. аргументы | `ExtraArgs` | пусто | добавляются в конец `args` |
| Папка движка | `EngineDir` | `C:\polystrat\stable\PolyStrata-0.2.20-poly.12\terminal` | `exe`, `cwd`, `tokenizer` |
| Активный профиль | `LastProfile` | `Стандартный` | выбор в списке профилей |

Служебные файлы: `config/active.json`, `config/backups/active-*.json`,
`config/launcher.json.bak`, `profiles/*.json`, `logs/*.log`.

---

## 3. Аргументы движка `strata-poly.exe`

Синтаксис: `strata-poly --model FILE.gguf (--serve | --tokens ID,ID,… [--max-new N])`.
Для API-сервера используется `--serve`; сервер добавляет его сам.

### 3.1. Модель, контекст, процессор, карта

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--model FILE.gguf` | путь | обязательно | первый шард модели; второй шард движок находит сам |
| `--serve` | — | — | резидентный режим для API (stdin/stdout-протокол) |
| `--tokens ID,ID,…` | список | — | одиночная генерация без сервера (`@FILE` тоже поддерживается) |
| `--max-new N` | целое | — | максимум новых токенов для `--tokens` |
| `--max-context N` | целое | `8192` | сколько токенов держат attention-кэши |
| `--threads N` | целое | 70 % доступных CPU | потоки CPU для экспертов вне VRAM |
| `--layer-split S` | `auto`, `20`, `20,30` | первая карта | распределение слоёв по нескольким CUDA-картам |
| `--expert-gpu N` | номер CUDA-карты | нет | вторая карта держит эксперты, которым не хватило места на первой |
| `--expert-gpu-reserve-mib N` | МиБ | `512` | свободная VRAM на второй карте |
| `--no-gpu-experts` | — | выкл. | все routed-эксперты оставить на CPU |
| `--any-node` | — | выкл. | разрешить потокам работать на любом NUMA-узле |
| `--pin-workers MODE` | `auto` или `2,4,6-9` | выкл. | привязка CPU-потоков (Linux; также `STRATA_POLY_PIN_WORKERS`) |
| `--gpu N` (сервер) | номер | `0` | карта, которую видит движок (через конфиг сервера) |

### 3.2. VRAM, эксперты и память

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--vram-reserve-mib N` | МиБ, ≥256 | 1/32 карты (256–768); иначе 1/16 (512–1024) при нехватке RAM | VRAM, оставляемая другим программам |
| `--vram-pool` | — | выкл. | один раз забрать свободную VRAM под пул и перераспределять её между кэшем экспертов и KV |
| `--expert-profile FILE` | путь | — | счётчики использования экспертов; читается при старте, пишется на выходе/после ответа |
| `--expert-swaps N` | 0–256 | `64` (`128` для Inkling 2) | сколько экспертов подгружать в VRAM во время ответа |
| `--ram-experts-mib N` | МиБ, `-1` | все, если помещаются; иначе свободная RAM − 4 ГиБ | RAM под экспертов вне VRAM |
| `--lock-experts` | — | выкл. | удержать экспертов в RAM (pin/mlock), чтобы ОС их не вытеснила |
| `--cpu-share F` | 0…1 | авто | доля «редких» экспертов, которые считает CPU параллельно |
| `--tail-skip N` | целое | `0` | пропускать эксперта вне VRAM, если в окне он всегда ниже N-го места (быстрее, ответы чуть меняются) |
| `--skip-weight F` | 0…1 | `0` | альтернатива `--tail-skip`: пропуск по весу эксперта |
| `--route-top N` | целое | `0` | оставлять только N экспертов при маршрутизации на хосте |
| `--cache-bias F` | число | `0` | смещение выбора в пользу экспертов, уже находящихся в VRAM (qwen35moe, Inkling 2) |
| `--defer-rank N` | `-1`, `0…` | `-1` (выкл.) | Expert Deferral: асинхронный расчёт промахов CPU; `0` — все |
| `STRATA_FREEZE_EXPERTS=1` | env | выкл. | зафиксировать раскладку экспертов между VRAM и CPU (детерминизм) |

### 3.3. Спекулятивная генерация, MTP и draft

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--window N` | 1–64 | `8` | сколько токенов проходит через модель за шаг; `1` = без угадывания |
| `--lookup N` | целое | `3` | угадывать продолжение по повтору последних N токенов; `0` = никогда |
| `--no-draft` | — | выкл. | не запускать блок угадывания (MTP) |
| `--draft-model PATH` | путь | — | внешний draft: GGUF, Gemma 4 assistant или Qwen4 DFlash2 |
| `--dflash2 PATH` | путь | — | алиас `--draft-model` для Qwen4 DFlash2 |
| `--draft-vocab N` | целое | `131072` для Qwen3.6/Ornith/Tiel, иначе весь словарь | словарь угадывания |
| `--draft-vocab-file PATH` | путь | — | curated int32-список токенов (например `terminal/data/draft_vocab.bin`) |
| `--draft-head-q4` | — | выкл. | 4-битная копия draft LM head (Qwen4 DFlash2/MTP, CUDA/HIP) |
| `--batch-mtp` | — | выкл. | MTP в параллельных слотах (`--batch` + draft) |
| `--no-graphs` | — | выкл. | отключить CUDA Graph (запускать ядра по одному) |

### 3.4. KV-кэш и BasinKV

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--kv fmt` | `fp16`, `q8_0`, `q4_0`, `nvfp4`/`fp4`, `int8`, `int8k`, `fp8` | `fp16` | формат K/V; поддержка зависит от архитектуры |
| `--kv-whole` | — | выкл. | выделить VRAM под весь контекст сразу |
| `--kv-resident N` | целое | `0` = все в VRAM | сколько ячеек KV держать в VRAM, остальное стримить из RAM |
| `--basinkv` / `--kv-sparse` | — | выкл. | разреженный KV: фиксированный FP16 hot-slab в VRAM + холодная история в pinned RAM |
| `--basinkv-resident N` | ≥256, кратно 256 | `2048` | размер hot-slab на слой |
| `--basinkv-cap N` | 1–64 | `8` | сколько холодных блоков допускается на KV-head за шаг |
| `--basinkv-index M` | `quest`, `sphere` | `quest` | индекс блоков: INT8 shrunk-box или INT4 WHT |
| `--basinkv-kv-quant Q` | `int8`, `wht_int4` | `int8` | формат холодного KV в RAM |
| `--basinkv-alpha F` | 0…1, `-1` авто | `-1` | вес радиуса Quest (0.25 при head_dim ≥256, иначе 1.0) |
| `--basinkv-beta F` | ≥0 | `0.10` | вес радиуса SphereIndex |

**Несовместимости:** BasinKV нельзя сочетать с `--kv` и `--kv-resident` (и с `--kv-whole`).
BasinKV поддерживает одну последовательность: `--batch 0` (параллельные запросы несовместимы).
BasinKV работает на CUDA/HIP для `qwen35moe`, `clover_moe`, `qwen4exp`, `inkling2`, не на Metal.

**Что выбрать для контекста в RAM.** На RTX 4060 8 ГБ и контексте 512K проверены два режима:

| Режим | Что делает | Скорость (замер) |
|---|---|---|
| BasinKV (`--basinkv`) | hot-slab в VRAM, холодная история в RAM; лучшее качество/скорость на длинном контексте | **15,2 ток/с** |
| Точный `--kv-resident 1` | почти весь KV стримится из RAM по PCIe, без разрежения | 7,2 ток/с |

Новый профиль по умолчанию включает BasinKV. `--kv-resident 1` полезен, если нужен точный KV без разрежения и скорость не критична. Оба режима освобождают VRAM под экспертов; `KvQuant = q8_0/q4_0` дополнительно уменьшает объём KV в RAM, но BasinKV несовместим с `--kv`.

### 3.4.1. Зрение (mmproj) и инструменты (tools)

Секция `vision` в `active.json` включает энкодер картинок:

```json
"vision": {
  "exe": "…\\engine-poly\\strata-vision.exe",
  "mmproj": "…\\mmproj-BF16.gguf",
  "model": "…\\Qwen4-…-00001-of-00002.gguf",
  "gpu": false,
  "max_tokens": 300
}
```

- **CPU-энкодер** (`"gpu": false`) рекомендован для 8 ГБ: стартует с первой картинкой, после 120 с простоя освобождает RAM; на первом кадре 16–25 с.
- **GPU-энкодер** (`"gpu": true`) быстрее, но занимает VRAM; на 8 ГБ может вытеснить экспертов.
- `max_tokens` ограничивает число визуальных токенов; `0`/отсутствие — авто (CPU 300, GPU 1024).
- API принимает OpenAI-части `image_url` (data URL, http(s) или локальный путь) и Anthropic image-блоки. В интерфейсе — «Картинка» в тесте генерации.

**Инструменты** настраивать в конфиге не нужно: передайте `tools` в `/v1/chat/completions`, сервер вернёт `finish_reason: "tool_calls"` и `message.tool_calls`. В лаунчере есть демо `get_weather` (кнопка «Тест инструментов»). Для Qwen4 включён разбор tool-call разметки; `STRATA_TOOL_MARKUP_RETRY=0` отключает повтор при битой разметке.

### 3.5. PLE, Cold LUT и дисковые кэши

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--ple-direct` | — | выкл. | читать строки PLE-таблицы прямо из GGUF на SSD (unbuffered, кэш строк ~100 МБ, keep-alive); не на Metal |
| `--cold-lut` | — | выкл. | перепаковать RAM-резидентных «холодных» экспертов в T-MAC bit-plane LUT при загрузке |
| `--cold-q2-lut` | — | выкл. | то же в 2-битном T-MAC LUT |
| `--prompt-cache N` | целое | `6` | число checkpoint’ов диалога (~150 МБ RAM каждый); `0` = без кэша |
| `--prompt-cache-every N` | целое | `2048` | checkpoint каждые N токенов промпта; `0` = только в конце |
| `--conversation-cache-mib N` | МиБ | `0` = выкл. | RAM для «припаркованных» диалогов |
| `--conversation-cache-slots N` | целое | `4` | максимум припаркованных диалогов |
| `--conversation-cache-min-tokens N` | целое | `1024` | диалог короче не паркуется |
| `--conversation-cache-min-free-mib N` | МиБ | `2560` | парковать, только пока столько RAM свободно |
| `--pinned-session FILE` | путь | — | закреплённая сессия/системный промпт на весь запуск (`--serve`) |
| `--pin-dir DIR` | путь | — | папка для именованных `<name>.bin` префиксов (`--serve`) |
| `--pin-cache-mib N` | МиБ | `0` = без лимита | лимит RAM для именованных префиксов |

### 3.6. Чтение промпта, staging и батчи

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--prompt-batch N` | целое | `1024` | сколько токенов промпта читать за раз (~1.4 МиБ VRAM на токен) |
| `--stage-mib N` | МиБ | `128` на NVIDIA, иначе `2048` | VRAM для экспертов вне кэша на батч промпта |
| `--stage-ahead N` | целое | `1024` | с какого числа токенов копировать экспертов заранее; `0` = никогда |
| `--stage-ring 0\|1` | 0/1 | `0` | два половины staging-буфера по очереди (нужен `--stage-ahead`) |
| `--stage-next 0\|1` | 0/1 | `0` | с `--stage-ring 1` расширить буфер на два слоя |
| `--stage-read-mib N` | МиБ | `2048` при `--stage-mib 128`; `0` = никогда | расширить staging на чтении нескольких батчей |
| `--batch N` / `--slots N` | 0–16 | `0` = по одному | N ответов параллельно, каждый со своим состоянием |
| `--check-batch K` | целое | — | проверка: K промптов по отдельности и вместе, сравнение токенов |
| `--check-stagger` | — | — | вариант `--check-batch` с разными длинами промптов |

### 3.7. Сэмплинг и диагностика (для `--tokens`)

| Флаг | Описание |
|---|---|
| `--temperature F`, `--top-k N`, `--top-p F`, `--min-p F`, `--seed N` | сэмплинг для `--tokens` (по умолчанию greedy) |
| `--eos-ids ID,ID,…` | токены конца ответа (по умолчанию eos/eot/eom из GGUF; `@FILE`) |
| `--images FILE`, `--image-pad ID` | картинки для `--tokens` и токен-заполнитель |
| `--dump-layers` | печать контрольных сумм слоёв в stderr |
| `--top-probs N` | печать N вероятных токенов на каждом шаге |
| `--follow ID,ID,…` | принудительно писать заданные токены (для проверок) |

### 3.8. Модельно-специфичные флаги

| Флаг | Модель | Описание |
|---|---|---|
| `--attn-requant TYPE` | Inkling 2 | повторная квантизация attention: `q5_k`, `q6_k`, `q5_0`, `q4_0`, `iq4_nl` |
| `--loop-bf16` / `--no-loop-bf16` | Inkling 2 | матрицы loop-контроллеров в BF16 вместо F32 |
| `--loopcd-hidden F` | Inkling 2, Looped Qwen4 | вес LoopCD-Hidden на выходе из цикла (0…1, по умолчанию 0) |
| `--loop-adapter PATH` | Qwen4 | sidecar Looped Qwen4 (`loop_adapter_mlx.json` + `.safetensors`) |
| `--loop-passes N` / `--loop-depth N` | Qwen4 | число проходов цикла T (1 = штатный T=1) |
| `--loopcd-ref MODE` | Qwen4 | опорное состояние LoopCD: `first` (s_0) или `prev` (s_{T-2}) |
| `--prompt-int8` / `--no-prompt-int8` | Inkling 2 (Turing), AMD RDNA3/4 | int8 tensor cores для промпта |

### 3.9. Переменные движка, упомянутые в `--help`

| Переменная | Значение | Описание |
|---|---|---|
| `STRATA_ROUTE_TAIL_SKIP` | N | то же, что `--tail-skip` (`0` выключает) |
| `STRATA_FREEZE_EXPERTS` | `1` | зафиксировать раскладку экспертов; с угадыванием добавить `--window 1` |
| `STRATA_POLY_PIN_WORKERS` | MODE | привязка CPU-потоков (Linux) |
| `STRATA_POLY_STAGE_RING` | `1` | то же, что `--stage-ring 1` |
| `STRATA_POLY_STAGE_NEXT` | `1` | то же, что `--stage-next 1` |
| `STRATA_QWEN4_DRAFT_VOCAB_FILE` | путь | curated draft vocabulary |
| `STRATA_QWEN4_DRAFT_HEAD_Q4` | `1` | 4-битная draft-голова |
| `STRATA_BATCH_MTP` | `1` | MTP в батче |
| `STRATA_DEFER_RANK` | N | Expert Deferral |
| `STRATA_INK_LOOPCD_HIDDEN` | F | LoopCD-Hidden для Inkling 2 |
| `STRATA_PF_I8MMA` | `0` | выключить int8-ядро промпта |
| `STRATA_POLY_EXPERT_TILES` | `0` | вернуть запуск экспертов по слотам |

Полный список 371 переключателя `STRATA_*` — в [ENGINE-ENV.md](ENGINE-ENV.md).

---

## 4. Аргументы сервера API `serve/server.py`

| Флаг | Значение | По умолчанию | Описание |
|---|---|---|---|
| `--engine {mock,strata}` | — | `mock` | `strata` — настоящий движок |
| `--config FILE` | путь | — | конфиг запуска (JSON) |
| `--host HOST` | адрес | `127.0.0.1` | `0.0.0.0`/`::` — сеть (нужен ключ) |
| `--port N` | 1–65535 | `8095` | порт API |
| `--parallel N` | 1–1024 | из конфига | одновременные слоты движка |
| `--batch-groups G` | `auto`/N | — | группы конвейера |
| `--max-queue N` | 0–4096 | — | максимум ожидающих вызовов; `0` — отказывать при перегрузке |
| `--queue-timeout S` | 0.1–600 | выкл. | максимум ожидания первого слота |
| `--batch-telemetry` / `--no-batch-telemetry` | — | из конфига | низкочастотная телеметрия окон декодирования для `/v1/telemetry` |
| `--offline` | — | выкл. | не качать URL-картинки и не запускать MCP |
| `--gpu N` или `0,2` | номера | из конфига | карта/карты, как в `nvidia-smi` |
| `--tokenizer DIR` | путь | из конфига | папка токенизатора |
| `--ready-file FILE` | путь | — | JSON-запись о готовности |
| `--shutdown-timeout S` | 0–300 | — | мягкое завершение с ожиданием запросов |
| `--open` | — | выкл. | открыть страницу в браузере после загрузки |
| `--fit-max-tokens` / `--no-fit-max-tokens` | — | включено | урезать `max_tokens` под остаток контекста или отвечать 400 |
| `--api-key KEY` | строка | `$STRATA_API_KEY` | ключ на `/v1/*`; можно несколько через запятую |
| `--no-api-key` | — | — | разрешить сеть без ключа (предупреждение) |
| `--mcp-config FILE` | путь | — | MCP-серверы в формате Claude Desktop |
| `--lazy` | — | выкл. | API стартует без модели, грузит по первому запросу |
| `--api-monitor` | — | выкл. | хранить последние 100 запросов (`/api-monitor`, `/api/requests`) |
| `--strict-model` | — | выкл. | отклонять запросы с чужим `model` |
| `--idle-unload S` | секунды | никогда | выгружать модель после простоя |
| `--min-free-vram-mib N` | МиБ | всегда грузить | грузить только при стольких свободных МиБ |
| `--before-load CMD` | команда | — | команда перед повторной загрузкой |
| `--slot-save-path DIR` | путь | — | включить `POST /slots/0?action=save\|restore` |
| `--pin-dir DIR` | путь | — | папка сохранённых префиксов |
| `--cache-dir DIR` | путь | — | кэш (`<dir>/pins`) |
| `--pin-cache-mib MIB` | МиБ | `0` | лимит RAM для префиксов |
| `--replicas N` | целое | — | data-parallel реплики (делит список GPU) |
| `--switch-on-request` | — | выкл. | список всех моделей и загрузка по имени в запросе |
| `--split-serve PREFILL,DECODE` | два номера | — | split serving: одна карта читает промпт, другая пишет ответ |
| `--script`, `--script-cycle`, `--script-delay` | — | — | только для `--engine mock` |

---

## 5. Ключи `active.json` (конфиг сервера)

### 5.1. Основные

| Ключ | Тип | Описание |
|---|---|---|
| `exe` | строка | путь к `strata-poly.exe` |
| `args` | массив строк | аргументы движка |
| `args_written` | массив | аргументы, записанные setup (для сверки) |
| `cwd` | строка | рабочий каталог движка |
| `tokenizer` | строка | папка токенизатора (`vocab.json`, `tokenizer.json`) |
| `model_name` | строка | внутреннее имя модели |
| `display_name` | строка | имя в `/v1/models` |
| `arch` | строка | архитектура (`qwen4exp` и т. п.) |
| `log` | строка | файл журнала движка |
| `lib_dirs` | массив | дополнительные DLL-каталоги (CUDA) |
| `port` | число | порт API |
| `host` | строка | адрес прослушивания |
| `gpu` | число/строка | номер карты (`0`) или список `"0,1"` |
| `gpus_asked` | bool | пользователь явно выбрал карту |
| `backend` | `cuda`/`hip`/`sycl` | аппаратный бэкенд |
| `api_key` | строка | ключ API; `"none"` — без ключа |
| `api_monitor` | bool | хранить запросы |
| `mtp` | bool | MTP включён/выключен (сервер сам убирает draft-флаги) |
| `parallel` | число | параллельные слоты |
| `batch` | число | размер батча (если задан напрямую) |
| `threads` | число | потоки CPU |
| `env` | объект | переменные `STRATA_*` для движка |
| `env_to_user` | объект | переменные, которые сервер возвращает клиенту |

### 5.2. Поведение сервера и качество

| Ключ | Тип | Описание |
|---|---|---|
| `sampling` | объект | `temperature`, `top_p`, `top_k`, `min_p` по умолчанию |
| `aliases` | массив | другие имена модели |
| `strict_model` | bool | отклонять чужой `model` |
| `switch_on_request` | bool | переключать модель по запросу |
| `fit_max_tokens` | bool | урезать `max_tokens` под контекст |
| `drop_oldest` | bool | выбрасывать старые ходы вместо 400 |
| `truncate_middle` | bool | обрезать середину слишком длинного промпта |
| `preserve_thinking` | bool | сохранять reasoning прошлых ходов |
| `anthropic_thinking` | `model`/`on_request` | thinking для Anthropic-запросов |
| `effort_position` | `start`/`end` | где передавать reasoning effort |
| `reasoning_effort` | строка | уровень reasoning по умолчанию |
| `reasoning_budget_tokens` | число | лимит thinking на запрос |
| `reasoning_close_retry`, `reasoning_loop_recovery` | bool | восстановление после «зацикливания» reasoning |
| `answer_room` | bool | резервировать место под ответ |
| `repeat_stop_tokens` | число | защита от повторов |
| `tool_markup_retry` | bool | повтор при повреждённой разметке tool call |
| `max_n` | число | ограничение `n` в запросах |
| `keep_files` | bool | хранить временные файлы |

### 5.3. Загрузка, выгрузка и сеть

| Ключ | Тип | Описание |
|---|---|---|
| `lazy_load` | bool | грузить модель по первому запросу |
| `idle_unload_s` | число | выгрузка после простоя |
| `min_free_vram_mib` | число | минимум свободной VRAM для загрузки |
| `before_load` | строка/массив | команда(ы) перед загрузкой |
| `before_load_timeout_s`, `before_load_ignore_failure`, `before_load_strict` | число/bool | поведение `before_load` |
| `engine_ready_s` | число | таймаут готовности движка |
| `timeout_s` | число | таймаут запроса |
| `max_queue`, `queue_timeout` | число | ограничения очереди |
| `open_browser` | bool | открыть Monitor после старта |
| `prevent_sleep` | bool | не давать системе уснуть |
| `telemetry_read_key` | строка | ключ только для `/v1/telemetry` |
| `allowed_hosts`, `trusted_origins`, `cors_origins` | массивы | сетевые ограничения |
| `replicas` | число/массив | реплики по картам |
| `split_serve` | объект | `prefill_gpu`, `decode_gpu` |
| `split_fallback`, `split_skip_if_fits` | bool | поведение split serving |
| `vram_elastic`, `vram_segment_mib` | bool/число | эластичная VRAM |
| `uma` | bool | unified memory (Apple) |
| `warm_start` | bool | тёплый старт (см. docs) |
| `slot_save_path`, `pin_dir`, `cache_dir`, `pin_cache_mib` | пути/число | сохранение слотов и префиксов |
| `native`, `memory_debug`, `need_mib`, `reload`, `quant`, `max_side`, `max_size`, `noise` | служебные | внутренние/диагностические ключи; менять вручную не рекомендуется |

### 5.4. BasinKV, MTP, draft

| Ключ | Тип | Описание |
|---|---|---|
| `basinkv` | bool | включить BasinKV |
| `basinkv_resident` | число | hot-slab токенов |
| `basinkv_cap` | число | холодных блоков за шаг |
| `basinkv_index` | `quest`/`sphere` | индекс |
| `basinkv_kv_quant` | `int8`/`wht_int4` | формат холодного KV |
| `basinkv_alpha`, `basinkv_beta` | число | параметры индексов |
| `drafting` | `auto`/`off`/… | режим draft |
| `draft_costs` | bool | учитывать стоимость draft |
| `expert_profile_save` | bool | сохранять профиль экспертов |

### 5.5. Зрение, картинки, MCP

| Ключ | Тип | Описание |
|---|---|---|
| `vision` | объект | `mmproj`, `gpu`, `threads`, `max_size`, `max_tokens`, `min_tokens`, `elastic`, `elastic_mib`, `elastic_idle_s`, `max_side` |
| `images` | объект | `exe`, `diffusion_model`, `vae`, `llm`, `out_dir`, `steps`, `sigmas`, `quant` — генерация изображений |
| `mcp_servers` | объект | MCP-серверы |
| `codex_thread_titles`, `codex_compaction_cache` | bool | совместимость с Codex |

---

## 6. Эндпоинты сервера

| Метод | Путь | Назначение |
|---|---|---|
| POST | `/v1/chat/completions` | OpenAI Chat Completions (stream/non-stream) |
| POST | `/v1/messages` | Anthropic Messages |
| POST | `/v1/responses` | OpenAI Responses |
| GET | `/v1/models`, `/models` | список моделей |
| GET | `/props`, `/slots`, `/health`, `/v1/status` | состояние |
| GET | `/metrics`, `/metrics/prometheus` | метрики и Prometheus |
| GET | `/v1/telemetry` | телеметрия (опционально) |
| GET | `/api/requests`, `/api/requests?id=…` | API Monitor |
| GET | `/api-monitor`, `/` | HTML-монитор |
| GET/POST | `/config` | настройки из веб-страницы |
| POST | `/v1/images/generations` | генерация изображений (если настроена) |
| POST | `/slots/0?action=save\|restore` | сохранение/восстановление слота (если включено) |
| GET | `/mcp` | статус MCP |

---

## 7. Проверенные сочетания и ограничения

| Сочетание | Статус | Комментарий |
|---|---|---|
| `--basinkv` + `--kv q8_0` | **нельзя** | BasinKV сам управляет KV |
| `--basinkv` + `--kv-resident` | **нельзя** | то же |
| `--basinkv` + `--kv-whole` | **нельзя** | то же |
| `--basinkv` + `--batch >0` | **нельзя** | BasinKV — одна последовательность |
| `--kv q8_0` + `--kv-resident` | можно | q8_0 уменьшает поток KV |
| `--kv nvfp4` | Qwen4, CUDA SM80+ | RTX 30/40/50; не Metal |
| `--ple-direct` | Qwen4 CUDA/HIP | не Metal |
| `--cold-lut` / `--cold-q2-lut` | RAM-эксперты | на 32 ГБ с PLE-шардом Qwen4 docs советуют **не включать**, чтобы PLE оставался в файловом кэше |
| `--vram-pool` | нужен VMM | на 8 ГБ проверен в docs для Qwen4 |
| `--parallel N` + `--batch` в `args` | конфликт | сервер откажет; задавайте что-то одно |
| `--window >1` + `--batch-mtp` | можно | MTP в параллельных слотах |

---

## 8. Быстрые ссылки

- [HARDWARE.md](HARDWARE.md) — авто-рекомендации, драйверы и что скачивать.
- [PRESETS.json](PRESETS.json) — машинно-читаемые пресеты по железу.
- [ENGINE-ENV.md](ENGINE-ENV.md) — все 371 переменная `STRATA_*`.
- `_engine-help-clean.txt`, `_server-help-clean.txt` — сырой вывод `--help` этой сборки.
- `../README.md` — установка и эксплуатация лаунчера.
