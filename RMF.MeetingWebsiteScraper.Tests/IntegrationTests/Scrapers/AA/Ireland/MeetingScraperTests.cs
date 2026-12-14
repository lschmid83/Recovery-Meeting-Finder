using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;
using RMF.MeetingWebsiteScraper.Scrapers;
using System.Collections.Generic;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.AA.Ireland
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion = "Antrim";
        private const string ExpectedTitle = "Belfast Antrim Road Group";
        private const string ExpectedTime = "20:00";
        private const string ExpectedPostcode = "BT15 2BP";
        private const string ExpectedDay = "Friday";

        [TestMethod]
        public void CanScrapeMeetingsByRegion()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.AA.Ireland.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.AA.Ireland.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "AA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Postcode == ExpectedPostcode && x.Day == ExpectedDay).FirstOrDefault();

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
            Assert.IsTrue(String.IsNullOrEmpty(meeting.Duration));
            AssertExtensions.IsNotNullOrEmpty(meeting.Postcode);
            Assert.IsFalse(meeting.Latitude == 0);
            Assert.IsFalse(meeting.Longitude == 0);
            AssertExtensions.IsNotNullOrEmpty(meeting.Venue);
            AssertExtensions.IsNotNullOrEmpty(meeting.Address);
            AssertExtensions.IsNotNullOrEmpty(meeting.Day);
            Assert.IsFalse(meeting.Hearing);
            Assert.IsFalse(meeting.Wheelchair);
            Assert.IsTrue(meeting.Open);
            Assert.IsFalse(meeting.Chit);
            Assert.IsTrue(String.IsNullOrEmpty(meeting.OpenFormat));
            AssertExtensions.IsNotNullOrEmpty(meeting.Format);
            Assert.IsFalse(String.IsNullOrEmpty(meeting.Note));
            Assert.IsTrue(String.IsNullOrEmpty(meeting.Code));
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingType);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingTypeNamespace);
        }
    }
}