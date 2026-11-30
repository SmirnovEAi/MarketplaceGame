from typing import Literal
from pydantic import BaseModel, Field, model_validator


class Catalog:
    terms = {
        "Полотенце": ("хлопок", "большое", "кухня"),
        "Контейнер": ("стекло", "малый", "хранение"),
        "Коврик": ("резина", "средний", "спорт"),
        "Плед": ("шерсть", "двуспальный", "сон"),
    }

    @classmethod
    def missing(cls, category: str, description: str) -> list[str]:
        import re
        words = set(re.findall(r"[^\W_]+", description.casefold()))
        return [term for term in cls.terms[category] if term not in words]


class Card(BaseModel):
    id: int = Field(ge=1, le=50)
    category: Literal["Полотенце", "Контейнер", "Коврик", "Плед"]
    description: str = Field(max_length=600)


class Change(BaseModel):
    card_id: int = Field(ge=1, le=50)
    description: str = Field(max_length=600)


class Day(BaseModel):
    day: int = Field(ge=1, le=1000000)
    positive: int = Field(ge=0, le=15)
    reviews: int = Field(ge=0, le=15)
    cards: list[Card] = Field(min_length=50, max_length=50)
    actions: list[Change] = Field(max_length=1000)

    @model_validator(mode="after")
    def validate_day(self):
        if self.positive > self.reviews:
            raise ValueError("число положительных отзывов превышает общее число")
        if len({c.id for c in self.cards}) != 50:
            raise ValueError("обнаружены повторные идентификаторы карточек")
        for card in self.cards:
            if card.category != list(Catalog.terms)[(card.id - 1) // 8 % 4]:
                raise ValueError("категория не соответствует каталогу")
        return self

    def rating(self, previous: float) -> float:
        filled = sum(3 - len(Catalog.missing(c.category, c.description)) for c in self.cards)
        share = self.positive / self.reviews if self.reviews else (previous - 1) / 4
        return previous + .25 * (1 + 4 * (.6 * filled / 150 + .4 * share) - previous)


class Preview(Card):
    previous: float = Field(default=3., ge=1, le=5)
    quality: float = Field(default=.5, ge=0, le=1)
    day: int = Field(ge=1, le=1000000)
