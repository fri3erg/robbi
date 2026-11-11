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

        [Fact]
        public void CatalogUrl_IsCanonical()
        {
            Assert.Equal("https://tarisio.com/auctions/catalog/3240", CatalogInput.CatalogUrl(3240));
        }
    }
}
