using MihaZupan;
using Newtonsoft.Json;
using RestSharp;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.OA.Scotland
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public async Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            return await Scrape("Scotland", cancellationToken);
        }

        public override string GetCountry(string regionName)
        {
            throw new NotImplementedException();
        }
    }
}