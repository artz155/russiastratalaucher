# Участие в проекте

Спасибо за интерес! Проект — русскоязычный лаунчер для PolyStrata.

## Что можно улучшить

- Новые пресеты и правила авто-рекомендаций (`docs/PRESETS.json`,
  `tools/hardware-advisor.*`).
- Переводы интерфейса (сейчас русский; английский — приветствуется).
- Поддержка других моделей/квантов и проверенные профили.
- Linux: тесты на Ubuntu/Debian/Fedora, Wayland/X11, AMD/NVIDIA.
- Скриншоты, документация, исправление ошибок.

## Как собрать

```powershell
.\build.ps1            # Windows EXE
.\package.ps1          # пакеты Windows + Linux
.\tools\hardware-advisor.ps1
python -m py_compile webui\launcher.py tools\hardware-advisor.py
bash -n installer/linux/install.sh
```

Требования: Windows 10/11, .NET Framework 4.8, Git, Python 3.9+ (для веб-части).

## Правила

- Не коммитьте модели, веса, `config/`, `profiles/`, `logs/`, `dist/` и собранный EXE.
- Не добавляйте параметры движка, которых нет в `strata-poly --help` установленной версии.
- Для новых настроек обновляйте `docs/PARAMETERS.md` и `launcher.json`/UI одновременно.
- Соблюдайте стиль существующего кода (C# 5 для WinForms, Python 3 stdlib для webui).
- Проверяйте сборку и запуск перед PR; описывайте, что именно проверено.

## Pull request

1. Форкните репозиторий и создайте ветку от `main`.
2. Сделайте изменение и проверьте сборку/запуск.
3. Опишите изменение, мотивацию и проверку.
4. Убедитесь, что в diff нет личных путей и секретов.

Шаблон PR — `.github/PULL_REQUEST_TEMPLATE.md`.
