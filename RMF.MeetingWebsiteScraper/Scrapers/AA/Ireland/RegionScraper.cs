using HtmlAgilityPack;
using System.Collections.Generic;
using RMF.MeetingWebsiteScraper.Models;
using System.Net.Http;
using System.Threading.Tasks;
using System.Globalization;
using RestSharp;
using MihaZupan;
using System.Net;
using System.Linq;
using System;
using RMF.MeetingWebsiteScraper.Exceptions;
using System.Threading;
using RMF.MeetingWebsiteScraper.WebServices;

namespace RMF.MeetingWebsiteScraper.Scrapers.AA.Ireland
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public async Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request HTML.
            var client = GetRestClient();
            var request = new RestRequest("https://www.alcoholicsanonymous.ie", Method.GET);
            var response = await client.ExecuteAsync(request, cancellationToken);
            TotalResponseSizeBytes += response.ContentLength;

            // Throw exception if response status code is not OK.
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ServiceUnavailableException(response.StatusCode);

            // Read into HtmlAgilityPack HtmlDocument.
            var htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(response.Content);

            // Search for select option items.
            var regionOptions = htmlDoc.DocumentNode.SelectNodes(".//select[@id='county_list']/option[not(@value='')]");

            // Add regions to return list.
            var regions = new List<Region>();
            foreach (var regionOption in regionOptions)
            {
                // Add area groups to regions.
                var area = "UK";
                var areaOrder = 0;
                var regionName = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(regionOption.InnerText.ToLower().Trim());
                var country = GetCountry(regionName);

                // Initialize area for grouping regions in data inserter.
                if (country == "Northern Ireland")
                    area = "Northern Ireland";
                else if (country == "Republic of Ireland")
                    area = "Republic of Ireland";

                // Set area order (AA GB region areas stop at 14=Glasgow).
                if (area == "Northern Ireland")
                    areaOrder = MeetingScraperBase.TotalAAUKAreas;
                else if (area == "Republic of Ireland")
                    areaOrder = MeetingScraperBase.TotalAAUKAreas + 1;

                if (regionName == "Unknown")
                    continue;

                var region = new Region()
                {
                    Name = regionName,
                    Identifier = regionOption.Attributes["value"].Value,
                    IdentifierType = "Region",
                    Area = area,
                    AreaOrder = areaOrder,
                    Country = country
                };
                regions.Add(region);

            }

            regions = regions.OrderBy(r => r.Name).ToList();

            return regions;
        }

        public override string GetCountry(string regionName)
        {
            if (regionName == "Antrim" ||
                regionName == "Armagh" ||
                regionName == "Derry" ||
                regionName == "Down" ||
                regionName == "Fermanagh" ||
                regionName == "Tyrone")
                return "Northern Ireland";

            if (regionName == "Carlow" ||
                regionName == "Cavan" ||
                regionName == "Clare" ||
                regionName == "Cork" ||
                regionName == "Donegal" ||
                regionName == "Dublin" ||
                regionName == "Galway" ||
                regionName == "Kerry" ||
                regionName == "Kildare" ||
                regionName == "Kilkenny" ||
                regionName == "Laois" ||
                regionName == "Leitrim" ||
                regionName == "Limerick" ||
                regionName == "Longford" ||
                regionName == "Louth" ||
                regionName == "Mayo" ||
                regionName == "Meath" ||
                regionName == "Monaghan" ||
                regionName == "Offaly" ||
                regionName == "Roscommon" ||
                regionName == "Sligo" ||
                regionName == "Tipperary" ||
                regionName == "Waterford" ||
                regionName == "Westmeath" ||
                regionName == "Wexford" ||
                regionName == "Wicklow")
                return "Republic of Ireland";

            return null;
        }
    }
}
