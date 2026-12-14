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
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.NA.Ireland
{
    public class MeetingScraper : MeetingScraperBase, IMeetingScraper
    {
        public MeetingScraper(IProxy proxy, IGeoLocationService geoLocationService) :
            base(proxy, geoLocationService)
        {
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, CancellationToken cancellationToken = default(CancellationToken))
        {
            if(region.Name == "Longford" || region.Name == "Monaghan")
            {
                // Longford region is not available on the NA Ireland website.
                return new List<Meeting>();
            }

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

                var headers = new Dictionary<string, string>();
                headers.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/74.0.3729.131 Safari/537.36");
                headers.Add("upgrade-insecure-requests", "1");
                headers.Add("accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3");
                headers.Add("accept-encoding", "gzip, deflate, br");
                headers.Add("accept-language", "en-US,en;q=0.9,en;q=0.8");

                await page.SetExtraHttpHeadersAsync(headers);

                var response = await page.GoToAsync("https://www.na-ireland.org" + region.Identifier, new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                // Let the page load.
                await Task.Delay(5000);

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

                // Add meeting details to return list.
                var meetings = new List<Meeting>();

                // Loop through tabs.
                for (var i = 1; i < 8; i++)
                {
                    // Weekday tabs.
                    var weekdayTabNode = htmlDoc.DocumentNode.SelectSingleNode(".//div[@class='tab-content']/div[@id='tab" + i + "']");
                    if (weekdayTabNode == null)
                        continue; // No meetings for this region.

                    // Weekday table rows.
                    var weekdayTableRows = weekdayTabNode.SelectNodes(".//tr[contains(@class,'bmlt-data-row')]");
                    if (weekdayTableRows == null)
                        continue; // No meetings for that day of the week.

                    foreach (var weekdayTableRow in weekdayTableRows)
                    {
                        // Meeting type.
                        var meetingTypeNode = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column3']//h3");
                        if (meetingTypeNode == null) // Skip if there are no meetings for the region.
                            continue;

                        // Skip if virtual meeting.
                        var meetingType = meetingTypeNode.InnerText.Trim();
                        if (meetingType != "Physically Open")
                            continue;

                        // Day.
                        var day = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column1']/div[@class='bmlt-meeting-day-favorite']/div[@class='bmlt-day']").InnerText.Trim();

                        // Time.
                        var timeString = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column1']/div[@class='bmlt-time-2']").InnerText.Trim();

                        // Start time.
                        var startTimeString = timeString.Split('-')[0].Trim();
                        var validStartTime = true;
                        DateTime startTime = DateTime.Now;
                        try
                        {
                            startTime = DateTime.ParseExact(startTimeString, "h:mm tt", null);
                        }
                        catch (Exception)
                        {
                            validStartTime = false;
                        }

                        // End time.
                        var endTimeString = timeString.Split('-')[1].Trim();
                        var validEndTime = true;
                        DateTime endTime = DateTime.Now;
                        try
                        {
                            endTime = DateTime.ParseExact(endTimeString, "h:mm tt", null);
                        }
                        catch (Exception)
                        {
                            validEndTime = false;
                        }

                        // Duration.
                        string duration = null;
                        if (validStartTime && validEndTime)
                        {
                            var durationTime = endTime.Subtract(startTime);
                            duration = durationTime.Hours + "hr " + (durationTime.Minutes != 0 ? durationTime.Minutes + "mins" : string.Empty);
                        }

                        // Meeting format.
                        string[] meetingFormats = null;
                        var meetingFormatNode = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column1']/a[@id='bmlt-formats']");
                        if (meetingFormatNode != null)
                            meetingFormats = meetingFormatNode.InnerText.Trim().Split(',');

                        var virtualMeeting = false;
                        var womenOnly = false;
                        var menOnly = false;
                        var open = false;
                        var closedBankHolidays = false;
                        var stepMeeting = false;
                        var justForToday = false;
                        var literature = false;
                        var newMeeting = false;
                        var wheelchair = false;
                        var candlelight = false;
                        var meditation = false;
                        var hybrid = false;
                        var covid = false;
                        if (meetingFormats != null)
                        {
                            foreach (var meetingFormat in meetingFormats)
                            {
                                if (meetingFormat == "VM")
                                    virtualMeeting = true;

                                if (meetingFormat == "W")
                                    womenOnly = true;

                                if (meetingFormat == "M")
                                    menOnly = true;

                                if (meetingFormat == "O")
                                    open = true;

                                if (meetingFormat == "CBH")
                                    closedBankHolidays = true;

                                if (meetingFormat == "St")
                                    stepMeeting = true;

                                if (meetingFormat == "Jt")
                                    justForToday = true;

                                if (meetingFormat == "Lit")
                                    literature = true;

                                if (meetingFormat == "NM")
                                    newMeeting = true;

                                if (meetingFormat == "WC")
                                    wheelchair = true;

                                if (meetingFormat == "CL")
                                    candlelight = true;

                                if (meetingFormat == "ME")
                                    meditation = true;

                                if (meetingFormat == "HY")
                                    hybrid = true;

                                if (meetingFormat == "C19")
                                    covid = true;
                            }
                        }

                        // Skip if virtual meeting or closed due to Covid.
                        if (virtualMeeting || covid)
                            continue;

                        // Title.                
                        string title = null;
                        var titleNode = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column2']//div[@class='meeting-name']//a");
                        if (titleNode != null)
                            title = titleNode.InnerText;

                        // Venue.
                        var venue = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column2']//div[@class='location-text']").InnerText.Trim();
                        if (String.IsNullOrEmpty(venue) || venue.ToLower().Contains("online"))
                            venue = null;

                        // Address.
                        var address = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column2']//div[@class='meeting-address']").InnerText.Trim();

                        // Postcode.
                        string postcode = null;
                        var eircodePostcodeMatch = StringUtil.ContainsPostcodeEirecode(address);
                        var ukPostcodeMatch = StringUtil.ContainsPostcodeUk(address);
                        if (eircodePostcodeMatch.Success == true)
                        {
                            address = address.Replace(eircodePostcodeMatch.Value, string.Empty).Trim();
                            postcode = eircodePostcodeMatch.Value;
                        }
                        else if (ukPostcodeMatch.Success == true)
                        {
                            address = address.Replace(ukPostcodeMatch.Value, string.Empty).Trim();
                            postcode = ukPostcodeMatch.Value;
                        }
                        address = address.TrimEnd(',');

                        // Notes.
                        var note = weekdayTableRow.SelectSingleNode(".//td[@class='bmlt-column2']//div[@class='location-information']").InnerText.Trim();
                        var notes = string.Empty;
                        if (!string.IsNullOrEmpty(note))
                        {
                            if (!note.EndsWith("."))
                                note += '.';
                            notes += note + Environment.NewLine;
                        }
                        if (womenOnly)
                            notes += "This meeting is meant to be attended by women only." + Environment.NewLine;
                        if (menOnly)
                            notes += "This meeting is meant to be attended by men only." + Environment.NewLine;
                        if (closedBankHolidays)
                            notes += "This meeting gathers in a facility that is usually closed on holidays." + Environment.NewLine;
                        if (stepMeeting)
                            notes += "This meeting is focused on discussion of the Twelve Steps of NA." + Environment.NewLine;
                        if (justForToday)
                            notes += "This meeting is focused on discussion of the Just For Today text." + Environment.NewLine;
                        if (literature)
                            notes += "This is a literature study group." + Environment.NewLine;
                        if (newMeeting)
                            notes += "This is a relatively new meeting, that has been started within the past 6 months." + Environment.NewLine;
                        if (wheelchair)
                            notes += "This meeting is wheelchair accessible." + Environment.NewLine;
                        if (candlelight)
                            notes += "This meeting is held by candlelight." + Environment.NewLine;
                        if (meditation)
                            notes += "This meeting encourages its participants to engage in quiet meditation." + Environment.NewLine;
                        if (hybrid)
                            notes += "Meets in-person and virtually." + Environment.NewLine;

                        notes = notes.Trim();

                        if (String.IsNullOrEmpty(notes))
                            notes = null;

                        // Add meeting to return list.
                        var meeting = new Meeting()
                        {
                            Day = day,
                            Time = validStartTime ? startTime.ToString("HH:mm") : null,
                            Duration = duration,
                            Title = title,
                            Venue = venue,
                            Address = address,
                            Postcode = postcode,
                            Note = notes,
                            Open = open,
                            Wheelchair = wheelchair,
                            Region = region.Name,
                            RegionArea = region.Area,
                            RegionIdentifier = region.Identifier,
                            RegionIdentifierType = region.IdentifierType,
                            Country = region.Country,
                            MeetingType = organisation.Name,
                            MeetingTypeNamespace = organisation.Namespace
                        };

                        meeting = FixInvalidMeeting(meeting);
                        meeting = NormalizeMeetingFields(meeting, eircodePostcodeMatch.Success);
                        meetings.Add(meeting);
                    }
                }
                return meetings;
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                // Close browser.
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (meeting.Title == "Gorey Friday NA Meeting")
                meeting.Venue = "Christ Church (Church Of Ireland)";

            return meeting;
        }

        public Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }
    }
}
