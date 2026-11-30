using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MarketGame
{
    [Serializable] public sealed class ApiSettings
    {
        public string apiBase;
        public string authToken;
        public int timeoutSeconds = 8;
    }

    public sealed class MarketApi : IDisposable
    {
        private readonly HttpClient http;

        //конструктор получает адрес сервиса из настроек установки.
        public MarketApi(ApiSettings settings)
        {
            var uri = new Uri(settings.apiBase.TrimEnd('/') + "/");
            if (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback))
                throw new ArgumentException("Для удаленного сервера требуется адрес HTTPS.");
            http = new HttpClient { BaseAddress = uri,
                Timeout = TimeSpan.FromSeconds(Math.Max(1, Math.Min(60, settings.timeoutSeconds))) };
            if (!string.IsNullOrWhiteSpace(settings.authToken))
                http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",settings.authToken);
        }

        private async Task<string> Request(HttpMethod method, string path, string body, CancellationToken token)
        {
            using (var message = new HttpRequestMessage(method, path))
            {
                if (body != null) message.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (var response = await http.SendAsync(message, token))
                {
                    string result = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                        throw new IOException("HTTP " + (int)response.StatusCode + ": " + result.Substring(0, Math.Min(200, result.Length)));
                    return result;
                }
            }
        }

        public async Task<Preview> Analyze(PreviewQuery card, CancellationToken token)
        {
            return JsonUtility.FromJson<Preview>(await Request(HttpMethod.Post, "v1/analyze", JsonUtility.ToJson(card), token));
        }

        public async Task<DayScore> Send(string shop, string payload, CancellationToken token)
        {
            return JsonUtility.FromJson<DayScore>(await Request(HttpMethod.Post, Path(shop) + "/days", payload, token));
        }

        public async Task<History> History(string shop, CancellationToken token)
        {
            return JsonUtility.FromJson<History>(await Request(HttpMethod.Get, Path(shop) + "/days", null, token));
        }

        public async Task<string> ReadCard(string shop, int id, CancellationToken token)
        {
            return JsonUtility.FromJson<Card>(await Request(HttpMethod.Get, Path(shop) + "/cards/" + id, null, token)).description;
        }

        private string Path(string shop) { return "v1/shops/" + Guid.Parse(shop).ToString("D"); }

        //освобождение клиента закрывает соединения сервиса.
        public void Dispose() { http.Dispose(); }
    }
}
