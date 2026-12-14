using Microsoft.VisualStudio.TestTools.UnitTesting;
using RMF.MeetingWebsiteScraper.Dialogs;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.ViewModels;
using System.Collections.Generic;
using System.Threading;

namespace RMF.MeetingWebsiteScraper.Tests.IntegrationTests.ViewModels
{
    [TestClass]
    public class MainViewModelTests : TestBase
    {
        [TestMethod]
        public void CanConstructMainViewModel()
        {
            // Arrange / Act.
            var mainViewModel = GetMainViewModel();

            // Assert.
            Assert.IsTrue(mainViewModel.Organisations.Count > 0);           
            foreach (var organisation in mainViewModel.Organisations)
                IsValidOrganisation(organisation);
        }

        [TestMethod]
        public void CanScrapeRegionsForSelectedCountry()
        {
            // Arrange.
            var mainViewModel = GetMainViewModel();
            mainViewModel.SelectedOrganisation = mainViewModel.Organisations[0];
            mainViewModel.SelectedWebsite = mainViewModel.Organisations[0].Websites[0];

            // Act.
            _ = new List<Region>(mainViewModel.GetRegions().Result);

            // Assert.
            Assert.IsTrue(mainViewModel.Regions.Count > 0);
            foreach (var region in mainViewModel.Regions)
                IsValidRegion(region);
        }

        /*
        [TestMethod]
        public void CanScrapeMeetingsForSelectedRegion()
        {
            // Arrange.
            var mainViewModel = GetMainViewModel();
            mainViewModel.regionCancellationTokenSource = new CancellationTokenSource();
            mainViewModel.meetingCancellationTokenSource = new CancellationTokenSource();
            mainViewModel.SelectedOrganisation = mainViewModel.Organisations[0];
            mainViewModel.SelectedWebsite = mainViewModel.Organisations[0].Websites[0];
            var regions = new List<Region>(mainViewModel.GetRegions().Result);
            mainViewModel.SelectedRegion = regions[0];
            mainViewModel.regionCancellationTokenSource = new CancellationTokenSource();
            mainViewModel.meetingCancellationTokenSource = new CancellationTokenSource();
            mainViewModel.RemoveInvalidMeetings = false;

            // Act.
            _ = new List<Meeting>(mainViewModel.GetMeetings().Result);

            // Assert.
            Assert.IsTrue(mainViewModel.Meetings.Count > 0);
            foreach (var meeting in mainViewModel.Meetings)
                IsValidMeeting(meeting);
        }*/

        private MainViewModel GetMainViewModel()
        {
            MainViewModel.UnitTesting = true;
            return new MainViewModel(new OrganisationReader(), new ScraperFactory(), new SaveFileDialog());
        }
    }
}
