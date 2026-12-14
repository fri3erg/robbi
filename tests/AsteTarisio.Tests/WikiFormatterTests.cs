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
            Assert.Equal("129534\t129/129534/ photo-452731-1920-462d4a8b.jpg;<br>",
                WikiFormatter.FormatLot(lot, detail, "€").Split('\n')[1]);
        }

        [Fact]
        public void FormatLot_PhotoLine_FolderOnceThenNames()
        {
            var lot = new CatalogLot { Lot = 4, Desc = "The late Cremonese violin makers", BidCount = 5, Hammer = 160, BuyerPremium = 29 };
            var detail = new LotDetail
            {
                Id = 131890,
                Photos =
                {
                    new Photo { Filename = "131890_1.jpg", Src = "/photos/131/131890/131890_1.jpg", ImgId = 452730, Width = 2000, Height = 2000 },
                    new Photo { Filename = "131890_2.jpg", Src = "/photos/131/131890/131890_2.jpg", ImgId = 452729, Width = 2000, Height = 2000 },
                },
            };
            string line = WikiFormatter.FormatLot(lot, detail, "€").Split('\n')[1];
            Assert.Matches(@"^131890\t131/131890/ photo-452730-1920-[0-9a-f]{8}\.jpg;photo-452729-1920-[0-9a-f]{8}\.jpg;<br>$", line);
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
        public void FormatHeader_MainSale()
        {
            var catalog = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            Assert.Equal(
                "back: [[Tarisio/Tarisio1]]<br>\n" +
                "=====e2026OctLondon=====\n" +
                "https://tarisio.com/auctions/catalog/3240\n" +
                "\n" +
                "London 2026 (OCT 15 - OCT 27): \"October 2026 London Fine Instruments & Bows\".  [[Tarisio/Tarisio/2026/OctLon|Lots 1 to 124]].\n" +
                "Retrieved PDFs: [[Image:tarisio_october_2026_london.pdf]] [[Image:tarisio_october_2026_london_corrections.pdf]] <BR>\n" +
                "Sale 3240 - October 15 - October 27: https://images.tarisio.com/catalogs/tarisio_october_2026_london.pdf https://images.tarisio.com/catalogs/tarisio_october_2026_london_corrections.pdf\n" +
                "\n" +
                "{{L|RL|pdf}}\n" +
                "\n" +
                "[[Image:tarisio_october_2026_london_all.jpg|||38px|]] [[Media:tarisio_october_2026_london_all.pdf]]\n" +
                "\n" +
                "October 2026 London Fine Instruments & Bows https://tarisio.com/auctions/catalog/3240<br>\n",
                WikiFormatter.FormatHeader(catalog));
        }

        [Fact]
        public void FormatHeader_T2Sale_NoCorrections()
        {
            var catalog = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html"));
            Assert.Equal(
                "back: [[Tarisio/Tarisio1]]<br>\n" +
                "=====e2026NovT2Berlin=====\n" +
                "https://tarisio.com/auctions/catalog-t2/3247\n" +
                "\n" +
                "Berlin 2026 (NOV 17 - NOV 27): \"T2 November 2026 Berlin\".  [[Tarisio/Tarisio/2026/NovT2|Lots 1 to 146]].\n" +
                "Retrieved PDFs: [[Image:november_2026_t2_berlin.pdf]] <BR>\n" +
                "Sale 3247 - November 17 - November 27: https://images.tarisio.com/catalogs/november_2026_t2_berlin.pdf\n" +
                "\n" +
                "{{L|RL|pdf}}\n" +
                "\n" +
                "[[Image:november_2026_t2_berlin_all.jpg|||38px|]] [[Media:november_2026_t2_berlin_all.pdf]]\n" +
                "\n" +
                "T2 November 2026 Berlin https://tarisio.com/auctions/catalog-t2/3247<br>\n",
                WikiFormatter.FormatHeader(catalog));
        }

        [Fact]
        public void FormatHeader_CityWithSpace_DatesAcrossMonths()
        {
            var c = new Catalog
            {
                SaleId = 3300, Title = "May 2027 New York Fine Instruments & Bows", SaleName = "May 2027", City = "New York",
                StartDate = new DateTime(2027, 4, 28, 11, 0, 0), EndDate = new DateTime(2027, 5, 8, 23, 59, 0),
                Lots = { new CatalogLot { Lot = 1 }, new CatalogLot { Lot = 166 } },
            };
            string header = WikiFormatter.FormatHeader(c);
            Assert.StartsWith("back: [[Tarisio/Tarisio1]]<br>\n=====e2027MayNewYork=====\n", header);
            Assert.Contains("New York 2027 (APR 28 - MAY 8): \"May 2027 New York Fine Instruments & Bows\".  [[Tarisio/Tarisio/2027/MayNew|Lots 1 to 166]].\n", header);
            Assert.Contains("Retrieved PDFs: <BR>\nSale 3300 - April 28 - May 8:\n", header);
            Assert.Contains("[[Image:tarisio_may_2027_new_york_all.jpg|||38px|]] [[Media:tarisio_may_2027_new_york_all.pdf]]\n", header);
        }

        [Fact]
        public void FormatHeader_T2_CityInitialsAndT2Page()
        {
            var c = new Catalog
            {
                SaleId = 3254, IsT2 = true, Title = "T2 December 2026 New York", SaleName = "December 2026", City = "New York",
                StartDate = new DateTime(2026, 12, 1, 11, 0, 0), EndDate = new DateTime(2026, 12, 11, 23, 59, 0),
                Lots = { new CatalogLot { Lot = 1 }, new CatalogLot { Lot = 218 } },
            };
            string header = WikiFormatter.FormatHeader(c);
            Assert.StartsWith("back: [[Tarisio/Tarisio1]]<br>\n=====e2026DecT2NY=====\n", header);
            Assert.Contains("[[Tarisio/Tarisio/2026/DecT2|Lots 1 to 218]]", header);
            Assert.EndsWith("\nT2 December 2026 New York https://tarisio.com/auctions/catalog-t2/3254<br>\n", header);
        }

        [Fact]
        public void FormatFooter_T2()
        {
            Assert.Equal(
                "[[Category:Ref]]\n[[Category:Auction_catalogues]]\n[[Category:Ref about Internet Auctions]]\n[[Category:T2_catalogues]]\n",
                WikiFormatter.FormatFooter(new Catalog { IsT2 = true }));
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
            Assert.StartsWith("back: [[Tarisio/Tarisio1]]<br>\n=====e2026OctLondon=====\n", text);
            Assert.Contains("\nOctober 2026 London Fine Instruments & Bows https://tarisio.com/auctions/catalog/3240<br>\n*1 ", text);
            Assert.EndsWith(
                "[[Category:Ref]]\n[[Category:Auction_catalogues]]\n[[Category:Ref about Internet Auctions]]\n[[Category:Tarisio_catalogues]]\n",
                text);
            Assert.DoesNotContain("\r", text);
            Assert.Contains("(Unsold Lots)\t0\t£18,000\t-", text);
            Assert.Contains("137653\t137/137653/ photo-442901-1920-d036418b.jpg;photo-", text);
            Assert.DoesNotContain(ImageUrls.Host + "/1", text);
        }
    }
}
