using Microsoft.VisualStudio.TestTools.UnitTesting;
using RestSharp;
using System;
using System.IO;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.CA.Ireland
{
    [TestClass]
    public class RegionScraperTests : TestBase
    {
        [TestMethod]
        public void CanScrapeRegions()
        {
            // Arange.
            var regionScraper = new MeetingWebsiteScraper.Scrapers.CA.Ireland.RegionScraper(GetProxy());

            // Act.
            var regions = regionScraper.Scrape().Result;

            // Assert.
            Assert.AreNotEqual(regions.Count(), 0);
            foreach (var region in regions)
                IsValidRegion(region);
        }
    }
}
