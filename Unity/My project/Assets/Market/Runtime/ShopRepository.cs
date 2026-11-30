using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace MarketGame
{
    [Serializable] public sealed class ActionList { public Change[] actions; }
    [Serializable] public sealed class Pending { public int day; public string body; }

    public sealed class ShopRepository
    {
        private readonly ILocalDatabase db;
        private readonly MarketRules rules;

        //конструктор принимает локальную базу и правила пересчёта рейтинга.
        public ShopRepository(ILocalDatabase db, MarketRules rules)
        {
            this.db = db;
            this.rules = rules;
        }

        private string Text(string value)
        {
            string bytes = Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
            return "convert_from(decode('" + bytes + "','base64'),'UTF8')";
        }

        public ShopState Load()
        {
            return JsonUtility.FromJson<ShopState>(db.Sql(@"SELECT json_build_object(
                'shop',shop,'day',day,'rating',rating,
                'pending',(SELECT count(*) FROM rating WHERE NOT sent),
                'cards',(SELECT json_agg(c ORDER BY id) FROM card c)) FROM shop;"));
        }

        public string ReadCard(int id)
        {
            if (id < 1 || id > 50) throw new ArgumentOutOfRangeException(nameof(id));
            return JsonUtility.FromJson<Card>(db.Sql("SELECT row_to_json(c) FROM card c WHERE id=" + id)).description;
        }

        public void Edit(int id, string draft)
        {
            if (id < 1 || id > 50 || draft == null || draft.Length > 600 || draft.Contains("\0"))
                throw new ArgumentException("Недопустимые данные карточки.");
            string text = Text(draft);
            db.Sql(@"BEGIN; DO $$ BEGIN IF (SELECT count(*) FROM action_log
                WHERE day=(SELECT day+1 FROM shop)) >= 1000 THEN
                RAISE EXCEPTION 'Достигнут лимит действий за день'; END IF; END $$;
                UPDATE card SET description=" + text + " WHERE id=" + id
                + "; INSERT INTO action_log(day,card_id,description) SELECT day+1,"
                + id + "," + text + " FROM shop; COMMIT;");
        }

        public DayScore CloseDay(ShopState current)
        {
            int day = current.day + 1;
            var random = new System.Random(unchecked(day * 417));
            int reviews = random.Next(16), positive = random.Next(reviews + 1);
            string actions = db.Sql(@"SELECT json_build_object('actions',coalesce(
                json_agg(json_build_object('card_id',card_id,'description',description)
                ORDER BY seq),'[]'::json)) FROM action_log WHERE day=" + day);
            var report = new DayReport { day = day, cards = current.cards, reviews = reviews,
                positive = positive, actions = JsonUtility.FromJson<ActionList>(actions).actions };
            double rating = rules.Next(current.rating, rules.Quality(current.cards), positive, reviews);
            string value = rating.ToString("R", CultureInfo.InvariantCulture);
            db.Sql("BEGIN; INSERT INTO rating(day,rating,payload) VALUES (" + day + "," + value
                + "," + Text(JsonUtility.ToJson(report)) + "::jsonb); UPDATE shop SET day=" + day
                + ",rating=" + value + "; COMMIT;");
            return new DayScore { day = day, rating = rating };
        }

        public Pending OldestPending()
        {
            string json = db.Sql("SELECT json_build_object('day',day,'body',payload::text) FROM rating WHERE NOT sent ORDER BY day LIMIT 1");
            return json.Length == 0 ? null : JsonUtility.FromJson<Pending>(json);
        }

        public void Acknowledge(int day)
        {
            db.Sql("UPDATE rating SET sent=true WHERE day=" + day);
        }
    }
}
