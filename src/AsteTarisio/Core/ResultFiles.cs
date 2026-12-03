using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AsteTarisio.Core
{
    public static class ResultFiles
    {
        /// <summary>File name offered by «Salva testo…», e.g. "Tarisio 3240 - October 2026 London Fine Instruments &amp; Bows.txt".</summary>
        public static string SuggestedName(Catalog c, string extension = ".txt")
        {
            string sale = c.SaleId.ToString(CultureInfo.InvariantCulture);
            var invalid = Path.GetInvalidFileNameChars();
            string title = new string((c.Title ?? "").Where(ch => !invalid.Contains(ch)).ToArray());
            title = Regex.Replace(title, @"\s+", " ").Trim();
            return title.Length == 0 ? "Tarisio " + sale + extension : "Tarisio " + sale + " - " + title + extension;
        }
    }
}
