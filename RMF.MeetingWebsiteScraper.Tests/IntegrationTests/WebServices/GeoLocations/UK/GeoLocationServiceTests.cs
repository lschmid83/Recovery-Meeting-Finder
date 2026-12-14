using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations.UK;
using System;
using System.Collections.Generic;
using System.Text;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.WebServices.GeoLocations.UK
{
    [TestClass]
    public class GeoLocationServiceTests : TestBase
    {
        [TestMethod]
        public void CanScrapeCoordinates()
        {
            // Arrange.
            var geoLocationService = new GeoLocationService(GetProxy());

            // Act.
            var result = geoLocationService.ScrapeByPostcode("AB15 5NZ").Result;

            // Assert.
            Assert.AreEqual(result.Longitude, -2.135155);
            Assert.AreEqual(result.Latitude, 57.150948);
        }

        [TestMethod]
        public void CanScrapePostcode()
        {
            // Arrange.
            var geoLocationService = new GeoLocationService(GetProxy());

            // Act.
            var result = geoLocationService.ScrapeByCoordinates(-0.15271, 51.36621).Result;

            // Assert.
            Assert.AreEqual(result.Postcode, "SM6 0AA");

        }
    }
}
