using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    /// <summary>Test handler: answers from a queue (or a function) and records every request.</summary>
    public class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _queue = new Queue<HttpStatusCode>();
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();

        public FakeHandler(params HttpStatusCode[] codes)
        {
            foreach (var c in codes) _queue.Enqueue(c);
            _respond = r => new HttpResponseMessage(_queue.Dequeue()) { Content = new StringContent("ok") };
        }

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(_respond(request));
        }
    }

    public class PoliteHttpTests
    {
        private readonly List<TimeSpan> _waits = new List<TimeSpan>();
        private readonly List<string> _status = new List<string>();

        private PoliteHttp Make(HttpMessageHandler h) =>
            new PoliteHttp(h, (t, ct) => { _waits.Add(t); return Task.CompletedTask; }, new Random(1), s => _status.Add(s));

        [Fact]
        public async Task Retries503ThenSucceeds()
        {
            var http = Make(new FakeHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK));
            Assert.Equal("ok", await http.GetStringAsync("https://x/a", "https://x/", PaceKind.Page, CancellationToken.None));
            Assert.Contains(TimeSpan.FromSeconds(60), _waits);
            Assert.Contains(TimeSpan.FromSeconds(120), _waits);
            Assert.Equal(2, _status.Count);
            Assert.Contains("riprovo tra 60 secondi", _status[0]);
        }

        [Fact]
        public async Task GivesUpAfterThreeRetries()
        {
            var handler = new FakeHandler(Enumerable.Repeat(HttpStatusCode.ServiceUnavailable, 4).ToArray());
            var http = Make(handler);
            await Assert.ThrowsAsync<HttpGaveUpException>(() => http.GetStringAsync("https://x/a", null, PaceKind.Page, CancellationToken.None));
            Assert.Equal(4, handler.Requests.Count);
        }

        [Fact]
        public async Task NotFound_ThrowsGone()
        {
            var handler = new FakeHandler(HttpStatusCode.NotFound);
            await Assert.ThrowsAsync<HttpGoneException>(() => Make(handler).GetStringAsync("https://x/a", null, PaceKind.Page, CancellationToken.None));
            Assert.Single(handler.Requests);
            Assert.Empty(_waits);
        }

        [Fact]
        public async Task PhotoPacing()
        {
            var http = Make(new FakeHandler(HttpStatusCode.OK, HttpStatusCode.OK));
            await http.GetBytesAsync("https://x/1.jpg", null, PaceKind.Photo, CancellationToken.None);
            Assert.Empty(_waits);
            await http.GetBytesAsync("https://x/2.jpg", null, PaceKind.Photo, CancellationToken.None);
            Assert.Single(_waits);
            Assert.InRange(_waits[0], TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(10));
        }

        [Fact]
        public async Task LotPacing()
        {
            var http = Make(new FakeHandler(HttpStatusCode.OK, HttpStatusCode.OK));
            await http.GetStringAsync("https://x/1", null, PaceKind.Page, CancellationToken.None);
            await http.GetStringAsync("https://x/2", null, PaceKind.Lot, CancellationToken.None);
            Assert.Single(_waits);
            Assert.InRange(_waits[0], TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5));
        }

        [Fact]
        public async Task SendsUserAgentAndReferer()
        {
            var handler = new FakeHandler(HttpStatusCode.OK);
            await Make(handler).GetStringAsync("https://x/a", "https://tarisio.com/auctions/catalog/3240", PaceKind.Page, CancellationToken.None);
            var r = handler.Requests[0];
            Assert.Equal(PoliteHttp.UserAgent, r.Headers.UserAgent.ToString());
            Assert.Equal("https://tarisio.com/auctions/catalog/3240", r.Headers.Referrer.ToString());
        }

        [Fact]
        public async Task RetryAfter_LongerThanBackoff_IsRespected()
        {
            int n = 0;
            var handler = new FakeHandler(req =>
            {
                if (n++ > 0) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") };
                var resp = new HttpResponseMessage((HttpStatusCode)429);
                resp.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(300));
                return resp;
            });
            await Make(handler).GetStringAsync("https://x/a", null, PaceKind.Page, CancellationToken.None);
            Assert.Contains(TimeSpan.FromSeconds(300), _waits);
        }

        [Fact]
        public async Task Cancellation_Propagates()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();
            var http = new PoliteHttp(new FakeHandler(HttpStatusCode.OK, HttpStatusCode.OK),
                (t, ct) => Task.Delay(t, ct), new Random(1), s => { });
            await http.GetStringAsync("https://x/1", null, PaceKind.Page, CancellationToken.None);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => http.GetStringAsync("https://x/2", null, PaceKind.Lot, cts.Token));
        }
    }
}
