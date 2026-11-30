import {execFileSync} from 'node:child_process';
import {cpSync, existsSync, mkdirSync, mkdtempSync, renameSync, rmSync, statSync, writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {resolve, dirname, join, basename} from 'node:path';
import {fileURLToPath} from 'node:url';

const site=resolve(dirname(fileURLToPath(import.meta.url)),'..');
const diploma=existsSync(join(site,'PGSQL/Dockerfile')) ? site : resolve(site,'..');
const project=resolve(diploma,'Unity/My project');
const downloads=join(site,'public/downloads');
const staging=mkdtempSync(join(tmpdir(),'marketplace-release-'));
const image='marketplace-game-services:1.0';
const archive='marketplace-services.tar.gz';
const windowsLauncher=String.raw`@echo off
setlocal
set "ROOT=%~dp0"
set "IMAGE=marketplace-game-services:1.0"
set "CONTAINER=marketplace-game-services"
set "ARCHIVE=%ROOT%marketplace-services.tar.gz"
set "GAME=%ROOT%Game\MarketplaceGame.exe"
docker info >nul 2>&1
if errorlevel 1 (
  echo Docker Desktop is not running. Start it and run this file again.
  pause
  exit /b 1
)
docker image inspect %IMAGE% >nul 2>&1
if errorlevel 1 (
  if not exist "%ARCHIVE%" (
    echo Docker image archive was not found: %ARCHIVE%
    pause
    exit /b 1
  )
  docker load --input "%ARCHIVE%"
  if errorlevel 1 goto failed
)
for /f %%P in ('powershell -NoProfile -Command "[guid]::NewGuid().ToString()"') do set "DB_PASSWORD=%%P"
docker container inspect %CONTAINER% >nul 2>&1
if errorlevel 1 (
  docker run --detach --name %CONTAINER% --restart unless-stopped -p 127.0.0.1:55432:5432 -p 127.0.0.1:8765:8765 -e POSTGRES_DB=market -e POSTGRES_USER=market -e POSTGRES_PASSWORD=%DB_PASSWORD% -e PGPASSWORD=%DB_PASSWORD% -e PGHOST=127.0.0.1 -e PGDATABASE=market -e PGUSER=market -e MARKET_BIND=0.0.0.0 -e MARKET_PORT=8765 -e MARKET_CORS_ORIGINS=http://localhost:5173 -v marketplace-game-data:/var/lib/postgresql/data %IMAGE%
  if errorlevel 1 goto failed
) else (
  docker start %CONTAINER% >nul
  if errorlevel 1 goto failed
)
set "READY="
for /l %%I in (1,1,60) do (
  powershell -NoProfile -Command "try { Invoke-RestMethod 'http://127.0.0.1:8765/v1/health' -TimeoutSec 2 | Out-Null; exit 0 } catch { exit 1 }" >nul 2>&1
  if not errorlevel 1 set "READY=1"
  if defined READY goto launch
  timeout /t 2 /nobreak >nul
)
echo The analytics service did not become ready.
docker logs --tail 40 %CONTAINER%
pause
exit /b 1
:launch
if not exist "%GAME%" (
  echo Game executable was not found: %GAME%
  pause
  exit /b 1
)
start "Marketplace Game" /wait "%GAME%"
exit /b %ERRORLEVEL%
:failed
echo The Docker image or container could not be started.
pause
exit /b 1
`;
const macLauncher=String.raw`#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
image='marketplace-game-services:1.0'
container='marketplace-game-services'
if ! command -v docker >/dev/null 2>&1 || ! docker info >/dev/null 2>&1; then echo 'Install and start Docker Desktop, then run this file again.'; read -r; exit 1; fi
if ! docker image inspect "$image" >/dev/null 2>&1; then docker load --input marketplace-services.tar.gz; fi
if docker container inspect "$container" >/dev/null 2>&1; then docker start "$container" >/dev/null; else password="$(openssl rand -hex 24)"; docker run --detach --name "$container" --restart unless-stopped -p 127.0.0.1:55432:5432 -p 127.0.0.1:8765:8765 -e POSTGRES_DB=market -e POSTGRES_USER=market -e POSTGRES_PASSWORD="$password" -e PGPASSWORD="$password" -e PGHOST=127.0.0.1 -e PGDATABASE=market -e PGUSER=market -e MARKET_BIND=0.0.0.0 -e MARKET_PORT=8765 -e MARKET_CORS_ORIGINS=http://localhost:5173 -v marketplace-game-data:/var/lib/postgresql/data "$image"; fi
ready=0
for _ in $(seq 1 60); do if curl --fail --silent http://127.0.0.1:8765/v1/health >/dev/null; then ready=1; break; fi; sleep 2; done
if [ "$ready" -ne 1 ]; then echo 'Analytics service did not become ready.'; docker logs --tail 40 "$container"; read -r; exit 1; fi
open -W 'Game/Market.app'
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
  const dockerPlatform=platform==='Windows'?'linux/amd64':'linux/arm64';
  execFileSync('docker',['buildx','build','--platform',dockerPlatform,'--tag',image,'--file','PGSQL/Dockerfile','--load','.'],{cwd:diploma,stdio:'inherit'});
  const imageTar=join(root,'marketplace-services.tar');
  execFileSync('docker',['save','--output',imageTar,image],{stdio:'inherit'});
  execFileSync('gzip',['-1',imageTar],{stdio:'inherit'});
  cpSync(join(site,'release/docs'),join(root,'Docs'),{recursive:true});
  const gameName=platform==='Windows'?'MarketplaceGame.exe':'Market.app';
  const launcher=platform==='Windows'?'start-game.bat':'start-game.command';
  const readme=`# Marketplace Game — ${platform}\n\n## Запуск\n\n1. Установите и запустите Docker Desktop.\n2. Распакуйте архив полностью в папку, доступную для записи.\n3. Запустите ${launcher}. При первом старте Docker импортирует единый образ PostgreSQL и API.\n4. Сценарий дождется ответа API и запустит игру ${gameName}. Контейнер и данные базы сохраняются между запусками.\n\n## Состав комплекта\n\n- Game/ — готовая сборка игры для ${platform};\n- marketplace-services.tar.gz — один Docker-образ с PostgreSQL, FastAPI, обработчиками машинного обучения и начальными данными;\n- Docker volume marketplace-game-data — постоянные данные базы PostgreSQL;\n- Docs/ — инструкции по Docker, базе, серверу и Unity.\n\nИгра использует API по адресу http://127.0.0.1:8765. Порты 55432 и 8765 привязаны только к localhost. Если порт занят, остановите программу, использующую его, и повторите запуск. Для остановки контейнера выполните docker stop marketplace-game-services; данные базы останутся в томе marketplace-game-data.\n`;
  writeFileSync(join(root,'README.md'),readme);
  if(platform==='Windows') writeFileSync(join(root,launcher),windowsLauncher);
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
