# Установка PolyStrata Launcher

Два простых установщика: Windows (графический EXE) и Linux (локальный веб-лаунчер в браузере).
Оба не требуют прав администратора и не скачивают модели/движок повторно.

---

## Windows 10/11 (x64)

### Что нужно

- Windows 10/11 x64.
- .NET Framework 4.8 (в Windows 10 1903+ уже есть).
- Установленная **PolyStrata** (`terminal\engine-poly\strata-poly.exe`) и GGUF-модель в `C:\models`.
- Драйвер NVIDIA **580+** (CUDA 13) или актуальный AMD Adrenalin.

### Установка

1. Распакуйте пакет `PolyStrata-Launcher-1.0.2-win-x64.zip`.
2. Запустите **`installer\windows\install.cmd`** (или `install.ps1`).
3. Установщик сам:
   - проверит ОС, .NET 4.8, CPU/RAM, GPU и драйвер;
   - найдёт PolyStrata в `C:\polystrat\stable\*` и первый шард модели в `C:\models`;
   - скопирует лаунчер в `%LOCALAPPDATA%\Programs\PolyStrata Launcher`;
   - создаст `config\launcher.json`, ярлыки на рабочем столе и в меню «Пуск»;
   - добавит запись в «Программы и компоненты» (HKCU, без админа).
4. Запустите ярлык **PolyStrata**.

Параметры:

```powershell
.\install.ps1 -InstallDir "D:\Apps\PolyStrata Launcher" -EngineDir "D:\polystrata\terminal"
.\install.ps1 -NoShortcuts -NoRegistry -NoLaunch   # тихая проверка
```

Если PolyStrata не найдена, установщик покажет официальную команду установки и не будет ничего скачивать сам.

### Удаление

`installer\windows\uninstall.cmd` или «Удалить PolyStrata» в меню «Пуск».
Конфигурацию можно сохранить: `uninstall.ps1 -KeepConfig`.

---

## Linux (x86_64)

Графический WinForms-EXE работает только в Windows. Для Linux ставится **тот же лаунчер
в виде локального веб-интерфейса** (Python 3 + браузер, без зависимостей и без root).
Он читает те же `config/launcher.json` и профили, запускает оригинальный `server.py`/`strata-poly`
и показывает настройки, мониторинг, логи и API Monitor.

### Что нужно

- Linux x86_64, Python **3.9+** (`python3`).
- PolyStrata (`terminal/engine-poly/strata-poly`) и GGUF в `~/models`.
- NVIDIA 580+ или amdgpu (AMD; ROCm не нужен для готового HIP-движка).

### Установка

```bash
tar -xzf PolyStrata-Launcher-1.0.2-linux-x86_64.tar.gz
cd PolyStrata-Launcher-1.0.2-linux-x86_64
bash installer/linux/install.sh
```

Установщик:

- проверит Python/GPU/драйвер и найдёт PolyStrata (`~/polystrata/terminal`, `/opt/polystrata/terminal`);
- скопирует файлы в `~/.local/share/polystrata-launcher`;
- создаст команду `~/.local/bin/polystrata-launcher`;
- создаст ярлык в меню приложений и (если есть) на рабочем столе;
- откроет браузер с `http://127.0.0.1:8099/`.

Параметры:

```bash
bash installer/linux/install.sh --engine ~/polystrata/terminal --models ~/models --ui-port 8099
bash installer/linux/install.sh --no-desktop --no-browser
bash installer/linux/install.sh --install-deps   # поставить python3 через apt/dnf/pacman (sudo)
```

Если PolyStrata не найдена, установщик покажет:

```bash
git clone https://github.com/simplexai-labs/PolyStrata.git ~/polystrata
cd ~/polystrata && ./setup.sh
```

### Удаление

```bash
~/.local/share/polystrata-launcher/uninstall.sh
# или с сохранением настроек:
~/.local/share/polystrata-launcher/uninstall.sh --keep-config
```

---

## Что устанавливается

| Компонент | Windows | Linux |
|---|---|---|
| Графический лаунчер | `PolyStrata.exe` (WinForms) | веб-интерфейс `webui/launcher.py` |
| Настройки/профили | `config/`, `profiles/` | те же |
| Логи | `logs/` | те же |
| Справка | `docs/` | та же |
| Авто-рекомендации | `tools/hardware-advisor.ps1`, `docs/HARDWARE.md` | `docs/HARDWARE.md` |
| Удаление | «Программы и компоненты» / `uninstall.cmd` | `uninstall.sh` |

Модели, веса и сама PolyStrata не изменяются и не удаляются.

---

## Если что-то не так

| Проблема | Решение |
|---|---|
| «.NET Framework 4.8 не найден» | <https://dotnet.microsoft.com/download/dotnet-framework/net48> |
| Драйвер NVIDIA ниже 580 | <https://www.nvidia.com/drivers> или NVIDIA App |
| AMD-карта | Windows: Adrenalin; Linux: amdgpu в ядре |
| PolyStrata не найдена | `git clone https://github.com/simplexai-labs/PolyStrata` и `START-HERE.bat` / `./setup.sh` |
| Порт 8080 занят | смените порт в настройках лаунчера |
| Порт 8099 занят (Linux) | `--ui-port 8100` при установке |
| Нет модели | положите GGUF в `C:\models` / `~/models` или выберите файл в лаунчере |
