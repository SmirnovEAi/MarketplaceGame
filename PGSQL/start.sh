#!/bin/sh
set -eu
cd "$(dirname "$0")"
if [ ! -f .env ]; then
    (umask 077; set -C; printf 'MARKET_DB_PASSWORD=%s\n' "$(openssl rand -hex 24)" > .env)
fi
exec docker compose up --build -d
