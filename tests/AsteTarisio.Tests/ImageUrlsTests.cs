using System.Collections.Generic;
using System.IO;
using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class ImageUrlsTests
    {
        private static readonly int[] Bbox = { 0, 0, 2300, 690 };

        [Theory]
        [InlineData("tip", "/photos/137/137307/l137307tip.jpg", 1920, 72, "https://images.tarisio.com/137/137307/tip-1920-b117259b.jpg")]
        [InlineData("tip", "/photos/137/137307/l137307tip.jpg", 960, 82, "https://images.tarisio.com/137/137307/tip-960-7e10b6e3.jpg")]
        [InlineData("frog", "/photos/137/137307/l137307frog.jpg", 1920, 72, "https://images.tarisio.com/137/137307/frog-1920-cecc638e.jpg")]
        public void Derivative_MatchesSite(string part, string src, int tier, int quality, string expected)
        {
            Assert.Equal(expected, ImageUrls.Derivative(137307, part, src, Bbox, tier, quality));
        }

        [Fact]
        public void Derivative_NarrowOriginal_UsesBboxWidth()
        {
            Assert.Equal("https://images.tarisio.com/1/1200/x-1200-d5aad434.jpg",
                ImageUrls.Derivative(1200, "x", "/photos/1/1200/x.jpg", new[] { 0, 0, 1200, 800 }));
        }

        [Fact]
        public void ForPhoto_UsesWholePhotoKey()
        {
            // Verified on the live site (HTTP 200).
            var p = new Photo { Filename = "136304_branding4.jpg", Src = "/photos/136/136304/136304_branding4.jpg", ImgId = 440046, Width = 2154, Height = 1436 };
            Assert.Equal("https://images.tarisio.com/136/136304/photo-440046-1920-6c413cc0.jpg", ImageUrls.ForPhoto(136304, p));
        }

        [Fact]
        public void ForPhoto_NarrowerThan960_UsesTheW960Tier()
        {
            // Verified on the live site: the 1920/q72 link for this 908 px photo returns 403, the w960/q82 one 200.
            var p = new Photo { Filename = "136611_1.jpg", Src = "/photos/136/136611/136611_1.jpg", ImgId = 452908, Width = 908, Height = 2734 };
            Assert.Equal("https://images.tarisio.com/136/136611/photo-452908-908-d00cc698.jpg", ImageUrls.ForPhoto(136611, p));
        }

        [Fact]
        public void FolderAndName_SplitTheLink()
        {
            var p = new Photo { Filename = "129534_1.jpg", Src = "/photos/129/129534/129534_1.jpg", ImgId = 452731, Width = 2480, Height = 3439 };
            Assert.Equal("129/129534/", ImageUrls.Folder(129534));
            Assert.Equal("photo-452731-1920-462d4a8b.jpg", ImageUrls.NameForPhoto(129534, p));
            Assert.Null(ImageUrls.NameForPhoto(129534, new Photo { Filename = "x.jpg" }));
        }

        [Fact]
        public void Thumbnail_MatchesCatalogPageSrcset()
        {
            // From the 3247 catalog page: srcSet "…photo-452731-340-2902609d.jpg 340w".
            var lot = new CatalogLot { Id = 129534, ThumbPart = "photo-452731", ThumbSrc = "/photos/129/129534/129534_1.jpg", ThumbBbox = new[] { 0, 0, 2480, 3439 } };
            Assert.Equal("https://images.tarisio.com/129/129534/photo-452731-340-2902609d.jpg", ImageUrls.Thumbnail(lot));
            Assert.Null(ImageUrls.Thumbnail(new CatalogLot { Id = 1 }));
        }

        [Theory]
        [InlineData("photo-453656", "photo-453656")]
        [InlineData("F 2", "f-2")]
        [InlineData("--Top__", "top")]
        [InlineData("", "photo")]
        public void Slug(string part, string expected)
        {
            Assert.Equal(expected, ImageUrls.Slug(part));
        }

        [Fact]
        public void LotParser_ReadsCertificates()
        {
            var d = LotParser.Parse(TestFiles.Read("lot-3240-21.json"));
            Assert.Equal(new[] { "136890_Millant_lettercert_redacted.jpg", "136890_PFCert.jpg" }, d.Documents.Select(x => x.File).ToArray());
            Assert.All(d.Documents, x => Assert.StartsWith("https://images.tarisio.com/certs/136/136890/", x.Src));
        }

        [Fact]
        public void PhotoTargets_IncludeCertificatesInTheLotFolder()
        {
            var d = LotParser.Parse(TestFiles.Read("lot-3240-21.json"));
            var c = new Catalog { SaleId = 3240, SaleName = "October 2026", City = "London" };
            var t = PhotoTargets.For(@"C:\foto", c, 21, d);
            Assert.Equal(d.Photos.Count + 2, t.Count);
            var cert = t.Single(x => x.FilePath.EndsWith("136890_PFCert.jpg"));
            Assert.Equal(Path.Combine(@"C:\foto", "Tarisio October 2026 London", "Lotto 21", "136890_PFCert.jpg"), cert.FilePath);
            Assert.Equal(d.Documents[1].Src, cert.Url);
        }

        [Fact]
        public void LotParser_IgnoresCertificatesOffTheSite()
        {
            var d = LotParser.Parse("{\"lot\":{\"id\":1},\"certImages\":{\"images\":[" +
                "{\"file\":\"a.jpg\",\"src\":\"http://images.tarisio.com/a.jpg\"}," +
                "{\"file\":\"b.jpg\",\"src\":\"https://evil.example/b.jpg\"}," +
                "{\"file\":\"..\\\\c.jpg\",\"src\":\"https://images.tarisio.com/c.jpg\"}]}}");
            Assert.Single(d.Documents);
            Assert.Equal("c.jpg", d.Documents[0].File); // no folder tricks in the name
        }

        [Theory]
        [InlineData("cert.jpg", true, "cert.jpg")]
        [InlineData("cert.JPEG", true, "cert.JPEG")]
        [InlineData("letter.pdf", true, "letter.pdf")]
        [InlineData("letter.pdf", false, "letter.pdf.jpg")]
        [InlineData("run.exe", true, "run.exe.jpg")]
        [InlineData("page.hta", false, "page.hta.jpg")]
        [InlineData("noext", true, "noext.jpg")]
        public void PhotoTargets_OnlyPictureAndPdfExtensions(string name, bool allowPdf, string expected)
        {
            Assert.Equal(expected, PhotoTargets.SafeExtension(name, allowPdf));
        }

        [Fact]
        public void PhotoTargets_Paths()
        {
            var d = new LotDetail { Id = 135450, Photos = { new Photo { Filename = "l135450fb.jpg", Src = "/photos/135/135450/l135450fb.jpg", ImgId = 7, Width = 2500, Height = 2000 } } };
            var c = new Catalog { SaleId = 3240, SaleName = "October 2026", City = "London" };
            var t = PhotoTargets.For(@"C:\foto", c, 2, d);
            Assert.Single(t);
            Assert.Equal(Path.Combine(@"C:\foto", "Tarisio October 2026 London", "Lotto 2", "l135450fb.jpg"), t[0].FilePath);
            Assert.Equal(ImageUrls.ForPhoto(135450, d.Photos[0]), t[0].Url);
        }

        [Fact]
        public void FormatAllret_OneLinePerPhoto()
        {
            var catalog = new Catalog
            {
                SaleId = 3240, Title = "October 2026 London Fine Instruments & Bows", CurrencySymbol = "£",
                Lots = { new CatalogLot { Lot = 1, Desc = "A cello bow by Richard Grünke" } },
            };
            var p = new Photo { Filename = "136304_branding4.jpg", Src = "/photos/136/136304/136304_branding4.jpg", ImgId = 440046, Width = 2154, Height = 1436 };
            var details = new Dictionary<int, LotDetail> { [1] = new LotDetail { Id = 136304, Photos = { p, p } } };
            string line = "A CELLO BOW BY [[Richard Grünke]] - October 2026 London Fine Instruments & Bows: https://images.tarisio.com/136/136304/photo-440046-1920-6c413cc0.jpg\n";
            Assert.Equal(line + line, WikiFormatter.FormatAllret(catalog, details));
        }
    }
}
