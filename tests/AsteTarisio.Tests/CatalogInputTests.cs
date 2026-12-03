using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class CatalogInputTests
    {
        [Theory]
        [InlineData("3240")]
        [InlineData(" 3240 ")]
        [InlineData("https://tarisio.com/auctions/catalog/3240")]
        [InlineData("http://tarisio.com/auctions/catalog/3240/")]
        [InlineData("tarisio.com/auctions/catalog/3240?x=1")]
        [InlineData("https://tarisio.com/auctions/lot/3240/5")]
        public void TryParseSaleId_Accepts(string input)
        {
            Assert.True(CatalogInput.TryParseSaleId(input, out int id));
            Assert.Equal(3240, id);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("ciao")]
        [InlineData("https://example.com/")]
        public void TryParseSaleId_Rejects(string input)
        {
            Assert.False(CatalogInput.TryParseSaleId(input, out _));
        }

        [Theory]
        [InlineData("https://tarisio.com/auctions/catalog-t2/3247", true)]
        [InlineData("https://tarisio.com/auctions/lot-t2/3247/12", true)]
        [InlineData("https://tarisio.com/auctions/catalog/3247", false)]
        [InlineData("https://tarisio.com/auctions/lot/3247/12", false)]
        public void TryParse_TellsT2FromUrl(string input, bool t2)
        {
            Assert.True(CatalogInput.TryParse(input, out int id, out bool? isT2));
            Assert.Equal(3247, id);
            Assert.Equal(t2, isT2);
        }

        [Fact]
        public void TryParse_NumberAlone_DoesNotKnowT2()
        {
            Assert.True(CatalogInput.TryParse("3247", out _, out bool? isT2));
            Assert.Null(isT2);
        }

        [Theory]
        [InlineData("https://images.tarisio.com/catalogs/x.pdf", true)]
        [InlineData("https://tarisio.com/catalogs/x.pdf", true)]
        [InlineData("http://images.tarisio.com/catalogs/x.pdf", false)]
        [InlineData("file:///C:/Windows/win.ini", false)]
        [InlineData("https://evil.example/x.pdf", false)]
        [InlineData("https://images.tarisio.com.evil.example/x.pdf", false)]
        [InlineData("https://nottarisio.com/x.pdf", false)]
        [InlineData("not a url", false)]
        [InlineData(null, false)]
        public void TrustedSiteUrl_OnlyHttpsOnTarisio(string url, bool trusted)
        {
            Assert.Equal(trusted ? url : null, CatalogInput.TrustedSiteUrl(url));
        }

        [Fact]
        public void CatalogUrl_IsCanonical()
        {
            Assert.Equal("https://tarisio.com/auctions/catalog/3240", CatalogInput.CatalogUrl(3240, false));
            Assert.Equal("https://tarisio.com/auctions/catalog-t2/3247", CatalogInput.CatalogUrl(3247, true));
        }
    }
}
