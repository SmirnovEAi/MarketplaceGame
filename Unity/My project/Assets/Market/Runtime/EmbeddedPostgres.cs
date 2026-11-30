using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;

namespace MarketGame
{
    public interface ILocalDatabase : IDisposable
    {
        void Start();
        string Sql(string sql);
    }

    public sealed class EmbeddedPostgres : ILocalDatabase
    {
        private readonly string assets, root, socket;
        private readonly object gate = new object();
        private string bin, cluster;
        private FileStream lease;
        private bool running, disposed;

        //конструктор получает пути приложения для размещения автономного кластера.
        public EmbeddedPostgres(string assets, string root)
        {
            this.assets = assets;
            this.root = root;
            using (var hash = SHA256.Create())
            {
                var id = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(root)))
                    .Replace("-", "").Substring(0, 20);
                socket = "/tmp/market-" + id;
            }
        }

        private string Arg(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private string Run(string exe, string args, string input = null, int timeout = 45000)
        {
            var settings = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, RedirectStandardError = true,
                RedirectStandardOutput = true, RedirectStandardInput = true,
                CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8
            };
            settings.EnvironmentVariables["LC_ALL"] = "C";
            settings.EnvironmentVariables["PGCLIENTENCODING"] = "UTF8";
            settings.EnvironmentVariables["PGCONNECT_TIMEOUT"] = "4";
            using (var process = Process.Start(settings))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                if (input != null)
                {
                    //байты запроса передаются в кодировке соединения с базой.
                    byte[] bytes = Encoding.UTF8.GetBytes(input);
                    process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                }
                process.StandardInput.Close();
                if (!process.WaitForExit(timeout))
                {
                    process.Kill();
                    throw new TimeoutException(Path.GetFileName(exe));
                }
                if (process.ExitCode != 0)
                    throw new IOException(Path.GetFileName(exe) + ": " + errors.GetAwaiter().GetResult().Trim());
                return output.GetAwaiter().GetResult().Trim();
            }
        }

        public void Start()
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(EmbeddedPostgres));
                Directory.CreateDirectory(root);
                lease = new FileStream(Path.Combine(root, "game.lock"), FileMode.OpenOrCreate,
                                       FileAccess.ReadWrite, FileShare.None);
                try
                {
                    string archive = Path.Combine(assets, "postgres-macos-arm64.tar.gz");
                    string runtime = Path.Combine(root, "postgres-16.16-arm64-v1");
                    if (!Directory.Exists(runtime))
                    {
                        string staging = Path.Combine(root, "unpack-" + Guid.NewGuid().ToString("N"));
                        Directory.CreateDirectory(staging);
                        try
                        {
                            Run("/usr/bin/tar", "-xzf " + Arg(archive) + " -C " + Arg(staging));
                            Directory.Move(staging, runtime);
                        }
                        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
                    }
                    bin = Path.Combine(runtime, "bin");
                    cluster = Path.Combine(root, "cluster16");
                    if (!Directory.Exists(cluster))
                    {
                        string initial = Path.Combine(root, "init-" + Guid.NewGuid().ToString("N"));
                        try
                        {
                            Run(Path.Combine(bin, "initdb"), "-D " + Arg(initial)
                                + " -U market --no-locale --encoding=UTF8 --auth-local=trust --auth-host=reject");
                            File.AppendAllText(Path.Combine(initial, "postgresql.conf"),
                                "\nlisten_addresses=''\nport=55439\nunix_socket_directories='" + socket
                                + "'\nunix_socket_permissions=0700\nmax_connections=12\nshared_buffers='16MB'\n");
                            Directory.Move(initial, cluster);
                        }
                        finally { if (Directory.Exists(initial)) Directory.Delete(initial, true); }
                    }
                    PrepareSocket();
                    string control = Path.Combine(bin, "pg_ctl");
                    bool alive = false;
                    if (File.Exists(Path.Combine(cluster, "postmaster.pid")))
                    {
                        try { Run(control, "-D " + Arg(cluster) + " status"); alive = true; }
                        catch (IOException) { }
                    }
                    if (!alive)
                        Run(control, "-D " + Arg(cluster) + " -l " + Arg(Path.Combine(root, "postgres.log"))
                            + " -w -t 25 start");
                    running = true;
                    Sql("BEGIN;\n" + File.ReadAllText(Path.Combine(assets, "local.sql")) + "\nCOMMIT;");
                }
                catch { Dispose(); throw; }
            }
        }

        private void PrepareSocket()
        {
            //закрытый каталог ограничивает доступ к локальному сокету владельцем игры.
            if (!Directory.Exists(socket))
                Run("/bin/mkdir", "-m 700 " + Arg(socket));
            string owner = Run("/usr/bin/stat", "-f %u:%Lp:%HT " + Arg(socket));
            string user = Run("/usr/bin/id", "-u");
            if (owner != user + ":700:Directory")
                throw new IOException("Некорректный владелец или режим каталога сокета.");
        }

        public string Sql(string sql)
        {
            lock (gate)
            {
                if (!running || disposed) throw new InvalidOperationException("Хранилище закрыто.");
                return Run(Path.Combine(bin, "psql"), "-X -qAt -v ON_ERROR_STOP=1 -U market -d postgres -h "
                    + Arg(socket) + " -p 55439", sql + "\n");
            }
        }

        //освобождение объекта завершает процесс базы и снимает блокировку.
        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                try
                {
                    if (running)
                        Run(Path.Combine(bin, "pg_ctl"), "-D " + Arg(cluster) + " -m fast -w -t 12 stop", timeout: 16000);
                }
                finally
                {
                    disposed = true;
                    running = false;
                    lease?.Dispose();
                }
            }
        }
    }
}
