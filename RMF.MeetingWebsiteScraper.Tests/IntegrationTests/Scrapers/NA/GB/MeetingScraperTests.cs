using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using RMF.MeetingWebsiteScraper.Scrapers.NA.GB;
using RMF.MeetingWebsiteScraper.Files;
using System.Linq;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.Models;
using System.Collections.Generic;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers.NA.GB
{
    [TestClass]
    public class MeetingScraperTests : TestBase
    {
        private const string ExpectedRegion = "Aberdeenshire";
        private const string ExpectedTitle = "Aberdeen Monday Night Meeting";
        private const string ExpectedTime = "19:00";
        private const string ExpectedPostcode = "AB25 2ZH";
        private const string ExpectedDay = "Monday";

        [TestMethod]
        public void CanScrapeMeetingsByRegion()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.NA.GB.MeetingScraper(GetProxy(), GetGeoLocationService());
            var regionScraper = new MeetingWebsiteScraper.Scrapers.NA.GB.RegionScraper(GetProxy());
            var regions = regionScraper.Scrape().Result;

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "NA").FirstOrDefault(),
                regions.Where(x => x.Name == ExpectedRegion).FirstOrDefault()).Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Day == ExpectedDay && x.Postcode == ExpectedPostcode).FirstOrDefault();
            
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

        /*
        [TestMethod]
        public void CanScrapeMeetingsByPostcode()
        {
            // Arange.
            var organisations = ArrangeOrganisations();
            var meetingScraper = new MeetingWebsiteScraper.Scrapers.NA.GB.MeetingScraper(GetProxy(), GetGeoLocationService());

            // Act.
            var meetings = meetingScraper.Scrape(organisations.Where(x => x.Namespace == "NA").FirstOrDefault(), ExpectedPostcode, "Scotland").Result;

            var meeting = meetings.Where(x => x.Title == ExpectedTitle && x.Time == ExpectedTime &&
                                         x.Day == ExpectedDay && x.Postcode == ExpectedPostcode).FirstOrDefault();

            meeting = meetingScraper.ScrapeDetails(meeting).Result;
            meeting = meetingScraper.ScrapeLocation(meeting).Result;

            // Assert.
            Assert.IsTrue(meetings.Count() > 0);

            AssertValidMeeting(meeting);
        }
        */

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
            // Scrape details enabled.
            Assert.IsTrue(meeting.Wheelchair);
            Assert.IsTrue(meeting.Open);
            AssertExtensions.IsNotNullOrEmpty(meeting.OpenFormat);
            AssertExtensions.IsNotNullOrEmpty(meeting.Format);
            AssertExtensions.IsNotNullOrEmpty(meeting.Note);
            /* 
            Assert.IsFalse(meeting.Wheelchair);
            Assert.IsFalse(meeting.Open);
            Assert.IsNull(meeting.OpenFormat);
            Assert.IsNull(meeting.Format);
            Assert.IsNull(meeting.Note);
            */
            Assert.IsNotNull(meeting.Code);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingType);
            AssertExtensions.IsNotNullOrEmpty(meeting.MeetingTypeNamespace);
        }
    }
}
