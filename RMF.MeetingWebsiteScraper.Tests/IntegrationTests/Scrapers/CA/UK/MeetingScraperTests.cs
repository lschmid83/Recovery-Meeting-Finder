using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Scrapers.CA.UK;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.CA.UK
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion = "Berkshire";
        private const string ExpectedTitle = "Road To Recovery";
        private const string ExpectedTime = "19:00";
        private const string ExpectedPostcode = "SL4 2PL";
        private const string ExpectedDay = "Thursday";

        [TestMethod]
        public void CanScrapeMeetings()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.CA.UK.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.CA.UK.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "CA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Postcode == ExpectedPostcode && x.Day == ExpectedDay).FirstOrDefault();
            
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
            Assert.IsTrue(meeting.Wheelchair);
            Assert.IsTrue(meeting.Open);
            AssertExtensions.IsNotNullOrEmpty(meeting.OpenFormat);
            AssertExtensions.IsNotNullOrEmpty(meeting.Format);
            //AssertExtensions.IsNotNullOrEmpty(meeting.Note);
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
