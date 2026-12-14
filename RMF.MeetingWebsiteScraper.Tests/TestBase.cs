using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Moq.Protected;
using RestSharp;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations.UK;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Tests
{
    public abstract class TestBase
    {
        private const string ProxyIP = "";
        private const int ProxyPort = 0;
        private const string ProxyUsername = "";
        private const string ProxyPassword = "";

        public IProxy GetProxy()
        {
            if (!string.IsNullOrEmpty(ProxyIP) && !string.IsNullOrEmpty(ProxyUsername) && !string.IsNullOrEmpty(ProxyPassword) && ProxyPort != 0)
            {
                var proxy = new Proxy()
                {
                    Ip = ProxyIP,
                    Port = ProxyPort,
                    Username = ProxyUsername,
                    Password = ProxyPassword
                };
            }
            return null;
        }

        public GeoLocationService GetGeoLocationService()
        {
            return new GeoLocationService(GetProxy());
        }

        public List<Organisation> ArrangeOrganisations()
        {
            var organisationReader = new OrganisationReader();
            return organisationReader.Read(AppDomain.CurrentDomain.BaseDirectory + "/organisations.json");
        }

        public void IsValidOrganisation(Organisation organisation)
        {
            Assert.IsNotNull(organisation.Name);
            Assert.IsNotNull(organisation.Websites);
            Assert.IsNotNull(organisation.Namespace);
            Assert.IsNotNull(organisation.Url);
            foreach (var country in organisation.Websites)
                IsValidCountry(country);
        }

        public void IsValidCountry(Website country)
        {
            Assert.IsNotNull(country.Name);
            Assert.IsNotNull(country.URL);
            Assert.IsNotNull(country.Namespace);
            Assert.IsNotNull(country.GeoLocationNamespace);
        }

        public void IsValidRegion(Region region)
        {
            Assert.IsNotNull(region.Identifier);
            Assert.IsNotNull(region.IdentifierType);
            Assert.IsNotNull(region.Name);
            Assert.IsNotNull(region.Area);
            Assert.IsNotNull(region.Country);
        }

        public void IsValidMeeting(Meeting meeting)
        {
            Assert.IsNotNull(meeting.Time);
            Assert.IsNotNull(meeting.Postcode);
            Assert.IsNotNull(meeting.Venue);
            Assert.IsNotNull(meeting.Address);
            Assert.IsNotNull(meeting.Day);
            Assert.IsNotNull(meeting.RegionIdentifier);
            Assert.IsNotNull(meeting.RegionIdentifierType);
            Assert.IsNotNull(meeting.MeetingType);
        }
    }
}
