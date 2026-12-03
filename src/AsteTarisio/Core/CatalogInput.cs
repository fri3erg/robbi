using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    public static class CatalogInput
    {
        private static readonly Regex UrlPattern =
            new Regex(@"tarisio\.com/auctions/(?:catalog|lot)(-t2)?/(\d+)", RegexOptions.IgnoreCase);

        /// <summary>Accepts "3240", a catalog URL or a lot URL; returns the sale id.</summary>
        public static bool TryParseSaleId(string input, out int saleId) => TryParse(input, out saleId, out _);

        /// <summary>
        /// Like <see cref="TryParseSaleId"/>, and also tells whether the URL is a T2 sale (catalog-t2, lot-t2).
        /// isT2 is null when only the number was given.
        /// </summary>
        public static bool TryParse(string input, out int saleId, out bool? isT2)
        {
            saleId = 0;
            isT2 = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string text = input.Trim();
            if (Regex.IsMatch(text, @"^\d+$"))
                return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out saleId);
            var m = UrlPattern.Match(text);
            if (!m.Success || !int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out saleId)) return false;
            isT2 = m.Groups[1].Success;
            return true;
        }

        /// <summary>
        /// The URL when it is https on tarisio.com or one of its subdomains (images.tarisio.com), else null.
        /// Addresses read from page data go through this before anything is downloaded.
        /// </summary>
        public static string TrustedSiteUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return null;
            if (uri.Scheme != Uri.UriSchemeHttps) return null;
            string host = uri.Host.ToLowerInvariant();
            return host == "tarisio.com" || host.EndsWith(".tarisio.com", StringComparison.Ordinal) ? url : null;
        }

        /// <summary>Main sales live at /auctions/catalog/N, T2 sales at /auctions/catalog-t2/N.</summary>
        public static string CatalogUrl(int saleId, bool isT2) =>
            "https://tarisio.com/auctions/catalog" + (isT2 ? "-t2/" : "/") + saleId.ToString(CultureInfo.InvariantCulture);
    }
}
