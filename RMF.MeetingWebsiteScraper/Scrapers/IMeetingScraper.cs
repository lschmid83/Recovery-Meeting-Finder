using MihaZupan;
using RMF.MeetingWebsiteScraper.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public interface IMeetingScraper : IScraper
    {
        Task<IEnumerable<Meeting>> Scrape(Organisation organisation, Region region, CancellationToken cancellationToken = default(CancellationToken));
        Task<IEnumerable<Meeting>> Scrape(Organisation organisation, string postcode, string country, CancellationToken cancellationToken = default(CancellationToken));
        Task<Meeting> ScrapeDetails(Meeting meeting, CancellationToken cancellationToken = default(CancellationToken));
        Task<Meeting> ScrapeLocation(Meeting meeting, bool overwriteLocation = true);
        Task<Meeting> ScrapeWhat3Words(Meeting meeting);
        Meeting FixInvalidMeeting(Meeting meeting);
    }
}
