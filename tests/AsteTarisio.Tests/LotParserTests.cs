using System;
using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class LotParserTests
    {
        [Fact]
        public void LotParser_Lot1()
        {
            var d = LotParser.Parse(TestFiles.Read("lot-3240-1.json"));
            Assert.Equal(137653, d.Id);
            Assert.Equal(new[] { "l137653a.jpg", "l137653b.jpg", "l137653c.jpg", "l137653d.jpg", "l137653e.jpg", "l137653f.jpg" },
                d.Photos.Select(p => p.Filename).ToArray());
            var p0 = d.Photos[0];
            Assert.Equal("/photos/137/137653/l137653a.jpg", p0.Src);
            Assert.Equal(442901, p0.ImgId);
            Assert.Equal(2500, p0.Width);
            Assert.Equal(2000, p0.Height);

            Assert.Equal(20, d.Bids.Count);
            Assert.Equal("5544", d.Bids[0].Bidder);
            Assert.Equal(200, d.Bids[0].Amount);
            Assert.Equal(new DateTime(2026, 10, 15, 11, 2, 53), d.Bids[0].Date);
        }

        [Fact]
        public void LotParser_Violin_KeepsAllPhotosInOrder()
        {
            var d = LotParser.Parse(TestFiles.Read("lot-3240-112.json"));
            Assert.Equal(17, d.Photos.Count);
            Assert.Equal("l136304top.jpg", d.Photos[0].Filename);
            Assert.Equal(1929, d.Photos[0].Width);
            Assert.Equal(4500, d.Photos[0].Height);
            Assert.Equal("136304_branding4.jpg", d.Photos[16].Filename);
        }

        [Fact]
        public void LotParser_NoBids()
        {
            Assert.Empty(LotParser.Parse(TestFiles.Read("lot-3240-21.json")).Bids);
        }
    }
}
