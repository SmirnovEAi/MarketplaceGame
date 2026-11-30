FROM postgres:16.16

ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update \
    && apt-get install -y --no-install-recommends python3 python3-venv gosu \
    && rm -rf /var/lib/apt/lists/* \
    && python3 -m venv /opt/market-venv

WORKDIR /opt/market
COPY Server/requirements.txt ./requirements.txt
RUN /opt/market-venv/bin/pip install --no-cache-dir -r requirements.txt
COPY Server/market ./market
COPY Server/data ./data
COPY Server/run.py ./run.py
COPY ["Unity/My project/Assets/StreamingAssets/Market/local.sql", "/docker-entrypoint-initdb.d/20-game.sql"]
COPY PGSQL/marketplace-entrypoint.sh /usr/local/bin/marketplace-entrypoint.sh
RUN chmod 755 /usr/local/bin/marketplace-entrypoint.sh

ENV POSTGRES_DB=market \
    POSTGRES_USER=market \
    MARKET_BIND=0.0.0.0 \
    MARKET_PORT=8765 \
    PGHOST=127.0.0.1 \
    PGDATABASE=market \
    PGUSER=market \
    MARKET_CORS_ORIGINS=http://localhost:5173

EXPOSE 5432 8765
VOLUME ["/var/lib/postgresql/data"]
HEALTHCHECK --interval=5s --timeout=3s --start-period=30s --retries=20 CMD python3 -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8765/v1/health', timeout=2)" || exit 1
ENTRYPOINT ["/usr/local/bin/marketplace-entrypoint.sh"]
