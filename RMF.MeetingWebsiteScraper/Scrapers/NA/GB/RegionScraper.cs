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
using PuppeteerSharp;
using RMF.MeetingWebsiteScraper.Utils;
using System.Threading;
using RMF.MeetingWebsiteScraper.WebServices;

namespace RMF.MeetingWebsiteScraper.Scrapers.NA.GB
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
                Headless = true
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
                await page.SetUserAgentAsync("Mozilla/5.0 (Windows NT 5.1; rv:5.0) Gecko/20100101 Firefox/5.0");
                var response = await page.GoToAsync("https://meetings.ukna.org/meeting/search", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                // Let the page load.
                await Task.Delay(1000);

                // Store the HTML of the current page.
                var content = await page.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Close browser.
                await browser.CloseAsync();

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK && response.Status != HttpStatusCode.Forbidden)
                    throw new ServiceUnavailableException(response.Status);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Search for select element by id -> search for option elements which don't have the value 'All'
                var regionOptions = htmlDoc.DocumentNode.SelectNodes(".//select[@id='edit-county']/option[not(@value='All')]");

                // Add regions to return list.
                var regions = new List<Region>();
                foreach (var regionOption in regionOptions)
                {
                    var name = WebUtility.HtmlDecode(regionOption.InnerHtml);

                    if (name.Contains("---")) // Skip headings.
                        continue;

                    if (name.Contains("Gibraltar"))
                        continue;

                    var region = new Region()
                    {
                        Name = name,
                        Identifier = regionOption.Attributes["value"].Value,
                        IdentifierType = "County",
                        Area = "UK"
                    };
                    region.Country = GetCountry(region.Name);
                    regions.Add(region);
                }

                // Close browser.
                await browser.CloseAsync();
                return regions.OrderBy(x => x.Name);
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
            if (regionName == "Bedfordshire" ||
                regionName == "Berkshire" ||
                regionName == "Buckinghamshire" ||
                regionName == "Cambridgeshire" ||
                regionName == "Cheshire" ||
                regionName == "Cornwall" ||
                regionName == "Cumbria" ||
                regionName == "Derbyshire" ||
                regionName == "Devon" ||
                regionName == "Dorset" ||
                regionName == "Durham" ||
                regionName == "East Riding of Yorkshire" ||
                regionName == "Essex" ||
                regionName == "Gloucestershire" ||
                regionName == "Greater London" ||
                regionName == "Greater Manchester" ||
                regionName == "Hampshire" ||
                regionName == "Herefordshire" ||
                regionName == "Hertfordshire" ||
                regionName == "Isle of Wight" ||
                regionName == "Kent" ||
                regionName == "Lancashire" ||
                regionName == "Leicestershire" ||
                regionName == "Lincolnshire" ||
                regionName == "Merseyside" ||
                regionName == "Norfolk" ||
                regionName == "North Yorkshire" ||
                regionName == "Northamptonshire" ||
                regionName == "Northumberland" ||
                regionName == "Nottinghamshire" ||
                regionName == "Oxfordshire" ||
                regionName == "Rutland" ||
                regionName == "Shropshire" ||
                regionName == "Somerset" ||
                regionName == "South Yorkshire" ||
                regionName == "Staffordshire" ||
                regionName == "Suffolk" ||
                regionName == "Surrey" ||
                regionName == "Sussex" ||
                regionName == "Tyne and Wear" ||
                regionName == "Warwickshire" ||
                regionName == "West Midlands" ||
                regionName == "West Yorkshire" ||
                regionName == "Wiltshire" ||
                regionName == "Worcestershire" ||
                regionName == "Isle of Man" ||
                regionName == "Jersey")
                return "England";

            if (regionName == "Aberdeenshire" ||
                regionName == "Angus" ||
                regionName == "Argyll and Bute" ||
                regionName == "Ayrshire and Arran" ||
                regionName == "Banffshire" ||
                regionName == "Berwickshire" ||
                regionName == "Caithness" ||
                regionName == "Clackmannanshire" ||
                regionName == "Dumfriesshire" ||
                regionName == "Dunbartonshire" ||
                regionName == "East Lothian" ||
                regionName == "Fife" ||
                regionName == "Inverness-shire" ||
                regionName == "Kincardineshire" ||
                regionName == "Kinross-shire" ||
                regionName == "Kirkcudbrightshire" ||
                regionName == "Lanarkshire" ||
                regionName == "Midlothian" ||
                regionName == "Moray" ||
                regionName == "Nairnshire" ||
                regionName == "Orkney Islands" ||
                regionName == "Peeblesshire" ||
                regionName == "Perthshire" ||
                regionName == "Renfrewshire" ||
                regionName == "Ross-shire" ||
                regionName == "Roxburghshire" ||
                regionName == "Selkirkshire" ||
                regionName == "Shetland Islands" ||
                regionName == "Stirlingshire" ||
                regionName == "Sutherland" ||
                regionName == "West Lothian" ||
                regionName == "Wigtownshire")
                return "Scotland";

            if (regionName == "Clwyd" ||
                regionName == "Dyfed" ||
                regionName == "Gwent" ||
                regionName == "Gwynedd County" ||
                regionName == "Mid Glamorgan" ||
                regionName == "Powys" ||
                regionName == "South Glamorgan" ||
                regionName == "West Glamorgan" ||
                regionName == "Guernsey")
                return "Wales";

            return null;
        }
    }
}
