using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    /// <summary>
    /// Produces Rob's wiki text in the exact format of the old Java program
    /// (net.robi.Instrument.toString / Result.toString).
    /// </summary>
    public static class WikiFormatter
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Port of Apache commons WordUtils.capitalizeFully (whitespace delimiters).</summary>
        public static string CapitalizeFully(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var chars = s.ToLowerInvariant().ToCharArray();
            bool capitalizeNext = true;
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsWhiteSpace(chars[i])) { capitalizeNext = true; continue; }
                if (capitalizeNext) { chars[i] = char.ToUpperInvariant(chars[i]); capitalizeNext = false; }
            }
            return new string(chars);
        }

        /// <summary>Upper case like the old site's descriptions, keeping "c. 1850" and "20th" lower case.</summary>
        public static string UpperDescription(string desc)
        {
            string up = (desc ?? "").ToUpperInvariant();
            up = Regex.Replace(up, @"\bC\. (?=\d)", "c. ");
            up = Regex.Replace(up, @"(?<=\d)(ST|ND|RD|TH)\b", m => m.Value.ToLowerInvariant());
            return up;
        }

        /// <summary>Exact port of Instrument.getElaboratedDescription(): wraps the maker in [[ ]].</summary>
        public static string ElaborateDescription(string d)
        {
            string lower = d.ToLowerInvariant();
            int byIndex = lower.IndexOf("by ", StringComparison.Ordinal) + 3;
            int pass = 3;
            if (byIndex < pass)
            {
                byIndex = lower.IndexOf("made for ", StringComparison.Ordinal) + 9;
                pass = 9;
            }
            if (byIndex <= pass) return d;

            int end = lower.IndexOf(",", byIndex, StringComparison.Ordinal);
            if (end <= 0)
            {
                end = lower.IndexOf("for", byIndex, StringComparison.Ordinal) - 1;
                // The old code tested "<= 0"; "< byIndex" also skips a name that starts with "For" (e.g. Forster),
                // which made the old program crash. Every other case behaves exactly as before.
                if (end < byIndex)
                {
                    end = lower.IndexOf("(unsold", byIndex, StringComparison.Ordinal) - 1;
                    if (end < byIndex) end = d.Length;
                }
            }
            string name = d.Substring(byIndex, end - byIndex);
            return d.Substring(0, byIndex) + "[[" + CapitalizeFully(name) + "]]" + d.Substring(end);
        }

        public static string LotDescription(CatalogLot lot) =>
            ElaborateDescription(UpperDescription(lot.Desc) + (lot.Unsold ? " (Unsold Lots)" : ""));

        public static string FormatPrice(string symbol, double amount) => symbol + amount.ToString("#,0", Inv);

        public static string FormatBidDate(DateTime d) => d.ToString("MMM d HH:mm", Inv);

        public static string FormatLot(CatalogLot lot, LotDetail detail, string symbol)
        {
            var sb = new StringBuilder();
            if (lot.Withdrawn)
            {
                sb.Append('*').Append(lot.Lot.ToString(Inv)).Append(" WITHDRAWN\t").Append(lot.BidCount.ToString(Inv)).Append("\t\t\n<br>\n");
                return sb.ToString();
            }

            string price, premium;
            if (lot.Hammer.HasValue)
            {
                price = FormatPrice(symbol, lot.Hammer.Value);
                premium = FormatPrice(symbol, lot.Hammer.Value + (lot.BuyerPremium ?? 0));
            }
            else
            {
                double? shown = lot.CurBid ?? lot.OpeningBid;
                price = shown.HasValue ? FormatPrice(symbol, shown.Value) : "";
                premium = "-";
            }

            sb.Append('*').Append(lot.Lot.ToString(Inv)).Append(' ').Append(LotDescription(lot))
              .Append('\t').Append(lot.BidCount.ToString(Inv))
              .Append('\t').Append(price)
              .Append('\t').Append(premium).Append('\n');

            if (detail != null && detail.Photos.Count > 0)
            {
                sb.Append(detail.Id.ToString(Inv)).Append('\t');
                // The old photo addresses (tarisio.com/photos/…/file name) are gone: write each photo's
                // images.tarisio.com path without the domain, or the file name if the link can't be computed.
                foreach (var p in detail.Photos) sb.Append(ImageUrls.PathForPhoto(detail.Id, p) ?? p.Filename).Append(';');
            }
            sb.Append("<br>");

            if (detail != null && detail.Bids.Count > 0)
            {
                sb.Append("\n{{Hidden|\nBID HISTORY:|\n<pre>\nDate & Time\tBidder ID\tAmount\n");
                foreach (var b in detail.Bids)
                    sb.Append(FormatBidDate(b.Date)).Append('\t').Append(b.Bidder).Append('\t').Append(FormatPrice(symbol, b.Amount)).Append('\n');
                sb.Append("</pre>\n}}\n");
            }
            sb.Append('\n');
            return sb.ToString();
        }

        /// <summary>The old "allret" file: one line per photo with its full 1920 px link.</summary>
        public static string FormatAllret(Catalog catalog, IDictionary<int, LotDetail> details)
        {
            var sb = new StringBuilder();
            foreach (var lot in catalog.Lots.OrderBy(l => l.Lot))
            {
                if (lot.Withdrawn || !details.TryGetValue(lot.Lot, out LotDetail detail)) continue;
                string desc = LotDescription(lot);
                foreach (var p in detail.Photos)
                    sb.Append(desc).Append(" - ").Append(catalog.Title).Append(": ").Append(ImageUrls.ForPhoto(detail.Id, p)).Append('\n');
            }
            return sb.ToString();
        }

        public static string FormatResult(Catalog catalog, IDictionary<int, LotDetail> details)
        {
            var sb = new StringBuilder();
            sb.Append(catalog.Title).Append('\n').Append(catalog.Url).Append('\n');
            foreach (var lot in catalog.Lots.OrderBy(l => l.Lot))
            {
                details.TryGetValue(lot.Lot, out LotDetail detail);
                sb.Append(FormatLot(lot, detail, catalog.CurrencySymbol));
            }
            return sb.ToString();
        }
    }
}
