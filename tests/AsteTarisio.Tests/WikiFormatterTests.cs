using System;
using System.Collections.Generic;
using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class WikiFormatterTests
    {
        [Theory]
        [InlineData("ÉMILE-FRANÇOIS OUCHARD", "Émile-françois Ouchard")]
        [InlineData("CHARLES JEAN-BAPTISTE COLLIN-MÉZIN III", "Charles Jean-baptiste Collin-mézin Iii")]
        [InlineData("LOUIS MORIZOT FRÈRES", "Louis Morizot Frères")]
        public void CapitalizeFully_MatchesOld(string input, string expected)
        {
            Assert.Equal(expected, WikiFormatter.CapitalizeFully(input));
        }

        [Theory]
        [InlineData("A cello by Johann Kulik, Prague, c. 1850", "A CELLO BY JOHANN KULIK, PRAGUE, c. 1850")]
        [InlineData("A violin, Paris, early 20th century, school of Paul Bailly", "A VIOLIN, PARIS, EARLY 20th CENTURY, SCHOOL OF PAUL BAILLY")]
        [InlineData("A violin, 1st or 2nd or 3rd", "A VIOLIN, 1st OR 2nd OR 3rd")]
        public void UpperDescription_KeepsCircaAndOrdinals(string input, string expected)
        {
            Assert.Equal(expected, WikiFormatter.UpperDescription(input));
        }

        [Theory]
        [InlineData("A cello by Mario Bedocchi, Reggio Emilia, 1922", true, "A CELLO BY [[Mario Bedocchi]], REGGIO EMILIA, 1922 (Unsold Lots)")]
        [InlineData("A 7/8 size cello bow by Victor François Fétique", true, "A 7/8 SIZE CELLO BOW BY [[Victor François Fétique]] (Unsold Lots)")]
        [InlineData("A violin bow made for Dodd", true, "A VIOLIN BOW MADE FOR [[Dodd]] (Unsold Lots)")]
        [InlineData("A violin bow, Adam workshop", false, "A VIOLIN BOW, ADAM WORKSHOP")]
        [InlineData("A cello bow by Richard Grünke", false, "A CELLO BOW BY [[Richard Grünke]]")]
        // Old quirk kept on purpose: the maker name stops at the first "for".
        [InlineData("A violin by Hans Forster", false, "A VIOLIN BY [[Hans]] FORSTER")]
        // Maker starting with "For": the old code would crash; fall through to the next rule.
        [InlineData("A violin bow by Forster", false, "A VIOLIN BOW BY [[Forster]]")]
        [InlineData("A violin bow by Forster", true, "A VIOLIN BOW BY [[Forster]] (Unsold Lots)")]
        [InlineData("A violin bow made for Ford", false, "A VIOLIN BOW MADE FOR [[Ford]]")]
        public void LotDescription_MatchesOld(string desc, bool unsold, string expected)
        {
            Assert.Equal(expected, WikiFormatter.LotDescription(new CatalogLot { Desc = desc, Unsold = unsold }));
        }

        [Fact]
        public void FormatBidDate_OldStyle()
        {
            Assert.Equal("Nov 4 11:55", WikiFormatter.FormatBidDate(new DateTime(2026, 11, 4, 11, 55, 54)));
            Assert.Equal("Sep 22 09:05", WikiFormatter.FormatBidDate(new DateTime(2026, 9, 22, 9, 5, 0)));
        }

        [Fact]
        public void FormatPrice_ThousandsSeparator()
        {
            Assert.Equal("€3,250", WikiFormatter.FormatPrice("€", 3250));
            Assert.Equal("€160,000", WikiFormatter.FormatPrice("€", 160000));
            Assert.Equal("£650", WikiFormatter.FormatPrice("£", 650));
        }

        private static LotDetail Detail(int id, string[] files, params Bid[] bids) => new LotDetail
        {
            Id = id,
            Photos = files.Select(f => new Photo { Filename = f }).ToList(),
            Bids = bids.ToList(),
        };

        private static Bid B(string date, string bidder, double amount) =>
            new Bid { Date = DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Bidder = bidder, Amount = amount };

        // Photos without size data (no link can be computed) keep their file name.
        [Fact]
        public void FormatLot_SoldWithBids()
        {
            var lot = new CatalogLot { Lot = 1, Desc = "A cello bow by Richard Grünke", BidCount = 16, Hammer = 3250, BuyerPremium = 650 };
            var detail = Detail(134070, new[] { "l134070tip.jpg", "l134070frog.jpg" },
                B("2026-09-22 11:01:10", "111211", 1000), B("2026-09-22 11:02:30", "maire", 1100));
            Assert.Equal(
                "*1 A CELLO BOW BY [[Richard Grünke]]\t16\t€3,250\t€3,900\n" +
                "134070\tl134070tip.jpg;l134070frog.jpg;<br>\n" +
                "{{Hidden|\nBID HISTORY:|\n<pre>\nDate & Time\tBidder ID\tAmount\n" +
                "Sep 22 11:01\t111211\t€1,000\nSep 22 11:02\tmaire\t€1,100\n</pre>\n}}\n\n",
                WikiFormatter.FormatLot(lot, detail, "€"));
        }

        [Fact]
        public void FormatLot_UnsoldNoBids()
        {
            var lot = new CatalogLot { Lot = 12, Desc = "A 7/8 size cello bow by Victor François Fétique", Unsold = true, OpeningBid = 8000 };
            var text = WikiFormatter.FormatLot(lot, Detail(137283, new[] { "l137283tip.jpg" }), "€");
            Assert.Equal(
                "*12 A 7/8 SIZE CELLO BOW BY [[Victor François Fétique]] (Unsold Lots)\t0\t€8,000\t-\n" +
                "137283\tl137283tip.jpg;<br>\n", text);
        }

        [Fact]
        public void FormatLot_PhotoLine_HasImagePathsWithoutDomain()
        {
            var lot = new CatalogLot { Lot = 1, Desc = "Ungarischer Geigenbau", BidCount = 4, Hammer = 80, BuyerPremium = 16 };
            var detail = new LotDetail
            {
                Id = 129534,
                Photos = { new Photo { Filename = "129534_1.jpg", Src = "/photos/129/129534/129534_1.jpg", ImgId = 452731, Width = 2480, Height = 3439 } },
            };
            Assert.Equal("129534\t129/129534/photo-452731-1920-462d4a8b.jpg;<br>",
                WikiFormatter.FormatLot(lot, detail, "€").Split('\n')[1]);
        }

        [Fact]
        public void FormatLot_ReserveNotMet()
        {
            var lot = new CatalogLot { Lot = 30, Desc = "A viola by Otello Bignami, Bologna, 1982", BidCount = 4, CurBid = 27500, OpeningBid = 20000 };
            var first = WikiFormatter.FormatLot(lot, Detail(1, new string[0]), "€").Split('\n')[0];
            Assert.Equal("*30 A VIOLA BY [[Otello Bignami]], BOLOGNA, 1982\t4\t€27,500\t-", first);
        }

        [Fact]
        public void FormatLot_Withdrawn()
        {
            var lot = new CatalogLot { Lot = 58, Desc = "A violin bow by X", Withdrawn = true, BidCount = 0 };
            Assert.Equal("*58 WITHDRAWN\t0\t\t\n<br>\n", WikiFormatter.FormatLot(lot, null, "€"));
        }

        [Fact]
        public void FormatLot_NoPhotos()
        {
            var lot = new CatalogLot { Lot = 3, Desc = "A violin bow by X", Hammer = 100, BuyerPremium = 20, BidCount = 0 };
            Assert.Equal("<br>", WikiFormatter.FormatLot(lot, Detail(5, new string[0]), "€").Split('\n')[1]);
        }

        [Fact]
        public void FormatLot_MissingDetail_WritesEmptyPhotoLine()
        {
            var lot = new CatalogLot { Lot = 3, Desc = "A violin bow by X", Hammer = 100, BuyerPremium = 20, BidCount = 2 };
            Assert.Equal("*3 A VIOLIN BOW BY [[X]]\t2\t€100\t€120\n<br>\n", WikiFormatter.FormatLot(lot, null, "€"));
        }

        [Fact]
        public void FormatResult_3240_Smoke()
        {
            var catalog = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            var details = new Dictionary<int, LotDetail>
            {
                [1] = LotParser.Parse(TestFiles.Read("lot-3240-1.json")),
                [2] = LotParser.Parse(TestFiles.Read("lot-3240-2.json")),
                [21] = LotParser.Parse(TestFiles.Read("lot-3240-21.json")),
            };
            string text = WikiFormatter.FormatResult(catalog, details);
            Assert.StartsWith("October 2026 London Fine Instruments & Bows\nhttps://tarisio.com/auctions/catalog/3240\n*1 ", text);
            Assert.DoesNotContain("\r", text);
            Assert.Contains("(Unsold Lots)\t0\t£18,000\t-", text);
            Assert.Contains("137653\t137/137653/photo-442901-1920-d036418b.jpg;137/137653/photo-", text);
            Assert.DoesNotContain(ImageUrls.Host, text);
        }
    }
}
