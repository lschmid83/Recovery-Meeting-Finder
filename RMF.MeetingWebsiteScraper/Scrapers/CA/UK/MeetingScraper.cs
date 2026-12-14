using HtmlAgilityPack;
using MihaZupan;
using Newtonsoft.Json.Linq;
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
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.UK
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

                var response = await pupeteerPage.GoToAsync("https://meetings.cocaineanonymous.org.uk/meetings/?tsml-day=any&tsml-region=" + region.Identifier + "&tsml-attendance_option=in_person", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                await pupeteerPage.SetViewportAsync(new ViewPortOptions() { Width = 1920, Height = 1080 });


                await pupeteerPage.WaitForTimeoutAsync(8000);
                await pupeteerPage.Mouse.ClickAsync(1342, 420, new PuppeteerSharp.Input.ClickOptions { Button = PuppeteerSharp.Input.MouseButton.Right });
                await pupeteerPage.WaitForTimeoutAsync(8000);


                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Store the HTML of the current page.
                var content = await pupeteerPage.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Close browser.
                await browser.CloseAsync();

                var meetingTableRows = htmlDoc.DocumentNode.SelectNodes(".//tbody[@id='meetings_tbody']/tr");

                // Add meeting details to return list.
                var meetings = new List<Meeting>();
                if (meetingTableRows == null)
                    return meetings;

                foreach (var row in meetingTableRows)
                {
                    var day = row.SelectSingleNode(".//td[@class='time']/span").InnerText.Trim();
                    if (day == "Appointment")
                        continue;
                    var timeString = row.SelectSingleNode(".//td[@class='time']/span/following-sibling::span").InnerText.Trim();

                    if (timeString == "Noon")
                        timeString = "12:00";

                    var validTime = DateTime.TryParse(timeString, out DateTime time);

                    string title = null;
                    var titleNode = row.SelectSingleNode(".//td[@class='name']/a");
                    if (titleNode != null)
                        title = titleNode.InnerText;

                    var venue = row.SelectSingleNode(".//td[@class='location']").InnerText.Trim();
                    venue = venue.Replace("In-person and Online", string.Empty).Trim();
                    venue = venue.TrimEnd('.');

                    var address = String.Empty;
                    var addressNode = row.SelectSingleNode(".//td[@class='address notranslate']");
                    if (addressNode != null)
                    {
                        var addressSplit = addressNode.InnerHtml.Split(new string[] { "<br>" }, StringSplitOptions.None);
                        foreach (var addressLine in addressSplit)
                        {
                            if (!String.IsNullOrEmpty(addressLine))
                                address += addressLine + ",";
                        }
                    }

                    var postcode = string.Empty;
                    var fullPostcodeMatch = StringUtil.ContainsPostcodeUk(address);
                    var partialPostcodeMatch = StringUtil.ContainsFirstPartPostcodeUk(address);

                    if (!string.IsNullOrEmpty(fullPostcodeMatch.Value))
                        address = address.Replace(fullPostcodeMatch.Value, string.Empty);

                    if (!string.IsNullOrEmpty(partialPostcodeMatch.Value))
                        address = address.Replace(partialPostcodeMatch.Value, string.Empty);

                    address = address.Replace(" ,", ",");
                    address = address.Replace("UK,", string.Empty);
                    address = address.Replace("United Kingdom", string.Empty);
                    address = address.TrimEnd(',');

                    var codeNode = row.SelectSingleNode(".//td[@class='name']/a");
                    var codeHref = codeNode.Attributes["href"].Value;
                    var code = codeHref.Split('/')[4];

                    var meeting = new Meeting()
                    {
                        Day = day,
                        Time = validTime ? time.ToString("HH:mm") : null,
                        Title = title,
                        Venue = venue,
                        Address = address,
                        Postcode = !string.IsNullOrEmpty(fullPostcodeMatch.Value) ? fullPostcodeMatch.Value.ToUpper() : null,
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

            // Request HTML.
            var client = GetRestClient();
            var request = new RestRequest("https://meetings.cocaineanonymous.org.uk/meetings/" + meeting.Code + "/?tsml-day=any&tsml-region=" + meeting.RegionIdentifier + "&tsml-type=F2F", Method.GET);
            var response = await client.ExecuteAsync(request, cancellationToken);
            TotalResponseSizeBytes += response.ContentLength;

            // Throw exception if response status code is not OK.
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ServiceUnavailableException(response.StatusCode);

            // Read into HtmlAgilityPack HtmlDocument.
            var htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(response.Content);

            var timeNode = htmlDoc.DocumentNode.SelectSingleNode(".//p[@class='meeting-time']");
            var timeString = timeNode.InnerText.Split(',')[1].Trim();
            var timeSplit = timeString.Split(new string[] { "to" }, StringSplitOptions.None);
            string timeStartString = null;
            string timeEndString = null;
            
            if(timeSplit != null) 
                timeStartString = timeSplit[0].Trim();

            if (timeSplit != null && timeSplit.Length == 2)
                timeEndString = timeSplit[1].Trim();

            if (timeStartString == "Noon")
                timeStartString = "12:00";

            if (timeEndString == "Noon")
                timeEndString = "12:00";

            DateTime timeStart;
            var validStartTime = DateTime.TryParse(timeStartString, out timeStart);

            DateTime timeEnd;
            var validEndTime = DateTime.TryParse(timeEndString, out timeEnd);

            TimeSpan duration = new TimeSpan();
            if (validStartTime && validEndTime)
                duration = timeEnd.Subtract(timeStart);

            var format = string.Empty;
            var meetingFormats = htmlDoc.DocumentNode.SelectNodes(".//ul[@class='meeting-types']/li");
            if (meetingFormats != null)
            {
                foreach (var node in meetingFormats)
                {
                    format += node.InnerText.Trim() + ",";
                }
                format = format.Trim();
                format = format.TrimEnd(',');
            }
            format = format.Replace(",,", ",");

            var openFormat = string.Empty;
            var meetingType = htmlDoc.DocumentNode.SelectSingleNode(".//p[@class='meeting-type-description']");
            if (meetingType != null && (meetingType.InnerText.ToLower().Contains("open") || meetingType.InnerText.ToLower().Contains("closed")))
                openFormat = meetingType.InnerText;

            var notice = string.Empty;
            var noticeNodes = htmlDoc.DocumentNode.SelectNodes(".//section[@class='meeting-notes']/p");
            if (noticeNodes != null)
            {
                foreach (var noticeNode in noticeNodes)
                {
                    if (!String.IsNullOrEmpty(noticeNode.InnerText))
                        notice += noticeNode.InnerText.Trim().Replace("\n", Environment.NewLine) + Environment.NewLine;
                }

                notice = notice.Trim();
                notice = notice.Replace("Please note:", "").Trim();
                notice = WebUtility.HtmlDecode(notice);
            }

            var extraItemNodes = htmlDoc.DocumentNode.SelectNodes(".//li[contains(@class, 'list-group-item')]");

            if (extraItemNodes != null)
            {
                foreach (var extraItemNode in extraItemNodes)
                {
                    var headingNode = extraItemNode.SelectSingleNode(".//h3");
                    if (headingNode != null && headingNode.InnerText.Trim().Contains("Online Meeting"))
                    {
                        string zoomUrl = null;

                        var zoomLinkHref = extraItemNode.SelectSingleNode(".//a").Attributes["href"].Value;
                        zoomUrl = "Zoom link: " + "<a href='" + zoomLinkHref + "'" + " target='_blank'>" + zoomLinkHref + "</a>";

                        if (zoomUrl != null)
                        {
                            if (!String.IsNullOrEmpty(notice))
                                notice = zoomUrl + Environment.NewLine + notice;
                            else
                                notice = zoomUrl;
                        }
                    }

                    var groupDistrictNode = extraItemNode.SelectSingleNode(".//section[@class='group-district']");
                    if (groupDistrictNode != null)
                    {
                        if (!String.IsNullOrEmpty(groupDistrictNode.InnerText))
                        {
                            var groupDistrict = "Group district: " + groupDistrictNode.InnerText;
                            if (!String.IsNullOrEmpty(notice))
                                notice += Environment.NewLine + groupDistrict;
                            else
                                notice = groupDistrict;
                        }
                    }
                }
            }

            // Venue.
            var venue = htmlDoc.DocumentNode.SelectSingleNode(".//a[contains(@class,'list-group-item-location')]/h3[@class='list-group-item-heading notranslate']").InnerText.Trim();

            // Address.
            var address = htmlDoc.DocumentNode.SelectSingleNode(".//a[contains(@class,'list-group-item-location')]/p[@class='location-address notranslate']").InnerHtml.Trim();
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
            address = address.TrimEnd(',');

            meeting.Venue = venue;
            meeting.Address = address;
            meeting.Postcode = postcode;
            meeting.Time = timeStart.ToString("HH:mm");
            meeting.Duration = validStartTime && validEndTime ? DateTimeUtil.ConvertTimeToDuration(duration) : null;
            meeting.Format = format;
            meeting.OpenFormat = openFormat;
            meeting.Note = notice;
            meeting.Open = IsOpen(meeting.OpenFormat);
            meeting.Wheelchair = IsWheelchair(meeting.Format) || IsWheelchair(meeting.Note);
            meeting.Chit = IsChit(meeting.Format) || IsChit(meeting.Note);
            meeting.ScrapedDetails = true;

            meeting = FixInvalidMeeting(meeting);
            meeting = NormalizeMeetingFields(meeting);

            return meeting;
        }

        public Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (meeting.Postcode == "SS4 1AS" && meeting.Title == "Rochford We Can Recover")
                return null;

            return meeting;
        }
    }
}
