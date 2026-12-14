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

namespace RMF.MeetingWebsiteScraper.Scrapers.NA.GB
{
    public class MeetingScraper : MeetingScraperBase, IMeetingScraper
    {
        public MeetingScraper(IProxy proxy, IGeoLocationService geoLocationService) :
            base(proxy, geoLocationService)
        {
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request advanced search page results by region ASC (Area Service Commitee) identifier.
            var browser = await Puppeteer.LaunchAsync(new LaunchOptions
            {
                ExecutablePath = FilePathHelper.GetHeadlessBrowserPath(),
                Headless = true,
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
                await page.SetUserAgentAsync("Mozilla/5.0 (Windows NT 5.1; rv:5.0) Gecko/20100101 Firefox/5.0");
                var response = await page.GoToAsync("https://meetings.ukna.org/meeting/search?postcode%5Bvalue%5D=10&postcode%5Bsource_configuration%5D%5Borigin_address%5D=&day=All&time=All&type=1&county=" + region.Identifier + "&name=", new NavigationOptions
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

                return ScrapeMeetings(content, organisation, region);
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request advanced search page results by region ASC (Area Service Commitee) identifier.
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
                var response = await page.GoToAsync("https://meetings.ukna.org/meeting/search?postcode%5Bvalue%5D=10&postcode%5Bsource_configuration%5D%5Borigin_address%5D=" + postcode + "&day=All&time=All&type=1&county=All&name=");

                // Let the page load.
                await Task.Delay(1000);

                // Store the HTML of the current page.
                string content = await page.GetContentAsync();
                
                // Close browser.
                await browser.CloseAsync();

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK && response.Status != HttpStatusCode.Forbidden)
                    throw new ServiceUnavailableException(response.Status);

                // Request advanced search page results by postcode.
                var region = new Region()
                {
                    Country = country
                };

                return ScrapeMeetings(content, organisation, region);
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                // Close browser.
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public List<Meeting> ScrapeMeetings(string response, Organisation organisation, Region region)
        {
            // Read into HtmlAgilityPack HtmlDocument.
            var htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(response);

            // Search for all article elements.
            var articles = htmlDoc.DocumentNode.SelectNodes(".//article");

            // Add meeting details to return list.
            var meetings = new List<Meeting>();
            if (articles == null)
                return meetings;

            foreach (var article in articles)
            {
                // Meeting code.
                string code = null;
                var codeNode = article.SelectSingleNode(".//h2[contains(@class,'node__title')]/a");
                if (codeNode != null)
                {
                    code = codeNode.GetAttributeValue("href", null);
                    code = code.Split('/').Last();
                }

                // Title.
                string title = null;
                var titleNode = article.SelectSingleNode(".//h2[contains(@class,'node__title')]");
                if (titleNode != null)
                    title = titleNode.InnerText;

                // Start time, end time and duration.
                var startTimeString = string.Empty;
                var endTimeString = string.Empty;
                var timeNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-times')]");
                if (timeNode != null)
                {
                    startTimeString = timeNode.InnerText.Split('~')[0].Trim();
                    endTimeString = timeNode.InnerText.Split('~')[1].Trim();
                }

                var validStartTime = DateTime.TryParse(startTimeString, out DateTime startTime);
                var validEndTime = DateTime.TryParse(endTimeString, out DateTime endTime);

                string duration = null;
                if (validStartTime && validEndTime)
                {
                    var durationTime = endTime.Subtract(startTime);
                    duration = durationTime.Hours + "hr " + (durationTime.Minutes != 0 ? durationTime.Minutes + "mins" : string.Empty);
                }

                // Postcode.
                string postcode = null;
                var postcodeNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-postcode')]");
                if (postcodeNode != null)
                    postcode = postcodeNode.InnerHtml;

                // Venue.
                string venue = null;
                var venueNameNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-venue-name')]");
                if (venueNameNode != null)
                {
                    venue = venueNameNode.InnerText.Trim();
                    venue = venue.TrimEnd('.');
                }

                // Room.
                var room = string.Empty;
                var roomNameNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-room')]");
                if (roomNameNode != null)
                {
                    room = WebUtility.HtmlDecode(roomNameNode.InnerText.Trim());
                    venue = room + ", " + venue;
                }

                // Address.
                var address1 = string.Empty;
                var address1Node = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-street')]");
                if (address1Node != null)
                    address1 = address1Node.InnerText.Trim();

                var address2 = string.Empty;
                var address2Node = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-address2')]");
                if (address2Node != null)
                    address2 = address2Node.InnerText.Trim();

                var address3 = string.Empty;
                var address3Node = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-town')]");
                if (address3Node != null)
                    address3 = address3Node.InnerText.Trim();

                var county = string.Empty;
                var countyNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-county')]");
                if (countyNode != null)
                    county = countyNode.InnerText.Trim();

                var address = address1 + "," + address2 + "," + address3; //+ "," + county;
                address.Replace(",,,", ",");
                address = address.Replace(",,", ",");
                address = address.Replace("--- ENGLAND ---", string.Empty);
                address = address.TrimEnd(',');
                address = address.Trim();
                address = WebUtility.HtmlDecode(address);

                // Folded date.
                var foldedDateNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-folded-date')]");
                if (foldedDateNode != null) // Meeting has folded.
                    continue;

                // Day.
                var day = string.Empty;
                var dayNode = article.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-day')]");
                if (dayNode != null)
                    day = dayNode.InnerHtml;

                // Construct meeting.
                var meeting = new Meeting()
                {
                    Title = title,
                    Time = validStartTime ? startTime.ToString("HH:mm") : null,
                    Duration = duration,
                    Postcode = postcode,
                    Venue = venue,
                    Address = address,
                    Day = day,
                    Code = code,
                    Country = "UK", // For meetings scraped by postcode. Region missing use "UK".
                    MeetingType = organisation.Name,
                    MeetingTypeNamespace = organisation.Namespace
                };

                // Only add region information if available.
                if (region != null)
                {
                    meeting.Region = region.Name;
                    meeting.RegionArea = region.Area;
                    meeting.RegionIdentifier = region.Identifier;
                    meeting.RegionIdentifierType = region.IdentifierType;
                    meeting.Country = region.Country;
                }

                meeting = FixInvalidMeeting(meeting);
                meeting = NormalizeMeetingFields(meeting);
                meetings.Add(meeting);
            }

            return meetings;
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (meeting == null)
                return meeting;

            // Request advanced search page results by region ASC (Area Service Commitee) identifier.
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
                var response = await page.GoToAsync("https://meetings.ukna.org/meeting/" + meeting.Code);

                // Let the page load.
                await Task.Delay(2000);

                // Store the HTML of the current page.
                string content = await page.GetContentAsync();

                // Close browser.
                await browser.CloseAsync();

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK && response.Status != HttpStatusCode.Forbidden)
                    throw new ServiceUnavailableException(response.Status);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);
                var details = htmlDoc.DocumentNode;

                // Open format.
                var openFormat = string.Empty;
                var openNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-open')]/div[2]");
                if (openNode != null)
                    openFormat = openNode.InnerText.Replace('"', ' ').Replace("  ", " ").Trim();

                var formats = string.Empty;
                var formatNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-naws-format')]/div[2]");
                if (formatNode != null)
                {
                    var formatNodes = formatNode.SelectNodes(".//div[contains(@class,'field__item')]");
                    foreach (var fn in formatNodes)
                        formats += fn.InnerText + ",";
                }
                formats = formats.Replace(",,", ",");
                formats = formats.TrimEnd(',');

                var additionalFormats = string.Empty;
                var additionalFormatNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-uk-format')]/div[2]");
                if (additionalFormatNode != null)
                {
                    var additionalFormatNodes = additionalFormatNode.SelectNodes(".//div[contains(@class,'field__item')]");
                    foreach (var fn in additionalFormatNodes)
                        additionalFormats += fn.InnerText + ",";
                }
                additionalFormats = additionalFormats.Replace(",,", ",");
                additionalFormats = additionalFormats.TrimEnd(',');

                if (!string.IsNullOrEmpty(additionalFormats))
                {
                    if (!string.IsNullOrEmpty(formats))
                        formats += ",";
                    formats += additionalFormats;
                }

                var wheelchair = string.Empty;
                var wheelchairNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-wheelchair')]/div[2]");
                if (wheelchairNode != null)
                    wheelchair = wheelchairNode.InnerText.Trim();

                var covidMax = string.Empty;
                var covidMaxNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-covid-max')]/div[2]");
                if (covidMaxNode != null)
                    covidMax = "Maximum Number of Attendees: " + covidMaxNode.InnerText.Trim();

                var covidInfo = string.Empty;
                var covidInfoNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-covid-info')]/div[2]");
                if (covidInfoNode != null)
                    covidInfo = "Covid Info: " + covidInfoNode.InnerText.Trim();

                var venueInfo = string.Empty;
                var venueInfoNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-venue-info')]");
                if (venueInfoNode != null)
                    venueInfo = "Venue Info: " + venueInfoNode.InnerText.Trim();

                var meetingComment = string.Empty;
                var meetingCommentNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-comment')]/div[2]");
                if (meetingCommentNode != null)
                {
                    var meetingCommentSplit = meetingCommentNode.InnerHtml.Split(new string[] { "<br>" }, StringSplitOptions.None);
                    foreach (var mcs in meetingCommentSplit)
                    {
                        if (!String.IsNullOrEmpty(mcs))
                            meetingComment += mcs + Environment.NewLine;
                    }
                }

                var busRoutes = string.Empty;
                var busRoutesNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-bus')]/div[2]");
                if (busRoutesNode != null)
                    busRoutes = "Bus Routes: " + busRoutesNode.InnerText.Trim();

                var travelComment = string.Empty;
                var travelCommentNode = details.SelectSingleNode(".//div[contains(@class,'field--name-field-meeting-travel')]/div[2]");
                if (travelCommentNode != null)
                    travelComment = "Travel Comment: " + travelCommentNode.InnerText.Trim();

                travelComment = travelComment.TrimStart('•');
                travelComment = travelComment.Replace('•', ' ');

                var note = string.Empty;
                if (!string.IsNullOrEmpty(covidMax))
                    note += covidMax + Environment.NewLine;
                if (!string.IsNullOrEmpty(covidInfo))
                    note += covidInfo + Environment.NewLine;
                if (!string.IsNullOrEmpty(venueInfo))
                    note += venueInfo + Environment.NewLine;
                if (!string.IsNullOrEmpty(meetingComment))
                    note += meetingComment + Environment.NewLine;
                if (!string.IsNullOrEmpty(busRoutes))
                    note += busRoutes + Environment.NewLine;
                if (!string.IsNullOrEmpty(travelComment))
                    note += travelComment + Environment.NewLine;

                note = note.Trim();
                note = Regex.Replace(note, @"^\s*$\n|\r", string.Empty, RegexOptions.Multiline).TrimEnd();

                meeting.Open = IsOpen(openFormat);
                meeting.OpenFormat = openFormat;
                meeting.Format = formats;
                meeting.Note = note;
                meeting.Wheelchair = wheelchair == "Yes";
                meeting.ScrapedDetails = true;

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

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (meeting.Title == "Super Sunday" && meeting.Venue == "Friend's Meeting House" && meeting.Postcode == "GL1 1UA")
            {
                meeting.Address = "House Greyfriars Southgate Street Gloucester";
                meeting.Postcode = "GL1 1TS";
            }

            if (meeting.Title == "Step & Tradition" && meeting.Venue == "St Paul's Centre" && meeting.Postcode == "JE2 3WP")
            {
                meeting.Postcode = "JE2 3RL";
                meeting.Latitude = -2.1075014;
                meeting.Longitude = 49.1853756;
            }

            if (meeting.Title == "Step and Chair" && meeting.Venue == "Turning Point - Lantern Hall" && meeting.Postcode == "CR0 1SE")
                meeting.Postcode = "CR0 1SH";

            return meeting;
        }
    }
}
