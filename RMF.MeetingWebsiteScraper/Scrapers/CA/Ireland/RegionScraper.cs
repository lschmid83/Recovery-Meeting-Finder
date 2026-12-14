using HtmlAgilityPack;
using MihaZupan;
using RestSharp;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers.CA.Ireland
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            var regions = new List<Region>();


            regions.Add(new Region()
            {
                Name = "All",
                Identifier = "All",
                IdentifierType = "Region",
                Area = "UK",
                Country = "Ireland",
            });
            regions = regions.OrderBy(r => r.Name).ToList();
            return Task.FromResult(regions.AsEnumerable()); 
        }

        public override string GetCountry(string regionName)
        {
            throw new NotImplementedException();   
        }
    }
}
