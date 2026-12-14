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
using System.Collections.Specialized;
using System.Globalization;
using System.IdentityModel.Metadata;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.Scotland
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
                    await browser.CloseAsync();
                    throw new ServiceUnavailableException(HttpStatusCode.ServiceUnavailable);
                }

                // Create a new page and go to it.
                await using var page = await browser.NewPageAsync();
                var response = await page.GoToAsync("https://www.cascotland.org.uk/meetings?tsml-region=" + region.Identifier + "&tsml-day=any&tsml-attendance_option=in_person", new NavigationOptions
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
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Close browser.
                await browser.CloseAsync();

                // Search for all meeting table rows.
                var meetingTableRows = htmlDoc.DocumentNode.SelectNodes(".//table[contains(@class,'table-striped')]/tbody/tr");

                // Add meeting details to return list.
                var meetings = new List<Meeting>();
                if (meetingTableRows == null)
                    return meetings;

                foreach (var row in meetingTableRows)
                {
                    if (row.InnerText == "1 meeting in progress")
                        continue;

                    // Day.
                    var dayNode = row.SelectNodes(".//td[@class='time']/span")[0];

                    string day = null;
                    if(dayNode != null)
                        day = row.SelectNodes(".//td[@class='time']/span")[0].InnerText.Trim();

                    // Time.
                    var timeString = row.SelectNodes(".//td[@class='time']/span")[1].InnerText.Trim();

                    // Start time.
                    var validStartTime = true;
                    DateTime startTime = DateTime.Now;
                    try
                    {
                        startTime = DateTime.ParseExact(timeString, "h:mm tt", null);
                    }
                    catch (Exception)
                    {
                        validStartTime = false;
                    }

                    // Title and details page link.
                    string title = null;
                    string code = null;
                    var titleNode = row.SelectSingleNode(".//td[@class='name']/a");
                    if (titleNode != null)
                    {
                        title = titleNode.InnerText.Trim();
                        var uri = new UriBuilder(titleNode.GetAttributeValue("href", "")).Uri;
                        code = uri.Segments[2].ToString().TrimEnd('/');
                    }

                    // Address.
                    var address = row.SelectSingleNode(".//td[contains(@class,'address')]").InnerText.Trim();

                    var meeting = new Meeting()
                    {
                        Day = day,
                        Time = validStartTime ? startTime.ToString("HH:mm") : null,
                        Title = title,
                        Address = address,
                        Code = code,
                        Region = region.Name,
                        RegionArea = region.Area,
                        RegionIdentifier = region.Identifier,
                        RegionIdentifierType = region.IdentifierType,
                        Country = region.Country,
                        MeetingType = organisation.Name,
                        MeetingTypeNamespace = organisation.Namespace
                    };

                    meeting = FixInvalidMeeting(meeting);
                    meeting = NormalizeMeetingFields(meeting);
                    meetings.Add(meeting);
                }
                return meetings;
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (meeting == null)
                return null;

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
                var response = await page.GoToAsync("https://www.cascotland.org.uk/meetings/" + meeting.Code, new NavigationOptions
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
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Close browser.
                await browser.CloseAsync();

                // Search for all meeting table rows.
                var timeString = htmlDoc.DocumentNode.SelectSingleNode(".//p[@class='meeting-time']").InnerText.Split(',')[1];
                var timeStart = timeString.Trim().Split(new string[] { "to" }, StringSplitOptions.None)[0].Trim();
                var timeEnd = timeString.Trim().Split(new string[] { "to" }, StringSplitOptions.None)[1].Trim();

                // Start time.
                var validStartTime = true;
                DateTime startTime = DateTime.Now;
                try
                {
                    startTime = DateTime.ParseExact(timeStart, "h:mm tt", null);
                }
                catch (Exception)
                {
                    validStartTime = false;
                }

                // End time.
                var validEndTime = true;
                DateTime endTime = DateTime.Now;
                try
                {
                    endTime = DateTime.ParseExact(timeEnd, "h:mm tt", null);
                }
                catch (Exception)
                {
                    validStartTime = false;
                }

                // Duration.
                string duration = null;
                if (validStartTime && validEndTime)
                {
                    var durationTime = endTime.Subtract(startTime);
                    duration = durationTime.Hours + "hr " + (durationTime.Minutes != 0 ? durationTime.Minutes + "mins" : string.Empty);
                }

                // Meeting formats.
                var formats = string.Empty;
                var formatNodes = htmlDoc.DocumentNode.SelectNodes(".//ul[@class='meeting-types']/li");
                if (formatNodes != null)
                {
                    foreach (var fn in formatNodes)
                        formats += fn.InnerText.Trim() + ",";
                }
                formats = formats.Replace(",,", ",");
                formats = formats.TrimEnd(',');

                // Open description.
                var open = false;
                open = IsOpen(formats);

                // Open description.
                /*
                var meetingTypeDescriptionNode = htmlDoc.DocumentNode.SelectSingleNode(".//p[@class='meeting-type-description']");
                var open = false;
                if (meetingTypeDescriptionNode != null)
                    open = IsOpen(meetingTypeDescriptionNode.InnerText.Trim());
                else
                    open = IsOpen(formats);

                // Notes. 
                var notes = string.Empty;
                var notesNode = htmlDoc.DocumentNode.SelectSingleNode(".//section[@class='meeting-notes']");
                if (notesNode != null)
                    notes = notesNode.InnerText.Replace("\n", Environment.NewLine).Trim();*/


                // Venue.
                var venue = htmlDoc.DocumentNode.SelectSingleNode(".//a[contains(@class,'list-group-item-location')]/h3").InnerText.Trim();

                // Address.
                var address = htmlDoc.DocumentNode.SelectSingleNode(".//a[contains(@class,'list-group-item-location')]/p").InnerText.Trim();
                address = address.Replace("<br>", ",");

                var postcode = string.Empty;
                var postcodeMatch = StringUtil.ContainsPostcodeUk(address);
                if (postcodeMatch.Success == true)
                {
                    address = address.Replace(postcodeMatch.Value, string.Empty).Trim();
                    postcode = postcodeMatch.Value;
                }

                var firstPartPostcodeMatch = StringUtil.ContainsFirstPartPostcodeUk(address);
                if (firstPartPostcodeMatch.Success == true)
                {
                    address = address.Replace(firstPartPostcodeMatch.Value, string.Empty).Trim();
                    postcode = firstPartPostcodeMatch.Value;
                }

                address = address.Replace("UK", string.Empty);
                address = address.Replace("United Kingdom", string.Empty);
                address = address.Replace(" ,", ",");
                address = address.Trim();
                address = address.TrimEnd(',');

                // Update meeting details.
                meeting.Time = validStartTime ? startTime.ToString("HH:mm") : null;
                meeting.Duration = duration;
                meeting.Format = formats;
                meeting.Open = open;
                meeting.Wheelchair = IsWheelchair(meeting.Format);
                meeting.Chit = IsChit(meeting.Format);
                //meeting.Note = notes;
                meeting.Venue = venue;
                meeting.Address = address;
                meeting.Postcode = postcode;

                meeting = FixInvalidMeeting(meeting);
                meeting = NormalizeMeetingFields(meeting);

                return meeting;
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                // Close browser.
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;
            return meeting;
        }
    }
}
