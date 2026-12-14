using MihaZupan;
using RestSharp;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Scrapers
{
    public class ScraperBase
    {
        protected readonly IProxy Proxy;
        public static int ConnectionTimeout { get; set; }
        public static long TotalResponseSizeBytes = 0;

        public ScraperBase(IProxy proxy)
        {
            this.Proxy = proxy;
        }

        public RestClient GetRestClient()
        {    
            if (Proxy != null &&
                !String.IsNullOrEmpty(Proxy.Ip) && Proxy.Port != 0 && 
                !String.IsNullOrEmpty(Proxy.Username) && !String.IsNullOrEmpty(Proxy.Password))
            {
                // Construct proxy handler if proxy settings initialized.
                var proxyHandler = new HttpToSocks5Proxy(Proxy.Ip, Proxy.Port, Proxy.Username, Proxy.Password);
                return new RestClient()
                {
                    Proxy = proxyHandler,
                    Timeout = ConnectionTimeout
                };
            }
            else 
                return new RestClient() { Timeout = ConnectionTimeout  };
        }
    }
}
