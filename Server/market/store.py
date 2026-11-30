from uuid import UUID
import psycopg
from psycopg.types.json import Jsonb
from .domain import Day


class Conflict(Exception):
    pass


class CloudStore:
    def __init__(self, dsn, catalog):
        #конструктор получает адрес сервера и начальное состояние магазина.
        self.dsn = dsn
        self.catalog = catalog

    def connect(self):
        return psycopg.connect(self.dsn, connect_timeout=4)

    def initialize(self):
        with self.connect() as conn:
            conn.execute("CREATE TABLE IF NOT EXISTS market_shop (id uuid PRIMARY KEY)")
            conn.execute("""CREATE TABLE IF NOT EXISTS market_day (
                shop_id uuid REFERENCES market_shop, day integer NOT NULL,
                payload jsonb NOT NULL, rating double precision NOT NULL,
                PRIMARY KEY(shop_id, day))""")
            conn.execute("""CREATE TABLE IF NOT EXISTS market_card (
                shop_id uuid REFERENCES market_shop, id integer, category text NOT NULL,
                description text NOT NULL, PRIMARY KEY(shop_id,id))""")
            conn.execute("""CREATE TABLE IF NOT EXISTS market_action (
                shop_id uuid, day integer, seq integer, card_id integer NOT NULL,
                description text NOT NULL, PRIMARY KEY(shop_id,day,seq),
                FOREIGN KEY(shop_id,day) REFERENCES market_day,
                FOREIGN KEY(shop_id,card_id) REFERENCES market_card)""")

    def save(self, shop: UUID, data: Day):
        payload = data.model_dump()
        with self.connect() as conn:
            conn.execute("INSERT INTO market_shop VALUES (%s) ON CONFLICT DO NOTHING", (shop,))
            conn.execute("SELECT id FROM market_shop WHERE id=%s FOR UPDATE", (shop,))
            existing = conn.execute("SELECT payload,rating FROM market_day WHERE shop_id=%s AND day=%s",
                                    (shop, data.day)).fetchone()
            if existing:
                if existing[0] != payload:
                    raise Conflict("день уже сохранен с другими данными")
                return existing[1]
            prior = conn.execute("""SELECT day,rating FROM market_day WHERE shop_id=%s
                                    ORDER BY day DESC LIMIT 1""", (shop,)).fetchone() or (0, 3.)
            if data.day != prior[0] + 1:
                raise Conflict("нарушен порядок игровых дней")
            rows = conn.execute("SELECT id, description FROM market_card WHERE shop_id=%s",
                                (shop,)).fetchall()
            state = dict(rows) if rows else {c["id"]: c["description"] for c in self.catalog}
            for action in data.actions:
                state[action.card_id] = action.description
            if state != {c.id: c.description for c in data.cards}:
                raise Conflict("журнал действий расходится с состоянием каталога")
            rating = data.rating(prior[1])
            conn.execute("INSERT INTO market_day VALUES (%s,%s,%s,%s)",
                         (shop, data.day, Jsonb(payload), rating))
            conn.execute("""INSERT INTO market_card
                SELECT %s, c.id, c.category, c.description
                FROM jsonb_to_recordset(%s) AS c(id integer,category text,description text)
                ON CONFLICT (shop_id,id) DO UPDATE SET description=EXCLUDED.description""",
                (shop, Jsonb(payload["cards"])))
            conn.execute("""INSERT INTO market_action
                SELECT %s, %s, a.ord-1, (a.value->>'card_id')::integer, a.value->>'description'
                FROM jsonb_array_elements(%s) WITH ORDINALITY AS a(value,ord)""",
                (shop, data.day, Jsonb(payload["actions"])))
            return rating

    def history(self, shop: UUID):
        with self.connect() as conn:
            rows = conn.execute("""SELECT day,rating FROM market_day WHERE shop_id=%s
                                   ORDER BY day DESC LIMIT 30""", (shop,)).fetchall()
        return [dict(day=d, rating=r) for d, r in rows]

    def card(self, shop: UUID, key: int):
        with self.connect() as conn:
            return conn.execute("SELECT description FROM market_card WHERE shop_id=%s AND id=%s",
                                (shop, key)).fetchone()
