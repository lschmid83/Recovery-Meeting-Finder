using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Scrapers;
using System;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers
{
    [TestClass]
    public class ScraperFactoryTests : TestBase
    {
        [TestMethod]
        public void CanGetScraperInstances()
        {
            // Arrange.          
            var scraperFactor = new ScraperFactory();   
            var organisationReader = new OrganisationReader();
            var organisations = organisationReader.Read(AppDomain.CurrentDomain.BaseDirectory + "/organisations.json");

            foreach(var organisation in organisations)
            {
                foreach(var website in organisation.Websites)
                {
                    var region = new Region() { };

                    // Act.
                    var regionScraper = scraperFactor.GetRegionScraper(organisation, website);
                    var meetingScraper = scraperFactor.GetMeetingScraper(organisation, website);

                    // Assert.
                    Assert.IsNotNull(regionScraper);
                    Assert.IsNotNull(meetingScraper);
                }
            }
        }
    }
}
