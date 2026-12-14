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
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Policy;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Xml.Serialization;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TaskbarClock;

namespace RMF.MeetingWebsiteScraper.Scrapers.AA.GB
{
    /*
    XPath Notes
    ===========
    .  = current node
    *  = select any element (no need to specifiy type)
    // = relative path (anything under current node)
    /  = absolute path (has to be directly under node)
    */

    public class MeetingScraper : MeetingScraperBase, IMeetingScraper
    {
        public static bool ScrapeAllPages = true;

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
          
                var response = await pupeteerPage.GoToAsync("https://www.alcoholics-anonymous.org.uk/find-a-meeting/?lat&lng&form=in_person&view=list&sort&location=" + region.Name + "&meeting_page=100", new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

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

                // Add meeting details to return list.
                var meetings = new List<Meeting>();

                // Select pagination div.
                var pageNumberSelect = htmlDoc.DocumentNode.SelectNodes(".//div[@class='wp-pagination']/span[contains(@class,'current')]");
                if (pageNumberSelect == null)
                    return meetings;
                var lastPageNumber = Int32.Parse(pageNumberSelect.FirstOrDefault().InnerText.Replace("\n", String.Empty));

                // Loop through result pages.
                for (var page = 1; page <= lastPageNumber; page++)
                {
                    // Add page of meetings.
                    meetings.AddRange(await ScrapePage(organisation, region, page, cancellationToken));

                    // Exit early if only scraping first page for testing.
                    if (!ScrapeAllPages)
                        break;
                }

                return meetings;
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }
        public async Task<IEnumerable<Meeting>> ScrapePage(Organisation organisation, Region region, int page, CancellationToken cancellationToken = default(CancellationToken))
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

                var response = await pupeteerPage.GoToAsync("https://www.alcoholics-anonymous.org.uk/find-a-meeting/?lat&lng&form=in_person&view=list&sort&location=" + region.Name + "&meeting_page=" + page, new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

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

                // Add meeting details to return list.
                var meetings = new List<Meeting>();

                // Select meeting rows.
                var meetingItems = htmlDoc.DocumentNode.SelectNodes(".//div[@class='meeting-card']");

                foreach (var meetingItem in meetingItems)
                {
                    // Day.
                    string day = null;
                    var dayNode = meetingItem.SelectSingleNode(".//div[@class='card-heading']");
                    if (dayNode != null)
                    {
                        day = dayNode.InnerText.Trim();
                        if (String.IsNullOrEmpty(day))
                            continue;
                    }

                    // Creates a TextInfo based on the "en-US" culture.
                    var textInfo = new CultureInfo("en-US", false).TextInfo;

                    // Title.
                    string title = null;
                    var titleNode = meetingItem.SelectSingleNode(".//h3[@class='meeting-card__heading']");
                    if (titleNode != null)
                    {
                        title = HttpUtility.HtmlDecode(titleNode.InnerText.Trim().ToLower());
                        title = textInfo.ToTitleCase(title);
                    }

                    // Address.
                    string address = null;
                    var addressNode = meetingItem.SelectSingleNode(".//h3[@class='meeting-card__heading']").NextSibling.NextSibling;
                    if (addressNode != null)
                    {
                        address = HttpUtility.HtmlDecode(addressNode.InnerText.Trim().ToLower());
                        address = textInfo.ToTitleCase(address);
                    }

                    // Venue.
                    var addressSplit = address.Split(',');
                    string venue = null;
                    if (!Regex.IsMatch(addressSplit[0], @"^\d+"))
                    {
                        venue = addressSplit[0].Trim();
                        venue = venue.TrimEnd('.');
                        venue = HttpUtility.HtmlDecode(venue);
                        address = address.Replace(addressSplit[0] + ",", string.Empty).Trim();
                    }

                    // Replace region.
                    address = address.Replace("," + addressSplit.Last(), "");

                    // Meeting headings.
                    var meetingHeadingNodes = meetingItem.SelectNodes(".//dt[@class='meeting-details-list__heading']");

                    bool validStartTime = false;
                    bool validEndTime = false;
                    DateTime timeStart = DateTime.Now;
                    DateTime timeEnd = DateTime.Now;
                    string duration = null;
                    string postcode = null;
                    if (meetingHeadingNodes != null)
                    {
                        foreach (var meetingHeadingNode in meetingHeadingNodes)
                        {
                            var heading = meetingHeadingNode.InnerText.Trim().ToLower();
                            // Time node.
                            if (heading.Contains("time"))
                            {
                                // Meeting time.
                                string timeString = null;
                                var timeNode = meetingHeadingNode.NextSibling.NextSibling;
                                if (timeNode != null)
                                    timeString = timeNode.InnerText.Trim();

                                var timeSplit = timeString.Split(new string[] { "–" }, StringSplitOptions.None);
                                if (timeSplit.Length == 2)
                                {
                                    var startTimeString = timeSplit[0].Trim();
                                    var endTimeString = timeSplit[1].Trim();
                                    validStartTime = DateTime.TryParse(startTimeString, out timeStart);
                                    validEndTime = DateTime.TryParse(endTimeString, out timeEnd);

                                    // Duration.
                                    if (validStartTime && validEndTime)
                                    {
                                        var durationTime = timeEnd.Subtract(timeStart);
                                        duration = durationTime.Hours + "hr " + (durationTime.Minutes != 0 ? durationTime.Minutes + "mins" : string.Empty);
                                    }
                                }
                                else
                                {
                                    timeString = timeString.Trim();
                                    validStartTime = DateTime.TryParse(timeString, out timeStart);
                                }
                            }
                            else if (heading.Contains("postcode"))
                            {
                                // Postcode.      
                                var postcodeNode = meetingHeadingNode.NextSibling.NextSibling;
                                if (postcodeNode != null)
                                    postcode = postcodeNode.InnerText.Trim();
                            }
                        }
                    }

                    // Meeting access.
                    var wheelchair = false;
                    var hearing = false;
                    var sign = false;
                    var chit = false;
                    var meetingAccessNodes = meetingItem.SelectNodes(".//span[@class='meeting-access__item']");
                    if (meetingAccessNodes != null)
                    {
                        foreach (var meetingAccessNode in meetingAccessNodes)
                        {
                            var value = meetingAccessNode.GetAttributeValue("title", "");
                            if (value == "Wheelchair Access")
                                wheelchair = true;
                            else if (value == "Hearing Aid Loop")
                                hearing = true;
                            else if (value == "Sign Language")
                                sign = true;
                            else if (value == "Chit System")
                                chit = true;
                        }
                    }

                    // Meeting code.
                    string meetingCode = null;
                    var moreLinkNode = meetingItem.SelectSingleNode(".//div[@class='meeting-card__more']/a");
                    if (moreLinkNode != null)
                    {
                        Uri moreUri = new Uri(moreLinkNode.GetAttributeValue("href", ""));
                        meetingCode = moreUri.Segments.Last().Split('?')[0];
                    }

                    // Add meeting to return list.
                    var meeting = new Meeting()
                    {
                        Title = title,
                        Time = validStartTime ? timeStart.ToString("HH:mm") : null,
                        Duration = duration,
                        Postcode = !string.IsNullOrEmpty(postcode) ? postcode : null,
                        Venue = venue != null ? venue : null,
                        Address = address,
                        Code = meetingCode,
                        Day = day,
                        Hearing = hearing,
                        Wheelchair = wheelchair,
                        Chit = chit,
                        MeetingType = organisation.Name,
                        MeetingTypeNamespace = organisation.Namespace.ToUpper()
                    };


                    // Only add region information if available. (Postcode scraping will have no region)
                    if (region != null)
                    {
                        meeting.Region = region.Name;
                        meeting.RegionArea = region.Area;
                        meeting.RegionAreaOrder = region.AreaOrder;
                        meeting.RegionIdentifier = region.Identifier;
                        meeting.RegionIdentifierType = region.IdentifierType;
                        meeting.Country = region.Country;
                    }

                    meeting = FixInvalidMeeting(meeting);
                    meeting = NormalizeMeetingFields(meeting);

                    if (meeting != null)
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

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (meeting == null)
                return meeting;

            // Launch headless browser.
            var browser = await Puppeteer.LaunchAsync(new LaunchOptions
            {
                ExecutablePath = FilePathHelper.GetHeadlessBrowserPath(),
                Headless = false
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
                var session = await page.Target.CreateCDPSessionAsync();
                var windowId = await session.SendAsync("Browser.getWindowForTarget");
                await session.SendAsync("Browser.setWindowBounds", JObject.Parse($"{{windowId:{windowId.Value<int>("windowId")}, bounds: {{windowState: \"minimized\"}}}}"));

                var response = await page.GoToAsync("https://www.alcoholics-anonymous.org.uk/meeting/" + meeting.Code, new NavigationOptions
                {
                    WaitUntil = new[] { WaitUntilNavigation.DOMContentLoaded }
                });

                // Throw exception if response status code is not OK.
                if (response.Status != HttpStatusCode.OK)
                    throw new ServiceUnavailableException(response.Status);

                // Store the HTML of the current page.
                var content = await page.GetContentAsync();
                TotalResponseSizeBytes += content.Length * sizeof(Char);

                // Read into HtmlAgilityPack HtmlDocument.
                var htmlDoc = new HtmlDocument();
                htmlDoc.LoadHtml(content);

                // Close browser.
                await browser.CloseAsync();

                // Check if add to calendar button exists otherwise online and exclude.
                var addToCalendar = htmlDoc.DocumentNode.SelectNodes(".//button[contains(@class,'dropdown-toggle')]");
                if (addToCalendar == null)
                {
                    meeting.Time = null; // 6remove time make meeting invalid.
                    return meeting;
                }

                // Get details and address venue.
                var detailsNode = htmlDoc.DocumentNode.SelectNodes(".//dl[@class='meeting-details-list']").Last();
                var detailsContentNode = detailsNode.SelectNodes(".//dt[@class='meeting-details-list__heading']");

                var openFormat = string.Empty;
                var notice = string.Empty;
                foreach (var detail in detailsContentNode)
                {
                    var heading = detail.InnerText.Trim();
                    if (heading.ToLower().Contains("open") || heading.ToLower().Contains("closed:"))
                    {
                        openFormat = detail.NextSibling.InnerText;
                        openFormat = StringUtil.StripHTML(heading).Trim();
                    }

                    if (heading.ToLower().Contains("note"))
                    {
                        notice = detail.NextSibling.NextSibling.InnerText;
                        notice = StringUtil.StripHTML(notice).Trim();
                        notice = notice.Replace("Please note:", "").Trim();
                        notice = HttpUtility.HtmlDecode(notice);
                    }

                }
                notice = notice.Replace("\r\n", Environment.NewLine);

                meeting.Open = IsOpen(openFormat); 
                meeting.OpenFormat = openFormat.Replace("Open: ", string.Empty);
                meeting.Note = notice;
                meeting.ScrapedDetails = true;

                meeting = FixInvalidMeeting(meeting);
                meeting = NormalizeMeetingFields(meeting);

                return meeting;
            }
            catch (PuppeteerException) when (cancellationToken.IsCancellationRequested)
            {
                await browser.CloseAsync();
                throw new OperationCanceledException();
            }
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (meeting.Postcode == "EX13 5EB")
            {
                meeting.Latitude = 50.783259;
                meeting.Longitude = -2.996574;
            }

            if (meeting.Postcode == "G14 0UG")
            {
                meeting.Latitude = 55.873482;
                meeting.Longitude = -4.336372;
            }

            if(meeting.Postcode == "CR0 1SH")
            {
                meeting.Postcode = "CR0 1SE";
            }

            if (meeting.Postcode == "TS26 9HT" && meeting.Title == "Hartlepool Big Book Study")
            {
                meeting.Venue = "Salvation Army Church Hall";
                meeting.Address = "Salvation Army Church Hall, Park Rd";
            }

            if (meeting.Postcode == "W3 9DE")
            {
                meeting.Venue = meeting.Venue.Replace(" (Old HSBC Bank)", string.Empty);
                meeting.Address = "199, 201 High St, Acton";
            }

            if (meeting.Title == "Acton: Into Action In Acton Step & Tradition")
                meeting.Address = "199, 201 High St, Acton";

            if (meeting.Address.Contains(",199 - 201 Acton High St"))
                meeting.Address = meeting.Address.Replace(",199 - 201 Acton High St", string.Empty);

            if (meeting.Title == "Bedford Wixams Beginners")
            {
                meeting.Address = meeting.Address.Replace(" (Opp Budgens)", string.Empty);
                meeting.Address += ", Bedford";
            }

            if (meeting.Postcode == "GL13 9BD")
                meeting.Postcode = "GL13 9BP";

            if (meeting.Postcode == "G82 2XX")
            {
                meeting.Postcode = "G82 2RD";
                meeting.Address = "5 Poplar Rd, Dumbarton";
                meeting.Venue = null;
            }

            if (meeting.Postcode == "L2 8GW")
                meeting.Venue = "Liverpool Parish Church";

            if (meeting.Postcode == "BP20 4FX")
                meeting.Postcode = "NP20 4FX";

            if (meeting.Postcode == "ST16 3DU")
            {
                meeting.Venue = "The Northfields Centre";
                meeting.Address = "Stafford";
            }

            if (meeting.Postcode == "G71 7PE")
                meeting.Venue = "The Castle Rooms";

            if (meeting.Venue == "155-160 Brooklands Ave")
            {
                meeting.Venue = null;
                meeting.Postcode = "MK42 6AB";
                meeting.Address = meeting.Address.Replace(" (Opp Budgens)", string.Empty);
            }

            if(meeting.Address.Contains("452 Streatham High Rd(Entrance via car park on Westfield Rd approach)"))
            {
                meeting.Address = "452 Streatham High Rd (Entrance via car park on Westfield Rd approach)";
            }

            // Meeting group concious has decided it is an open meeting.
            if(meeting.Title == "South Hornchurch Big Book Study" &&  meeting.Postcode == "RM13 7XT")
            {
                meeting.Open = true;
                return meeting;
            }    

            // Fix for Isle of Man meetings in Liverpool City region.
            if (meeting.Postcode == "IM1 3EY" || meeting.Postcode == "IM1 2LY")
                return null;

            // Fix incorrect region information.
            var postcode = meeting.Postcode;

            // Bournemouth District region.
            if (postcode == "SP6 3HD" || postcode == "BH31 6DR" || postcode == "BH24 1DN" || postcode == "BH22 0AR")
                meeting.Region = null;

            // Plymouth.
            if (postcode == "PL19 0AW" || postcode == "PL6 7TR")
                meeting.Region = null;

            // East Herts or West Essex.
            if (postcode == "CB10 1AA")
                meeting.Region = null;

            // Milton Keynes.
            if (postcode == "LU6 3AH")
                meeting.Region = null;

            // North Thames.
            if (postcode == "CM77 8DQ" || postcode == "CM1 7AH" || postcode == "CM1 2DU" || postcode == "CM1 2XB" ||
                postcode == "CM2 0AW" || postcode == "CM2 0JD" || postcode == "CM2 0PP" || postcode == "CM2 0HG")
                meeting.Region = null;

            // Birmingham.
            if (postcode == "WR5 1PJ" || postcode == "WR9 8AW" || postcode == "B98 7DQ" || postcode == "B60 1AS" ||
                postcode == "CV9 1EX" || postcode == "B79 7RH")
                meeting.Region = null;

            // Manchester.
            if (postcode == "CW10 9EB" || postcode == "CW8 2NF" || postcode == "CW8 1ER" || postcode == "CW9 5HH" ||
                postcode == "CW9 5EA" || postcode == "CW9 5DP" || postcode == "CW9 7PU" || postcode == "WA16 6BY")
                meeting.Region = null;

            // North West.
            if (postcode == "CA10 3RU" || postcode == "CA13 9LU" || postcode == "CA11 7YA")
                meeting.Region = null;

            // Durham and Cleveland.
            if (postcode == "DL11 6QT")
                meeting.Region = null;

            // South Yorkshire and North East Derbyshire.
            if (postcode == "S42 5RB" || postcode == "S40 4AG" || postcode == "S40 1QU")
                meeting.Region = null;

            // Sunderland and District.
            if (postcode == "DH3 3EB")
                meeting.Region = null;

            // Tyne and Northumbria.
            if (postcode == "NE49 0AH" || postcode == "NE46 3LS" || postcode == "NE42 5HH")
                meeting.Region = null;

            // Hastings and Rother.
            if (postcode == "TN5 7BB" || postcode == "TN31 7HE" || postcode == "TN31 7LB" || postcode == "TN33 0EA")
                meeting.Region = null;

            // Brighton Area.
            if (postcode == "BN7 2AH" || postcode == "BN7 2LE")
                meeting.Region = null;

            // East London.
            if (postcode == "BN22 8AG" || postcode == "BN27 2BH" || postcode == "TN21 8LB" || postcode == "TN6 1HA" ||
                postcode == "TN13 2LL" || postcode == "TN13 3TJ")
                meeting.Region = null;

            // London Chelsea (bad data postcode is appearing in Australia).
            if (postcode == "SW3 5SZ")
                meeting = null;

            if (postcode == "TN17 3HA" || postcode == "TN12 6DZ" || postcode == "TN13 3TJ" || postcode == "TN14 7AH" ||
                postcode == "BR6 6AA" || postcode == "BR2 8PE" || postcode == "BR2 8LB" || postcode == "BR2 7BA" ||
                postcode == "BR2 9JG" || postcode == "BR2 9RZ" || postcode == "BR1 1HU")
                meeting.Region = null;

            // London North Middlesex.
            if (postcode == "NW2 1RL")
                meeting.Region = null;

            // London North West.
            if (postcode == "HA8 0HQ" || postcode == "HA8 7JE" || postcode == "NW7 2JB")
                meeting.Region = null;

            // London West End.
            if (postcode == "N1 0XF" || postcode == "SE5 8RW" || postcode == "SE17 3QU" || postcode == "SE11 4JQ" ||
                postcode == "SW1P 3BU" || postcode == "SE1 8LN")
                meeting.Region = null;

            // London Westway.
            if (postcode == "SW13 0NX" || postcode == "W5 5QT")
                meeting.Region = null;

            // London North East.
            if (postcode == "N8 0LG" && meeting.Venue == "60-62 Alexandra Rd (Mtg Rm is on the jctn of Alexander Rd/Arnold Bennett Way)")
                meeting.Venue = null;

            if (postcode == "N8 0LG" || postcode == "N22 8HE")
                meeting.Region = null;

            // London, Croydon, Epsom and Surrey.
            if (postcode == "KT20 7RR")
                meeting.Region = null;

            // London South East (East).
            if (postcode == "SE2 9EU")
                meeting.Region = null;

            // Edinburgh and Midloathian.
            if (postcode == "EH22 3ND")
                meeting.Region = null;

            // Forth Valley.
            if (postcode == "FK17 8AL" || postcode == "FK21 8TN")
                meeting.Region = null;

            // Kelvin Valley.
            if (postcode == "G65 0NA")
                meeting.Region = null;

            // Dundee and Area.
            if (postcode == "DD4 8DB" || postcode == "DD5 1DW")
                meeting.Region = null;

            // Angus and District.
            if (postcode == "DD8 2EG" || postcode == "DD9 6EU")
                meeting.Region = null;

            // Aberdeen and District.
            if (postcode == "AB45 1AR")
                meeting.Region = null;

            // North and East Ayshire.
            if (postcode == "KA27 8BY")
                meeting.Region = null;

            // Glasgow North West.
            if (postcode == "G75 0AE")
                meeting.Region = null;

            // Glasgow South (bad data postcode is appearing in Chicargo US).
            if (postcode == "G43 1NY")
                meeting = null;

            if (postcode == "F92 X611" || postcode == "F92 H60P" || postcode == "F93 N403" ||
                postcode == "KA29 0AD" || postcode == "KA25 7DJ" || postcode == "PA12 4AJ")
                meeting.Region = null;

            // Derry.
            if (postcode == "BT47 4LD" || postcode == "BT46 5JE")
                meeting.Region = null;

            // Kerry. 
            if (postcode == "V23 R726")
                meeting.Region = null;

            // Remove non UK meetings.
            if (meeting != null && !String.IsNullOrEmpty(meeting.Title))
            {
                if (meeting.Title.Contains("Cyprus") ||
                    meeting.Title.Contains("Germany") ||
                    meeting.Title.Contains("Lefkosa") ||
                    meeting.Title.Contains("Netherlands") ||
                    meeting.Title.Contains("Valencia"))
                    meeting = null;
            }

            return meeting;
        }
    }
}
