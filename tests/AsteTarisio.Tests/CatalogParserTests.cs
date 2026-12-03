using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class CatalogParserTests
    {
        [Fact]
        public void DecodeFlight_JoinsChunks()
        {
            Assert.Contains("\"lots\":[{\"lot\":1,", CatalogParser.DecodeFlight(TestFiles.Read("catalog-3240.html")));
        }

        [Fact]
        public void Parse_3240()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            Assert.Equal(3240, c.SaleId);
            Assert.Equal("October 2026 London Fine Instruments & Bows", c.Title);
            Assert.Equal("£", c.CurrencySymbol);
            Assert.False(c.IsActive);
            Assert.Equal(124, c.Lots.Count);

            var lot1 = c.Lots.Single(l => l.Lot == 1);
            Assert.Equal(137653, lot1.Id);
            Assert.Equal(20, lot1.BidCount);
            Assert.Equal(650, lot1.Hammer);
            Assert.Equal(130, lot1.BuyerPremium);
            Assert.Equal("A violin case by M. A. Gordge", lot1.Desc);
            Assert.Equal(6, lot1.NPhotos);

            var lot2 = c.Lots.Single(l => l.Lot == 2);
            Assert.True(lot2.Unsold);
            Assert.Equal(6500, lot2.Hammer);

            var lot21 = c.Lots.Single(l => l.Lot == 21);
            Assert.True(lot21.Unsold);
            Assert.Null(lot21.Hammer);
            Assert.Equal(18000, lot21.OpeningBid);
        }

        [Fact]
        public void Parse_3253_IsActive()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3253.html"));
            Assert.True(c.IsActive);
            Assert.Equal(184, c.Lots.Count);
            Assert.Equal("$", c.CurrencySymbol);
            Assert.Equal("November 2026 New York Fine Instruments & Bows", c.Title);
        }

        [Fact]
        public void Parse_T2()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html"));
            Assert.True(c.IsT2);
            Assert.False(c.IsActive);
            Assert.Equal(3247, c.SaleId);
            Assert.Equal(146, c.Lots.Count);
            Assert.Equal("€", c.CurrencySymbol);
            Assert.Equal("T2 November 2026 Berlin", c.Title);
            Assert.Equal("https://tarisio.com/auctions/catalog-t2/3247", c.Url);
            var lot1 = c.Lots.Single(l => l.Lot == 1);
            Assert.Equal(80, lot1.Hammer);
            Assert.Equal(16, lot1.BuyerPremium);
        }

        [Fact]
        public void Parse_SaleDetailsForTheHeader()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            Assert.Equal("October 2026", c.SaleName);
            Assert.Equal("London", c.City);
            Assert.Equal(new System.DateTime(2026, 10, 15, 11, 0, 0), c.StartDate);
            Assert.Equal(new System.DateTime(2026, 10, 27, 23, 59, 0), c.EndDate);
            Assert.Equal("https://images.tarisio.com/catalogs/tarisio_october_2026_london.pdf", c.CatalogPdf);
            Assert.Equal("https://images.tarisio.com/catalogs/tarisio_october_2026_london_corrections.pdf", c.AddendaPdf);
        }

        [Fact]
        public void Parse_T2_HasNoCorrections()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html"));
            Assert.Equal("https://images.tarisio.com/catalogs/november_2026_t2_berlin.pdf", c.CatalogPdf);
            Assert.Null(c.AddendaPdf);
        }

        [Fact]
        public void Parse_LotDetailsForThePrintedPage()
        {
            var lot1 = CatalogParser.Parse(TestFiles.Read("catalog-3247-t2.html")).Lots.Single(l => l.Lot == 1);
            Assert.Equal("By Peter Benedek, 1997.", lot1.Label);
            Assert.Equal(100, lot1.LowEst);
            Assert.Equal(150, lot1.HighEst);
            Assert.Equal("photo-452731", lot1.ThumbPart);
            Assert.Equal("/photos/129/129534/129534_1.jpg", lot1.ThumbSrc);
            Assert.Equal(new[] { 0, 0, 2480, 3439 }, lot1.ThumbBbox);
        }

        [Fact]
        public void Parse_Main_IsNotT2()
        {
            var c = CatalogParser.Parse(TestFiles.Read("catalog-3240.html"));
            Assert.False(c.IsT2);
            Assert.Equal("https://tarisio.com/auctions/catalog/3240", c.Url);
        }

        [Fact]
        public void Parse_PageWithoutLots_Throws()
        {
            Assert.Throws<System.FormatException>(() => CatalogParser.Parse("<html><title>Tarisio - Sale not available</title></html>"));
        }
    }
}
