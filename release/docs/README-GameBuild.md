# Сборка игры

В комплект включена готовая сборка Unity 6000.0.62f1:

- `Game/MarketplaceGame.exe` и каталог `Game/MarketplaceGame_Data` — Windows x86_64;
- `Game/Market.app` — macOS Apple Silicon.

Запускайте игру через `start-game.bat` (Windows) или `start-game.command` (macOS) в корне комплекта: сценарий загружает единый Docker-образ, запускает PostgreSQL и аналитический сервер, проверяет API и затем запускает игровой файл. Контейнер и данные базы сохраняются после выхода из игры; при необходимости контейнер останавливается командой `docker stop marketplace-game-services`. Сборка macOS использует встроенную локальную PostgreSQL arm64 для игрового состояния; серверные прогнозы и синхронизация используют комплектный API.

Самостоятельная повторная сборка выполняется из Unity Hub в проекте `Unity/My project`; Windows-цель называется Standalone Windows x86_64, macOS-цель — Standalone macOS Apple Silicon. Игровые сохранения Windows находятся в PostgreSQL-томе Docker, macOS — в каталоге данных приложения пользователя.
