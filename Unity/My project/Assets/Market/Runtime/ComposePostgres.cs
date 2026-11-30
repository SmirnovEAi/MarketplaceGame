using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace MarketGame
{
    public sealed class ComposePostgres : ILocalDatabase
    {
        private readonly string container;
        private bool started, disposed;

        //конструктор получает имя контейнера из среды запуска приложения.
        public ComposePostgres()
        {
            container = Environment.GetEnvironmentVariable("MARKETGAME_PG_CONTAINER");
            if (string.IsNullOrWhiteSpace(container)) container = "marketplace-game-postgres";
            foreach (char value in container)
                if (!(char.IsLetterOrDigit(value) || value == '-' || value == '_' || value == '.'))
                    throw new ArgumentException("Недопустимое имя контейнера PostgreSQL.");
        }

        private string Execute(string sql, int timeout)
        {
            var info = new ProcessStartInfo("docker", "exec -i " + container +
                " psql -X -qAt -v ON_ERROR_STOP=1 -U market -d market")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var process = Process.Start(info))
            {
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> errors = process.StandardError.ReadToEndAsync();
                if (sql != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(sql);
                    process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                }
                process.StandardInput.Close();
                if (!process.WaitForExit(timeout))
                {
                    process.Kill();
                    throw new TimeoutException("Превышено время выполнения запроса PostgreSQL.");
                }
                if (process.ExitCode != 0)
                    throw new IOException("Ошибка PostgreSQL: " + errors.GetAwaiter().GetResult().Trim());
                return output.GetAwaiter().GetResult().Trim();
            }
        }

        public void Start()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComposePostgres));
            string result = Execute("SELECT 1;", 15000);
            if (result != "1") throw new IOException("Контейнер PostgreSQL не вернул ответ.");
            started = true;
        }

        public string Sql(string sql)
        {
            if (!started || disposed) throw new InvalidOperationException("Хранилище закрыто.");
            return Execute(sql + Environment.NewLine, 45000);
        }

        //освобождение объекта закрывает доступ к контейнеру без остановки общего сервиса.
        public void Dispose()
        {
            disposed = true;
            started = false;
        }
    }
}
