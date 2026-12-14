using HtmlAgilityPack;
using System.Collections.Generic;
using System.Net;
using RMF.MeetingWebsiteScraper.Models;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text;
using RestSharp;
using MihaZupan;
using System.Linq;
using System;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Utils;
using PuppeteerSharp;
using System.Threading;
using RMF.MeetingWebsiteScraper.WebServices;

namespace RMF.MeetingWebsiteScraper.Scrapers.NA.Ireland
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public async Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            var regions = new List<Region>();
            regions.AddRange(await Scrape("https://www.na-ireland.org/na-meetings/east/", cancellationToken));
            regions.AddRange(await Scrape("https://www.na-ireland.org/na-meetings/north/", cancellationToken));
            regions.AddRange(await Scrape("https://www.na-ireland.org/na-meetings/south/", cancellationToken));
            regions.AddRange(await Scrape("https://www.na-ireland.org/na-meetings/west/", cancellationToken));
            return regions;
        }

        public async Task<IEnumerable<Region>> Scrape(string url, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Launch headless browser.
            var browser = await Puppeteer.LaunchAsync(new LaunchOptions
            {
                ExecutablePath = FilePathHelper.GetHeadlessBrowserPath(),
                Headless = true,
                Timeout = 180000,

            });

            try
            {
                // Throw service unavailable if method is cancelled on timeout.
                if (cancellationToken.IsCancellationRequested)
                {
                    // Close browser.
                    await browser.CloseAsync();
                    throw new ServiceUnavailableException(HttpStatusCode.ServiceUnavailable);
                }

                // Create a new page and go to it.
                await using var page = await browser.NewPageAsync();

                var headers = new Dictionary<string, string>();
                headers.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/74.0.3729.131 Safari/537.36");
                headers.Add("upgrade-insecure-requests", "1");
                headers.Add("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3");
                headers.Add("accept-encoding", "gzip, deflate, br");
                headers.Add("accept-language", "en-US,en;q=0.9,en;q=0.8");

                await page.SetExtraHttpHeadersAsync(headers);

                var response = await page.GoToAsync(url, new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                // Let the page load.
                await Task.Delay(2000);

                // Store the HTML of the current page.
                var content = await page.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Close browser.
                await browser.CloseAsync();

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Search for county links.
                var countyLinks = htmlDoc.DocumentNode.SelectNodes(".//div[@class='entry-content']/ul/li/a");

                // Add regions to return list.
                var regions = new List<Region>();
                foreach (var countyLink in countyLinks)
                {
                    var regionName = countyLink.InnerText;
                    var country = GetCountry(regionName);

                    var region = new Region()
                    {
                        Name = regionName,
                        Identifier = countyLink.Attributes["href"].Value,
                        IdentifierType = "County",
                        Area = "UK",
                        Country = country
                    };
                    regions.Add(region);
                }
                regions = regions.OrderBy(r => r.Name).ToList();
                return regions;

            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                // Close browser.
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public override string GetCountry(string regionName)
        {
            if (regionName == "Antrim" ||
               regionName == "Armagh" ||
               regionName == "Down" ||
               regionName == "Derry" ||
               regionName == "Fermanagh" ||
               regionName == "Tyrone")
                return "Northern Ireland";

            if (regionName == "Dublin" ||
                regionName == "Carlow" ||
                regionName == "Cavan" ||
                regionName == "Kildare" ||
                regionName == "Laois" ||
                regionName == "Kilkenny" ||
                regionName == "Louth" ||
                regionName == "Monaghan" ||
                regionName == "Meath" ||
                regionName == "Westmeath" ||
                regionName == "Wicklow" ||
                regionName == "Wexford" ||
                regionName == "Offaly" ||
                regionName == "Donegal" ||
                regionName == "Cavan" ||
                regionName == "Monaghan" ||
                regionName == "Cork" ||
                regionName == "Clare" ||
                regionName == "Kerry" ||
                regionName == "Limerick" ||
                regionName == "Tipperary" ||
                regionName == "Waterford" ||
                regionName == "Galway" ||
                regionName == "Leitrim" ||
                regionName == "Longford" ||
                regionName == "Mayo" ||
                regionName == "Roscommon" ||
                regionName == "Sligo")
                return "Republic of Ireland";

            return null;
        }
    }
}
