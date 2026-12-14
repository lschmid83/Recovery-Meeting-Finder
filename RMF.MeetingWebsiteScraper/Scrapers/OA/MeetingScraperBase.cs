using HtmlAgilityPack;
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
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.OA
{
    public abstract class MeetingScraperBase : RMF.MeetingWebsiteScraper.Scrapers.MeetingScraperBase
    {
        public MeetingScraperBase(IProxy proxy, IGeoLocationService geoLocationService) : base(proxy, geoLocationService)
        {
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request API method.
            var client = GetRestClient();

            /*
            var request = new RestRequest("https://oa.org/wp/wp-admin/admin-ajax.php", Method.POST);
            request.AlwaysMultipartFormData = true;
            request.AddParameter("action", "get_meetings");
            request.AddParameter("country", "other");
            request.AddParameter("city", region.Name);
            request.AddParameter("other_country", country);
            request.AddParameter("distance", "25");
            request.AddParameter("limit", "100");
            */

            var request = new RestRequest("https://oa.org/find-a-meeting/?type=0&country=Other&city=" + region.Name + "&other_country=" + country + "&sort=ASC&distance=25&limit=20&paged=1&submit=true", Method.POST);

            var response = await client.ExecuteAsync(request, cancellationToken);
            TotalResponseSizeBytes += response.ContentLength;

            // Throw exception if response status code is not OK.
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ServiceUnavailableException(response.StatusCode);

            // Read into HtmlAgilityPack HtmlDocument.
            var htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(response.Content);

            // Search for all meeting elements.
            var meetingDivs = htmlDoc.DocumentNode.SelectNodes("//div[contains(@class,'meeting ')]");

            // Add meeting details to return list.
            var meetings = new List<Meeting>();
            if (meetingDivs == null)
                return meetings;

            foreach (var div in meetingDivs)
            {
                var meetingDateNode = div.SelectSingleNode(".//div[@class='meeting--date']");
                if (meetingDateNode == null)
                    continue;
                var meetingDate = meetingDateNode.InnerText.Trim();

                var day = meetingDate.Split(' ')[0];
                var timeString = meetingDate.Split(' ')[1] + " " + meetingDate.Split(' ')[2];
                var validTime = DateTime.TryParse(timeString, out DateTime parsedTime);
                var time = validTime ? parsedTime.ToString("HH:mm") : null;

                var open = false;
                var meta = div.SelectSingleNode(".//div[@class='meeting--meta']").InnerText.Trim();
                if (meta.Contains("Meeting WITH visitors (open)"))
                    open = true;

                var venue = div.SelectSingleNode(".//div[@class='meeting--name']").InnerText.Trim();
                venue = venue.TrimEnd('.').ToLower();
                if (venue.Contains("suspended") || venue.Contains("virtually") || venue.Contains("closed"))
                    continue;

                var address = div.SelectSingleNode(".//div[@class='meeting--address']").InnerText.Trim()
                    .Replace("\t", string.Empty)
                    .Replace("\n", string.Empty)
                    .Replace("    ", ",")
                    .Replace(",  ", ",")
                    .Replace(", , ", ",")
                    .Replace(", ", ",")
                    .Replace(" ,,", ",,")
                    .Replace(",,", ",")
                    .Trim();

                address = address.Replace(",England", string.Empty);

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
                address = address.Replace(",,", ",");
                address = address.Replace(",,", ",");

                if (!String.IsNullOrEmpty(postcode))
                    postcode = postcode.ToUpper();

                var contact = div.SelectSingleNode(".//div[@class='meeting--contact']");
                var contactName = contact.SelectSingleNode(".//div[@class='meeting--contact--name']").InnerText.Trim();
                var contactNumber = contact.SelectSingleNode(".//div[@class='meeting--contact--phone']").InnerText.Trim();

                var metaData = div.SelectSingleNode(".//div[contains(@class,'meeting--meta')]")
                               .InnerHtml.Split(new string[] { "<br>" }, StringSplitOptions.None);

                string openFormat = null;
                string language = null;
                string format = null;
                string code = null;
                string meetingComment = null;
                string intergroupNumber = null;
                string intergroupName = null;
                string intergroupPhone = null;

                foreach (var detail in metaData)
                {
                    if (detail.Contains("<strong>Open/Closed: </strong>"))
                    {
                        openFormat = detail.Replace("<strong>Open/Closed: </strong>", string.Empty)
                                            .Replace("\n", string.Empty)
                                            .Trim();
                    }

                    if (detail.Contains("<strong>Language: </strong>"))
                    {
                        language = detail.Replace("<strong>Language: </strong>", string.Empty)
                            .Replace("\n", string.Empty)
                            .Trim();
                    }

                    if (detail.Contains("<strong>Specific topic: </strong>"))
                    {
                        format = detail.Split(new string[] { "<span class=\"find-a-meeting-info\"" }, StringSplitOptions.None)[0].Replace("<strong>Specific topic: </strong>", string.Empty)
                            .Replace("\n", string.Empty)
                            .Trim();
                    }
                }

                var details = div.SelectSingleNode(".//div[contains(@class,'info-row')]").InnerHtml;
                var detailsExtendedDivNode = div.SelectSingleNode(".//div[contains(@class,'meeting-detail')]/div");

                if(detailsExtendedDivNode != null)
                    details = details.Replace(detailsExtendedDivNode.InnerHtml, string.Empty);
  
                var detailsLines = details.Split(new string[] { "<br>" }, StringSplitOptions.None);

                foreach (var detail in detailsLines)
                {
                    if (detail.Contains("<strong>Meeting #:</strong>"))
                    {
                        code = detail.Replace("<strong>Meeting #:</strong>", string.Empty)
                            .Replace("\n", string.Empty)
                            .Trim();
                    }

                    if (detail.Contains("<strong>Notes: </strong>"))
                    {
                        meetingComment = detail.Replace("<strong>Notes: </strong>", string.Empty)
                            .Replace("\n", string.Empty)
                            .Trim();
                        meetingComment = meetingComment.Replace("Please note:", "");
                        meetingComment = meetingComment.Replace("<div></div>", "");
                        meetingComment = Regex.Replace(meetingComment, @"http[^\s]+", "");
                        meetingComment = meetingComment.Trim();
                    }
                }

                var detailsExtendedNode = div.SelectSingleNode(".//div[contains(@class,'meeting-detail')]/div");
                if (detailsExtendedNode != null)
                {
                    var detailsExtended = detailsExtendedNode.InnerHtml.Split(new string[] { "<br>" }, StringSplitOptions.None);

                    // website

                    foreach (var detail in detailsExtended)
                    {
                        if (detail.Contains("<strong>Intergroup #:</strong>"))
                        {
                            intergroupNumber = detail.Replace("<strong>Intergroup #:</strong>", string.Empty)
                                .Replace("\n", string.Empty)
                                .Trim();
                        }

                        if (detail.Contains("<strong>Intergroup name:</strong>"))
                        {
                            intergroupName = detail.Replace("<strong>Intergroup name:</strong>", string.Empty)
                                .Replace("\n", string.Empty)
                                .Trim();
                        }

                        if (detail.Contains("<strong>Phone #:</strong>"))
                        {
                            intergroupPhone = detail.Replace("<strong>Phone #:</strong>", string.Empty)
                                .Replace("\n", string.Empty)
                                .Trim();
                            intergroupPhone = intergroupPhone.Replace("07 ", "07");
                        }
                    }
                }

                string note = string.Empty;

                if (!String.IsNullOrEmpty(contactName))
                    note += "Contact: " + contactName + " " + contactNumber + Environment.NewLine;

                if (!String.IsNullOrEmpty(meetingComment))
                    note += "Meeting Comment: " + meetingComment + Environment.NewLine;

                if (!String.IsNullOrEmpty(language))
                    note += "Language: " + language + Environment.NewLine;

                if (!String.IsNullOrEmpty(intergroupNumber))
                    note += "Integroup Number: " + intergroupNumber + Environment.NewLine;

                if (!String.IsNullOrEmpty(intergroupName))
                    note += "Integroup Name: " + intergroupName + Environment.NewLine;

                if(!String.IsNullOrEmpty(intergroupPhone))
                    note += "Integroup Phone: " + intergroupPhone; 

                note = note.Trim();

                // Special cases: The Lions Mind Centre, Town Arsenal, St Peter Port
                //https://www.guernseymind.org.gg/guernsey/lions-mind-centre

                double lon = 0;
                double lat = 0;

                if (postcode == "GY11PL")
                {
                    postcode = "GY1 1UW";
                    lon = -2.5428157000000002;
                    lat = 49.45821325;
                }

                var meeting = new Meeting()
                {
                    Title = "OA Meeting",
                    Day = day,
                    Time = time,
                    Venue = venue,
                    Address = address,
                    Postcode = postcode,
                    Longitude = lon,
                    Latitude = lat,
                    Code = code,
                    Format = WebUtility.HtmlDecode(format),
                    Open = open,
                    Wheelchair = IsWheelchair(meetingComment),
                    Chit = IsChit(meetingComment),
                    OpenFormat = null,
                    Note = note,
                    Region = region.Name,
                    RegionArea = region.Area,
                    RegionIdentifier = region.Identifier,
                    RegionIdentifierType = region.IdentifierType,
                    Country = region.Country,
                    MeetingType = organisation.Name,
                    MeetingTypeNamespace = organisation.Namespace,
                    ScrapedDetails = true
                };

                meeting = FixInvalidMeeting(meeting);
                meeting = NormalizeMeetingFields(meeting, eircodePostcodeMatch.Success);
                meetings.Add(meeting);
            }

            return meetings;
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (meeting.Postcode == "G67 1AA")
                meeting.Postcode = "G67 1AX";

            if (meeting.Venue == "Benview House" && meeting.Address == "Strathleven Pl,Dumbarton,West Dumbartonshire,G82,Scotland")
            {
                meeting.Address = "50 Strathleven Pl,Dumbarton,West Dumbartonshire,Scotland";
                meeting.Postcode = "G82 1BA";
            }

            if (meeting.Venue == "Cardigan Centre" && meeting.Address == "Cardigan,Cardigan,SA43,Wales")
            {
                meeting.Address = "Cardigan Integrated Care Centre,Rhodfa'r Felin,Ceredigion";
                meeting.Postcode = "SA43 1JX";
            }

            return meeting;
        }
    }
}
