using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AsteTarisio.Core
{
    public class RunStatus
    {
        public double Fraction { get; set; }
        public string Message { get; set; }

        /// <summary>Set once, as soon as result.txt is written (before photos start).</summary>
        public string ResultText { get; set; }
    }

    public class RunResult
    {
        public string ResultText { get; set; }
        public string ResultPath { get; set; }
        public List<string> Skipped { get; } = new List<string>();
        public int PhotosSaved { get; set; }
        public bool Cancelled { get; set; }

        /// <summary>The site refused several requests in a row; the run stopped early to leave it alone.</summary>
        public bool SiteBlocked { get; set; }
    }

    /// <summary>The catalog is no longer online (Tarisio removes it about a month after the auction).</summary>
    public class CatalogGoneException : Exception
    {
        public CatalogGoneException(int saleId) : base("Catalog " + saleId + " not found") { }
    }

    /// <summary>Stage 1: lot data for every lot → result.txt/allret.txt. Stage 2: photos of the ticked lots.</summary>
    public class Runner
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly PoliteHttp _http;
        private readonly string _baseDir;
        private readonly IDocumentTools _docs;

        /// <param name="docs">Makes the cover picture, the printed page and the joined PDF; null skips them.</param>
        public Runner(PoliteHttp http, string baseDir, IDocumentTools docs = null)
        {
            _http = http;
            _baseDir = baseDir;
            _docs = docs;
            PhotoRoot = Path.Combine(baseDir, "Foto");
        }

        /// <summary>Where each sale's folder (photos and PDFs) goes.</summary>
        public string PhotoRoot { get; set; }

        /// <summary>The local copy of the site's pages and styles, shared by all sales (styles are downloaded once).</summary>
        public static string SiteCopyFolder(string baseDir) => Path.Combine(baseDir, "Risultati", "sito");

        public async Task<Catalog> LoadCatalogAsync(string input, CancellationToken ct)
        {
            if (!CatalogInput.TryParse(input, out int saleId, out bool? isT2))
                throw new ArgumentException("Indirizzo non riconosciuto: incolla l'indirizzo del catalogo Tarisio oppure solo il numero (per esempio 3253).");

            // With only the number we don't know if it is a main or a T2 sale: try the main catalog,
            // then T2 if that one does not exist.
            string html = null;
            foreach (bool t2 in isT2.HasValue ? new[] { isT2.Value } : new[] { false, true })
            {
                string url = CatalogInput.CatalogUrl(saleId, t2);
                try
                {
                    html = await _http.GetStringAsync(url, "https://tarisio.com/auctions/auction-calendar", PaceKind.Page, ct).ConfigureAwait(false);
                    break;
                }
                catch (HttpGoneException)
                {
                    Log.Write(_baseDir, url + " returned 404");
                }
            }
            if (html == null) throw new CatalogGoneException(saleId);

            Catalog catalog;
            try
            {
                catalog = CatalogParser.Parse(html);
            }
            catch (FormatException e)
            {
                Log.Write(_baseDir, "Catalog " + saleId + " not parsable: " + e);
                throw new CatalogGoneException(saleId);
            }
            if (catalog.SaleId == 0) catalog.SaleId = saleId;
            Log.Write(_baseDir, "Loaded catalog " + saleId + " with " + catalog.Lots.Count + " lots");
            return catalog;
        }

        public async Task<RunResult> RunAsync(Catalog c, ISet<int> photoLots, IProgress<RunStatus> progress, CancellationToken ct)
        {
            var result = new RunResult();
            var details = new Dictionary<int, LotDetail>();
            string catalogUrl = c.Url;
            string sale = c.SaleId.ToString(CultureInfo.InvariantCulture);

            var lots = c.Lots.Where(l => !l.Withdrawn).OrderBy(l => l.Lot).ToList();
            var ticked = lots.Where(l => photoLots.Contains(l.Lot)).ToList();
            int total = lots.Count + ticked.Sum(l => l.NPhotos);
            int done = 0;
            void Report(string message) =>
                progress?.Report(new RunStatus { Fraction = total == 0 ? 1 : Math.Min(1.0, (double)done / total), Message = message });

            // Stage 1: lot data. Each lot's JSON is saved as it arrives so an interrupted run resumes;
            // a live auction is always fetched fresh because its prices still change.
            string dataDir = Path.Combine(_baseDir, "Risultati", sale, "dati");
            // Live data is never kept: a later run after the close must fetch the final bids.
            bool keepData = !c.IsActive && TryCreateFolder(dataDir);
            int refusedInARow = 0;
            try
            {
                for (int i = 0; i < lots.Count; i++)
                {
                    var lot = lots[i];
                    Report("Dati del lotto " + lot.Lot + " (" + (i + 1) + " di " + lots.Count + ")");
                    string savedPath = Path.Combine(dataDir, "lotto-" + lot.Lot.ToString(CultureInfo.InvariantCulture) + ".json");
                    LotDetail saved = c.IsActive ? null : TryReadSaved(savedPath);
                    if (saved != null)
                    {
                        details[lot.Lot] = saved;
                        done++;
                        continue;
                    }
                    try
                    {
                        string json = await _http.GetStringAsync("https://tarisio.com/api/lot/" + sale + "/" + lot.Lot, catalogUrl, PaceKind.Lot, ct).ConfigureAwait(false);
                        details[lot.Lot] = LotParser.Parse(json);
                        refusedInARow = 0;
                        if (keepData) TrySaveData(savedPath, json);
                    }
                    catch (Exception e) when (!(e is OperationCanceledException))
                    {
                        result.Skipped.Add("Lotto " + lot.Lot + ": dati non scaricati");
                        Log.Write(_baseDir, "Lot " + lot.Lot + " failed: " + e);
                        if (e is HttpGaveUpException && ++refusedInARow >= MaxRefusedInARow)
                        {
                            result.SiteBlocked = true;
                            Log.Write(_baseDir, "Site refused " + refusedInARow + " lots in a row; stopping");
                            break;
                        }
                    }
                    done++;
                }
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
            }

            WriteTextFiles(c, details, result);
            if (result.Cancelled || result.SiteBlocked) return result;
            progress?.Report(new RunStatus
            {
                Fraction = total == 0 ? 1 : (double)done / total,
                Message = ticked.Count > 0 ? "Testo pronto. Ora scarico le foto, con calma." : "Testo pronto.",
                ResultText = result.ResultText,
            });

            // Stage 2: the sale's documents (catalogue PDFs, cover picture, joined PDF).
            try
            {
                await MakeDocumentsAsync(c, catalogUrl, result, Report, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                return result;
            }

            // Stage 3: photos of the ticked lots.
            refusedInARow = 0;
            var targets = new List<(int Lot, PhotoTarget Target)>();
            foreach (var lot in ticked)
                if (details.TryGetValue(lot.Lot, out LotDetail d))
                    targets.AddRange(PhotoTargets.For(PhotoRoot, c, lot.Lot, d).Select(t => (lot.Lot, t)));
            total = lots.Count + targets.Count;

            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var (lotNo, target) = targets[i];
                    if (File.Exists(target.FilePath)) { done++; continue; }
                    Report("Foto " + (i + 1) + " di " + targets.Count + " (lotto " + lotNo + ")");
                    try
                    {
                        byte[] bytes = await _http.GetBytesAsync(target.Url, catalogUrl, PaceKind.Photo, ct).ConfigureAwait(false);
                        bool wantPdf = target.FilePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
                        if (wantPdf ? !IsPdf(bytes) : !IsJpeg(bytes))
                            throw new InvalidDataException("Not a " + (wantPdf ? "PDF" : "JPEG") + " (" + bytes.Length + " bytes)");
                        refusedInARow = 0;
                        Directory.CreateDirectory(Path.GetDirectoryName(target.FilePath));
                        string part = target.FilePath + ".part";
                        File.WriteAllBytes(part, bytes);
                        if (File.Exists(target.FilePath)) File.Delete(part);
                        else File.Move(part, target.FilePath);
                        result.PhotosSaved++;
                    }
                    catch (Exception e) when (!(e is OperationCanceledException))
                    {
                        result.Skipped.Add("Lotto " + lotNo + ": foto " + Path.GetFileName(target.FilePath) + " non scaricata");
                        Log.Write(_baseDir, "Photo " + target.Url + " failed: " + e);
                        if ((e is HttpGaveUpException || e is InvalidDataException) && ++refusedInARow >= MaxRefusedInARow)
                        {
                            result.SiteBlocked = true;
                            Log.Write(_baseDir, "Site refused " + refusedInARow + " photos in a row; stopping");
                            break;
                        }
                    }
                    done++;
                }
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                return result;
            }

            Report("Fatto");
            Log.Write(_baseDir, "Run finished for " + sale + ": " + result.PhotosSaved + " photos, " + result.Skipped.Count + " skipped");
            return result;
        }

        /// <summary>After this many refusals in a row the run stops instead of waiting minutes per item.</summary>
        private const int MaxRefusedInARow = 3;

        private static bool IsJpeg(byte[] b) => b != null && b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

        private static bool IsPdf(byte[] b) => b != null && b.Length > 4 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F';

        /// <summary>
        /// Saves the site's catalogue and corrections PDFs in the sale folder, a picture of the site's catalog page,
        /// and "…_all.pdf": catalogue + corrections + a printed page of every lot. Finished files are kept on later
        /// runs, except the printed page and joined PDF of a live sale, whose prices still change.
        /// Problems are reported in <see cref="RunResult.Skipped"/> and never stop the run.
        /// </summary>
        private async Task MakeDocumentsAsync(Catalog c, string catalogUrl, RunResult result, Action<string> report, CancellationToken ct)
        {
            string saleDir = PhotoTargets.SaleFolder(PhotoRoot, c);
            var names = CatalogDocs.Names(c);
            string catalogPath = names.CatalogPdf == null ? null : Path.Combine(saleDir, names.CatalogPdf);
            string addendaPath = names.AddendaPdf == null ? null : Path.Combine(saleDir, names.AddendaPdf);

            foreach (var (url, path, what) in new[] { (c.CatalogPdf, catalogPath, "PDF del catalogo"), (c.AddendaPdf, addendaPath, "PDF delle correzioni") })
            {
                if (url == null || path == null || File.Exists(path)) continue;
                report("Scarico il " + what);
                try
                {
                    byte[] bytes = await _http.GetBytesAsync(url, catalogUrl, PaceKind.Photo, ct).ConfigureAwait(false);
                    if (!IsPdf(bytes)) throw new InvalidDataException("Not a PDF (" + bytes.Length + " bytes)");
                    Directory.CreateDirectory(saleDir);
                    WriteBytesAtomic(path, bytes);
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    result.Skipped.Add(what + " non scaricato");
                    Log.Write(_baseDir, "PDF " + url + " failed: " + e);
                }
            }

            if (_docs == null) return;

            string coverPath = Path.Combine(saleDir, names.CoverJpg);
            if (!File.Exists(coverPath) && !string.IsNullOrEmpty(c.PageHtml))
            {
                report("Fotografo la pagina del catalogo");
                try
                {
                    string pageCopy = await CopySitePageAsync(c, catalogUrl, ct).ConfigureAwait(false);
                    Directory.CreateDirectory(saleDir);
                    await _docs.ScreenshotAsync(pageCopy, coverPath, ct).ConfigureAwait(false);
                }
                catch (BrowserMissingException)
                {
                    result.Skipped.Add("Immagine della pagina non creata: serve Edge o Chrome");
                    Log.Write(_baseDir, "No browser for the page screenshot");
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    result.Skipped.Add("Immagine della pagina non creata");
                    Log.Write(_baseDir, "Page screenshot failed: " + e);
                }
            }

            if (catalogPath == null || !File.Exists(catalogPath)) return;

            string allPath = Path.Combine(saleDir, names.AllPdf);
            if (File.Exists(allPath) && !c.IsActive) return;

            var parts = new List<string> { catalogPath };
            if (addendaPath != null && File.Exists(addendaPath)) parts.Add(addendaPath);

            string dataDir = Path.Combine(_baseDir, "Risultati", c.SaleId.ToString(CultureInfo.InvariantCulture));
            string htmlPath = Path.Combine(dataDir, "pagina-catalogo.html");
            string pagePdf = Path.Combine(saleDir, names.ResultsPdf);
            report("Stampo la pagina con tutti i lotti");
            try
            {
                Directory.CreateDirectory(dataDir);
                Directory.CreateDirectory(saleDir);
                File.WriteAllText(htmlPath, PrintPage.Build(c), Utf8NoBom);
                if (File.Exists(pagePdf)) File.Delete(pagePdf);
                await _docs.PrintToPdfAsync(htmlPath, pagePdf, ct).ConfigureAwait(false);
                if (File.Exists(pagePdf)) parts.Add(pagePdf);
            }
            catch (BrowserMissingException)
            {
                result.Skipped.Add("Pagina dei lotti non stampata nel PDF unito: serve Edge o Chrome");
                Log.Write(_baseDir, "No browser for the printed page");
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                result.Skipped.Add("Pagina dei lotti non stampata nel PDF unito");
                Log.Write(_baseDir, "Printed page failed: " + e);
            }

            report("Unisco i PDF");
            try
            {
                _docs.MergePdfs(parts, allPath);
            }
            catch (Exception e)
            {
                result.Skipped.Add("PDF unito (" + names.AllPdf + ") non creato");
                Log.Write(_baseDir, "Merge failed: " + e);
            }
        }

        /// <summary>
        /// Writes the catalog page to the site copy folder with its styles, fonts and logos next to it, fetching only
        /// what earlier runs haven't saved yet. Returns the page's path.
        /// </summary>
        private async Task<string> CopySitePageAsync(Catalog c, string catalogUrl, CancellationToken ct)
        {
            string root = SiteCopyFolder(_baseDir);
            var page = SitePage.MakeLocal(c.PageHtml);
            foreach (string asset in page.Assets)
            {
                string path = Path.Combine(root, SitePage.SafePath(asset));
                if (File.Exists(path)) continue;
                try
                {
                    byte[] bytes = await _http.GetBytesAsync("https://tarisio.com" + asset, catalogUrl, PaceKind.Lot, ct).ConfigureAwait(false);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (asset.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
                    {
                        var css = SitePage.LocalCss(Utf8NoBom.GetString(bytes));
                        foreach (string font in css.Assets)
                        {
                            string fontPath = Path.Combine(root, SitePage.SafePath(font));
                            if (File.Exists(fontPath)) continue;
                            byte[] fontBytes = await _http.GetBytesAsync("https://tarisio.com" + font, catalogUrl, PaceKind.Lot, ct).ConfigureAwait(false);
                            Directory.CreateDirectory(Path.GetDirectoryName(fontPath));
                            WriteBytesAtomic(fontPath, fontBytes);
                        }
                        bytes = Utf8NoBom.GetBytes(css.Css);
                    }
                    WriteBytesAtomic(path, bytes);
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    // A missing logo or font only makes the picture plainer.
                    Log.Write(_baseDir, "Site file " + asset + " not saved: " + e.Message);
                }
            }
            Directory.CreateDirectory(root);
            string htmlPath = Path.Combine(root, "catalogo-" + c.SaleId.ToString(CultureInfo.InvariantCulture) + ".html");
            File.WriteAllText(htmlPath, page.Html, Utf8NoBom);
            return htmlPath;
        }

        private static void WriteBytesAtomic(string path, byte[] bytes)
        {
            string part = path + ".part";
            File.WriteAllBytes(part, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(part, path);
        }

        private LotDetail TryReadSaved(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return LotParser.Parse(File.ReadAllText(path, Utf8NoBom));
            }
            catch (Exception e)
            {
                Log.Write(_baseDir, "Saved lot data unreadable, refetching " + path + ": " + e.Message);
                return null;
            }
        }

        private static void WriteAtomic(string path, string text)
        {
            string part = path + ".part";
            File.WriteAllText(part, text, Utf8NoBom);
            if (File.Exists(path)) File.Delete(path);
            File.Move(part, path);
        }

        private void WriteTextFiles(Catalog c, Dictionary<int, LotDetail> details, RunResult result)
        {
            string dir = Path.Combine(_baseDir, "Risultati", c.SaleId.ToString(CultureInfo.InvariantCulture));
            result.ResultText = WikiFormatter.FormatResult(c, details);
            string allret = WikiFormatter.FormatAllret(c, details);
            // The text is the point of the run: if Windows won't let us save it, it stays available to copy.
            try
            {
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "result.txt");
                File.WriteAllText(path, result.ResultText, Utf8NoBom);
                File.WriteAllText(Path.Combine(dir, "allret.txt"), allret, Utf8NoBom);
                result.ResultPath = path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                result.Skipped.Add("Testo non salvato nella cartella " + dir + " (" + e.Message + "): usa «Copia testo» o «Salva testo…»");
                Log.Write(_baseDir, "Result text not saved: " + e);
            }
        }

        private bool TryCreateFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.Write(_baseDir, "Folder " + dir + " not created: " + e.Message);
                return false;
            }
        }

        private void TrySaveData(string path, string json)
        {
            try
            {
                WriteAtomic(path, json);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.Write(_baseDir, "Lot data not saved " + path + ": " + e.Message);
            }
        }
    }
}
