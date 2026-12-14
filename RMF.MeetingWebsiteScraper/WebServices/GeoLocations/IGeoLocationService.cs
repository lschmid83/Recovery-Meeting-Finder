using MihaZupan;
using RMF.MeetingWebsiteScraper.Models;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.WebServices.GeoLocations
{
    public interface IGeoLocationService
    {
        Task<GeoLocation> ScrapeByPostcode(string postcode);
        Task<GeoLocation> ScrapeByCoordinates(double longitude, double latitude);
        Task<GeoLocation> ScrapeByAddress(string address);
    }
}
