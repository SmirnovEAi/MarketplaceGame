using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MarketGame
{
    [Serializable] public sealed class Card
    {
        public int id;
        public string category;
        public string description;
    }

    [Serializable] public sealed class Change
    {
        public int card_id;
        public string description;
    }

    [Serializable] public sealed class DayReport
    {
        public int day, positive, reviews;
        public Card[] cards;
        public Change[] actions;
    }

    [Serializable] public sealed class ShopState
    {
        public string shop;
        public int day, pending;
        public double rating;
        public Card[] cards;
    }

    [Serializable] public sealed class DayScore { public int day; public double rating; }
    [Serializable] public sealed class History { public DayScore[] days; }
    [Serializable] public sealed class Preview
    {
        public double expected_filled, forecast, projected_rating;
        public string[] missing;
    }

    [Serializable] public sealed class PreviewQuery
    {
        public int id, day;
        public double previous, quality;
        public string category, description;

        //конструктор связывает черновик с выбранной карточкой.
        public PreviewQuery(Card card, string draft, int day, double previous, double quality)
        {
            id = card.id;
            category = card.category;
            description = draft;
            this.day = day;
            this.previous = previous;
            this.quality = quality;
        }
    }

    public sealed class MarketRules
    {
        private readonly Dictionary<string, string[]> terms = new Dictionary<string, string[]>
        {
            {"Полотенце", new[] {"хлопок", "большое", "кухня"}},
            {"Контейнер", new[] {"стекло", "малый", "хранение"}},
            {"Коврик", new[] {"резина", "средний", "спорт"}},
            {"Плед", new[] {"шерсть", "двуспальный", "сон"}}
        };

        //словарь категории определяет признаки для оценки описания.
        public string[] Missing(string category, string description)
        {
            var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in Regex.Matches(description ?? "", @"[\p{L}\p{Nd}]+"))
                words.Add(match.Value);
            return terms[category].Where(term => !words.Contains(term)).ToArray();
        }

        public double Quality(Card[] cards)
        {
            if (cards == null || cards.Length == 0)
                throw new ArgumentException("Каталог пуст.");
            return cards.Average(c => (3 - Missing(c.category, c.description).Length) / 3.0);
        }

        //сводка завершённого дня определяет новый рейтинг магазина.
        public double Next(double previous, double quality, int positive, int total)
        {
            if (!(previous >= 1 && previous <= 5 && quality >= 0 && quality <= 1)
                || positive < 0 || total < positive)
                throw new ArgumentOutOfRangeException();
            double share = total == 0 ? (previous - 1) / 4 : (double)positive / total;
            return previous + .25 * (1 + 4 * (.6 * quality + .4 * share) - previous);
        }
    }
}
