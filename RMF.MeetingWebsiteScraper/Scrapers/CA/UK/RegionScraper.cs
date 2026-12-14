using HtmlAgilityPack;
using MihaZupan;
using Newtonsoft.Json.Linq;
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
using System.Windows.Media.Media3D;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.UK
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
                // path to chrome executable
                ExecutablePath = @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                // run Chrome in headless mode
                Headless = false,
                // slow down the automation by 10ms to observe the actions
                SlowMo = 10
            });

            try
            {
                // Throw service unavailable if method is cancelled on timeout.
                if (cancellationToken.IsCancellationRequested)
                {
                    await browser.CloseAsync();
                    throw new ServiceUnavailableException(HttpStatusCode.ServiceUnavailable);
                }

                // Create a new page and go to it.
                await using var pupeteerPage = await browser.NewPageAsync();
                var session = await pupeteerPage.Target.CreateCDPSessionAsync();
                var windowId = await session.SendAsync("Browser.getWindowForTarget");
                await session.SendAsync("Browser.setWindowBounds", JObject.Parse($"{{windowId:{windowId.Value<int>("windowId")}, bounds: {{windowState: \"minimized\"}}}}"));

                var response = await pupeteerPage.GoToAsync("https://meetings.cocaineanonymous.org.uk/meetings/?tsml-attendance_option=in_person", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                await pupeteerPage.SetViewportAsync(new ViewPortOptions() { Width = 1920, Height = 1080 });

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Store the HTML of the current page.
                var content = await pupeteerPage.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Click through cookies popup.
                await pupeteerPage.WaitForTimeoutAsync(3000);
                await pupeteerPage.Mouse.ClickAsync(910, 488, new PuppeteerSharp.Input.ClickOptions { Button = PuppeteerSharp.Input.MouseButton.Left });
                await pupeteerPage.WaitForTimeoutAsync(3000);

                // Search for region elements.
                var districtLinks = htmlDoc.DocumentNode.SelectNodes(".//div[@id='region']/ul/li[@class='region notranslate']/a");

                // Close browser.
                await browser.CloseAsync();

                // Add regions to return list.
                var regions = new List<Region>();
                foreach (var districtLink in districtLinks)
                {
                    if (districtLink.InnerText == "Online")
                        continue;

                    var dataId = districtLink.Attributes["data-id"];
                    if (dataId == null)
                        continue;

                    var region = new Region()
                    {
                        Name = districtLink.InnerText,
                        Identifier = dataId.Value,
                        IdentifierType = "Region",
                        Area = "UK"
                    };
                    region.Country = GetCountry(region.Name);
                    regions.Add(region);
                }
                return regions.OrderBy(x => x.Name);
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public override string GetCountry(string regionName)
        {
            if (regionName == "Bedfordshire" ||
                regionName == "Berkshire" ||
                regionName == "Bristol" ||
                regionName == "Buckinghamshire" ||
                regionName == "Cambridgeshire" ||
                regionName == "Central" ||
                regionName == "Cheshire" ||
                regionName == "Cornwall" ||
                regionName == "Cumbria" ||
                regionName == "County Durham" ||
                regionName == "Derbyshire" ||
                regionName == "Devon" ||
                regionName == "Dorset" ||
                regionName == "East Anglia" ||
                regionName == "Essex" ||
                regionName == "Gloucestershire" ||
                regionName == "Hampshire" ||
                regionName == "Hertfordshire" ||
                regionName == "Herefordshire" ||
                regionName == "Ireland" ||
                regionName == "Isle of Man" ||
                regionName == "Kent" ||
                regionName == "Lancashire" ||
                regionName == "Leicestershire" ||
                regionName == "Lincolnshire" ||
                regionName == "London" ||
                regionName == "Manchester" ||
                regionName == "Merseyside" ||
                regionName == "Middlesbrough" ||
                regionName == "Middlesex" ||
                regionName == "Midlands" ||
                regionName == "Norfolk" ||
                regionName == "North Somerset" ||
                regionName == "Northamptonshire" ||
                regionName == "Northern Ireland" ||
                regionName == "Northumberland" ||
                regionName == "Nottinghamshire" ||
                regionName == "Oxfordshire" ||
                regionName == "Roxburghshire" ||
                regionName == "Somerset" ||
                regionName == "Staffordshire" ||
                regionName == "Suffolk" ||
                regionName == "Surrey" ||
                regionName == "Sussex" ||
                regionName == "Tyne and Wear" ||
                regionName == "Warwickshire" ||
                regionName == "West Midlands" ||
                regionName == "Wiltshire" ||
                regionName == "Worcestershire" ||
                regionName == "Yorkshire" ||
                regionName == "Bolsover" ||
                regionName == "Radcliffe on Trent")
                return "England";

            if (regionName == "Ireland")
                return "Republic of Ireland";

            if (regionName == "Northern Ireland")
                return "Nothern Ireland";

            if (regionName == "Wales")
                return "Wales";

            if (regionName == "Dunbartonshire" ||
                regionName == "Moray")
                return "Scotland";

            if (regionName == "CAUK")
                return "UK";
            else if (regionName == "Channel Islands")
                return "UK";
            else if(regionName == "Isle of Wight")
                return "UK";

            return null;
        }
    }
}
