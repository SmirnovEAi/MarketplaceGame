# Комплектный Compose для сборки игры

`compose.launch.yaml` поднимает PostgreSQL 16.16 и API из каталога `Server`. SQL локальной схемы подключается из исходного проекта Unity. Команды предназначены для запуска из каталога `PGSQL`:

```sh
cp .env.example .env
docker compose -f compose.launch.yaml up --build -d --wait
curl http://127.0.0.1:8765/v1/health
docker compose -f compose.launch.yaml down
```

Переменные `MARKET_DB_PASSWORD`, `MARKET_DB_PORT` и `MARKET_API_PORT` задаются в `.env`. Том `market-data` сохраняет данные между запусками. Не добавляйте файл `.env` в систему контроля версий.
