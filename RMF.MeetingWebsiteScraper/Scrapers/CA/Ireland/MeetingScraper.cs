using HtmlAgilityPack;
using MihaZupan;
using PuppeteerSharp;
using RestSharp;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Utils;
using RMF.MeetingWebsiteScraper.WebServices;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using what3words.dotnet.wrapper.models;
using static System.Net.Mime.MediaTypeNames;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.Ireland
{
    public class MeetingScraper : MeetingScraperBase, IMeetingScraper
    {
        public MeetingScraper(IProxy proxy, IGeoLocationService geoLocationService) :
            base(proxy, geoLocationService)
        {
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, CancellationToken cancellationToken = default(CancellationToken))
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
                var response = await page.GoToAsync("https://www.caireland.live/meeting-schedule", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                await page.SetViewportAsync(new ViewPortOptions() { Width = 1920, Height = 1080 });

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Store the HTML of the current page.
                var content = await page.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Uses mouse click as page.select does not work here.
                // Click meeting type selector.
                await page.WaitForTimeoutAsync(8000);
                await page.Mouse.ClickAsync(1342, 420, new PuppeteerSharp.Input.ClickOptions { Button = PuppeteerSharp.Input.MouseButton.Left });

                // Click In-person meetings selection
                await page.WaitForTimeoutAsync(3000);
                await page.Mouse.ClickAsync(1309, 505);

                await page.WaitForTimeoutAsync(5000);

                // Click search button.
                await page.Mouse.ClickAsync(945, 508);
                await page.WaitForTimeoutAsync(5000);

                // Add meeting details to return list.
                var meetings = new List<Meeting>();

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(await page.GetContentAsync());

                // Select meeting elements.
                var meetingElements = htmlDoc.DocumentNode.SelectNodes(".//div[@data-testid='mesh-container-content']");

                // Close browser.
                await browser.CloseAsync();

                foreach (var meetingElement in meetingElements)
                {
                    // Title.
                    var meetingTitleNode = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq4638im3')]");

                    if(meetingTitleNode == null)
                        continue;

                    var meetingTitleText = meetingTitleNode.InnerText.Trim();

                    // Region
                    var meetingRegionText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq4fg7um')]/p/span").InnerText;

                    // Day.
                    var meetingDayText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq4702q8')]/p/span").InnerText;
                    meetingDayText = Regex.Replace(meetingDayText, @"\(.*\)", "").Trim();

                    // Time.
                    var meetingTimeText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq4718tv')]/p/span").InnerText.Trim();
                    var validStartTime = true;
                    DateTime startTime = DateTime.Now;
                    try
                    {
                        if (meetingTimeText.Substring(meetingTimeText.Length - 3, 3) == " pm" ||
                            meetingTimeText.Substring(meetingTimeText.Length - 3, 3) == " am")
                            startTime = DateTime.ParseExact(meetingTimeText, "h:mm tt", null);
                        else
                            startTime = DateTime.ParseExact(meetingTimeText, "h:mmtt", null);
                    }
                    catch (Exception)
                    {
                        validStartTime = false;
                    }

                    // Type (in-person / online).
                    var meetingTypeText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq47l1v1')]/p/span").InnerText;

                    // Format.
                    var meetingFormatText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq47eogc')]/p/span").InnerText;

                    // Address
                    var meetingAddressText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq4638iq1')]/p").InnerText;

                    // Split address and replace venue name.
                    var addressSplit = meetingAddressText.Split(',');
                    string meetingVenueText = addressSplit[0].Trim();
                    meetingAddressText = meetingAddressText.Replace(addressSplit[0] + ",", string.Empty);
                    if (meetingVenueText.Contains("Zoom"))
                        continue;

                    string postcode = null;
                    var eircodePostcodeMatch = StringUtil.ContainsPostcodeEirecode(meetingAddressText);
                    var ukPostcodeMatch = StringUtil.ContainsPostcodeUk(meetingAddressText);
                    if (eircodePostcodeMatch.Success == true)
                    {
                        meetingAddressText = meetingAddressText.Replace(eircodePostcodeMatch.Value, string.Empty).Trim();
                        postcode = eircodePostcodeMatch.Value;
                    }
                    else if (ukPostcodeMatch.Success == true)
                    {
                        meetingAddressText = meetingAddressText.Replace(ukPostcodeMatch.Value, string.Empty).Trim();
                        postcode = ukPostcodeMatch.Value;
                    }

                    meetingAddressText = meetingAddressText.Trim().TrimEnd(',');
                    meetingAddressText = Regex.Replace(meetingAddressText, @"^\s+$[\r\n]*", string.Empty, RegexOptions.Multiline);

                    // Notes (Closed dates)
                    /*
                    var meetingNotesClosedOuterEl = await meetingElement.QuerySelectorAsync<HtmlElement>(".comp-lq9i9zvl");
                    var meetingNotesClosedEl = await meetingNotesClosedOuterEl.QuerySelectorAsync<HtmlElement>(".wixui-rich-text__text");
                    var meetingNotesClosedText = await meetingNotesClosedEl.GetInnerTextAsync();
                    */

                    // Notes (Open dates)
                    /*
                     var meetingNotesOpenOuterEl = await meetingElement.QuerySelectorAsync<HtmlElement>(".comp-lq9ht8fz");
                     var meetingNotesOpenEl = await meetingNotesOpenOuterEl.QuerySelectorAsync<HtmlElement>(".wixui-rich-text__text");
                     var meetingNotesOpenText = await meetingNotesOpenEl.GetInnerTextAsync();
                     */

                    // Open / Closed meeting
                    var meetingOpenText = meetingElement.SelectSingleNode(".//div[contains(@class,'comp-lq47fu1j')]/p").InnerText;

                    var meeting = new Meeting()
                    {
                        Day = meetingDayText,
                        Time = validStartTime ? startTime.ToString("HH:mm") : null,
                        Title = meetingTitleText,
                        Venue = meetingVenueText,
                        Address = meetingAddressText,
                        Postcode = postcode,
                        Open = IsOpen(meetingOpenText),
                        Format = meetingFormatText,
                        //Note = meetingNotesClosedText + ", " + meetingNotesOpenText,
                        Region = meetingRegionText,
                        RegionArea = region.Area, //GetCountry(meetingRegionText),
                        RegionIdentifier = region.Identifier,
                        RegionIdentifierType = region.IdentifierType,
                        Country = GetCountry(meetingRegionText), //region.Country,
                        MeetingType = organisation.Name,
                        MeetingTypeNamespace = organisation.Namespace
                    };

                    meeting = FixInvalidMeeting(meeting);
                    meeting = NormalizeMeetingFields(meeting);
                    meetings.Add(meeting);
                }

                return meetings;
            }
            catch (PuppeteerException) when(cancellationToken.IsCancellationRequested)
            {
                // Close browser.
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }


        public string GetCountry(string regionName)
        {
            if (regionName == "Co. Antrim" ||
                regionName == "Co. Armagh" ||
                regionName == "Co. Derry" || 
                regionName == "Co. Down")
                return "Northern Ireland";

            if (regionName == "Co. Carlow" ||
                regionName == "Co. Clare" ||
                regionName == "Co. Cork" ||
                regionName == "Co. Dublin North" ||
                regionName == "Co. Dublin South" ||
                regionName == "Co. Galway" ||
                regionName == "Co. Kildare" ||
                regionName == "Co. Limerick" || 
                regionName == "Co. Longford" ||
                regionName == "Co. Louth" || 
                regionName == "Co. Mayo" || 
                regionName == "Co. Monaghan" ||
                regionName == "Co. Meath" ||
                regionName == "Co. Tipperary" ||
                regionName == "Co. Waterford" ||
                regionName == "Co. Wexford" ||
                regionName == "Co. Wicklow")
                return "Republic of Ireland";

            return null;
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;
            return meeting;
        }
    }
}
