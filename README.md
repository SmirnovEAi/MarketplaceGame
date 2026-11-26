# MarketplaceGame

Одностраничный сайт React + Vite с описанием симулятора и выбором скачивания Windows x86_64 или macOS Apple Silicon. Статические изображения сайта находятся в `public/art`, оформление — в `src/style.css`.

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

Сборка сайта сохраняется в `dist`. Платформенные пакеты формируются скриптом `npm run release`. Скрипт берет готовые Windows- и macOS-сборки из соседнего Unity-проекта и включает в каждый ZIP игру, Docker Compose, исходники Server, начальную схему базы, лаунчер и отдельные README-инструкции. После формирования ссылки и размеры пакетов обновляются в `src/release.json`. Кнопки скачивания обращаются к архивам в ветке `main` через GitHub Raw.

Для генерации архивов должны существовать `Unity/My project/Builds/Windows/MarketplaceGame.exe` и `Unity/My project/Builds/macOS/Market.app`. Архивы сохраняются в `public/downloads`. Сборка сайта выполняется после их формирования командой `npm run build`. Команда `npm run deploy` публикует статический сайт в `gh-pages`, не копируя большие ZIP-архивы в ветку публикации.
