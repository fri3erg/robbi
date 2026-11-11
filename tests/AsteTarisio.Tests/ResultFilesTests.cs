using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class ResultFilesTests
    {
        [Fact]
        public void SuggestedName_HasSaleAndTitle()
        {
            var c = new Catalog { SaleId = 3240, Title = "October 2026 London Fine Instruments & Bows" };
            Assert.Equal("Tarisio 3240 - October 2026 London Fine Instruments & Bows.txt", ResultFiles.SuggestedName(c));
        }

        [Fact]
        public void SuggestedName_RemovesCharactersWindowsForbids()
        {
            var c = new Catalog { SaleId = 1, Title = "A/B: \"C\" <D>? *E|" };
            Assert.Equal("Tarisio 1 - AB C D E.txt", ResultFiles.SuggestedName(c));
        }

        [Fact]
        public void SuggestedName_NoTitle()
        {
            Assert.Equal("Tarisio 7.txt", ResultFiles.SuggestedName(new Catalog { SaleId = 7, Title = "" }));
        }
    }
}
