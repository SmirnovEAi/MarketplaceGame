# PostgreSQL

Служба PostgreSQL версии 16.16 работает в контейнере `marketplace-game-postgres`. При первичном создании тома выполняется `Database/local.sql`: создается локальная схема магазина и начальный набор из 50 карточек. API использует ту же базу для сохранения истории и серверных карточек.

Данные остаются в томе `market-data` после остановки игры. Команда `docker compose down -v` удаляет том и все сохраненные данные; применять ее следует только при намеренном сбросе базы.

Проверка состояния: `docker compose exec postgres pg_isready -U market -d market`. Проверка SQL: `docker compose exec postgres psql -U market -d market -c 'SELECT 1'`.
