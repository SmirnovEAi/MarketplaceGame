# Сервер аналитики Marketplace Game

FastAPI-сервис принимает игровые события и карточки товаров, запускает алгоритмические и нейросетевые модели, сохраняет историю дней в PostgreSQL. Исходный код, Python-зависимости и учебные CSV находятся в `market/`, `requirements.txt` и `data/`.

## Запуск для разработки

Из каталога `Server` установите зависимости и задайте параметры подключения к PostgreSQL:

```sh
python3 -m venv .venv
. .venv/bin/activate
pip install -r requirements.txt
PGHOST=127.0.0.1 PGDATABASE=market PGUSER=market PGPASSWORD=... python run.py
```

Сервис слушает `http://127.0.0.1:8765`. Для поставки игры сервер и PostgreSQL упаковываются в единый Docker-образ командой из `PGSQL/README.md`; отдельная папка `Server` пользователю не нужна.

## API

- `GET /v1/health` — метрики качества моделей;
- `POST /v1/analyze` — прогноз заполненности карточки, рейтинга и спроса;
- `POST /v1/shops/{shop}/days` — сохранение итогов игрового дня;
- `GET /v1/shops/{shop}/days` — история дней;
- `GET /v1/shops/{shop}/cards/{key}` — чтение серверной карточки.

OpenAPI: `http://127.0.0.1:8765/docs`. Разрешенные браузерные источники задаются переменной `MARKET_CORS_ORIGINS`.
