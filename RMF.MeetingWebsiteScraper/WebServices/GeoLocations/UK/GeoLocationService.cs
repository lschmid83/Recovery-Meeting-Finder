using MihaZupan;
using Newtonsoft.Json;
using RestSharp;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.Utils;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.WebServices.GeoLocations.UK
{
    public class GeoLocationService : IGeoLocationService
    {
        private readonly IProxy proxy;

        public GeoLocationService(IProxy proxy)
        {
            this. proxy = proxy;
        }

        public async Task<GeoLocation> ScrapeByPostcode(string postcode)
        {
            // Request by postcode.
            var client = new RestClient() { Timeout = ScraperBase.ConnectionTimeout };
            var request = new RestRequest("http://api.postcodes.io/postcodes/" + postcode, Method.GET);
            var response = await client.ExecuteAsync(request);

            // Ignore missing fields.
            var jsonSerializerSettings = new JsonSerializerSettings();
            jsonSerializerSettings.MissingMemberHandling = MissingMemberHandling.Ignore;

            // Deserialize result.
            var geoLocation = JsonConvert.DeserializeObject<PostcodeIoResult>(response.Content, jsonSerializerSettings);

            if (geoLocation == null ||
                geoLocation.result == null ||
                string.IsNullOrEmpty(geoLocation.result.latitude) ||
                string.IsNullOrEmpty(geoLocation.result.longitude))
                return null;
            else
                return new GeoLocation()
                {
                    Longitude = double.Parse(geoLocation.result.longitude),
                    Latitude = double.Parse(geoLocation.result.latitude),
                    Postcode = geoLocation.result.postcode
                };
        }

        public async Task<GeoLocation> ScrapeByCoordinates(double longitude, double latitude)
        {
            // Request by lon, lat coordinates.
            var client = new RestClient() { Timeout = ScraperBase.ConnectionTimeout };
            var request = new RestRequest("http://api.postcodes.io/postcodes/?lon=" + longitude + "&lat=" + latitude, Method.GET);
            var response = await client.ExecuteAsync(request);

            // Ignore missing fields.
            var jsonSerializerSettings = new JsonSerializerSettings();
            jsonSerializerSettings.MissingMemberHandling = MissingMemberHandling.Ignore;

            // Deserialize result.
            var geoLocation = JsonConvert.DeserializeObject<PostcodeIoResults>(response.Content, jsonSerializerSettings);

            if (geoLocation == null ||
                geoLocation.result == null ||
                geoLocation.result[0] == null ||
                geoLocation.result[0].postcode == null)
                return null;
            else
                return new GeoLocation()
                {
                    Longitude = double.Parse(geoLocation.result[0].longitude),
                    Latitude = double.Parse(geoLocation.result[0].latitude),
                    Postcode = geoLocation.result[0].postcode
                };

        }

        public async Task<GeoLocation> ScrapeByAddress(string address)
        {
            // Request by address.
            var client = new RestClient() { Timeout = ScraperBase.ConnectionTimeout };
            var request = new RestRequest("https://nominatim.openstreetmap.org/search?q=" + address + "&countrycodes=gb&format=json", Method.GET);
            var response = await client.ExecuteAsync(request);

            // Ignore missing fields.
            var jsonSerializerSettings = new JsonSerializerSettings();
            jsonSerializerSettings.MissingMemberHandling = MissingMemberHandling.Ignore;

            // Deserialize result.
            var geoLocation = JsonConvert.DeserializeObject<NominatimResult[]>(response.Content, jsonSerializerSettings);
            if (geoLocation.Length == 0)
                return null;
            else
            {
                var postcodeMatch = StringUtil.ContainsPostcodeUk(geoLocation[0].display_name);

                return new GeoLocation()
                {
                    Longitude = double.Parse(geoLocation[0].lon),
                    Latitude = double.Parse(geoLocation[0].lat),
                    Postcode = postcodeMatch != null ? postcodeMatch.Value : null
                };
            }
        }
    }
}
