using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AsteTarisio.Core
{
    /// <summary>File names of a sale's documents, as the wiki text refers to them.</summary>
    public class DocNames
    {
        /// <summary>The site's catalogue PDF, e.g. "tarisio_may_2026_berlin.pdf"; null when the sale has none.</summary>
        public string CatalogPdf { get; set; }

        /// <summary>The corrections PDF, e.g. "tarisio_may_2026_berlin_corrections.pdf"; null when the sale has none.</summary>
        public string AddendaPdf { get; set; }

        /// <summary>Catalogue + corrections + printed catalog page, joined: "…_all.pdf".</summary>
        public string AllPdf { get; set; }

        /// <summary>Picture of the site's catalog page: "…_all.jpg".</summary>
        public string CoverJpg { get; set; }

        /// <summary>The printed page of every lot with prices and pictures: "…_results.pdf".</summary>
        public string ResultsPdf { get; set; }
    }

    public static class CatalogDocs
    {
        public static DocNames Names(Catalog c)
        {
            var names = new DocNames { CatalogPdf = FileNameOf(c.CatalogPdf), AddendaPdf = FileNameOf(c.AddendaPdf) };
            string stem = names.CatalogPdf != null ? names.CatalogPdf.Substring(0, names.CatalogPdf.Length - 4) : FallbackStem(c);
            names.AllPdf = stem + "_all.pdf";
            names.CoverJpg = stem + "_all.jpg";
            names.ResultsPdf = stem + "_results.pdf";
            return names;
        }

        /// <summary>
        /// The sale's folder inside the photo folder: "Tarisio October 2026 London", "Tarisio T2 December 2026 New York";
        /// "Tarisio 3300" when the sale has no name.
        /// </summary>
        public static string SaleFolderName(Catalog c)
        {
            string sale = string.Join(" ", new[] { c.IsT2 ? "T2" : null, c.SaleName, c.City }
                .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));
            if (string.IsNullOrWhiteSpace(c.SaleName)) sale = c.SaleId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string name = Safe("Tarisio " + sale);
            return string.Join(" ", name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        }

        /// <summary>The site's own naming: "tarisio_may_2026_berlin", T2 "may_2026_t2_berlin".</summary>
        private static string FallbackStem(Catalog c)
        {
            var key = SaleKey.For(c);
            string city = (c.City ?? "").Trim().ToLowerInvariant().Replace(' ', '_');
            string stem = c.IsT2
                ? key.MonthLongLower + "_" + key.Year + "_t2_" + city
                : "tarisio_" + key.MonthLongLower + "_" + key.Year + "_" + city;
            return Safe(stem.Trim('_'));
        }

        /// <summary>"https://…/catalogs/tarisio_may_2026_berlin.pdf" → "tarisio_may_2026_berlin.pdf".</summary>
        private static string FileNameOf(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return null;
            string name = Safe(Uri.UnescapeDataString(uri.Segments.LastOrDefault() ?? "").Trim('/'));
            if (name.Length == 0) return null;
            return name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) + ".pdf" : name + ".pdf";
        }

        private static string Safe(string name) =>
            new string(name.Where(ch => Array.IndexOf(Path.GetInvalidFileNameChars(), ch) < 0).ToArray());
    }

    /// <summary>Neither Edge nor Chrome is installed, so the catalog page can't be photographed or printed to PDF.</summary>
    public class BrowserMissingException : Exception
    {
        public BrowserMissingException() : base("Neither Microsoft Edge nor Google Chrome was found") { }
    }

    /// <summary>What the run needs from Windows and the browser to make the sale's documents.</summary>
    public interface IDocumentTools
    {
        /// <summary>Opens a local HTML file and saves the top of the page as a JPEG; throws <see cref="BrowserMissingException"/> without a browser.</summary>
        Task ScreenshotAsync(string htmlPath, string jpgPath, CancellationToken ct);

        /// <summary>Prints a local HTML file to PDF; throws <see cref="BrowserMissingException"/> without a browser.</summary>
        Task PrintToPdfAsync(string htmlPath, string pdfPath, CancellationToken ct);

        /// <summary>Joins the PDFs, in order, into one file.</summary>
        void MergePdfs(System.Collections.Generic.IList<string> parts, string outputPath);
    }
}
