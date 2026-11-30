import {execFileSync} from 'node:child_process';
import {cpSync, existsSync, mkdirSync, mkdtempSync, renameSync, rmSync, statSync, writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {resolve, dirname, join, basename} from 'node:path';
import {fileURLToPath} from 'node:url';

const site=resolve(dirname(fileURLToPath(import.meta.url)),'..');
const diploma=resolve(site,'..');
const project=resolve(diploma,'Unity/My project');
const server=resolve(diploma,'Server');
const downloads=join(site,'public/downloads');
const staging=mkdtempSync(join(tmpdir(),'marketplace-release-'));
const compose=`name: marketplace-game
services:
  postgres:
    container_name: marketplace-game-postgres
    image: postgres:16.16
    environment:
      POSTGRES_DB: market
      POSTGRES_USER: market
      POSTGRES_PASSWORD: \${MARKET_DB_PASSWORD:?set MARKET_DB_PASSWORD in .env}
    ports:
      - "127.0.0.1:\${MARKET_DB_PORT:-55432}:5432"
    volumes:
      - market-data:/var/lib/postgresql/data
      - ./Database/local.sql:/docker-entrypoint-initdb.d/20-game.sql:ro
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U market -d market"]
      interval: 5s
      timeout: 3s
      retries: 20
    restart: unless-stopped
  api:
    build: ./Server
    depends_on:
      postgres:
        condition: service_healthy
    environment:
      PGHOST: postgres
      PGDATABASE: market
      PGUSER: market
      PGPASSWORD: \${MARKET_DB_PASSWORD:?set MARKET_DB_PASSWORD in .env}
      MARKET_BIND: 0.0.0.0
      MARKET_PORT: 8765
      MARKET_CORS_ORIGINS: \${MARKET_CORS_ORIGINS:-http://localhost:5173}
    ports:
      - "127.0.0.1:\${MARKET_API_PORT:-8765}:8765"
    restart: unless-stopped
volumes:
  market-data:
`;
const windowsLauncher=String.raw`$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Установите Docker Desktop и запустите его перед запуском игры.' }
docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker Desktop не запущен.' }
if (-not (Test-Path (Join-Path $root '.env'))) {
  $password = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
  @("MARKET_DB_PASSWORD=$password",'MARKET_DB_PORT=55432','MARKET_API_PORT=8765','MARKET_CORS_ORIGINS=http://localhost:5173') | Set-Content -Encoding ascii (Join-Path $root '.env')
}
try {
  docker compose up --build --detach --wait
  if ($LASTEXITCODE -ne 0) { throw 'Не удалось запустить PostgreSQL и сервер.' }
  $ready = $false
  for ($i = 0; $i -lt 60; $i++) {
    try { Invoke-RestMethod 'http://127.0.0.1:8765/v1/health' -TimeoutSec 2 | Out-Null; $ready = $true; break } catch { Start-Sleep -Seconds 2 }
  }
  if (-not $ready) { throw 'Сервер аналитики не ответил. Проверьте docker compose logs.' }
  $env:MARKETGAME_PG_CONTAINER = 'marketplace-game-postgres'
  & (Join-Path $root 'Game/MarketplaceGame.exe')
  if ($LASTEXITCODE -ne 0) { throw 'Игра завершилась с ошибкой.' }
} finally { docker compose down }
`;
const macLauncher=String.raw`#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
if ! command -v docker >/dev/null 2>&1; then echo 'Установите Docker Desktop и запустите его перед запуском игры.'; read -r; exit 1; fi
if ! docker info >/dev/null 2>&1; then echo 'Docker Desktop не запущен.'; read -r; exit 1; fi
if [ ! -f .env ]; then printf 'MARKET_DB_PASSWORD=%s\nMARKET_DB_PORT=55432\nMARKET_API_PORT=8765\nMARKET_CORS_ORIGINS=http://localhost:5173\n' "$(openssl rand -hex 32)" > .env; chmod 600 .env; fi
stop_services(){ docker compose down || true; }
trap stop_services EXIT INT TERM
docker compose up --build --detach --wait
ready=0
for _ in $(seq 1 60); do if curl --fail --silent http://127.0.0.1:8765/v1/health >/dev/null; then ready=1; break; fi; sleep 2; done
if [ "$ready" -ne 1 ]; then echo 'Сервер аналитики не ответил; проверьте docker compose logs.'; exit 1; fi
open -W "Game/Market.app"
`;
function copyTree(source,destination){
  if(!existsSync(source)) throw Error('Не найден каталог: '+source);
  cpSync(source,destination,{recursive:true,filter:path=>!/(^|\/)(Library|Temp|obj|\.venv|__pycache__|\.pytest_cache)(\/|$)/.test(path)});
}
function packagePlatform(platform,buildPath){
  if(!existsSync(buildPath)) throw Error('Не найдена сборка '+platform+': '+buildPath);
  const root=join(staging,'MarketplaceGame-'+platform);
  mkdirSync(root,{recursive:true});
  const game=join(root,'Game');
  if(platform==='macOS'){
    const plist=join(buildPath,'Contents/Info.plist');
    const binary=execFileSync('/usr/libexec/PlistBuddy',['-c','Print :CFBundleExecutable',plist],{encoding:'utf8'}).trim();
    if(!binary||basename(binary)!==binary||!existsSync(join(buildPath,'Contents/MacOS',binary))) throw Error('В сборке macOS отсутствует исполняемый файл.');
    copyTree(buildPath,join(game,'Market.app'));
  }else{
    if(!buildPath.endsWith('.exe')) throw Error('Windows Player должен завершаться файлом .exe.');
    copyTree(dirname(buildPath),game);
  }
  copyTree(server,join(root,'Server'));
  mkdirSync(join(root,'Database'),{recursive:true});
  cpSync(join(project,'Assets/StreamingAssets/Market/local.sql'),join(root,'Database/local.sql'));
  cpSync(join(site,'release/docs'),join(root,'Docs'),{recursive:true});
  writeFileSync(join(root,'compose.yaml'),compose);
  writeFileSync(join(root,'.env.example'),'MARKET_DB_PASSWORD=replace-this-local-password\nMARKET_DB_PORT=55432\nMARKET_API_PORT=8765\nMARKET_CORS_ORIGINS=http://localhost:5173\n');
  const gameName=platform==='Windows'?'MarketplaceGame.exe':'Market.app';
  const launcher=platform==='Windows'?'start-game.bat':'start-game.command';
  const readme=`# Marketplace Game — ${platform}\n\n## Запуск\n\n1. Установите и запустите Docker Desktop с Docker Compose v2.\n2. Распакуйте архив полностью в папку, доступную для записи.\n3. Запустите ${launcher}. При первом старте Docker загрузит PostgreSQL и соберет API.\n4. Сценарий дождется ответа API и запустит игру ${gameName}. После закрытия игры контейнеры будут остановлены, база сохранится.\n\n## Состав комплекта\n\n- Game/ — готовая сборка игры для ${platform};\n- compose.yaml — конфигурация PostgreSQL и API;\n- Server/ — FastAPI, модели и исходные данные;\n- Database/local.sql — схема и каталог начальных товаров;\n- Docs/ — отдельные инструкции по Compose, PostgreSQL, серверу и сборке Unity.\n\nИгра использует API по адресу http://127.0.0.1:8765. Порты 55432 и 8765 привязаны к localhost. Если они заняты, остановите приложение, использующее эти порты, и повторите запуск.\n\nТом market-data сохраняется после обычного завершения. Команда docker compose down -v удаляет сохраненные данные.\n`;
  writeFileSync(join(root,'README.md'),readme);
  writeFileSync(join(root,'Server/README.md'),'# Server в комплекте игры\n\nИнструкция по API и Docker-сервису находится в ../Docs/README-Server.md. Сервер запускается из корня комплекта командой start-game; исходный код, Dockerfile, зависимости и обучающие данные находятся в этом каталоге.\n');
  if(platform==='Windows'){
    writeFileSync(join(root,launcher),windowsLauncher);
    writeFileSync(join(root,'start-game.bat'),'@echo off\r\npowershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0start-game.ps1"\r\nif errorlevel 1 pause\r\n');
  }
  else writeFileSync(join(root,launcher),macLauncher,{mode:0o755});
  mkdirSync(downloads,{recursive:true});
  const filename='MarketplaceGame-'+platform+'.zip';
  const zip=join(downloads,filename), temporary=zip+'.tmp';
  if(platform==='Windows') execFileSync('zip',['-q','-r','-X',temporary,basename(root)],{cwd:staging});
  else execFileSync('ditto',['-c','-k','--sequesterRsrc','--keepParent',root,temporary]);
  execFileSync('unzip',['-tq',temporary]);
  renameSync(temporary,zip);
  return {filename,mb:(statSync(zip).size/1048576).toFixed(1),architecture:platform==='Windows'?'x86_64':'arm64'};
}
try{
  const release={platforms:{
    windows:packagePlatform('Windows',resolve(project,'Builds/Windows/MarketplaceGame.exe')),
    macos:packagePlatform('macOS',resolve(project,'Builds/macOS/Market.app'))
  }};
  writeFileSync(join(site,'src/release.json'),JSON.stringify(release,null,2)+'\n');
  console.log(JSON.stringify(release,null,2));
}finally{rmSync(staging,{recursive:true,force:true});}
