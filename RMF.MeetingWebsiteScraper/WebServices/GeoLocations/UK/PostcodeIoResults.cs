using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.WebServices.GeoLocations.UK
{
    public class PostcodeIoResults
    {
        public string status { get; set; }

        public List<PostcodeIoDetails> result { get; set; }

    }
}
