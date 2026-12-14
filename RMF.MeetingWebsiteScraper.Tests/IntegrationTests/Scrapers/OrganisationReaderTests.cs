using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Scrapers;
using System;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.Scrapers
{
    [TestClass]
    public class OrganisationReaderTests : TestBase
    {
        [TestMethod]
        public void CanReadOrganisationsJson()
        {
            // Arrange.
            var organisationReader = new OrganisationReader();

            // Act.
            var organisations = organisationReader.Read(AppDomain.CurrentDomain.BaseDirectory + "/organisations.json");

            // Assert.
            foreach(var organisation in organisations)
                IsValidOrganisation(organisation);
        }
    }
}
