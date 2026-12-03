using System.Globalization;
using System.Linq;
using System.Text;

namespace AsteTarisio.Core
{
    /// <summary>
    /// A printable page of every lot in the sale, built from the catalog data (the site's own page can't be printed
    /// automatically and only holds the first lots until you scroll). The browser prints it to PDF from a local file.
    /// </summary>
    public static class PrintPage
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private const string Style = @"
@page { size: A4; margin: 12mm; }
body { font-family: Arial, Helvetica, sans-serif; color: #222; margin: 0; }
h1 { font-size: 22pt; margin: 0 0 4pt 0; }
.sub { color: #555; font-size: 10pt; margin-bottom: 4pt; }
.link { color: #555; font-size: 9pt; margin-bottom: 12pt; }
.grid { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 8pt; }
.lot { border: 1px solid #ddd; border-radius: 4px; padding: 6pt; break-inside: avoid; page-break-inside: avoid; }
.n { font-weight: bold; font-size: 11pt; margin-bottom: 4pt; }
.pic { height: 110pt; background: #f1efea; display: flex; align-items: center; justify-content: center; margin-bottom: 4pt; }
.pic img { max-width: 100%; max-height: 110pt; }
.d { color: #1d6b3a; font-size: 9.5pt; }
.l { color: #666; font-style: italic; font-size: 8.5pt; margin-top: 2pt; }
.e { color: #666; font-size: 8.5pt; margin-top: 4pt; }
.r { text-align: right; font-size: 10pt; margin-top: 4pt; border-top: 1px solid #eee; padding-top: 3pt; }
";

        public static string Build(Catalog c)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html>\n<html><head><meta charset=\"utf-8\"><title>").Append(Esc(c.Title)).Append("</title>\n<style>")
              .Append(Style).Append("</style></head>\n<body>\n");
            sb.Append("<h1>").Append(Esc(c.Title)).Append("</h1>\n");

            var sub = new StringBuilder(c.City ?? "");
            if (c.StartDate.HasValue && c.EndDate.HasValue)
                sub.Append(sub.Length > 0 ? " · " : "").Append(c.StartDate.Value.ToString("MMMM d", Inv)).Append(" – ").Append(c.EndDate.Value.ToString("MMMM d, yyyy", Inv));
            sub.Append(sub.Length > 0 ? " · " : "").Append(c.Lots.Count.ToString(Inv)).Append(" lots");
            sb.Append("<div class=\"sub\">").Append(Esc(sub.ToString())).Append("</div>\n");
            sb.Append("<div class=\"link\">").Append(Esc(c.Url)).Append("</div>\n");

            sb.Append("<div class=\"grid\">\n");
            foreach (var lot in c.Lots.OrderBy(l => l.Lot))
            {
                sb.Append("<div class=\"lot\">");
                sb.Append("<div class=\"n\">Lot ").Append(lot.Lot.ToString(Inv)).Append("</div>");
                string thumb = ImageUrls.Thumbnail(lot);
                sb.Append("<div class=\"pic\">");
                if (thumb != null) sb.Append("<img src=\"").Append(Esc(thumb)).Append("\" alt=\"\">");
                sb.Append("</div>");
                sb.Append("<div class=\"d\">").Append(Esc(lot.Desc)).Append("</div>");
                if (!string.IsNullOrEmpty(lot.Label)) sb.Append("<div class=\"l\">").Append(Esc(lot.Label)).Append("</div>");
                if (lot.LowEst.HasValue && lot.HighEst.HasValue && !lot.Withdrawn)
                    sb.Append("<div class=\"e\">Estimate: ").Append(Esc(Price(c, lot.LowEst.Value))).Append(" – ").Append(Esc(Price(c, lot.HighEst.Value))).Append("</div>");
                sb.Append("<div class=\"r\">").Append(Esc(Result(c, lot))).Append("</div>");
                sb.Append("</div>\n");
            }
            sb.Append("</div>\n</body></html>\n");
            return sb.ToString();
        }

        private static string Result(Catalog c, CatalogLot lot)
        {
            if (lot.Withdrawn) return "Withdrawn";
            if (lot.Hammer.HasValue) return "Sold for: " + Price(c, lot.Hammer.Value + (lot.BuyerPremium ?? 0));
            if (c.IsActive && lot.CurBid.HasValue && lot.BidCount > 0) return "Current bid: " + Price(c, lot.CurBid.Value);
            if (lot.Unsold || !c.IsActive) return "Unsold";
            return lot.OpeningBid.HasValue ? "Opening bid: " + Price(c, lot.OpeningBid.Value) : "";
        }

        private static string Price(Catalog c, double amount) => WikiFormatter.FormatPrice(c.CurrencySymbol ?? "", amount);

        private static string Esc(string s) =>
            (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }
}
