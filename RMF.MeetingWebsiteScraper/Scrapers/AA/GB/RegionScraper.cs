using HtmlAgilityPack;
using System.Collections.Generic;
using RMF.MeetingWebsiteScraper.Models;
using System.Net.Http;
using System.Threading.Tasks;
using System.Globalization;
using RestSharp;
using MihaZupan;
using System.Net;
using System.Linq;
using System;
using RMF.MeetingWebsiteScraper.Exceptions;
using System.Threading;
using RMF.MeetingWebsiteScraper.WebServices;
using CsvHelper;
using System.IO;
using System.Text;
using RMF.MeetingWebsiteScraper.Files;
using CsvHelper.Configuration;

namespace RMF.MeetingWebsiteScraper.Scrapers.AA.GB
{
    public class RegionScraper : RegionScraperBase, IRegionScraper
    {
        public RegionScraper(IProxy proxy) : base(proxy)
        {
        }

        public async Task<IEnumerable<Region>> Scrape(CancellationToken cancellationToken = default(CancellationToken))
        {
            // Read uk-cities.csv.
            var regions = new List<Region>();
            var ukCities = new List<City>();
            var csvConfiguration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true
            };
            using (var reader = new StreamReader("uk-cities.csv"))
            using (var csv = new CsvReader(reader, csvConfiguration))
            {
                ukCities = csv.GetRecords<City>().ToList();
            }

            // Add cities to region list.
            foreach (var city in ukCities)
            {
                var region = new Region()
                {
                    Name = city.Name,
                    Identifier = city.Name,
                    IdentifierType = "City",
                    Area = "UK",
                    Country = city.Country,
                };              
                regions.Add(region);
            }

            return regions;
        }
    }
}
