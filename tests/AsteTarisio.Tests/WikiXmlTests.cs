using System;
using System.Linq;
using System.Xml.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class WikiXmlTests
    {
        private static readonly XNamespace Mw = "http://www.mediawiki.org/xml/export-0.3/";
        private static readonly DateTime When = new DateTime(2026, 12, 3, 18, 5, 9);

        private static Catalog Main() => new Catalog
        {
            SaleId = 3240, SaleName = "October 2026", City = "London", Title = "October 2026 London Fine Instruments & Bows",
            Lots = { new CatalogLot { Lot = 1 } },
        };

        [Fact]
        public void Build_IsAMediaWikiExportWithTheTextAsMainPage()
        {
            string text = "=====e2026OctLondon=====\n*1 A <b> & \"c\" €3,250\n[[Category:Ref]]\n";
            string xml = WikiXml.Build(Main(), text, When);

            Assert.StartsWith("<mediawiki xmlns=\"http://www.mediawiki.org/xml/export-0.3/\"", xml);
            Assert.Contains("<sitename>StradPad</sitename>", xml);
            Assert.Contains("\r\n", xml);
            Assert.DoesNotContain("\n", xml.Replace("\r\n", ""));

            var doc = XDocument.Parse(xml);
            var pages = doc.Root.Elements(Mw + "page").ToList();
            var main = pages[0];
            Assert.Equal("Tarisio/Tarisio/2026/OctLon", (string)main.Element(Mw + "title"));
            Assert.Equal("1", (string)main.Element(Mw + "id"));
            var rev = main.Element(Mw + "revision");
            Assert.Equal("2026-12-03T18:05:09", (string)rev.Element(Mw + "timestamp"));
            Assert.Equal("SP-BiblioBot", (string)rev.Element(Mw + "contributor").Element(Mw + "ip"));
            // XML readers turn the file's \r\n back into \n.
            Assert.Equal("\n" + text, (string)rev.Element(Mw + "text"));
            Assert.Contains("A &lt;b&gt; &amp; \"c\" €3,250", xml);
        }

        [Fact]
        public void Build_AddsCategoryPagesExceptRef()
        {
            var doc = XDocument.Parse(WikiXml.Build(Main(), "x", When));
            var pages = doc.Root.Elements(Mw + "page").Skip(1).ToList();
            Assert.Equal(new[] { "Category:Auction catalogues", "Category:Ref about Internet Auctions", "Category:Tarisio catalogues" },
                pages.Select(p => (string)p.Element(Mw + "title")).ToArray());
            Assert.Equal(new[] { "2", "3", "4" }, pages.Select(p => (string)p.Element(Mw + "id")).ToArray());
            var rev = pages[1].Element(Mw + "revision");
            Assert.Equal("Filling article Category:Ref about Internet Auctions if necessary", (string)rev.Element(Mw + "comment"));
            Assert.Equal("{{PagenamePF}}\nAvailable Literature on Internet Auctions:\n", (string)rev.Element(Mw + "text"));
        }

        [Fact]
        public void Build_T2_UsesT2PathAndCategory()
        {
            var c = Main();
            c.IsT2 = true;
            c.SaleName = "November 2026";
            c.City = "Berlin";
            var doc = XDocument.Parse(WikiXml.Build(c, "x", When));
            var titles = doc.Root.Elements(Mw + "page").Select(p => (string)p.Element(Mw + "title")).ToArray();
            Assert.Equal("Tarisio/Tarisio/2026/NovT2", titles[0]);
            Assert.Equal("Category:T2 catalogues", titles.Last());
        }

        [Fact]
        public void SuggestedName_IsTheTextNameWithXml()
        {
            var c = new Catalog { SaleId = 3240, Title = "October 2026 London Fine Instruments & Bows" };
            Assert.Equal("Tarisio 3240 - October 2026 London Fine Instruments & Bows.xml", ResultFiles.SuggestedName(c, ".xml"));
        }
    }
}
