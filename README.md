# FLPilot 0.15.0 SUR для Windows x86

Клиент для управления виртуальными пилотами Freelancer через DirectPlay. Пилоты прокладывают маршрут через системы, проходят торговые линии, ищут астероиды и ведут добычу до остановки оператором.

## Установка

1. Скачайте [ZIP этой ветки](https://github.com/jeka1202/flhook/archive/refs/heads/pilot-emulator-v015-sur.zip) и распакуйте его.
2. В папке `FLPilot-0.15.0/archive` запустите `Assemble.cmd`. Он соединит 16 частей в `FLPilot-0.15.0-SUR-Full-win-x86.zip` и проверит SHA-256. Можно также открыть файл .001 в 7-Zip.
3. Распакуйте полученный архив. Включите DirectPlay в компонентах Windows и запустите `FLPilot.exe`. Среда .NET включена.
4. Выберите DATA той же версии игры, что и сервер. Подключите существующего пилота. При обновлении сохраните файл `%LOCALAPPDATA%\FLPilot\test.id`.

**SHA-256 полного архива** — `35224d9672f20b5584d8230f967ea2fd52168c29934b32ee8103b6438bcaec24`

## Что изменилось

- Поддержка составной геометрии SUR с отдельной проверкой частей и зазоров между ними.
- Поиск статических и движущихся камней в одном поле. Учёт поворота отдельных объектов Cube.
- Выбор типа руды по положению камня в момент контакта с учётом границ LootableZone.

## Проверки и ограничения

Тесты прошли на модели сети и синтетических данных. Реальное появление груза зависит от FLServer и мода. Раскладка статических камней приближённая. При отсутствии подходящей геометрии доступна только стрельба без отчёта о добыче. Автоматического сбора груза в трюм нет.

[Исходники](FLPilot-0.15.0/Source-0.15.0) · [Руководство](FLPilot-0.15.0/README-0.15.0-RU.txt) · [Тесты](FLPilot-0.15.0/TESTS-0.15.0.txt) · [Лицензия FLTestClient](FLPilot-0.15.0/FLTestClient-LICENSE.txt)

Предыдущая версия в корневой папке PilotEmulator сохранена для истории. Актуальный проект находится в FLPilot-0.15.0.

---

FLHook Discovery 3.1.0
=============

This is the public repository for Discovery Freelancer's FLHook.
The client hook and the server anticheat are not available due to their sensitivity.
It's also currently missing ducktales and disabledock.

The original SVN can be found here: http://forge.the-starport.net/projects/flhookplugin

This project is configured to run under Visual Studio 2017. Everybody can contribute with the Community Edition.
The Windows SDK version is 8.1. 
The compiler is VC141.

Our current starport revision is #267.

If you find old contributions you wish to refactor, you are welcome to do so

How to use
-------

Open the solution FLHook.sln
Do not use the solution in DEBUG configuration. Always use RELEASE.

Your compiled plugins are in Binaries/bin-vc14/flhook_plugins.
Sometimes it also like to not copy over the new dll from the plugin's folder into bin-vc14/flhook_plugins for mysterious reasons.

License
-------

Don't claim other's work as your own. Past that, do what you want.
This has been a collaborative project for years and we expect you to respect that.

Contributing
------------

Send pull requests or create issues to discuss
