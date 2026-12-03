using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    /// <summary>Reads the lot list out of a Tarisio catalog page (Next.js streamed payload).</summary>
    public static class CatalogParser
    {
        private static readonly Regex FlightChunk =
            new Regex(@"self\.__next_f\.push\(\[1,""(.*?)""\]\)</script>", RegexOptions.Singleline);

        private static readonly Regex TitleTag =
            new Regex(@"<title>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

        public static string DecodeFlight(string html)
        {
            var sb = new StringBuilder();
            foreach (Match m in FlightChunk.Matches(html))
                sb.Append((string)Json.Parse("\"" + m.Groups[1].Value + "\""));
            return sb.ToString();
        }

        public static Catalog Parse(string html)
        {
            string flight = DecodeFlight(html);

            int lotsAt = flight.IndexOf("\"lots\":[{\"lot\":", StringComparison.Ordinal);
            if (lotsAt < 0) throw new FormatException("No lots found in catalog page");
            var lots = (List<object>)Json.ParseAt(flight, flight.IndexOf('[', lotsAt), out _);

            Dictionary<string, object> sale = null;
            int saleAt = flight.IndexOf("\"sale\":{\"saleId\":", StringComparison.Ordinal);
            if (saleAt >= 0) sale = (Dictionary<string, object>)Json.ParseAt(flight, flight.IndexOf('{', saleAt), out _);

            var catalog = new Catalog
            {
                SaleId = sale.Int("saleId") ?? 0,
                PageHtml = html,
                Title = TitleFrom(html),
                CurrencySymbol = Rsc(sale.Str("currencySymbol")) ?? SymbolFor(lots.FirstOrDefault().Str("currency")),
                IsActive = sale.Str("state") == "active",
                IsT2 = sale.Str("type") == "t2",
                SaleName = NonEmpty(Rsc(sale.Str("name"))),
                City = NonEmpty(Rsc(sale.Str("city"))),
                StartDate = SaleDate(sale.Str("startDate")),
                EndDate = SaleDate(sale.Str("endDate")),
                CatalogPdf = CatalogInput.TrustedSiteUrl(NonEmpty(Rsc(sale.Str("catalogPdf")))),
                AddendaPdf = CatalogInput.TrustedSiteUrl(NonEmpty(Rsc(sale.Str("addendaPdf")))),
            };
            foreach (var l in lots)
            {
                bool hideEst = l.Bool("hideEst");
                var thumb = l.Obj("thumbs").Obj("main");
                catalog.Lots.Add(new CatalogLot
                {
                    Label = NonEmpty(Rsc(l.Str("label"))),
                    LowEst = hideEst ? null : l.Dbl("lowEst"),
                    HighEst = hideEst ? null : l.Dbl("highEst"),
                    ThumbPart = NonEmpty(Rsc(thumb.Str("part"))),
                    ThumbSrc = NonEmpty(Rsc(thumb.Str("full"))),
                    ThumbBbox = Bbox(thumb.Str("bbox")),
                    Lot = l.Int("lot") ?? 0,
                    Id = l.Int("id") ?? 0,
                    Desc = Rsc(l.Str("desc")) ?? "",
                    BidCount = l.Int("bidCount") ?? 0,
                    Hammer = l.Dbl("hammer"),
                    BuyerPremium = l.Dbl("buyerPremium"),
                    CurBid = l.Dbl("curBid"),
                    OpeningBid = l.Dbl("openingBid"),
                    Unsold = l.Bool("unsold"),
                    Withdrawn = l.Bool("withdrawn"),
                    NPhotos = l.Int("nPhotos") ?? 0,
                });
            }
            catalog.Lots.Sort((a, b) => a.Lot.CompareTo(b.Lot));
            return catalog;
        }

        /// <summary>"Tarisio - October 2026 - London - Fine Instruments &amp; Bows" → "October 2026 London Fine Instruments &amp; Bows".</summary>
        private static string TitleFrom(string html)
        {
            var m = TitleTag.Match(html);
            if (!m.Success) return "";
            string title = WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
            var parts = title.Split(new[] { " - " }, StringSplitOptions.None).ToList();
            // Main sales: "Tarisio - October 2026 - London - …"; T2 sales: "T2 - November 2026 - Berlin - Tarisio".
            if (parts.Count > 1 && parts[0].Trim() == "Tarisio") parts.RemoveAt(0);
            else if (parts.Count > 1 && parts[parts.Count - 1].Trim() == "Tarisio") parts.RemoveAt(parts.Count - 1);
            return string.Join(" ", parts.Select(p => p.Trim()));
        }

        /// <summary>
        /// React's streamed payload escapes strings that start with "$" by doubling it ("$" arrives as "$$");
        /// a single leading "$" marks an internal reference such as "$undefined".
        /// </summary>
        private static string Rsc(string value)
        {
            if (value == null || !value.StartsWith("$", StringComparison.Ordinal)) return value;
            return value.StartsWith("$$", StringComparison.Ordinal) ? value.Substring(1) : null;
        }

        private static string NonEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        /// <summary>"2026-10-15 11:00:00" → that date; null when missing or malformed.</summary>
        private static DateTime? SaleDate(string s) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out DateTime d) ? d : (DateTime?)null;

        /// <summary>"0,0,2480,3439" → {0,0,2480,3439}; null unless four integers.</summary>
        private static int[] Bbox(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var parts = s.Split(',');
            if (parts.Length != 4) return null;
            var result = new int[4];
            for (int i = 0; i < 4; i++)
                if (!int.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out result[i]))
                    return null;
            return result;
        }

        private static string SymbolFor(string currency)
        {
            switch (currency)
            {
                case "EUR": return "€";
                case "GBP": return "£";
                case "USD": return "$";
                default: return currency ?? "";
            }
        }
    }
}
