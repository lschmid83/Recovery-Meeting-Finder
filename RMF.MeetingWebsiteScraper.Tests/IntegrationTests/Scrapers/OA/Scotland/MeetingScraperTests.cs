using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Scrapers.OA.England;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.OA.Scotland
{
    [TestClass]
    public class MeetingScraperTests : MeetingScraperTestBase
    {
        private const string ExpectedRegion = "Glasgow (Cumbernauld)";
        private const string ExpectedTitle = "OA Meeting";
        private const string ExpectedTime = "19:30";
        private const string ExpectedPostcode = "G67 1AX";
        private const string ExpectedDay = "Tuesday";

        [TestMethod]
        public void CanScrapeMeetings()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.OA.Scotland.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.OA.Scotland.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "OA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Postcode == ExpectedPostcode && x.Day == ExpectedDay).FirstOrDefault();
            
            meeting = meetingScraper.ScrapeLocation(meeting).Result;

            // Assert.
            Assert.IsTrue(meetings.Count() > 0);

            AssertExtensions.IsNotNullOrEmpty(meeting.Title);
            AssertExtensions.IsNotNullOrEmpty(meeting.Time);
            Assert.IsNull(meeting.Duration);
            AssertExtensions.IsNotNullOrEmpty(meeting.Postcode);
            Assert.IsFalse(meeting.Latitude == 0);
            Assert.IsFalse(meeting.Longitude == 0);
            AssertExtensions.IsNotNullOrEmpty(meeting.Venue);
            AssertExtensions.IsNotNullOrEmpty(meeting.Address);
            AssertExtensions.IsNotNullOrEmpty(meeting.Day);
            Assert.IsFalse(meeting.Hearing); 
            Assert.IsFalse(meeting.Wheelchair);
            Assert.IsTrue(meeting.Open);
            Assert.IsNull(meeting.OpenFormat);
            AssertExtensions.IsNotNullOrEmpty(meeting.Format);
            AssertExtensions.IsNotNullOrEmpty(meeting.Note);
            AssertExtensions.IsNotNullOrEmpty(meeting.Code);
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
