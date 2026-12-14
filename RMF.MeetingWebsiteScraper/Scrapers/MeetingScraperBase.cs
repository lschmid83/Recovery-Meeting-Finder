using GoogleMaps.LocationServices;
using MihaZupan;
using RestSharp;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Utils;
using RMF.MeetingWebsiteScraper.WebServices;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Threading.Tasks;
using what3words.dotnet.wrapper;
using what3words.dotnet.wrapper.models;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public abstract class MeetingScraperBase : ScraperBase
    {
        private readonly IGeoLocationService geoLocationService;
        private bool UseGoogleMapsApi = true;
        public static int TotalAAUKAreas = 0; // Total number of AA region areas. Used in AA Ireland scraper to set order.

        public MeetingScraperBase(IProxy proxy, IGeoLocationService geoLocationService) : base(proxy)
        {
            this.geoLocationService = geoLocationService;
        }

        public async Task<Meeting> ScrapeLocation(Meeting meeting, bool overwriteLocation = true)
        {
            // Can't scrape location of null meeting details.
            if (meeting == null)
                return meeting;

            // AA GB meetings can already have a location scaped.
            if (overwriteLocation)
            {
                meeting.Latitude = 0;
                meeting.Longitude = 0;
            }

            // Scrape Geolocation from postcode.
            if (!String.IsNullOrEmpty(meeting.Postcode) && 
               (meeting.Longitude == 0 || meeting.Latitude == 0))
            {
                var geoLocation = await geoLocationService.ScrapeByPostcode(meeting.Postcode);
                if (geoLocation != null)
                {
                    meeting.Latitude = geoLocation.Latitude;
                    meeting.Longitude = geoLocation.Longitude;
                }
            }

            // Scrape postcode from Geolocation.
            if (String.IsNullOrEmpty(meeting.Postcode) && 
               (meeting.Longitude != 0 && meeting.Latitude != 0))
            {
                var geoLocation = await geoLocationService.ScrapeByCoordinates(meeting.Longitude, meeting.Latitude);
                if (geoLocation != null)
                    meeting.Postcode = geoLocation.Postcode;
            }

            // Use Google address lookup.
            if (UseGoogleMapsApi)
            {
                // Scrape location using Google Maps Services by postcode.
                var locationService = new GoogleLocationService("<Your Google Maps API Key>");
                MapPoint point = null;
                if(!String.IsNullOrEmpty(meeting.Postcode) && 
                  (meeting.Longitude == 0 || meeting.Latitude == 0))
                {
                    point = locationService.GetLatLongFromAddress(meeting.Postcode);
                    if (point != null)
                    {
                        meeting.Latitude = point.Latitude;
                        meeting.Longitude = point.Longitude;
                    }
                }

                // If location is still null then try last resort address lookup.
                if(meeting.Longitude == 0 || meeting.Latitude == 0)
                {
                    var address = !String.IsNullOrEmpty(meeting.Venue) ? meeting.Venue + "," + meeting.Address : meeting.Address;
                    point = locationService.GetLatLongFromAddress(address);
                    if (point != null)
                    {
                        meeting.Latitude = point.Latitude;
                        meeting.Longitude = point.Longitude;
                    }
                }

                // Scrape postcode from Geolocation.
                if (String.IsNullOrEmpty(meeting.Postcode))
                {
                    var geoLocation = await geoLocationService.ScrapeByCoordinates(meeting.Longitude, meeting.Latitude);
                    if (geoLocation != null)
                        meeting.Postcode = geoLocation.Postcode;
                }
            }
            else
            {
                // Scrape address using Nominatim.
                if (String.IsNullOrEmpty(meeting.Postcode) && 
                   (meeting.Longitude == 0 || meeting.Latitude == 0)) 
                {
                    // Scrape location using Nominatim.
                    var geoLocation = await geoLocationService.ScrapeByAddress(meeting.Address);
                    if (geoLocation != null)
                    {
                        meeting.Latitude = geoLocation.Latitude;
                        meeting.Longitude = geoLocation.Longitude;
                        meeting.Postcode = geoLocation.Postcode;
                    }
                }
            }

            return meeting;
        }

        public async Task<Meeting> ScrapeWhat3Words(Meeting meeting)
        {
            var wrapper = new What3WordsV3("<Your What3Words API Key>");
            var result = await wrapper.ConvertTo3WA(new Coordinates(meeting.Latitude, meeting.Longitude)).RequestAsync();
            if (result.IsSuccessful)
            {
                meeting.What3Words = result.Data.Words;

                if (meeting.Postcode == "DE1 3RD")
                    meeting.What3Words = "crops.stones.chop";
            }
            return meeting;
        }

        public Meeting NormalizeMeetingFields(Meeting meeting, bool useEirecode = false)
        {
            if (meeting == null)
                return null;

            var textInfo = new CultureInfo("en-US", false).TextInfo;

            if (!String.IsNullOrEmpty(meeting.Day))
                meeting.Address = WebUtility.HtmlDecode(meeting.Address.Trim());

            if (!String.IsNullOrEmpty(meeting.Address))
            {
                meeting.Address = WebUtility.HtmlDecode(meeting.Address.Trim());
                meeting.Address = textInfo.ToTitleCase(meeting.Address);
            }
            
            if(!String.IsNullOrEmpty(meeting.Format))
                meeting.Format = WebUtility.HtmlDecode(meeting.Format.Trim());
            
            if(!String.IsNullOrEmpty(meeting.Note))
                meeting.Note = WebUtility.HtmlDecode(meeting.Note.Trim());
            
            if(!String.IsNullOrEmpty(meeting.OpenFormat))          
                meeting.OpenFormat = WebUtility.HtmlDecode(meeting.OpenFormat.Trim());

            if (!String.IsNullOrEmpty(meeting.Postcode))
            {
                if(!useEirecode)
                    meeting.Postcode = StringUtil.NormalizeUkPostcode(meeting.Postcode.ToUpper());
                else
                    meeting.Postcode = StringUtil.NormalizeEircodePostcode(meeting.Postcode.ToUpper());
            }

            if (!String.IsNullOrEmpty(meeting.Title))
            {
                meeting.Title = WebUtility.HtmlDecode(meeting.Title.Trim());
                meeting.Title = textInfo.ToTitleCase(meeting.Title);
            }

            if (!String.IsNullOrEmpty(meeting.Venue))
            {
                meeting.Venue = WebUtility.HtmlDecode(meeting.Venue.Trim());
                meeting.Venue = textInfo.ToTitleCase(meeting.Venue);
            }

            return meeting;
        }

        public bool IsOpen(string format)
        {
            if (string.IsNullOrEmpty(format))
                return false;

            format = format.ToLower();
            if (format.Contains("open") && !format.Contains("addicts"))
                return true;
            else
                return false;
        }

        public bool IsWheelchair(string format)
        {
            if (string.IsNullOrEmpty(format))
                return false;

            format = format.ToLower();
            if (format.Contains("wheelchair"))
                return true;
            else
                return false;
        }

        public bool IsChit(string format)
        {
            if (string.IsNullOrEmpty(format))
                return false;

            format = format.ToLower();
            if (format.Contains("chit"))
                return true;
            else
                return false;
        }

        public static bool IsValidMeeting(Meeting meeting, out List<string> missingFields, bool scrapeDetails = true, bool scrapeLocation = true)
        {
            if (meeting == null)
            {
                missingFields = null;
                return false;
            }

            missingFields = new List<string>();

            if (string.IsNullOrEmpty(meeting.Time))
                missingFields.Add("Time");

            if (string.IsNullOrEmpty(meeting.Address) && scrapeDetails)
                missingFields.Add("Address");

            if (string.IsNullOrEmpty(meeting.Day))
                missingFields.Add("Day");

            if (string.IsNullOrEmpty(meeting.MeetingType))
                missingFields.Add("Type");

            if (meeting.Latitude == 0 && scrapeLocation)
                missingFields.Add("Latitude");

            if (meeting.Longitude == 0 && scrapeLocation)
                missingFields.Add("Longitude");

            if (string.IsNullOrEmpty(meeting.Country))
                missingFields.Add("Country");

            if (missingFields.Count > 0)
                return false;
            else
                return true;
        }

        public static string GetInvalidMeetingLog(Meeting meeting, List<string> missingFields)
        {
            if (meeting == null)
                return null;

            var fields = string.Empty;
            if(missingFields != null)
                fields = string.Join(",", missingFields);

            return "Invalid data. Skipped " + meeting.MeetingTypeNamespace + " meeting. Address: " + meeting.Address + " Missing fields: " + fields;
        }

        public virtual Meeting FixInvalidMeeting(Meeting meeting)
        {
            return meeting;
        }
    }
}
