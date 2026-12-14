using System;
using System.IO;
using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class CatalogDocsTests
    {
        [Fact]
        public void Names_FromTheSitePdfs()
        {
            var n = CatalogDocs.Names(CatalogParser.Parse(TestFiles.Read("catalog-3240.html")));
            Assert.Equal("tarisio_october_2026_london.pdf", n.CatalogPdf);
            Assert.Equal("tarisio_october_2026_london_corrections.pdf", n.AddendaPdf);
            Assert.Equal("tarisio_october_2026_london_all.pdf", n.AllPdf);
            Assert.Equal("tarisio_october_2026_london_all.jpg", n.CoverJpg);
            Assert.Equal("tarisio_october_2026_london_results.pdf", n.ResultsPdf);
        }

        [Fact]
        public void SaleFolderName_TarisioThenSale()
        {
            Assert.Equal("Tarisio October 2026 London", CatalogDocs.SaleFolderName(new Catalog { SaleId = 3240, SaleName = "October 2026", City = "London" }));
            Assert.Equal("Tarisio T2 December 2026 New York",
                CatalogDocs.SaleFolderName(new Catalog { SaleId = 3254, IsT2 = true, SaleName = "December 2026", City = "New York" }));
            Assert.Equal("Tarisio 3300", CatalogDocs.SaleFolderName(new Catalog { SaleId = 3300 }));
            Assert.Equal("Tarisio May 2027 St Louis", CatalogDocs.SaleFolderName(new Catalog { SaleName = "May 2027", City = "St: Louis?" }));
        }

        [Fact]
        public void Names_WithoutPdfs_FallBackToSaleNameAndCity()
        {
            var main = CatalogDocs.Names(new Catalog { SaleName = "May 2027", City = "New York" });
            Assert.Null(main.CatalogPdf);
            Assert.Null(main.AddendaPdf);
            Assert.Equal("tarisio_may_2027_new_york_all.pdf", main.AllPdf);
            var t2 = CatalogDocs.Names(new Catalog { SaleName = "May 2027", City = "Berlin", IsT2 = true });
            Assert.Equal("may_2027_t2_berlin_all.jpg", t2.CoverJpg);
        }

        [Fact]
        public void PrintPage_ListsEveryLot()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html"));
            string html = PrintPage.Build(c);
            Assert.StartsWith("<!DOCTYPE html>", html);
            Assert.Contains("<h1>T2 November 2026 Berlin</h1>", html);
            Assert.Equal(146, CountOf(html, "<div class=\"lot\">"));
            Assert.Contains("https://images.tarisio.com/129/129534/photo-452731-340-2902609d.jpg", html);
            Assert.Contains("Ungarischer Geigenbau", html);
            Assert.Contains("By Peter Benedek, 1997.", html);
            Assert.Contains("Estimate: €100 – €150", html);
            Assert.Contains("Sold for: €96", html);
            Assert.DoesNotContain("loading=", html);
        }

        [Fact]
        public void PrintPage_EscapesText()
        {
            var c = new Catalog
            {
                Title = "A & B", CurrencySymbol = "£",
                Lots = { new CatalogLot { Lot = 1, Desc = "<b>x</b>", Unsold = true }, new CatalogLot { Lot = 2, Withdrawn = true } },
            };
            string html = PrintPage.Build(c);
            Assert.Contains("<h1>A &amp; B</h1>", html);
            Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
            Assert.Contains("Unsold", html);
            Assert.Contains("Withdrawn", html);
        }

        private static int CountOf(string text, string what)
        {
            int n = 0;
            for (int i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + what.Length, StringComparison.Ordinal)) n++;
            return n;
        }
    }

    public class AppSettingsTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "AsteTarisioSettings-" + Guid.NewGuid().ToString("N"));

        public AppSettingsTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        [Fact]
        public void PhotoFolder_DefaultsToFotoNextToTheProgram()
        {
            Assert.Equal(Path.Combine(_dir, "Foto"), AppSettings.Load(_dir).PhotoFolder);
        }

        [Fact]
        public void PhotoFolder_IsRemembered()
        {
            var s = AppSettings.Load(_dir);
            s.PhotoFolder = @"D:\Violini\Foto Tarisio";
            s.Save();
            Assert.Equal(@"D:\Violini\Foto Tarisio", AppSettings.Load(_dir).PhotoFolder);
        }

        [Fact]
        public void UnreadableFile_FallsBackToDefault()
        {
            File.WriteAllText(Path.Combine(_dir, AppSettings.FileName), "garbage without equals\ncartella_foto=\n");
            Assert.Equal(Path.Combine(_dir, "Foto"), AppSettings.Load(_dir).PhotoFolder);
        }
    }
}
