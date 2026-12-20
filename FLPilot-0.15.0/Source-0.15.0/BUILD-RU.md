# Сборка FLPilot 0.9

Выполнять из каталога с этим файлом. Понадобится .NET SDK 10. Для публикации среда сборки должна иметь доступ к пакетам .NET для win-x86 либо уже заполненный кэш. Проверено с SDK 10.0.100, средой выполнения 10.0.16. Полный штатный GUI работает на Windows с DirectPlay.

## Тесты без сервера и игры

```powershell
dotnet run --project NavigationTests -c Release
```

При наличии оригинальной DATA можно дополнительно запустить старые проверки маршрутов, снаряжения и оригинального SUR.

```powershell
dotnet run --project NavigationTests -c Release -- "D:\[GAME]\Freelancer_orig\DATA"
```

Если требуется пересобрать выборку из двух исходных дампов, из той же папки выполните команду с Python 3. Порядок файлов имеет значение. Скрипт рассчитан на формат именно этих двух записей Windows Npcap, IPv4 и клиентские потоки в этих файлах.

```powershell
python NavigationTests/extract_capture.py "freelancer._1pcapng.gz(1).pcapng" "freelancer.pcapng(1).gz" NavigationTests/capture.tsv
```

## Публикация

```powershell
dotnet publish PilotEmulator/FLPilot.csproj -c Release -r win-x86 --self-contained true -p:EnableWindowsTargeting=true -p:RuntimeFrameworkVersion=10.0.16 -o dist
```

Для проверки окон на Windows доступен режим без входа на сервер. При успешной проверке процесс завершается с кодом 0.

```powershell
(Start-Process -FilePath ".\dist\FLPilot.exe" -ArgumentList "--test" -Wait -PassThru).ExitCode
```
