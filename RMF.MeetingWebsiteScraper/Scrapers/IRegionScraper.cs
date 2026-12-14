using MihaZupan;
using RMF.MeetingWebsiteScraper.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public interface IRegionScraper : IScraper
    {
        Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken));
        string GetCountry(string regionName);
    }
}
