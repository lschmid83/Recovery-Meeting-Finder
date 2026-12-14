using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;
using RMF.MeetingWebsiteScraper.Scrapers;
using System.Collections.Generic;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.AA.GB
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion = "Brighton";
        private const string ExpectedTitle = "Brighton Keep It Simple";
        private const string ExpectedTime = "14:00";
        private const string ExpectedPostcode = "BN2 1SA";
        private const string ExpectedDay = "Sunday";

        [TestMethod]
        public void CanScrapeMeetingsByRegion()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.AA.GB.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.AA.GB.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "AA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Postcode == ExpectedPostcode && x.Day == ExpectedDay).FirstOrDefault();

            meeting = meetingScraper.ScrapeDetails(meeting).Result;
            meeting = meetingScraper.ScrapeLocation(meeting).Result;

            // Assert.
            Assert.IsTrue(meetings.Count() > 0);

            AssertValidMeeting(meeting);

            AssertExtensions.IsNotNullOrEmpty(meeting.Region);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionArea);
            Assert.IsTrue(meeting.RegionAreaOrder == 0);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionIdentifier);
            AssertExtensions.IsNotNullOrEmpty(meeting.RegionIdentifierType);
        }

        private void AssertValidMeeting(Meeting meeting)
        {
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
            Assert.IsTrue(meeting.Chit);
            AssertExtensions.IsNotNullOrEmpty(meeting.OpenFormat);
            Assert.IsNull(meeting.Format);
            //Needs work figure out why meeting note is not there.
            //Assert.IsFalse(String.IsNullOrEmpty(meeting.Note));
            AssertExtensions.IsNotNullOrEmpty(meeting.Code);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingType);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingTypeNamespace);
        }
    }
}