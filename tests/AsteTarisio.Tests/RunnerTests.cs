using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    /// <summary>Stands in for the browser, the Windows PDF renderer and PdfSharp; writes small marker files.</summary>
    public class FakeDocs : IDocumentTools
    {
        public bool NoBrowser;
        public string CoverFrom, CoverTo, PrintedHtml, PrintedPdf, MergedInto;
        public List<string> MergedParts;

        public void Reset() => CoverFrom = CoverTo = PrintedHtml = PrintedPdf = MergedInto = null;

        public Task ScreenshotAsync(string htmlPath, string jpgPath, CancellationToken ct)
        {
            CoverFrom = htmlPath;
            CoverTo = jpgPath;
            File.WriteAllBytes(jpgPath, new byte[] { 0xFF, 0xD8, 0xFF });
            return Task.CompletedTask;
        }

        public Task PrintToPdfAsync(string htmlPath, string pdfPath, CancellationToken ct)
        {
            if (NoBrowser) throw new BrowserMissingException();
            PrintedHtml = htmlPath;
            PrintedPdf = pdfPath;
            File.WriteAllText(pdfPath, "%PDF page");
            return Task.CompletedTask;
        }

        public void MergePdfs(IList<string> parts, string outputPath)
        {
            MergedParts = parts.ToList();
            MergedInto = outputPath;
            File.WriteAllText(outputPath, "%PDF all");
        }
    }

    public class RunnerTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "AsteTarisioTests-" + Guid.NewGuid().ToString("N"));
        private readonly HashSet<int> _missingLots = new HashSet<int>();
        private bool _imagesAreHtml;
        private bool _siteBlocked;
        private bool _pdfsMissing;
        private readonly FakeDocs _docs = new FakeDocs();
        private readonly FakeHandler _handler;

        public RunnerTests()
        {
            Directory.CreateDirectory(_dir);
            _handler = new FakeHandler(Serve);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        private HttpResponseMessage Serve(HttpRequestMessage r)
        {
            string url = r.RequestUri.ToString();
            if (url == "https://tarisio.com/auctions/catalog/3240")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TestFiles.Read("catalog-3240.html")) };
            if (url == "https://tarisio.com/auctions/catalog-t2/3247")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TestFiles.Read("catalog-3247-t2.html")) };
            if (_siteBlocked && url.StartsWith("https://tarisio.com/api/"))
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (url == "https://tarisio.com/api/lot/3247/1")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TestFiles.Read("lot-3247-1.json")) };
            if (url.StartsWith("https://tarisio.com/api/lot/3240/"))
            {
                int lot = int.Parse(url.Substring(url.LastIndexOf('/') + 1));
                if (_missingLots.Contains(lot)) return new HttpResponseMessage(HttpStatusCode.NotFound);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(TestFiles.Read("lot-3240-" + lot + ".json")) };
            }
            if (url.StartsWith("https://tarisio.com/_next/static/css/"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("@font-face{src:url(/_next/static/media/f.woff2)}") };
            if (url.StartsWith("https://tarisio.com/_next/static/media/") || url.StartsWith("https://tarisio.com/images/"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1, 2, 3 }) };
            if (url.StartsWith(ImageUrls.Host + "/catalogs/"))
            {
                if (_imagesAreHtml || _pdfsMissing)
                    return new HttpResponseMessage(_pdfsMissing ? HttpStatusCode.Forbidden : HttpStatusCode.OK) { Content = new StringContent("<html>Just a moment...</html>") };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 " + url)) };
            }
            if (url.StartsWith(ImageUrls.Host))
            {
                if (_imagesAreHtml)
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>Just a moment...</html>") };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 }) };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private Runner MakeRunner() =>
            new Runner(new PoliteHttp(_handler, (t, ct) => Task.CompletedTask, new Random(1), s => { }), _dir, _docs);

        private static Catalog ThreeLots()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            c.Lots = c.Lots.Where(l => l.Lot == 1 || l.Lot == 2 || l.Lot == 21).ToList();
            return c;
        }

        private static int PhotoCount(int lot) => LotParser.Parse(TestFiles.Read("lot-3240-" + lot + ".json")).Photos.Count;

        [Fact]
        public async Task Run_WritesResultBeforePhotos()
        {
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            string path = Path.Combine(_dir, "Risultati", "3240", "result.txt");
            Assert.Equal(path, result.ResultPath);
            byte[] bytes = File.ReadAllBytes(path);
            Assert.Equal((byte)'b', bytes[0]); // no BOM
            Assert.Equal(result.ResultText, File.ReadAllText(path));
            Assert.StartsWith("back: [[Tarisio/Tarisio1]]<br>\n=====e2026OctLondon=====\n", result.ResultText);
            Assert.True(File.Exists(Path.Combine(_dir, "Risultati", "3240", "allret.txt")));
            Assert.Empty(Directory.GetDirectories(Path.Combine(_dir, "Foto", "Tarisio October 2026 London")));
        }

        [Fact]
        public async Task Run_KeepsTheTextWhenTheFolderCannotBeWritten()
        {
            // A file where the sale folder should be: Windows refuses to create the folder, as on Rob's PC.
            Directory.CreateDirectory(Path.Combine(_dir, "Risultati"));
            File.WriteAllText(Path.Combine(_dir, "Risultati", "3240"), "");

            var progress = new List<RunStatus>();
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), new SyncProgress(progress), CancellationToken.None);

            Assert.StartsWith("back: [[Tarisio/Tarisio1]]<br>\n=====e2026OctLondon=====\n", result.ResultText);
            Assert.Contains("*1 ", result.ResultText);
            Assert.Null(result.ResultPath);
            Assert.Contains(result.Skipped, s => s.StartsWith("Testo non salvato nella cartella"));
            Assert.Contains(progress, p => p.ResultText == result.ResultText);
        }

        [Fact]
        public async Task Run_DownloadsOnlyTickedLots()
        {
            var progress = new List<RunStatus>();
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 2 }, new SyncProgress(progress), CancellationToken.None);
            string lotDir = Path.Combine(_dir, "Foto", "Tarisio October 2026 London", "Lotto 2");
            Assert.Equal(PhotoCount(2), Directory.GetFiles(lotDir).Length);
            Assert.Single(Directory.GetDirectories(Path.Combine(_dir, "Foto", "Tarisio October 2026 London")));
            Assert.Equal(PhotoCount(2), result.PhotosSaved);
            Assert.Empty(Directory.GetFiles(lotDir, "*.part"));
            Assert.Equal(1.0, progress.Last().Fraction, 3);
        }

        [Fact]
        public async Task Run_SavesTheCertificatesOfTickedLots()
        {
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 21 }, null, CancellationToken.None);
            string lotDir = Path.Combine(_dir, "Foto", "Tarisio October 2026 London", "Lotto 21");
            Assert.True(File.Exists(Path.Combine(lotDir, "136890_PFCert.jpg")));
            Assert.True(File.Exists(Path.Combine(lotDir, "136890_Millant_lettercert_redacted.jpg")));
            Assert.Equal(PhotoCount(21) + 2, Directory.GetFiles(lotDir).Length);
            Assert.Empty(result.Skipped);
        }

        [Fact]
        public async Task Run_ReportsTextReadyBeforeFirstPhoto()
        {
            var progress = new List<RunStatus>();
            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 2 }, new SyncProgress(progress), CancellationToken.None);
            int textAt = progress.FindIndex(s => s.ResultText != null);
            int firstPhotoAt = progress.FindIndex(s => s.Message.StartsWith("Foto "));
            Assert.True(textAt >= 0, "no status carried the text");
            Assert.True(textAt < firstPhotoAt, "text must be ready before photos start");
            Assert.Contains("October 2026 London", progress[textAt].ResultText);
        }

        [Fact]
        public async Task Run_SkipsExistingPhotos()
        {
            var detail = LotParser.Parse(TestFiles.Read("lot-3240-2.json"));
            var first = PhotoTargets.For(Path.Combine(_dir, "Foto"), ThreeLots(), 2, detail)[0];
            Directory.CreateDirectory(Path.GetDirectoryName(first.FilePath));
            File.WriteAllBytes(first.FilePath, new byte[] { 9 });

            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 2 }, null, CancellationToken.None);

            Assert.DoesNotContain(_handler.Requests, r => r.RequestUri.ToString() == first.Url);
            Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(first.FilePath));
            Assert.Equal(PhotoCount(2) - 1, result.PhotosSaved);
        }

        [Fact]
        public async Task Run_LotFailureIsSkippedNotFatal()
        {
            _missingLots.Add(21);
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            Assert.Contains(result.Skipped, s => s.Contains("Lotto 21"));
            Assert.Contains("*21 ", result.ResultText);
            Assert.True(File.Exists(Path.Combine(_dir, "Risultati", "log.txt")));
        }

        [Fact]
        public async Task Run_Cancelled_StillWritesText()
        {
            var cts = new CancellationTokenSource();
            var progress = new SyncProgress(new List<RunStatus>(), s => { if (s.Message.Contains("lotto 2")) cts.Cancel(); });
            var runner = new Runner(new PoliteHttp(_handler, (t, ct) => { ct.ThrowIfCancellationRequested(); return Task.CompletedTask; }, new Random(1), s => { }), _dir);
            var result = await runner.RunAsync(ThreeLots(), new HashSet<int>(), progress, cts.Token);
            Assert.True(result.Cancelled);
            Assert.True(File.Exists(result.ResultPath));
        }

        private int LotRequests() => _handler.Requests.Count(r => r.RequestUri.ToString().Contains("/api/lot/"));

        [Fact]
        public async Task Run_SavesLotDataAsItArrives()
        {
            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            string dati = Path.Combine(_dir, "Risultati", "3240", "dati");
            Assert.True(File.Exists(Path.Combine(dati, "lotto-1.json")));
            Assert.True(File.Exists(Path.Combine(dati, "lotto-21.json")));
            Assert.Empty(Directory.GetFiles(dati, "*.part"));
        }

        [Fact]
        public async Task Run_SecondRun_ReusesSavedLotData()
        {
            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            int before = LotRequests();
            var again = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            Assert.Equal(before, LotRequests());
            Assert.Contains("137653\t137/137653/ photo-442901-1920-d036418b.jpg;", again.ResultText);
        }

        [Fact]
        public async Task Run_AfterFailure_FetchesOnlyMissingLots()
        {
            _missingLots.Add(21);
            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            _missingLots.Clear();
            _handler.Requests.Clear();

            var again = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);

            Assert.Equal(new[] { "https://tarisio.com/api/lot/3240/21" },
                _handler.Requests.Select(r => r.RequestUri.ToString()).Where(u => u.Contains("/api/lot/")).ToArray());
            Assert.Empty(again.Skipped);
        }

        [Fact]
        public async Task Run_ActiveAuction_AlwaysRefetches()
        {
            var c = ThreeLots();
            c.IsActive = true;
            await MakeRunner().RunAsync(c, new HashSet<int>(), null, CancellationToken.None);
            int before = LotRequests();
            await MakeRunner().RunAsync(c, new HashSet<int>(), null, CancellationToken.None);
            Assert.Equal(before * 2, LotRequests());
        }

        [Fact]
        public async Task Run_ActiveThenClosed_RefetchesLotData()
        {
            var live = ThreeLots();
            live.IsActive = true;
            await MakeRunner().RunAsync(live, new HashSet<int>(), null, CancellationToken.None);
            int before = LotRequests();

            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);

            Assert.Equal(before * 2, LotRequests());
        }

        [Fact]
        public async Task Run_SiteBlocked_StopsAfterThreeLotsInARow()
        {
            _siteBlocked = true;
            var full = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            var result = await MakeRunner().RunAsync(full, new HashSet<int> { 1 }, null, CancellationToken.None);

            int distinctLots = _handler.Requests.Select(r => r.RequestUri.ToString()).Where(u => u.Contains("/api/lot/")).Distinct().Count();
            Assert.Equal(3, distinctLots);
            Assert.True(result.SiteBlocked);
            Assert.True(File.Exists(result.ResultPath));
            Assert.DoesNotContain(_handler.Requests, r => r.RequestUri.ToString().StartsWith(ImageUrls.Host));
        }

        [Fact]
        public async Task Run_NonImageResponse_IsNotSavedAsPhoto()
        {
            _imagesAreHtml = true;
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 2 }, null, CancellationToken.None);
            Assert.Equal(0, result.PhotosSaved);
            Assert.False(Directory.Exists(Path.Combine(_dir, "Foto", "Tarisio October 2026 London", "Lotto 2"))
                         && Directory.GetFiles(Path.Combine(_dir, "Foto", "Tarisio October 2026 London", "Lotto 2")).Length > 0);
            Assert.Contains(result.Skipped, s => s.StartsWith("Lotto 2: foto"));
        }

        [Fact]
        public async Task Run_CorruptSavedData_IsRefetched()
        {
            string dati = Path.Combine(_dir, "Risultati", "3240", "dati");
            Directory.CreateDirectory(dati);
            File.WriteAllText(Path.Combine(dati, "lotto-1.json"), "{broken");
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            Assert.Contains(_handler.Requests, r => r.RequestUri.ToString() == "https://tarisio.com/api/lot/3240/1");
            Assert.Contains("137653\t137/137653/ photo-442901-1920-d036418b.jpg;", result.ResultText);
        }

        [Fact]
        public async Task Load_ParsesCatalog()
        {
            var c = await MakeRunner().LoadCatalogAsync("https://tarisio.com/auctions/catalog/3240", CancellationToken.None);
            Assert.Equal(124, c.Lots.Count);
        }

        [Fact]
        public async Task Load_T2Url_FetchesT2Catalog()
        {
            var c = await MakeRunner().LoadCatalogAsync("https://tarisio.com/auctions/catalog-t2/3247", CancellationToken.None);
            Assert.True(c.IsT2);
            Assert.Single(_handler.Requests);
        }

        [Fact]
        public async Task Load_NumberOfT2Sale_FallsBackToT2()
        {
            var c = await MakeRunner().LoadCatalogAsync("3247", CancellationToken.None);
            Assert.Equal(146, c.Lots.Count);
            Assert.Equal(new[] { "https://tarisio.com/auctions/catalog/3247", "https://tarisio.com/auctions/catalog-t2/3247" },
                _handler.Requests.Select(r => r.RequestUri.ToString()).ToArray());
        }

        [Fact]
        public async Task Load_MainUrl_DoesNotTryT2()
        {
            await Assert.ThrowsAsync<CatalogGoneException>(() => MakeRunner().LoadCatalogAsync("https://tarisio.com/auctions/catalog/3999", CancellationToken.None));
            Assert.Single(_handler.Requests);
        }

        [Fact]
        public async Task Run_T2_UsesT2UrlInTextAndReferer()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html"));
            c.Lots = c.Lots.Where(l => l.Lot == 1).ToList();
            var result = await MakeRunner().RunAsync(c, new HashSet<int>(), null, CancellationToken.None);
            Assert.Contains("\nT2 November 2026 Berlin https://tarisio.com/auctions/catalog-t2/3247<br>\n*1 ", result.ResultText);
            Assert.Contains("129534\t129/129534/ photo-452731-1920-462d4a8b.jpg;<br>", result.ResultText);
            Assert.Empty(result.Skipped);
            var api = _handler.Requests.Single(r => r.RequestUri.ToString() == "https://tarisio.com/api/lot/3247/1");
            Assert.Equal("https://tarisio.com/auctions/catalog-t2/3247", api.Headers.Referrer.ToString());
        }

        private string SaleFolder => Path.Combine(_dir, "Foto", "Tarisio October 2026 London");
        private string CatalogPdf => Path.Combine(SaleFolder, "tarisio_october_2026_london.pdf");
        private string CorrectionsPdf => Path.Combine(SaleFolder, "tarisio_october_2026_london_corrections.pdf");

        [Fact]
        public async Task Run_SavesCatalogPdfsCoverAndAllPdfInSaleFolder()
        {
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            Assert.StartsWith("%PDF", File.ReadAllText(CatalogPdf));
            Assert.StartsWith("%PDF", File.ReadAllText(CorrectionsPdf));
            Assert.Equal(Path.Combine(SaleFolder, "tarisio_october_2026_london_all.jpg"), _docs.CoverTo);
            // The screenshot is of a local copy of the site's catalog page, with the site's styles saved alongside.
            string sito = Path.Combine(_dir, "Risultati", "sito");
            Assert.Equal(Path.Combine(sito, "catalogo-3240.html"), _docs.CoverFrom);
            Assert.Contains("href=\"_next/static/css/", File.ReadAllText(_docs.CoverFrom));
            Assert.NotEmpty(Directory.GetFiles(Path.Combine(sito, "_next", "static", "css")));
            Assert.Contains("url(../../../_next/static/media/f.woff2)", File.ReadAllText(Directory.GetFiles(Path.Combine(sito, "_next", "static", "css"))[0]));
            Assert.True(File.Exists(Path.Combine(sito, "_next", "static", "media", "f.woff2")));
            // The printed page of every lot is also kept on its own in the sale folder.
            Assert.Equal(Path.Combine(SaleFolder, "tarisio_october_2026_london_results.pdf"), _docs.PrintedPdf);
            Assert.Equal(new[] { CatalogPdf, CorrectionsPdf, _docs.PrintedPdf }, _docs.MergedParts);
            Assert.Equal(Path.Combine(SaleFolder, "tarisio_october_2026_london_all.pdf"), _docs.MergedInto);
            Assert.Contains("<div class=\"lot\">", File.ReadAllText(_docs.PrintedHtml));
            Assert.Empty(result.Skipped);
        }

        [Fact]
        public async Task Run_SecondRun_KeepsFinishedCatalogFiles()
        {
            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            _handler.Requests.Clear();
            _docs.Reset();

            await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);

            Assert.DoesNotContain(_handler.Requests, r => r.RequestUri.ToString().Contains("/catalogs/"));
            Assert.DoesNotContain(_handler.Requests, r => r.RequestUri.ToString().Contains("/_next/") || r.RequestUri.ToString().Contains("tarisio.com/images/"));
            Assert.Null(_docs.CoverTo);
            Assert.Null(_docs.MergedInto);
        }

        [Fact]
        public void SiteFilesAreSharedBetweenSales()
        {
            // Covered by Run_SecondRun_KeepsFinishedCatalogFiles: the site copy lives in Risultati\sito, not per sale.
            Assert.Equal(Path.Combine(_dir, "Risultati", "sito"), Runner.SiteCopyFolder(_dir));
        }

        [Fact]
        public async Task Run_LiveSale_RedoesThePrintedPageAndAllPdf()
        {
            var live = ThreeLots();
            live.IsActive = true;
            await MakeRunner().RunAsync(live, new HashSet<int>(), null, CancellationToken.None);
            _docs.Reset();

            await MakeRunner().RunAsync(live, new HashSet<int>(), null, CancellationToken.None);

            Assert.Null(_docs.CoverTo);
            Assert.NotNull(_docs.MergedInto);
        }

        [Fact]
        public async Task Run_NoBrowser_JoinsTheTwoPdfsAndSaysSo()
        {
            _docs.NoBrowser = true;
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int>(), null, CancellationToken.None);
            Assert.Equal(new[] { CatalogPdf, CorrectionsPdf }, _docs.MergedParts);
            Assert.Contains(result.Skipped, s => s.Contains("Edge o Chrome"));
        }

        [Fact]
        public async Task Run_PdfsRefused_TextAndPhotosStillDone()
        {
            _pdfsMissing = true;
            var result = await MakeRunner().RunAsync(ThreeLots(), new HashSet<int> { 2 }, null, CancellationToken.None);
            Assert.Contains(result.Skipped, s => s.Contains("PDF del catalogo"));
            Assert.False(File.Exists(CatalogPdf));
            Assert.NotNull(_docs.CoverTo); // the screenshot doesn't need the PDFs
            Assert.Null(_docs.MergedInto);
            Assert.False(result.SiteBlocked);
            Assert.Equal(PhotoCount(2), result.PhotosSaved);
        }

        [Fact]
        public async Task Run_UsesTheChosenPhotoFolder()
        {
            string chosen = Path.Combine(_dir, "Altrove");
            var runner = MakeRunner();
            runner.PhotoRoot = chosen;
            await runner.RunAsync(ThreeLots(), new HashSet<int> { 2 }, null, CancellationToken.None);
            Assert.Equal(PhotoCount(2), Directory.GetFiles(Path.Combine(chosen, "Tarisio October 2026 London", "Lotto 2")).Length);
            Assert.True(File.Exists(Path.Combine(chosen, "Tarisio October 2026 London", "tarisio_october_2026_london.pdf")));
            Assert.False(Directory.Exists(Path.Combine(_dir, "Foto")));
        }

        [Fact]
        public async Task Load_404_ThrowsCatalogGone()
        {
            await Assert.ThrowsAsync<CatalogGoneException>(() => MakeRunner().LoadCatalogAsync("3999", CancellationToken.None));
        }

        [Fact]
        public async Task Load_BadInput_ThrowsArgument()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => MakeRunner().LoadCatalogAsync("ciao", CancellationToken.None));
            Assert.Empty(_handler.Requests);
        }

        /// <summary>IProgress that reports synchronously (Progress&lt;T&gt; posts to the thread pool).</summary>
        private class SyncProgress : IProgress<RunStatus>
        {
            private readonly List<RunStatus> _list;
            private readonly Action<RunStatus> _then;
            public SyncProgress(List<RunStatus> list, Action<RunStatus> then = null) { _list = list; _then = then; }
            public void Report(RunStatus value) { _list.Add(value); _then?.Invoke(value); }
        }
    }
}
