import os
import secrets
from pathlib import Path
from uuid import UUID

import psycopg
from fastapi import Depends, FastAPI, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from .domain import Day, Preview
from .learning import MarketModels
from .store import CloudStore, Conflict


class MarketService:
    def __init__(self):
        self.models = MarketModels(Path(__file__).resolve().parents[1] / "data")
        self.store = CloudStore(os.environ.get("DATABASE_URL", ""), self.models.catalog)
        self.access_token = os.environ.get("MARKET_API_TOKEN", "")
        self.api = FastAPI(title="Аналитика магазина", version="1.0",
                           dependencies=[Depends(self.authorize)])
        origins = os.environ.get("MARKET_CORS_ORIGINS", "http://localhost:5173").split(",")
        self.api.add_middleware(CORSMiddleware, allow_origins=[s.strip() for s in origins if s.strip()],
                                allow_methods=["GET", "POST"], allow_headers=["Content-Type", "Authorization"])
        self.api.add_api_route("/v1/health", self.health, methods=["GET"])
        self.api.add_api_route("/v1/analyze", self.analyze, methods=["POST"])
        self.api.add_api_route("/v1/shops/{shop}/days", self.save, methods=["POST"])
        self.api.add_api_route("/v1/shops/{shop}/days", self.history, methods=["GET"])
        self.api.add_api_route("/v1/shops/{shop}/cards/{key}", self.card, methods=["GET"])
        self.api.add_exception_handler(psycopg.OperationalError, self.unavailable)

    def authorize(self, request: Request):
        expected = self.access_token
        if expected:
            header = request.headers.get("Authorization", "")
            if not secrets.compare_digest(header.encode(), ("Bearer " + expected).encode()):
                raise HTTPException(401, "требуется токен сетевого стенда")

    async def unavailable(self, request: Request, error: Exception):
        return JSONResponse(status_code=503, content={"detail": "база данных недоступна"})

    def health(self):
        return dict(text_mae=self.models.text_mae, rating_mae=self.models.rating_mae,
                    demand_mae=self.models.demand_mae)

    def analyze(self, card: Preview):
        return self.models.preview(card)

    def save(self, shop: UUID, data: Day):
        try:
            rating = self.store.save(shop, data)
        except Conflict as error:
            raise HTTPException(409, str(error)) from error
        return dict(day=data.day, rating=rating)

    def history(self, shop: UUID):
        return dict(days=self.store.history(shop))

    def card(self, shop: UUID, key: int):
        row = self.store.card(shop, key)
        if row is None:
            raise HTTPException(404, "карточка отсутствует")
        return dict(id=key, description=row[0])


service = MarketService()
app = service.api
