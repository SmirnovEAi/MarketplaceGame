import csv
import math
import random
from pathlib import Path

from sklearn.feature_extraction.text import CountVectorizer
from sklearn.linear_model import LinearRegression
from sklearn.neural_network import MLPRegressor
from sklearn.pipeline import make_pipeline

from .domain import Catalog, Preview


class MarketModels:
    def __init__(self, data: Path):
        #конструктор обучает модели на фиксированных учебных наблюдениях.
        with (data / "card.csv").open(encoding="utf-8") as file:
            cards = list(csv.DictReader(file))
        self.catalog = [dict(id=int(c["id"]), category=c["category"],
                             description=c["description"]) for c in cards[:50]]
        self.text_models = {}
        errors = []
        for category in Catalog.terms:
            rows = [r for r in cards if r["category"] == category]
            train = [r for r in rows if int(r["id"]) <= 800]
            test = [r for r in rows if int(r["id"]) > 800]
            model = make_pipeline(
                CountVectorizer(binary=True, token_pattern=r"(?u)\b[^\W_]+\b"),
                MLPRegressor(hidden_layer_sizes=(6,), solver="lbfgs",
                             max_iter=500, random_state=417),
            )
            model.fit([r["description"] for r in train], [int(r["filled"]) for r in train])
            pred = model.predict([r["description"] for r in test])
            errors.extend(abs(p - int(r["filled"])) for p, r in zip(pred, test))
            self.text_models[category] = model
        self.text_mae = sum(errors) / len(errors)
        with (data / "rating.csv").open(encoding="utf-8") as file:
            ratings = list(csv.DictReader(file))
        self.rating_model = LinearRegression()
        previous = {}
        x_train, y_train, x_test, y_test = [], [], [], []
        for row in ratings:
            shop = int(row["shop_id"])
            old = previous.get(shop, 3.)
            positive, total = int(row["positive"]), int(row["reviews"])
            ratio = positive / total if total else (old - 1) / 4
            features = [old, int(row["filled_sum"]) / 150, ratio]
            score = float(row["score"])
            x, y = (x_train, y_train) if int(row["day"]) <= 10 else (x_test, y_test)
            x.append(features)
            y.append(score)
            previous[shop] = score
        self.rating_model.fit(x_train, y_train)
        self.rating_mae = sum(abs(self.rating_model.predict(x_test) - y_test)) / len(y_test)
        self.demand_model = LinearRegression()
        rng = random.Random(417)
        samples, orders = [], []
        for day in range(1, 85):
            for filled in range(4):
                f = self.season(day, filled)
                samples.append(f)
                orders.append(round(12 + .04 * day + 2 * filled + 4 * f[2]
                                    - 2 * f[3] + rng.uniform(-1, 1)))
        split = 70 * 4
        self.demand_model.fit(samples[:split], orders[:split])
        self.demand_mae = sum(abs(self.demand_model.predict(samples[split:])
                                  - orders[split:])) / (len(orders) - split)

    @staticmethod
    def season(day, filled):
        phase = 2 * math.pi * (day % 7) / 7
        return [day, filled, math.sin(phase), math.cos(phase)]

    def preview(self, card: Preview):
        filled = float(self.text_models[card.category].predict([card.description])[0])
        filled = max(0., min(3., filled))
        demand = self.demand_model.predict([self.season(card.day, filled)])[0]
        projected = self.rating_model.predict([[card.previous, card.quality, (card.previous-1)/4]])[0]
        return dict(projected_rating=round(float(projected), 5), expected_filled=round(filled, 3), forecast=round(max(0., demand), 1),
                    missing=Catalog.missing(card.category, card.description))
