using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AsteTarisio.Core
{
    /// <summary>
    /// The pieces Rob's wiki names a sale by: "e2026MayBerlin", "Tarisio/Tarisio/2026/MayBer", "tarisio_may_2026_berlin".
    /// Year and month come from the sale's name ("May 2026"), or from its dates when the name doesn't parse.
    /// </summary>
    public class SaleKey
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>"2026".</summary>
        public string Year { get; private set; } = "";

        /// <summary>"May", "Oct".</summary>
        public string Month { get; private set; } = "";

        /// <summary>"may", "october".</summary>
        public string MonthLongLower { get; private set; } = "";

        /// <summary>"Berlin", "NewYork".</summary>
        public string CityJoined { get; private set; } = "";

        /// <summary>"Tarisio/Tarisio/2026/MayBer"; T2 sales "Tarisio/Tarisio/2026/DecT2".</summary>
        public string WikiPage { get; private set; } = "";

        /// <summary>"e2026MayBerlin"; T2 sales "e2026DecT2NY", "e2026NovT2Berlin".</summary>
        public string Heading { get; private set; } = "";

        /// <summary>"New York" → "NY" (initials of a city of several words), "Berlin" → "Berlin".</summary>
        private static string CityShort(string city)
        {
            var words = (city ?? "").Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1 ? string.Concat(words.Select(w => char.ToUpperInvariant(w[0]))) : string.Concat(words);
        }

        public static SaleKey For(Catalog c)
        {
            var key = new SaleKey();
            DateTime? month = null;
            if (DateTime.TryParseExact((c.SaleName ?? "").Trim(), "MMMM yyyy", Inv, DateTimeStyles.None, out DateTime named)) month = named;
            else month = c.EndDate ?? c.StartDate;
            if (month.HasValue)
            {
                key.Year = month.Value.Year.ToString(Inv);
                key.Month = month.Value.ToString("MMM", Inv);
                key.MonthLongLower = month.Value.ToString("MMMM", Inv).ToLowerInvariant();
            }
            key.CityJoined = (c.City ?? "").Replace(" ", "");
            string city3 = key.CityJoined.Length > 3 ? key.CityJoined.Substring(0, 3) : key.CityJoined;
            key.WikiPage = "Tarisio/Tarisio/" + key.Year + "/" + key.Month + (c.IsT2 ? "T2" : city3);
            key.Heading = "e" + key.Year + key.Month + (c.IsT2 ? "T2" + CityShort(c.City) : key.CityJoined);
            return key;
        }

        /// <summary>The categories at the end of every sale page, in order.</summary>
        public static IList<string> Categories(Catalog c) => new[]
        {
            "Ref",
            "Auction_catalogues",
            "Ref about Internet Auctions",
            c.IsT2 ? "T2_catalogues" : "Tarisio_catalogues",
        };
    }
}
