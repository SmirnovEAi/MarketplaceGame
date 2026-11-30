#!/usr/bin/env bash
set -u

docker-entrypoint.sh postgres &
database_pid=$!

ready=0
for attempt in $(seq 1 90); do
    if pg_isready -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" >/dev/null 2>&1; then
        ready=1
        break
    fi
    if ! kill -0 "$database_pid" >/dev/null 2>&1; then
        wait "$database_pid"
        exit 1
    fi
    sleep 1
done

if [ "$ready" -ne 1 ]; then
    kill -TERM "$database_pid" >/dev/null 2>&1 || true
    wait "$database_pid" || true
    exit 1
fi

PGPASSWORD="${POSTGRES_PASSWORD}" gosu postgres /opt/market-venv/bin/python /opt/market/run.py &
api_pid=$!
trap 'kill -TERM "$api_pid" "$database_pid" >/dev/null 2>&1 || true; wait "$api_pid" "$database_pid" 2>/dev/null || true' EXIT TERM INT
wait -n "$api_pid" "$database_pid"
result=$?
exit "$result"
