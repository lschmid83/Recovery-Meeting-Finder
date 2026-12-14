using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.Scrapers.CA.UK;
using System;
using System.IO;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.CA.UK
{
    [TestClass]
    public class RegionScraperTests : TestBase
    {
        [TestMethod]
        public void CanScrapeRegions()
        {
            var regionScraper = new MeetingWebsiteScraper.Scrapers.CA.UK.RegionScraper(GetProxy());

            // Act.
            var regions = regionScraper.Scrape().Result;

            // Assert.
            Assert.AreNotEqual(regions.Count(), 0);
            foreach (var region in regions)
            {
                IsValidRegion(region);
            }
        }
    }
}
