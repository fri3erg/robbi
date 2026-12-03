using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    public class SiteCopy
    {
        public string Html { get; set; }

        /// <summary>Site paths ("/_next/static/css/….css", "/images/….svg") the copy needs saved next to it.</summary>
        public List<string> Assets { get; } = new List<string>();
    }

    public class CssCopy
    {
        public string Css { get; set; }
        public List<string> Assets { get; } = new List<string>();
    }

    /// <summary>
    /// A local copy of the site's catalog page for the "…_all.jpg" screenshot. The browser can't open tarisio.com
    /// itself (Cloudflare), so it opens this copy: the page already downloaded, without scripts or cookie banner,
    /// with the site's styles, fonts and logos saved in a mirror folder next to it. The lot pictures stay on
    /// images.tarisio.com, which serves browsers normally.
    /// </summary>
    public static class SitePage
    {
        private static readonly Regex Script = new Regex(@"<script\b[^>]*>.*?</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        private static readonly Regex Stylesheet = new Regex(@"href=""(/_next/static/css/[^""]+\.css)""");
        private static readonly Regex NextImage = new Regex(@"src=""/_next/image\?url=([^&""]+)[^""]*""");
        private static readonly Regex RootImage = new Regex(@"src=""(/images/[^""?]+)""");
        private static readonly Regex NextSrcSet = new Regex(@"\s(?:srcSet|imageSrcSet)=""[^""]*/_next/image[^""]*""");
        private static readonly Regex CssUrl = new Regex(@"url\((/[^)""'\s]+)\)");
        private static readonly Regex Plain = new Regex(@"^/(?:[A-Za-z0-9._-]+/)*[A-Za-z0-9._-]+$");

        private const string HideCookies =
            "<style>section[aria-label=\"Cookies\"]{display:none!important}</style>";

        public static SiteCopy MakeLocal(string html)
        {
            var copy = new SiteCopy();
            void Need(string path)
            {
                if (SafePath(path) != null && !copy.Assets.Contains(path)) copy.Assets.Add(path);
            }

            string h = Script.Replace(html ?? "", "");
            h = h.Replace(" loading=\"lazy\"", "");
            h = NextSrcSet.Replace(h, "");
            h = Stylesheet.Replace(h, m => { Need(m.Groups[1].Value); return "href=\"" + m.Groups[1].Value.Substring(1) + "\""; });
            h = NextImage.Replace(h, m =>
            {
                string path = WebUtility.UrlDecode(m.Groups[1].Value);
                if (SafePath(path) == null) return m.Value;
                Need(path);
                return "src=\"" + path.Substring(1) + "\"";
            });
            h = RootImage.Replace(h, m => { Need(m.Groups[1].Value); return "src=\"" + m.Groups[1].Value.Substring(1) + "\""; });
            int head = h.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
            h = head >= 0 ? h.Insert(head, HideCookies) : HideCookies + h;
            copy.Html = h;
            return copy;
        }

        /// <summary>Points the stylesheet's fonts at the mirror (it sits in _next/static/css/) and lists them.</summary>
        public static CssCopy LocalCss(string css)
        {
            var copy = new CssCopy();
            copy.Css = CssUrl.Replace(css ?? "", m =>
            {
                string path = m.Groups[1].Value;
                if (path.StartsWith("//", StringComparison.Ordinal) || SafePath(path) == null) return m.Value;
                if (!copy.Assets.Contains(path)) copy.Assets.Add(path);
                return "url(../../../" + path.Substring(1) + ")";
            });
            return copy;
        }

        /// <summary>
        /// "/images/t2-logo.svg" → "images\t2-logo.svg", the file's place inside the mirror folder; null for
        /// anything that isn't a plain site path (no "..", query, host or odd characters).
        /// </summary>
        public static string SafePath(string path)
        {
            if (string.IsNullOrEmpty(path) || !Plain.IsMatch(path)) return null;
            var parts = path.Substring(1).Split('/');
            if (parts.Any(p => p == "." || p == "..")) return null;
            return string.Join(Path.DirectorySeparatorChar.ToString(), parts);
        }
    }
}
