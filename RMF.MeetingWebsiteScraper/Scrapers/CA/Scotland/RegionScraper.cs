using HtmlAgilityPack;
using MihaZupan;
using PuppeteerSharp;
using RestSharp;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Utils;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.Scotland
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public async Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            // Launch headless browser.
            var browser = await Puppeteer.LaunchAsync(new LaunchOptions
            {
                ExecutablePath = FilePathHelper.GetHeadlessBrowserPath(),
                Headless = false,
                Args = new[] { "--start-maximized" }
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
                var response = await page.GoToAsync("https://cascotland.org.uk/blog/meetings/?tsml-day=1&tsml-attendance_option=in_person", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Let the page load.
                await Task.Delay(3000);

                // Store the HTML of the current page.
                var content = await page.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlAgilityPack.HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Search for all regions rows.
                var regionNames = htmlDoc.DocumentNode.SelectNodes(".//li[contains(@class,'region')]/a");

                // Close browser.
                await browser.CloseAsync();

                // Get regions. 
                var regions = new List<Region>();
                foreach(var regionName in regionNames)
                {
                    var name = regionName.InnerHtml.Split('<')[0];

                    var region = new Region()
                    {
                        Name = name,
                        Identifier = name.ToLower().Replace(" ", "-"),
                        IdentifierType = "Region",
                        Area = "UK",
                        Country = "Scotland"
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
            throw new NotImplementedException();
        }
    }
}
