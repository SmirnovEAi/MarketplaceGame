# MarketplaceGame

Одностраничный сайт React + Vite с описанием симулятора и выбором скачивания Windows x86_64 или macOS Apple Silicon. Статические изображения сайта находятся в `public/art`, оформление — в `src/style.css`.

## Исходники

- [Unity](Unity/) — проект игры, сцены, графика и настройки сборки.
- [Server](Server/) — сервер аналитики, данные и тесты.
- [PGSQL](PGSQL/) — конфигурация PostgreSQL, Docker и материалы эксперимента.
- [src](src/) — исходники сайта.

Готовые установочные архивы доступны в [GitHub Releases](https://github.com/SmirnovEAi/MarketplaceGame/releases).

## Запуск

Из этой папки:

```sh
npm ci
npm run dev
```

Для сборки и локального просмотра:

```sh
npm run build
npm run preview
```

Сборка сайта сохраняется в `dist`. Платформенные пакеты формируются скриптом `npm run release`. Скрипт берет готовые Windows- и macOS-сборки из Unity-проекта и включает в каждый ZIP игру, готовый образ Docker с PostgreSQL и сервером аналитики, лаунчер и отдельные README-инструкции. После формирования ссылки и размеры пакетов обновляются в `src/release.json`.

Для генерации архивов должны существовать `Unity/My project/Builds/Windows/MarketplaceGame.exe` и `Unity/My project/Builds/macOS/Market.app`. Архивы сохраняются в `public/downloads`. Сборка сайта выполняется после их формирования командой `npm run build`. Для публикации загрузите оба ZIP в выпуск GitHub Releases и укажите его тег в поле tag файла src/release.json. Команда npm run deploy публикует сайт в ветке gh-pages.
