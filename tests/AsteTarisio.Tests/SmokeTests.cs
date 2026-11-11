using Xunit;

namespace AsteTarisio.Tests
{
    public class SmokeTests
    {
        [Fact]
        public void FixturesLoad()
        {
            Assert.Contains("\"saleId\\\":3240", TestFiles.Read("catalog-3240.html"));
        }
    }
}
