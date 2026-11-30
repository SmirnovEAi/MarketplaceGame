using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MarketGame
{
    public sealed class ReadExperiment
    {
        private readonly MarketApi api;
        private readonly ShopRepository store;

        //конструктор принимает измеряемые источники карточек.
        public ReadExperiment(MarketApi api, ShopRepository store)
        {
            this.api = api;
            this.store = store;
        }

        public async Task<string> Run(ShopState state, string root, CancellationToken token)
        {
            var reference = state.cards.ToDictionary(c => c.id, c => c.description);
            for (int id = 1; id <= 50; id++)
            {
                if (await api.ReadCard(state.shop, id, token) != reference[id])
                    throw new InvalidOperationException("Для измерения требуется завершить и отправить текущий день.");
            }
            var rows = new List<string> { "round,mode,n,median_ms,p95_ms" };
            string[] names = { "cloud_http", "hybrid_cache_98", "local_postgres" };
            for (int round = 0; round < 5; round++)
                for (int step = 0; step < names.Length; step++)
                {
                    int mode = (step + round) % names.Length;
                    var samples = new double[1000];
                    for (int i = 0; i < samples.Length; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        int id = 1 + (i * 17 + round) % 50;
                        long start = Stopwatch.GetTimestamp();
                        string text;
                        if (mode == 2)
                            text = await Task.Run(() => store.ReadCard(id), token);
                        else if (mode == 1 && i % 50 != 0)
                            text = reference[id];
                        else
                            text = await api.ReadCard(state.shop, id, token);
                        samples[i] = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
                        if (text != reference[id]) throw new InvalidDataException("Состояние карточки изменилось.");
                    }
                    Array.Sort(samples);
                    int p95 = (int)Math.Ceiling(samples.Length * .95) - 1;
                    rows.Add(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3:F4},{4:F4}",
                        round + 1, names[mode], samples.Length,
                        (samples[499] + samples[500]) / 2, samples[p95]));
                }
            string path = Path.Combine(root, "read-" + Guid.NewGuid().ToString("N") + ".csv");
            File.WriteAllLines(path, rows);
            return path;
        }
    }
}
