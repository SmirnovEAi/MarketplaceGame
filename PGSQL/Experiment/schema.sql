\set ON_ERROR_STOP on
BEGIN;
CREATE SCHEMA shop_lab;
CREATE TABLE shop_lab.shop(id integer PRIMARY KEY, name text NOT NULL);
CREATE TABLE shop_lab.card(id integer PRIMARY KEY, shop_id integer NOT NULL REFERENCES shop_lab.shop, category text NOT NULL, description text NOT NULL, filled integer NOT NULL CHECK(filled BETWEEN 0 AND 3));
CREATE TABLE shop_lab.action_log(id integer PRIMARY KEY, card_id integer NOT NULL REFERENCES shop_lab.card, day integer NOT NULL CHECK(day > 0), description text NOT NULL);
CREATE TABLE shop_lab.rating(shop_id integer REFERENCES shop_lab.shop, day integer CHECK(day > 0), filled_sum integer NOT NULL CHECK(filled_sum >= 0), positive integer NOT NULL CHECK(positive >= 0), reviews integer NOT NULL CHECK(reviews >= positive), score numeric(10,8) NOT NULL CHECK(score BETWEEN 1 AND 5), PRIMARY KEY(shop_id,day));
\copy shop_lab.shop FROM 'data/shop.csv' WITH (FORMAT csv, HEADER true)
\copy shop_lab.card FROM 'data/card.csv' WITH (FORMAT csv, HEADER true, FORCE_NOT_NULL(description))
\copy shop_lab.action_log FROM 'data/action_log.csv' WITH (FORMAT csv, HEADER true, FORCE_NOT_NULL(description))
\copy shop_lab.rating FROM 'data/rating.csv' WITH (FORMAT csv, HEADER true)
COMMIT;
