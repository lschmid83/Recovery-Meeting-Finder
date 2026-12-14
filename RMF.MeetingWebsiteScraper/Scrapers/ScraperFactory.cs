using MihaZupan;
using RestSharp;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations;
using System;
using System.Reflection;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public class ScraperFactory : IScraperFactory
    {
        private readonly string projectName;
        public IProxy Proxy { get; set; }
        public int ConnectionTimeout { get; set; }

        public ScraperFactory()
        { 
            projectName = Assembly.GetExecutingAssembly().GetName().Name;
            ScraperBase.ConnectionTimeout = ConnectionTimeout;
        }

        public IRegionScraper GetRegionScraper(Organisation organisation, Website website)
        {
            var scraperToInstantiate = GetScraperServicePath<IRegionScraper>(organisation, website);
            var scraperType = Type.GetType(scraperToInstantiate);
            return (IRegionScraper)Activator.CreateInstance(scraperType, Proxy);
        }

        public IMeetingScraper GetMeetingScraper(Organisation organisation, Website website)
        {
            var scraperToInstantiate = GetScraperServicePath<IMeetingScraper>(organisation, website);
            var scraperType = Type.GetType(scraperToInstantiate);

            var geoLocationToInstantiate = GetGeoLocationServicePath(website);
            var geoLocationServiceType = Type.GetType(geoLocationToInstantiate);
            var geoLocationService = (IGeoLocationService)Activator.CreateInstance(geoLocationServiceType, Proxy);

            return (IMeetingScraper)Activator.CreateInstance(scraperType, Proxy, geoLocationService);
        }

        private string GetGeoLocationServicePath(Website website)
        {
            return projectName + ".WebServices.GeoLocations." + website.GeoLocationNamespace + ".GeoLocationService" +  ", " + projectName;
        }

        private string GetScraperServicePath<T>(Organisation organisation, Website website) where T: IScraper
        {
            return projectName + ".Scrapers." + organisation.Namespace +
                "." + website.Namespace + "." + typeof(T).Name.TrimStart('I') + ", " + projectName;
        }
    }
}
