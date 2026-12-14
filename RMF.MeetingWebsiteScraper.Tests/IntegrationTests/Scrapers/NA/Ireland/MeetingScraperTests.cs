using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Scrapers.NA.GB;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.Models;
using System.Collections.Generic;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.NA.Ireland
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion =  "Dublin";
        private const string ExpectedTitle = "Frontline To Freedom Group";
        private const string ExpectedTime = "13:00";
        private const string ExpectedPostcode = "D01 KC83";
        private const string ExpectedDay = "Saturday";

        [TestMethod]
        public void CanScrapeMeetingsByRegion()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.NA.Ireland.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.NA.Ireland.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            var cts = new CancellationTokenSource(10);

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "NA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result; //, cts.Token).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Day == ExpectedDay && x.Postcode == ExpectedPostcode).FirstOrDefault();
            
            meeting = meetingScraper.ScrapeLocation(meeting).Result;

            // Assert.
            Assert.IsTrue(meetings.Count() > 0);

            AssertExtensions.IsNotNullOrEmpty(meeting.Title);
            AssertExtensions.IsNotNullOrEmpty(meeting.Time);
            AssertExtensions.IsNotNullOrEmpty(meeting.Duration);
            AssertExtensions.IsNotNullOrEmpty(meeting.Postcode);
            Assert.IsFalse(meeting.Latitude == 0);
            Assert.IsFalse(meeting.Longitude == 0);
            AssertExtensions.IsNotNullOrEmpty(meeting.Venue);
            AssertExtensions.IsNotNullOrEmpty(meeting.Address);
            AssertExtensions.IsNotNullOrEmpty(meeting.Day);
            Assert.IsFalse(meeting.Hearing);
            Assert.IsFalse(meeting.Wheelchair);
            Assert.IsFalse(meeting.Open);
            Assert.IsNull(meeting.OpenFormat);
            Assert.IsNull(meeting.Format);
            //AssertExtensions.IsNotNullOrEmpty(meeting.Note);
            Assert.IsNull(meeting.Code);
            AssertExtensions.IsNotNullOrEmpty(meeting.Region);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionArea);
            Assert.IsTrue(meeting.RegionAreaOrder == 0);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionIdentifier);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionIdentifierType);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingType);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingTypeNamespace);
        }
    }
}
