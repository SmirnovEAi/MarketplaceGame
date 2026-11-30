# PostgreSQL

PostgreSQL 16.16 входит в единый Docker-образ и запускается внутри контейнера вместе с аналитическим сервером. Устанавливать PostgreSQL и скачивать отдельные папки с файлами базы не требуется.

При первом запуске контейнера PostgreSQL исполняет встроенный начальный SQL-файл. Он создает схему магазина и тестовые карточки товаров. API сохраняет историю дней и изменения каталога в той же базе.

Состояние хранится в именованном томе `marketplace-game-data`. Подключение для диагностики выполняется командой `docker exec -it marketplace-game-services psql -U market -d market`. Проверка готовности — `docker exec marketplace-game-services pg_isready -U market -d market`.
