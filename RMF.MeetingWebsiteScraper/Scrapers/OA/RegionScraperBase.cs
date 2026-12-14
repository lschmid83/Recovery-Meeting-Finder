using Newtonsoft.Json;
using RestSharp;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.OA
{
    public abstract class RegionScraperBase : Scrapers.RegionScraperBase
    {
        public RegionScraperBase(IProxy proxy) : base(proxy)
        {
         }

        public async Task<IEnumerable<Region>> Scrape(string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request API method.
            var client = GetRestClient();
            var request = new RestRequest("https://oa.org/wp/wp-admin/admin-ajax.php", Method.POST)
            {
                AlwaysMultipartFormData = true
            };
            request.AddParameter("action", "get_locales");
            request.AddParameter("country", country);
            request.AddParameter("locale", "cities");
            var response = await client.ExecuteAsync(request, cancellationToken);
            TotalResponseSizeBytes += response.ContentLength;

            // Throw exception if response status code is not OK.
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ServiceUnavailableException(response.StatusCode);

            var cities = JsonConvert.DeserializeObject<RegionJson>(response.Content);

            // Add cities to return list.
            var regions = new List<Region>();

            var identifier = 0;
            string countryName = string.Empty;

            foreach (var city in cities.locales)
            {
                // Handle Northern Ireland
                if (country == "Ireland")
                {
                    if (city.locale == "Belfast" || city.locale == "Derry")
                        countryName = "Northern Ireland";
                    else
                        countryName = "Republic of Ireland";
                }

                if (city.locale == "Select a City")
                    continue;

                regions.Add(new Region()
                {
                    Name = city.locale,
                    Identifier = city.key,
                    IdentifierType = "City",
                    Area = "UK",
                    Country = country == "Ireland" ? countryName : country
                });
                identifier++;
            }
            return regions.OrderBy(x => x.Name);
        }
    }
}
