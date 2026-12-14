using MihaZupan;
using RestSharp;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public interface IScraperFactory
    {
        IProxy Proxy { get; set; }
        int ConnectionTimeout { get; set; }
        IRegionScraper GetRegionScraper(Organisation organisation, Website country);
        IMeetingScraper GetMeetingScraper(Organisation organisation, Website country);

    }
}
