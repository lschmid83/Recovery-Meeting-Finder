using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public abstract class RegionScraperBase : ScraperBase
    {
        public RegionScraperBase(IProxy proxy) : base(proxy)
        {
        }

        public void WriteRegionsToTextFile(List<Region> regions, string path)
        {
            using (StreamWriter sw = File.CreateText(path))
            {
                foreach (var region in regions)
                {
                    sw.WriteLine("regionName ==" + @"""" + region.Name + @"""" + " ||");
                }
            }
        }

        public virtual string GetCountry(string regionName)
        {
            throw new NotImplementedException();
        }
    }
}
