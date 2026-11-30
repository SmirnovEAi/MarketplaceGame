from copy import deepcopy
import os
from uuid import uuid4

import psycopg
import pytest
from fastapi.testclient import TestClient

from market.app import service
from market.domain import Day, Catalog
from market.store import CloudStore, Conflict


class TestModel:
    def setup_method(self):
        self.client = TestClient(service.api)
        self.data = dict(day=1, cards=deepcopy(service.models.catalog), actions=[],
                         positive=0, reviews=0)

    def test_repeat_and_missing(self):
        assert Catalog.missing("Полотенце", "ХЛОПОК, хлопок! кухня") == ["большое"]

    def test_neural_preview_and_season(self):
        query = dict(self.data["cards"][0], day=7)
        first = self.client.post("/v1/analyze", json=query)
        assert first.status_code == 200
        query["description"] = "хлопок большое кухня"
        full = self.client.post("/v1/analyze", json=query).json()
        assert full["expected_filled"] > first.json()["expected_filled"]
        assert full["missing"] == []
        query["day"] = 9
        assert self.client.post("/v1/analyze", json=query).json()["forecast"] != full["forecast"]

    def test_dates_held_out(self):
        assert service.models.rating_mae < 1e-6
        assert service.models.text_mae < .2
        assert service.models.demand_mae < 2

    def test_no_reviews(self):
        day = Day(**self.data)
        fill = sum(3 - len(Catalog.missing(c.category,c.description)) for c in day.cards)
        assert day.rating(3.) == pytest.approx(3. + .25 * (1 + 4*(.6*fill/150+.4*.5) - 3))

    def test_incorrect_payload(self):
        self.data["cards"][1]["id"] = 1
        assert self.client.post(f"/v1/shops/{uuid4()}/days", json=self.data).status_code == 422

    def test_network_token(self, monkeypatch):
        monkeypatch.setattr(service, "access_token", "test-token")
        assert self.client.get("/v1/health").status_code == 401
        response = self.client.get("/v1/health", headers={"Authorization": "Bearer test-token"})
        assert response.status_code == 200

    def test_preflight(self):
        path = "/v1/analyze"
        headers = {"Origin":"http://localhost:5173", "Access-Control-Request-Method":"POST"}
        assert self.client.options(path, headers=headers).headers["access-control-allow-origin"] == headers["Origin"]
        headers["Origin"] = "https://other.invalid"
        assert "access-control-allow-origin" not in self.client.options(path, headers=headers).headers


@pytest.mark.skipif(not os.getenv("MARKET_TEST_DSN"), reason="требуется отдельная тестовая база")
class TestCloudTransaction:
    def test_sync_order_retry_and_rollback(self):
        store = CloudStore(os.environ["MARKET_TEST_DSN"], service.models.catalog)
        store.initialize()
        shop = uuid4()
        cards = deepcopy(service.models.catalog)
        cards[0]["description"] = "хлопок"
        changes = [dict(card_id=1,description="хлопок")]
        day = Day(day=1,positive=2,reviews=3,cards=cards,actions=changes)
        assert store.save(shop,day) == store.save(shop,day)
        assert store.card(shop,1)[0] == "хлопок"
        with pytest.raises(Conflict):
            store.save(shop,day.model_copy(update=dict(positive=0)))
        with pytest.raises(Conflict):
            store.save(shop,day.model_copy(update=dict(day=3)))
        cards[1]["description"] = "изменено"
        with pytest.raises(Conflict):
            store.save(shop,Day(day=2,positive=0,reviews=0,cards=cards,actions=[]))
        assert len(store.history(shop)) == 1
        with psycopg.connect(os.environ["MARKET_TEST_DSN"]) as db:
            assert db.execute("SELECT count(*) FROM market_action WHERE shop_id=%s",(shop,)).fetchone()[0] == 1
