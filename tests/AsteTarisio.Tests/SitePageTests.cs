using System.Linq;
using AsteTarisio.Core;
using Xunit;

namespace AsteTarisio.Tests
{
    public class SitePageTests
    {
        [Fact]
        public void MakeLocal_PointsTheCatalogPageAtLocalCopies()
        {
            var copy = SitePage.MakeLocal(TestFiles.Read("catalog-3247-t2.html"));

            Assert.DoesNotContain("<script", copy.Html);
            Assert.DoesNotContain(" loading=\"lazy\"", copy.Html);
            Assert.Contains("href=\"_next/static/css/1560c286120ecf3c.css\"", copy.Html);
            Assert.DoesNotContain("href=\"/_next/static/css/", copy.Html);
            Assert.Contains("src=\"images/t2-logo.svg\"", copy.Html);
            Assert.Contains("src=\"images/homepage/logo-dark.png\"", copy.Html);
            Assert.DoesNotContain("src=\"/_next/image", copy.Html);
            Assert.Contains("section[aria-label=\"Cookies\"]", copy.Html);
            // The lot pictures stay on images.tarisio.com, which the browser may load.
            Assert.Contains("src=\"https://images.tarisio.com/129/129534/photo-452731-1920-462d4a8b.jpg\"", copy.Html);

            Assert.Contains("/_next/static/css/1560c286120ecf3c.css", copy.Assets);
            Assert.Contains("/images/t2-logo.svg", copy.Assets);
            Assert.Contains("/images/homepage/logo-dark.png", copy.Assets);
            Assert.Equal(copy.Assets.Count, copy.Assets.Distinct().Count());
            Assert.All(copy.Assets, a => Assert.NotNull(SitePage.SafePath(a)));
        }

        [Fact]
        public void LocalCss_PointsFontsAtTheCopyAndListsThem()
        {
            var css = SitePage.LocalCss(
                "@font-face{src:url(/_next/static/media/a-s.p.woff2) format(\"woff2\")}" +
                ".x{background:url(data:image/png;base64,AAA)}.y{background:url(https://cdn.example/z.png)}" +
                "@font-face{src:url(/_next/static/media/a-s.p.woff2)}");
            Assert.Contains("url(../../../_next/static/media/a-s.p.woff2)", css.Css);
            Assert.Contains("url(data:image/png;base64,AAA)", css.Css);
            Assert.Contains("url(https://cdn.example/z.png)", css.Css);
            Assert.Equal(new[] { "/_next/static/media/a-s.p.woff2" }, css.Assets.ToArray());
        }

        [Theory]
        [InlineData("/_next/static/css/1560c286120ecf3c.css", @"_next\static\css\1560c286120ecf3c.css")]
        [InlineData("/images/t2-logo.svg", @"images\t2-logo.svg")]
        [InlineData("/../windows/win.ini", null)]
        [InlineData("/images/a?b=1", null)]
        [InlineData("images/no-leading-slash.svg", null)]
        [InlineData("//evil.example/x.css", null)]
        [InlineData("/", null)]
        public void SafePath_OnlyPlainSitePaths(string path, string expected)
        {
            Assert.Equal(expected, SitePage.SafePath(path));
        }
    }
}
