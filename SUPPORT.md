# Поддержка

## Куда обратиться

- **Ошибка/баг:** [Issues](https://github.com/artz155/russiastratalaucher/issues/new?template=bug_report.yml)
- **Идея/функция:** [Feature request](https://github.com/artz155/russiastratalaucher/issues/new?template=feature_request.yml)
- **Вопрос:** [Discussions](https://github.com/artz155/russiastratalaucher/discussions) (если включены)
- **Уязвимость:** [SECURITY.md](../SECURITY.md), не публичный issue.

## Что приложить к обращению

1. Версия лаунчера (`PolyStrata.exe` → свойства файла или `CHANGELOG.md`).
2. ОС, CPU, GPU, VRAM, RAM, драйвер.
3. Что делали и что ожидали.
4. Вывод кнопки «Проверить пути» и предупреждения из «Итоговой команды».
5. Последние 50–100 строк `logs\server.log` и `logs\engine.log` (без секретов).
6. Для Linux: `installer/linux/install.sh` вывод, `python3 --version`, `uname -a`.

## Быстрые ответы

- Драйвер NVIDIA < 580 → обновите: <https://www.nvidia.com/drivers>.
- Порт занят → смените порт API в настройках.
- Модель не грузится → «Проверить пути», затем `logs\engine.log`.
- Мало RAM/VRAM → уменьшите контекст, включите `q8_0`/`nvfp4`, BasinKV или кэш экспертов.
- Linux: полный список шагов — [installer/README.md](../installer/README.md).

## Политика

Поддержка — по возможности, без гарантий. Коммерческие модели и драйверы
поддерживаются их производителями.
