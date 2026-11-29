# Единый Docker-образ

`marketplace-services.tar.gz` — готовый платформенный образ с PostgreSQL 16.16, Python API, моделями анализа и начальным SQL-набором. В комплекте нет исходных каталогов `Server` и `Database`, а также файла Compose.

Для запуска требуется Docker Desktop. Лаунчер проверяет Docker, загружает образ командой `docker load`, создает или запускает контейнер `marketplace-game-services`, ожидает ответа API и запускает игру. Для Windows используется образ `linux/amd64`, для macOS — `linux/arm64`.

API опубликован на `127.0.0.1:8765`, PostgreSQL — на `127.0.0.1:55432`. Данные базы сохраняются в Docker volume `marketplace-game-data`, в том числе после перезапуска компьютера. Для ручной остановки используется `docker stop marketplace-game-services`; для полного удаления базы — `docker volume rm marketplace-game-data` после остановки контейнера.
