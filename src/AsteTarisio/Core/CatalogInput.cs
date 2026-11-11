using System.Globalization;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    public static class CatalogInput
    {
        private static readonly Regex UrlPattern =
            new Regex(@"tarisio\.com/auctions/(?:catalog|lot)/(\d+)", RegexOptions.IgnoreCase);

        /// <summary>Accepts "3240", a catalog URL or a lot URL; returns the sale id.</summary>
        public static bool TryParseSaleId(string input, out int saleId)
        {
            saleId = 0;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string text = input.Trim();
            if (Regex.IsMatch(text, @"^\d+$"))
                return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out saleId);
            var m = UrlPattern.Match(text);
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out saleId);
        }

        public static string CatalogUrl(int saleId) =>
            "https://tarisio.com/auctions/catalog/" + saleId.ToString(CultureInfo.InvariantCulture);
    }
}
