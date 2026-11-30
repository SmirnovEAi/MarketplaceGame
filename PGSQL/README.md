# Сборный образ PostgreSQL и сервера аналитики

В этой папке находится Dockerfile и точка запуска единого контейнера. PostgreSQL 16.16, SQL-схема магазина, FastAPI, модели обработки данных и стартовый набор обучающих данных помещаются в один образ. В пользовательский установщик включается архив этого образа; каталоги `Server` и `Database` и Compose-файл ему не нужны.

## Сборка из корня дипломного проекта

```sh
docker buildx build --platform linux/amd64 --tag marketplace-game-services:1.0 --file PGSQL/Dockerfile --load .
```

Для Apple Silicon используется `--platform linux/arm64`. Установщик собирает и включает вариант под выбранную ОС.

## Ручной запуск

```sh
docker run --detach --name marketplace-game-services \
  --restart unless-stopped \
  --publish 127.0.0.1:55432:5432 \
  --publish 127.0.0.1:8765:8765 \
  --env POSTGRES_DB=market \
  --env POSTGRES_USER=market \
  --env POSTGRES_PASSWORD=change-this-password \
  --env PGPASSWORD=change-this-password \
  --env PGHOST=127.0.0.1 \
  --env PGDATABASE=market \
  --env PGUSER=market \
  --env MARKET_BIND=0.0.0.0 \
  --volume marketplace-game-data:/var/lib/postgresql/data \
  marketplace-game-services:1.0
```

API доступен на `http://127.0.0.1:8765`, PostgreSQL — на `127.0.0.1:55432`. Том `marketplace-game-data` сохраняет базу между запусками. PostgreSQL локально устанавливать не требуется; необходим Docker Desktop.
