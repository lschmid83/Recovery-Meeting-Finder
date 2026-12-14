using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.Scrapers.NA.Ireland;
using System;
using System.IO;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.NA.Ireland
{
    [TestClass]
    public class RegionScraperTests : TestBase
    {
        [TestMethod]
        public void CanScrapeRegions()
        {
            // Arange.
            var regionScraper = new MeetingWebsiteScraper.Scrapers.NA.Ireland.RegionScraper(GetProxy());

            // Act.
            var regions = regionScraper.Scrape().Result;

            // Assert.
            Assert.AreNotEqual(regions.Count(), 0);
            foreach (var region in regions)
                IsValidRegion(region);
        }
    }
}
