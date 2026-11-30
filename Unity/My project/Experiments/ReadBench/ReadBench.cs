using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Data.Odbc;

//хранилище возвращает число заполненных признаков карточки.
public interface ICardReader
{
    int Read(int id);
}

public sealed class ServerReader : ICardReader
{
    private readonly OdbcConnection connection;

    //конструктор получает открытое соединение со стендом.
    public ServerReader(OdbcConnection connection)
    {
        this.connection = connection;
    }

    public int Read(int id)
    {
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT filled FROM shop_lab.card WHERE id = ?";
            cmd.Parameters.Add("id", OdbcType.Int).Value = id;
            object value = cmd.ExecuteScalar();
            if (value == null) throw new InvalidDataException();
            return Convert.ToInt32(value);
        }
    }
}

public sealed class HybridReader : ICardReader
{
    private readonly Dictionary<int, int> snapshot;
    private readonly ICardReader server;

    //конструктор получает снимок и источник отсутствующих записей.
    public HybridReader(Dictionary<int, int> snapshot, ICardReader server)
    {
        this.snapshot = snapshot;
        this.server = server;
    }

    public int Read(int id)
    {
        int value;
        return snapshot.TryGetValue(id, out value) ? value : server.Read(id);
    }
}

public sealed class ReadBench
{
    private readonly int[] expected;

    //конструктор загружает эталон вне измеряемого интервала.
    public ReadBench(byte[] values)
    {
        expected = Array.ConvertAll(values, value => (int)value);
    }

    //метод измеряет одинаковую последовательность чтений.
    public void Measure(string mode, ICardReader reader, int round)
    {
        var times = new double[1000];
        for (int i = 0; i < times.Length; i++)
        {
            int id = 1 + (i * 137 + round) % expected.Length;
            long start = Stopwatch.GetTimestamp();
            int value = reader.Read(id);
            long ticks = Stopwatch.GetTimestamp() - start;
            if (value != expected[id - 1])
                throw new InvalidDataException();
            times[i] = ticks * 1000.0 / Stopwatch.Frequency;
        }
        Array.Sort(times);
        double median = (times[499] + times[500]) / 2;
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2:F6},{3:F6}", round, mode, median, times[949]));
    }

    //точка входа передаёт параметры стенда объекту эксперимента.
    public static void Main(string[] args)
    {
        byte[] data = File.ReadAllBytes(args[0]);
        if (data.Length != 1000) throw new InvalidDataException();
        var bench = new ReadBench(data);
        using (var db = new OdbcConnection(
            Environment.GetEnvironmentVariable("SHOP_BENCH_ODBC")))
        {
            db.Open();
            var remote = new ServerReader(db);
            var modes = new List<KeyValuePair<string, ICardReader>>();
            modes.Add(new KeyValuePair<string, ICardReader>("server", remote));
            foreach (int size in new[] { 800, 1000 })
            {
                var cache = Enumerable.Range(1, size)
                    .ToDictionary(id => id, id => (int)data[id - 1]);
                modes.Add(new KeyValuePair<string, ICardReader>(
                    "hybrid" + size, new HybridReader(cache, remote)));
            }
            foreach (var mode in modes)
                for (int id = 1; id <= 1000; id++)
                    if (mode.Value.Read(id) != data[id - 1])
                        throw new InvalidDataException();
            Console.WriteLine("round,mode,median_ms,p95_ms");
            for (int round = 0; round < 5; round++)
                for (int index = 0; index < modes.Count; index++)
                {
                    var mode = modes[(round + index) % modes.Count];
                    bench.Measure(mode.Key, mode.Value, round);
                }
        }
    }
}
