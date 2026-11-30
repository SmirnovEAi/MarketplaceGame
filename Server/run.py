import os

import uvicorn
from market.app import service


class ServerRunner:
    def run(self):
        if not (os.environ.get("DATABASE_URL") or os.environ.get("PGHOST")):
            raise SystemExit("Требуется DATABASE_URL или параметры подключения PGHOST, PGDATABASE, PGUSER.")
        service.store.initialize()
        uvicorn.run(service.api, host=os.getenv("MARKET_BIND", "127.0.0.1"),
                    port=int(os.getenv("MARKET_PORT", "8765")))


if __name__ == "__main__":
    ServerRunner().run()
