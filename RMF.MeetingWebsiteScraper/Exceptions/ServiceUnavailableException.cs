using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Exceptions
{
    [Serializable]
    public class ServiceUnavailableException : Exception
    {
        public ServiceUnavailableException(HttpStatusCode statusCode)
            : base(String.Format("Service Unavailable. Status code: " + statusCode.ToString()))
        {
        }
    }
}
