using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AsteTarisio.Core
{
    public enum PaceKind
    {
        /// <summary>No pause (the single catalog page).</summary>
        Page,
        /// <summary>3–5 s pause before the request.</summary>
        Lot,
        /// <summary>6–10 s pause before the request.</summary>
        Photo,
    }

    /// <summary>HTTP 404: the page or catalog is not online.</summary>
    public class HttpGoneException : Exception
    {
        public HttpGoneException(string url) : base("404 " + url) { }
    }

    /// <summary>The site kept refusing after all retries.</summary>
    public class HttpGaveUpException : Exception
    {
        public HttpGaveUpException(string url, string reason) : base("Gave up on " + url + ": " + reason) { }
    }

    /// <summary>
    /// One request at a time, with a pause before each one, and patient retries when the site pushes back.
    /// </summary>
    public class PoliteHttp
    {
        public const string UserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";

        private static readonly int[] RetryWaitSeconds = { 60, 120, 240 };

        private readonly HttpClient _client;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly Random _random;
        private readonly Action<string> _status;
        private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1, 1);
        private bool _first = true;

        public PoliteHttp(HttpMessageHandler handler, Func<TimeSpan, CancellationToken, Task> delay, Random random, Action<string> status)
        {
            _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(300) };
            _delay = delay;
            _random = random;
            _status = status ?? (s => { });
        }

        public static PoliteHttp CreateDefault(Action<string> status)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            // tarisio.com challenges the .NET Framework client but serves Windows' own curl.exe normally.
            string curl = CurlHandler.FindCurl();
            HttpMessageHandler handler = curl != null
                ? (HttpMessageHandler)new CurlHandler(curl)
                : new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate };
            return new PoliteHttp(handler, (t, ct) => Task.Delay(t, ct), new Random(), status);
        }

        public async Task<string> GetStringAsync(string url, string referer, PaceKind pace, CancellationToken ct)
        {
            var bytes = await GetBytesAsync(url, referer, pace, ct).ConfigureAwait(false);
            return Encoding.UTF8.GetString(bytes);
        }

        public async Task<byte[]> GetBytesAsync(string url, string referer, PaceKind pace, CancellationToken ct)
        {
            await _oneAtATime.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!_first && pace != PaceKind.Page) await _delay(PauseFor(pace), ct).ConfigureAwait(false);
                _first = false;

                for (int attempt = 0; ; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    string reason;
                    TimeSpan? retryAfter = null;
                    try
                    {
                        using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                        {
                            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
                            if (!string.IsNullOrEmpty(referer)) request.Headers.Referrer = new Uri(referer);
                            using (var response = await _client.SendAsync(request, ct).ConfigureAwait(false))
                            {
                                if (response.IsSuccessStatusCode)
                                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                                if (response.StatusCode == HttpStatusCode.NotFound) throw new HttpGoneException(url);
                                reason = "HTTP " + (int)response.StatusCode;
                                retryAfter = response.Headers.RetryAfter?.Delta;
                            }
                        }
                    }
                    catch (TaskCanceledException) when (!ct.IsCancellationRequested)
                    {
                        reason = "timeout";
                    }
                    catch (HttpRequestException e)
                    {
                        reason = e.Message;
                    }

                    if (attempt >= RetryWaitSeconds.Length) throw new HttpGaveUpException(url, reason);
                    var wait = TimeSpan.FromSeconds(RetryWaitSeconds[attempt]);
                    if (retryAfter.HasValue && retryAfter.Value > wait) wait = retryAfter.Value;
                    _status("Il sito chiede una pausa, riprovo tra " + (int)wait.TotalSeconds + " secondi");
                    await _delay(wait, ct).ConfigureAwait(false);
                }
            }
            finally
            {
                _oneAtATime.Release();
            }
        }

        private TimeSpan PauseFor(PaceKind pace)
        {
            double min = pace == PaceKind.Photo ? 6 : 3;
            double max = pace == PaceKind.Photo ? 10 : 5;
            return TimeSpan.FromSeconds(min + _random.NextDouble() * (max - min));
        }
    }
}
