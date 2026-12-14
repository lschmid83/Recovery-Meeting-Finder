using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.CA.Scotland
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion = "Airdrie";
        private const string ExpectedTitle = "Airdrie Cocaine Anonymous Meeting";
        private const string ExpectedTime = "19:30";
        private const string ExpectedPostcode = "ML6 6DE";
        private const string ExpectedDay = "Wednesday";

        [TestMethod]
        public void CanScrapeMeetings()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.CA.Scotland.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.CA.Scotland.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "CA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Day == ExpectedDay).FirstOrDefault();

            meeting = meetingScraper.ScrapeDetails(meeting).Result;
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
            Assert.IsTrue(meeting.Open);
            Assert.IsNull(meeting.OpenFormat);
            AssertExtensions.IsNotNullOrEmpty(meeting.Format);
            Assert.IsNull(meeting.Note);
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
