using System.Collections.Generic;
using System.IO;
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
        public void PhotoTargets_Paths()
        {
            var d = new LotDetail { Id = 135450, Photos = { new Photo { Filename = "l135450fb.jpg", Src = "/photos/135/135450/l135450fb.jpg", ImgId = 7, Width = 2500, Height = 2000 } } };
            var t = PhotoTargets.For(@"C:\base", 3240, 2, d);
            Assert.Single(t);
            Assert.Equal(Path.Combine(@"C:\base", "Foto", "3240", "Lotto 2", "l135450fb.jpg"), t[0].FilePath);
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
