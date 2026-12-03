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
                // The old photo addresses (tarisio.com/photos/…/file name) are gone. The line now holds the
                // images.tarisio.com folder once, then each photo's name: "131890\t131/131890/ photo-…jpg;photo-…jpg;".
                // A photo whose link can't be computed keeps its file name; with no link at all the folder is left out.
                sb.Append(detail.Id.ToString(Inv)).Append('\t');
                var names = detail.Photos.Select(p => ImageUrls.NameForPhoto(detail.Id, p)).ToList();
                if (names.Any(n => n != null)) sb.Append(ImageUrls.Folder(detail.Id)).Append(' ');
                for (int i = 0; i < names.Count; i++) sb.Append(names[i] ?? detail.Photos[i].Filename).Append(';');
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
            sb.Append(FormatHeader(catalog));
            foreach (var lot in catalog.Lots.OrderBy(l => l.Lot))
            {
                details.TryGetValue(lot.Lot, out LotDetail detail);
                sb.Append(FormatLot(lot, detail, catalog.CurrencySymbol));
            }
            sb.Append(FormatFooter(catalog));
            return sb.ToString();
        }

        /// <summary>
        /// The block Rob used to write by hand above the lots: section heading, sale summary with the link to the
        /// lots page, the site's PDFs, the {{L|RL|pdf}} marker, the cover picture and joined PDF, then title and link.
        /// </summary>
        public static string FormatHeader(Catalog c)
        {
            var key = SaleKey.For(c);
            var names = CatalogDocs.Names(c);
            var sb = new StringBuilder();
            sb.Append("=====e").Append(key.Year).Append(key.Month).Append(key.CityJoined).Append(c.IsT2 ? "T2" : "").Append("=====\n");
            sb.Append(c.Url).Append("\n\n");

            sb.Append(c.City ?? "").Append(' ').Append(key.Year);
            if (c.StartDate.HasValue && c.EndDate.HasValue)
                sb.Append(" (").Append(ShortDate(c.StartDate.Value)).Append(" - ").Append(ShortDate(c.EndDate.Value)).Append(')');
            sb.Append(": \"").Append(c.Title).Append("\".  [[").Append(key.WikiPage).Append("|Lots ");
            if (c.Lots.Count > 0) sb.Append(c.Lots.Min(l => l.Lot).ToString(Inv)).Append(" to ").Append(c.Lots.Max(l => l.Lot).ToString(Inv));
            sb.Append("]].\n");

            sb.Append("Retrieved PDFs:");
            foreach (var pdf in new[] { names.CatalogPdf, names.AddendaPdf }.Where(n => n != null))
                sb.Append(" [[Image:").Append(pdf).Append("]]");
            sb.Append(" <BR>\n");

            sb.Append("Sale ").Append(c.SaleId.ToString(Inv));
            if (c.StartDate.HasValue && c.EndDate.HasValue)
                sb.Append(" - ").Append(LongDate(c.StartDate.Value)).Append(" - ").Append(LongDate(c.EndDate.Value));
            sb.Append(':');
            foreach (var url in new[] { c.CatalogPdf, c.AddendaPdf }.Where(u => u != null))
                sb.Append(' ').Append(url);
            sb.Append("\n\n");

            sb.Append("{{L|RL|pdf}}\n\n");
            sb.Append("[[Image:").Append(names.CoverJpg).Append("|||38px|]] [[Media:").Append(names.AllPdf).Append("]]\n\n");
            sb.Append(c.Title).Append('\n').Append(c.Url).Append('\n');
            return sb.ToString();
        }

        /// <summary>The fixed categories at the end of the page, plus the Tarisio or T2 catalogue one.</summary>
        public static string FormatFooter(Catalog c) =>
            string.Concat(SaleKey.Categories(c).Select(cat => "[[Category:" + cat + "]]\n"));

        /// <summary>"APR 28".</summary>
        private static string ShortDate(DateTime d) => d.ToString("MMM d", Inv).ToUpperInvariant();

        /// <summary>"April 28".</summary>
        private static string LongDate(DateTime d) => d.ToString("MMMM d", Inv);
    }
}
