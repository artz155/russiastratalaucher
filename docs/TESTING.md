# Тестирование

## Матрица

| Что | Windows | Linux | Как проверено |
|---|---|---|---|
| Сборка EXE | ✅ | — | `build.ps1` / csc 4.8 |
| Запуск GUI | ✅ | — | реальный запуск, скриншоты |
| Установщик | ✅ | ⚠️ | Windows — реальная установка/удаление; Linux — `bash -n` + Git Bash |
| Загрузка модели | ✅ | — | Qwen4 UD-Q4_K_M, 11–22 с |
| Генерация | ✅ | — | `/v1/chat/completions`, 14–20 ток/с |
| Контекст 512K в RAM | ✅ | — | BasinKV 15,2 ток/с; `--kv-resident 1` 7,2 ток/с |
| Зрение (mmproj) | ✅ | — | CPU-энкодер, картинка POLYSTRATA распознана |
| Инструменты (tools) | ✅ | ✅ | `get_weather` → `tool_calls`; Windows + webui |
| Стоп/рестарт | ✅ | ✅ | WinForms + webui mock |
| Метрики/логи | ✅ | ✅ | `/metrics`, `/api/requests` |
| Профили | ✅ | ✅ | сохранение/загрузка/удаление |
| API Monitor | ✅ | ✅ | реальный запрос + mock |
| Авто-рекомендации | ✅ | ✅ | PS/Python advisor, пример в docs |
| GitHub Actions | ✅ | — | workflow `build` успешен |

Легенда: ✅ проверено, ⚠️ частично, — не применимо.

## Команды

```powershell
# Windows
.\build.ps1 -SkipIcon
.\package.ps1
.\PolyStrata.exe --selftest        # загружает модель, генерирует, пишет logs\selftest.txt
.\tools\hardware-advisor.ps1

# Кроссплатформенно
python -m py_compile webui\launcher.py tools\hardware-advisor.py
bash -n installer/linux/install.sh
```

## Самотест

`PolyStrata.exe --selftest`:

1. проверяет пути/железо;
2. пишет `active.json` и запускает сервер;
3. ждёт `loaded=true` до 15 минут;
4. читает `/v1/models`;
5. отправляет запрос и проверяет непустой ответ;
6. читает `/metrics`, `/api/requests`;
7. останавливает всё, пишет `logs/selftest.txt`.

Успех — exit code 0 и `ИТОГ: OK`.

## Ручной сценарий

1. Запустить `PolyStrata.exe`, нажать «Проверить пути» — все ✓.
2. «Запустить», дождаться «Работает».
3. «Мониторинг» — скорость/prefill/MTP/RAM/VRAM/SSD обновляются.
4. «Тест генерации» — ответ на русском, скорость.
5. «Тест инструментов» — появляется `tool_calls` с `get_weather`.
6. Выбрать картинку в «Тесте генерации» — модель описывает/читает её.
7. «API Monitor» — запрос появился.
8. «Логи» — строки сервера и движка.
9. «Остановить» — процессы `python`/`strata-poly` завершены, порт свободен.
10. «Перезапустить» — новый PID, модель снова загружена.

## Что не проверено

- Полный прогон Linux-установщика на реальном Linux (Ubuntu/Debian/Fedora).
- AMD GPU (HIP) на реальном железе.
- 1M контекст и 96 ГБ RAM.
- Одновременные параллельные запросы > 1 на 8 ГБ.

Если проверяете — приложите вывод и конфигурацию в issue.
