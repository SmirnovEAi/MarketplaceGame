CREATE TABLE IF NOT EXISTS shop (id boolean PRIMARY KEY CHECK(id), shop uuid NOT NULL, day integer NOT NULL DEFAULT 0, rating double precision NOT NULL DEFAULT 3);
CREATE TABLE IF NOT EXISTS card (id integer PRIMARY KEY, category text NOT NULL, description text NOT NULL);
CREATE TABLE IF NOT EXISTS action_log (seq bigserial PRIMARY KEY, day integer NOT NULL, card_id integer NOT NULL REFERENCES card, description text NOT NULL);
CREATE TABLE IF NOT EXISTS rating (day integer PRIMARY KEY, rating double precision NOT NULL, payload jsonb NOT NULL, sent boolean NOT NULL DEFAULT false);
INSERT INTO shop(id,shop) VALUES(true,gen_random_uuid()) ON CONFLICT DO NOTHING;
INSERT INTO card VALUES
(1,'Полотенце',''),
(2,'Полотенце','хлопок'),
(3,'Полотенце','большое'),
(4,'Полотенце','хлопок большое'),
(5,'Полотенце','кухня'),
(6,'Полотенце','хлопок кухня'),
(7,'Полотенце','большое кухня'),
(8,'Полотенце','хлопок большое кухня'),
(9,'Контейнер',''),
(10,'Контейнер','стекло'),
(11,'Контейнер','малый'),
(12,'Контейнер','стекло малый'),
(13,'Контейнер','хранение'),
(14,'Контейнер','стекло хранение'),
(15,'Контейнер','малый хранение'),
(16,'Контейнер','стекло малый хранение'),
(17,'Коврик',''),
(18,'Коврик','резина'),
(19,'Коврик','средний'),
(20,'Коврик','резина средний'),
(21,'Коврик','спорт'),
(22,'Коврик','резина спорт'),
(23,'Коврик','средний спорт'),
(24,'Коврик','резина средний спорт'),
(25,'Плед',''),
(26,'Плед','шерсть'),
(27,'Плед','двуспальный'),
(28,'Плед','шерсть двуспальный'),
(29,'Плед','сон'),
(30,'Плед','шерсть сон'),
(31,'Плед','двуспальный сон'),
(32,'Плед','шерсть двуспальный сон'),
(33,'Полотенце',''),
(34,'Полотенце','хлопок'),
(35,'Полотенце','большое'),
(36,'Полотенце','хлопок большое'),
(37,'Полотенце','кухня'),
(38,'Полотенце','хлопок кухня'),
(39,'Полотенце','большое кухня'),
(40,'Полотенце','хлопок большое кухня'),
(41,'Контейнер',''),
(42,'Контейнер','стекло'),
(43,'Контейнер','малый'),
(44,'Контейнер','стекло малый'),
(45,'Контейнер','хранение'),
(46,'Контейнер','стекло хранение'),
(47,'Контейнер','малый хранение'),
(48,'Контейнер','стекло малый хранение'),
(49,'Коврик',''),
(50,'Коврик','резина')
ON CONFLICT (id) DO UPDATE SET
    category = EXCLUDED.category,
    description = CASE
        WHEN card.description ~ '^[? ]+$'
             AND NOT EXISTS (SELECT 1 FROM action_log WHERE card_id = card.id)
        THEN EXCLUDED.description
        ELSE card.description
    END
WHERE card.category IS DISTINCT FROM EXCLUDED.category;
