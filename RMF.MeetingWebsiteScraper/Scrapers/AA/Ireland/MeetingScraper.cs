using HtmlAgilityPack;
using MihaZupan;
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
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.AA.Ireland
{
    public class MeetingScraper : MeetingScraperBase, IMeetingScraper
    {
        public MeetingScraper(IProxy proxy, IGeoLocationService geoLocationService) :
            base(proxy, geoLocationService)
        {
        }

        public async Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, CancellationToken cancellationToken = default(CancellationToken))
        {
            // Request HTML.
            var client = GetRestClient();
            var request = new RestRequest("https://www.alcoholicsanonymous.ie/find-meeting/?day=anyday&time=&type=Physical&county=" + region.Identifier, Method.GET);
            var response = await client.ExecuteAsync(request, cancellationToken);
            TotalResponseSizeBytes += response.ContentLength;

            // Throw exception if response status code is not OK.
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ServiceUnavailableException(response.StatusCode);

            // Read into HtmlAgilityPack HtmlDocument.
            var htmlDoc = new HtmlDocument();
            htmlDoc.LoadHtml(response.Content);
            
            // Select meeting rows.
            var meetingItems = htmlDoc.DocumentNode.SelectNodes(".//div[@class='meeting_list']/div[contains(@class,'item')]");

            // Add meeting details to return list.
            var meetings = new List<Meeting>();
            if (meetingItems == null)
                return meetings;

            foreach (var meetingItem in meetingItems)
            {
                // Title.
                string title = null;
                var titleNode = meetingItem.SelectSingleNode(".//div[@class='item_title']");
                if (titleNode != null)
                    title = titleNode.InnerText.Trim();

                // Popup details.
                var detailsPopup = meetingItem.SelectSingleNode(".//div[contains(@class,'item_popup')]");

                // Address.
                var address = detailsPopup.SelectSingleNode(".//div[@class='item_address']").InnerText.Trim();
                var county = detailsPopup.SelectSingleNode(".//div[@class='item_address']/div[@class='item_county']").InnerText.Trim();

                address = address.Replace("\n", ",");
                address = address.Replace(" ,", ",");
                address = address.Replace(", ", ",");

                // Venue.
                var addressSplit = address.Split(',');
                string venue = null;
                if (!Regex.IsMatch(addressSplit[0], @"^\d+")) { 
                    venue = addressSplit[0].Trim();
                    venue = venue.TrimEnd('.');
                    address = address.Replace(addressSplit[0] + ",", string.Empty);
                }

                address = address.Replace(county, string.Empty).Trim();
                address = address.TrimEnd(',').Trim();
                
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
                var notes = detailsPopup.SelectSingleNode(".//div[@class='item_notes_data']").InnerText.Trim();
                notes = notes.Replace("\n\n", "\n");
                notes = notes.Replace("\n", Environment.NewLine);

                if (notes.StartsWith("Zoom Meetings"))
                {
                    notes = notes.Replace("Zoom Meetings", string.Empty).Trim();
                    notes = "Zoom Meeting: " + notes;
                }

                if (notes.StartsWith("Zoom Meeting"))
                {
                    notes = notes.Replace("Zoom Meeting", string.Empty).Trim();
                    notes = "Zoom Meeting: " + notes;
                }
                notes = notes.Replace(" : ", " ");
                notes = notes.Replace("email\r\n", "email ");

                if (String.IsNullOrEmpty(notes))
                    notes = null;

                // AA Ireland lists the days, times and formats for each meeting address in a separate popup.
                // One address can host multiple meetings on different days and times.
                var dayListItems = detailsPopup.SelectNodes(".//div[@class='item_popup_inner_right']//div[@class='times_list_item']");
                foreach(var dayItem in dayListItems)
                {
                    // Day.
                    var day = dayItem.SelectSingleNode(".//div[@class='day_label']").InnerText.Trim();

                    // Select time list for the current day.
                    var timeListItems = dayItem.SelectNodes(".//div[@class='time_list_item']");
                    foreach(var timeItem in timeListItems)
                    {
                        // Meeting type: Online or Physical.
                        var typeNode = timeItem.SelectSingleNode(".//span[@class='meeting_description']");
                        if (typeNode == null)
                            continue;
                        var type = typeNode.InnerText.Trim();

                        if (type == "Physical")
                        {
                            // Start time.
                            var startTimeString = timeItem.SelectSingleNode(".//span[@class='time']").InnerText.Trim();
                            var validStartTime = true;
                            DateTime startTime = DateTime.Now;
                            try
                            {
                                startTime = DateTime.ParseExact(startTimeString, "HH.mm", null);
                            }
                            catch (Exception)
                            {
                                validStartTime = false;
                            }

                            // Format.
                            var formatString = timeItem.SelectSingleNode(".//span[@class='type']").InnerText.Trim();
                            var format = String.Empty;

                            // Open / Closed.
                            var open = false;
                            if (formatString == "O")
                                open = true;

                            if (formatString =="B")
                                format = "Beginner";

                            if (formatString == "BB")
                                format = "Big Book";

                            if (formatString =="S")
                                format = "Steps";

                            if (formatString == "T")
                                format = "Tradition";

                            if (formatString == "S & T")
                                format = "Steps & Tradition";

                            if (notes != null && notes.ToLower().Contains("open meeting"))
                                open = true;

                            // Special case (Google returns incorrect location in England.
                            if(title == "Garristown One Day at a Time")
                                postcode = null;

                            // Add meeting to return list.
                            var meeting = new Meeting()
                            {
                                Day = StringUtil.ShorthandWeekdayToLong(day),
                                Time = validStartTime ? startTime.ToString("HH:mm") : null,
                                Title = title,
                                Venue = venue,
                                Address = address,
                                Postcode = postcode,
                                Format = format,
                                Open = open,
                                Note = notes,                             
                                Region = region.Name,
                                RegionArea = region.Area,
                                RegionAreaOrder = region.AreaOrder,
                                RegionIdentifier = region.Identifier,
                                RegionIdentifierType = region.IdentifierType,
                                Country = region.Country,
                                MeetingType = organisation.Name,
                                MeetingTypeNamespace = organisation.Namespace,
                                ScrapedDetails = true
                            };

                            meeting = FixInvalidMeeting(meeting);
                            meeting = NormalizeMeetingFields(meeting, eircodePostcodeMatch.Success);
                            
                            if(meeting != null)
                                meetings.Add(meeting);
                        }
                    }
                }
            }
            return meetings;
        }

        public override Meeting FixInvalidMeeting(Meeting meeting)
        {
            if (meeting == null)
                return null;

            if (!String.IsNullOrEmpty(meeting.Title))
            {
                var cities = new string[] { "Cork City", "Dublin City", "Galway City", "Limerick City" };

                foreach(var city in cities)
                {
                    if (meeting.Title.Contains("(" + city + " )"))
                        meeting.Title = meeting.Venue.Replace("(" + city + " )", "(" + city + ")");

                    if (meeting.Title.Contains("(" + city + ")"))
                    {
                        var titleSplit = meeting.Title.Split(new string[] { "(" + city + ")" }, StringSplitOptions.None);
                        meeting.Title = "(" + city + ") " + titleSplit[1].Trim();
                    }
                }
            }

            // Banbridge
            if (meeting.Title == "Banbridge" && meeting.Postcode == "BT32 4PD")
                return null;

            // Belfast Rosetta
            if (meeting.Postcode == "BT7 3HX")
               return null;

            return meeting;
        }

        public async Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }

        public Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken))
        {
            throw new NotImplementedException();
        }
    }
}
