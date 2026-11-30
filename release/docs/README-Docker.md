# Docker Compose

Комплектный `compose.yaml` поднимает PostgreSQL 16.16 и аналитический API. Контейнеры собираются из исходного кода `Server`, а PostgreSQL сохраняет данные в именованном Docker volume `market-data`.

Порт PostgreSQL привязан только к `127.0.0.1:55432`, API — к `127.0.0.1:8765`. Эти адреса используются приложением и не открываются для других устройств сети.

`start-game` запускает `docker compose up --build --detach --wait`, проверяет API и только после этого запускает игру. При закрытии приложения контейнеры останавливаются командой `docker compose down`; volume с базой сохраняется. Для ручного запуска доступны команды `docker compose ps`, `docker compose logs -f` и `docker compose down`.

Требуется установленный и запущенный Docker Desktop с поддержкой Docker Compose v2. При первом старте Docker загружает базовый образ PostgreSQL и устанавливает Python-зависимости API.
