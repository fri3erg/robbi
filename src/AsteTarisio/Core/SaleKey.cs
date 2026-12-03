using System;
using System.Collections.Generic;
using System.Globalization;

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

        /// <summary>"Tarisio/Tarisio/2026/MayBer", "Tarisio/T2/2026/NovBer".</summary>
        public string WikiPage { get; private set; } = "";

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
            key.WikiPage = "Tarisio/" + (c.IsT2 ? "T2" : "Tarisio") + "/" + key.Year + "/" + key.Month + city3;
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
