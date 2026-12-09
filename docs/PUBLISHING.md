# Публикация на GitHub

Репозиторий готов к публикации: исходники, документация, установщики и скрипт сборки.
Ниже — что исключить, как загрузить и как выпустить релиз.

## 1. Что не должно попасть в git

`.gitignore` уже исключает:

- `PolyStrata.exe`, `dist/`, `assets/` — артефакты сборки;
- `config/`, `profiles/`, `logs/` — личные настройки, пути и журналы;
- `webui/__pycache__/`, `.vs/`, `*.user`.

Проверьте перед первым коммитом:

```powershell
git status
git ls-files | Select-String "config/|logs/|profiles/|\.exe$|dist/"
```

В `config/active.json` и `logs/*` могут быть личные пути (`C:\Users\...`) и промпты —
они не должны попасть в публичный репозиторий.

## 2. Первый коммит

```powershell
cd C:\polystrat\Launcher
git init
git add .
git commit -m "PolyStrata Launcher 1.0.0"
git branch -M main
git remote add origin https://github.com/<ваш-аккаунт>/polystrata-launcher.git
git push -u origin main
```

Если репозиторий уже создан на GitHub, сначала добавьте remote, затем push.

## 3. Релиз с установщиками

Автоматически: создайте и запушьте тег — workflow `release` соберёт пакеты и опубликует
GitHub Release с zip/tar и контрольными суммами.

```powershell
git tag -a v1.0.1 -m "PolyStrata Launcher 1.0.1"
git push origin v1.0.1
```

Вручную:

```powershell
.\build.ps1
.\package.ps1
gh release create v1.0.1 `
  dist\PolyStrata-Launcher-1.0.1-win-x64.zip `
  dist\PolyStrata-Launcher-1.0.1-linux-x86_64.tar.gz `
  dist\SHA256SUMS.txt `
  --title "PolyStrata Launcher 1.0.1" `
  --generate-notes
```

Без `gh` те же файлы прикрепляются вручную на странице Releases.

## 4. GitHub Actions (опционально)

`.github/workflows/build.yml` собирает Windows-пакет на `windows-latest` и Linux-архив,
затем выкладывает `dist/` артефактом. Секреты не нужны.

## 5. Что писать в описании репозитория

Коротко:

> Русскоязычный лаунчер PolyStrata для Windows и Linux: настройки Qwen4, BasinKV, PLE,
> MTP, мониторинг, API Monitor, профили и авто-рекомендации по железу.

Topics: `polystrata`, `llm`, `qwen4`, `local-ai`, `windows`, `linux`, `cuda`, `hip`,
`launcher`, `russian`, `gguf`, `basinkv`.

Social preview (обложка ссылки): GitHub → Settings → Social preview → загрузить
`docs/social-preview.png` (1280×640). Через git/API это поле не задаётся.

## 6. Перед публикацией

- [ ] `build.ps1` проходит без ошибок.
- [ ] `package.ps1` создаёт оба архива и `SHA256SUMS.txt`.
- [ ] В репозитории нет `config/launcher.json` с личными путями.
- [ ] В `docs/HARDWARE.md` и `README.md` нет обещаний скорости, не подтверждённых замерами.
- [ ] Указана лицензия (`LICENSE`, MIT) и `NOTICE.md` для документации PolyStrata.
- [ ] Проверен Linux-установщик на реальной системе (в этой среде — только Git Bash).
