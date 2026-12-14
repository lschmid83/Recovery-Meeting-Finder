using CsvHelper;
using CsvHelper.Configuration;
using CsvHelper.TypeConversion;
using FuzzyString;
using MihaZupan;
using NLog;
using NLog.Targets;
using RestSharp;
using RMF.MeetingWebsiteScraper.Exceptions;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.Scrapers.AA.GB;
using RMF.MeetingWebsiteScraper.Utils;
using RMF.MeetingWebsiteScraper.WebServices;
using RMF.MeetingWebsiteScraper.WebServices.GeoLocations.UK;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.CLI
{
    /// <summary>
    /// Change log:
    /// 
    /// 19/05/2022
    /// 
    /// I have examined the meeting data retrieved from the fellowships and it appears they have not assigned a regional intergroup area to all of 
    /// the meetings in every case. Currently I only scrape meetings by region and there is missing meeting data.
    /// 
    /// This means I will have to update this program so that it not only scrapes by region but by a list of the postcode areas in the UK.
    /// 
    /// For AA I will use a list of postcode districts found at https://ideal-postcodes.co.uk/guides/postcode-areas.
    /// 
    /// The NA website works slightly differently and requires a full postcode to perform a relevant search. I will group the existing AA meetings
    /// by region and select the first postcode from each region to perform a postcode search. Luckily NA allows you to search for up to a 100 mile
    /// radius which means for any given region all meetings should be returned.
    /// 
    /// The results will obviously contain duplicate meeting data. When the first pass of the scraper completes I will use LINQ to filter the results
    /// and get the distinct meetings. I can then scrape the details of any remaining meetings afterwards which will save a lot of time.
    /// 
    /// 21/03/2023
    /// 
    /// I have encounters a lot of errors which prevent the program completing after the meeting data has been scraped and the data is being processed.
    /// To avoid wasting time running the scrapers unecessarly a CSV dump of all the meeting data is created first and then it is processed. The scraping can
    /// then be skipped by seeting the UseExistingDataDump flag to debug errors in the processing.
    /// 
    /// </summary>

    class Program
    {
        private const string ProxyIP = "";
        private const int ProxyPort = 0;
        private const string ProxyUsername = "";
        private const string ProxyPassword = "";

        private static string ScrapeDate = DateTime.Now.ToString("yyyy-MM-dd");

        private static string DumpPath = @"c:\Data\Data Dump\";
        private static string LatestDumpFilePath = DumpPath + ScrapeDate + @"\";
        private static string MeetingsFilePath = LatestDumpFilePath + "meetings-" + ScrapeDate + ".csv";
        private static string NonUkMeetingsFilePath = LatestDumpFilePath + "non-uk-meetings-" + ScrapeDate + ".csv";
        private static string InvalidMeetingsFilePath = LatestDumpFilePath + "invalid-meetings-" + ScrapeDate + ".csv";
        private static string StatisticsFilePath = LatestDumpFilePath + "statistics-" + ScrapeDate + ".csv";
        private static string AllStatisticsFilePath = DumpPath + "statistics.csv";
        private static string RegionsFilePath = DumpPath + "regions.csv";
        private static string LogFilePath = LatestDumpFilePath + "rmf.mws.cli-" + ScrapeDate + ".log";

        private static readonly string[] UseCountries = new string[] { "England", "Scotland", "Wales", "Ireland", "Northern Ireland", "Republic of Ireland" };
        private static readonly string[] UseOrganisations = new string[] { "AA", "CA", "NA" }; // "OA" };

        private static readonly ILogger Logger = LogManager.GetCurrentClassLogger();
        private static int Errors = 0; // Errors occur when the program fails to scrape data and throws an exception.
        private static int Warnings = 0; // Warnings occur for empty regional or postcode result sets and invalid meeting data.

        private static ScraperFactory ScraperFactory;
        private const int ConnectionTimeout = 300000; // Rest client connection timeout (5 mins).
        private static readonly int RetryLimit = 5; // Number of times to retry requests.

        private const int RegionScraperTimeout = 1200000;  // 20 mins.
        private const int MeetingScraperTimeout = 1200000; // 20 mins.
        private const int MeetingDetailsTimeout = 1200000; // 20 mins.
        private const int ServiceUnavailableTimeout = 60000; // If scraper response is not OK then wait. (1 min).
        private const int DetailsDelay = 1000; // Delay detail scraping. (1 secs)

        private static DateTime StartTime;
        private static DateTime EndTime;

        private const bool UseExistingDataDump = false;
        private static string AllMeetingsFilePath = LatestDumpFilePath + "all-meetings-" + ScrapeDate + ".csv";

        static void Main()
        {
            // Set start time.
            StartTime = DateTime.Now;

            // Set log file path.
            LogManager.Configuration.Variables["logFilePath"] = LogFilePath;

            if (!UseExistingDataDump)
            {
                // Construct scraper factory.
                ScraperFactory = new ScraperFactory { Proxy = GetProxy(), ConnectionTimeout = ConnectionTimeout * 1000 };

                // Scrape meetings.
                ScrapeMeetings().Wait();
            }

            ProcessMeetingData();

            Console.ReadLine();
        }

        private static async Task<List<Meeting>> ScrapeMeetings()
        {
            var results = new List<Meeting>();

            // Delete data dump directory if it already exists.
            if (Directory.Exists(Path.GetDirectoryName(MeetingsFilePath)))
            {
                while (true)
                {
                    Console.WriteLine("Are you sure you want to overwrite the existing meeting csv files? Y or N");
                    var line = Console.ReadLine().ToLower();
                    if (line == "y")
                    {
                        Directory.Delete(Path.GetDirectoryName(MeetingsFilePath), true);
                        Directory.CreateDirectory(Path.GetDirectoryName(MeetingsFilePath));
                        break;
                    }
                    else if (line == "n")
                        Environment.Exit(0);
                }
            }

            // Read organisations.json.
            var organisationReader = new OrganisationReader();
            var organisations = organisationReader.Read(AppDomain.CurrentDomain.BaseDirectory + "/organisations.json");

            foreach (var organisation in organisations)
            {
                // Skip organisation.
                if (!UseOrganisations.Contains(organisation.Namespace))
                    continue;

                // Sort countries by name.
                organisation.Websites.OrderBy(x => x.Name);

                foreach (var website in organisation.Websites)
                {

                    // Get region scraper.
                    var regionScraper = ScraperFactory.GetRegionScraper(organisation, website);

                    // Scrape regions.
                    var regions = await ScrapeRegions(regionScraper, organisation, website);

                    KillAllChromeProcesses();

                    foreach (var region in regions)
                    {
                        // Temp fix check region areas
                        //if (!region.Country.Contains(""))
                        //   continue;

                        // Get meeting scraper for organisation, country and region.
                        var meetingScraper = ScraperFactory.GetMeetingScraper(organisation, website);
                        IEnumerable<Meeting> meetings = null;

                        // Scrape meetings.                       
                        meetings = await ScrapeMeetings(meetingScraper, organisation, website, region);

                        KillAllChromeProcesses();

                        if (meetings == null)
                            continue;

                        var meetingList = new List<Meeting>();
                        meetingList = meetings.ToList();

                        // Scrape meeting details.
                        for (var i = 0; i < meetingList.Count(); i++)
                        {
                            if (website.HasDetailsPage)
                            {
                                meetingList[i] = await ScrapeMeetingDetails(meetingScraper, organisation, meetingList[i]);
                            }
                        }

                        results.AddRange(meetingList);
                    }
                }
            }

            // Remove null objects.
            results = results.Where(x => x != null).ToList();

            // Order by title.          
            results = results.OrderBy(x => x.MeetingTypeNamespace).ThenBy(x => x.Title).ToList();

            // Remove null meetings.
            results = results.Where(x => x != null).ToList();

            // Remove duplicate meetings. (There will be duplicates from postcode scraping)
            results = results.DistinctBy(x => new { x.Title, x.Time, x.Day, x.Postcode, x.Latitude, x.Longitude, x.MeetingTypeNamespace }).ToList();

            // Fix. Scrape AA meeting details last when duplicates have been removed.
            var organisationAA = new Organisation() { Namespace = "AA", Name = "Alcoholics Anonymous" };
            var websiteAA = new Website() { Namespace = "GB", GeoLocationNamespace = "UK" };
            var meetingScraperAA = ScraperFactory.GetMeetingScraper(organisationAA, websiteAA);
            for (var i = 0; i < results.Count(); i++)
            {
                if (results[i].MeetingTypeNamespace == "AA" && results[i].Country == "England")
                {
                    var meetingDetails = await ScrapeMeetingDetails(meetingScraperAA, organisationAA, results[i]);
                    if(meetingDetails != null)
                        results[i] = meetingDetails;   
                }
            }

            // Scrape geolocations.
            results = await ScrapeGeoLocation(results);

            // Scrape what3words.
            //results = await ScrapeWhat3Words(results);

            // Write all scraped meetings to CSV.
            WriteMeetingsCsv(results, AllMeetingsFilePath);
                      
            return results;
        }

        private static void ProcessMeetingData()
        {
            // Check all meetings CSV exists.
            if (!File.Exists(AllMeetingsFilePath))
            {
                Console.WriteLine("All meetings data dump does not exist.");
                return;
            }

            // Copy existing regions dump to latest directory.
            File.Copy(RegionsFilePath, Path.GetDirectoryName(MeetingsFilePath) + @"\regions-" + ScrapeDate + ".csv");

            // Read all meetings CSV file.
            var allMeetings = new List<Meeting>();
            using (var reader = new StreamReader(AllMeetingsFilePath, Encoding.UTF8))
            {
                using (var csv = new CsvReader(reader, CultureInfo.InvariantCulture))
                {
                    allMeetings = csv.GetRecords<Meeting>().ToList();
                }
            }

            var validMeetings = new List<Meeting>();
            var invalidMeetings = new List<Meeting>();
            var nonUkMeetings = new List<Meeting>();

            // Remove duplicate meetings.
            validMeetings = allMeetings.DistinctBy(x => new { x.Title, x.Time, x.Day, x.Postcode, x.Latitude, x.Longitude, x.MeetingTypeNamespace }).ToList();

            // Order results.
            validMeetings = validMeetings.OrderBy(x => x.MeetingTypeNamespace).ThenBy(x => x.Title).ToList();
            invalidMeetings = invalidMeetings.OrderBy(x => x.MeetingTypeNamespace).ThenBy(x => x.Title).ToList();
            nonUkMeetings = nonUkMeetings.OrderBy(x => x.MeetingTypeNamespace).ThenBy(x => x.Title).ToList();

            // Normalize locations.
            var normalizedByVenue = 0;
            validMeetings = NormalizeLocations(validMeetings, out normalizedByVenue);

            // Assign GUID's.  
            validMeetings = AssignGuids(validMeetings);

            // Remove meetings which don't have a UK postcode.
            validMeetings = RemoveNonUkMeetings(validMeetings, out nonUkMeetings);

            // Check for valid meetings.
            validMeetings = RemoveInvalidMeetings(validMeetings, out invalidMeetings);

            // Write meetings to CSV files.
            WriteMeetingsCsv(validMeetings, MeetingsFilePath);
            WriteMeetingsCsv(invalidMeetings, InvalidMeetingsFilePath);
            WriteMeetingsCsv(nonUkMeetings, NonUkMeetingsFilePath);

            // Log number of errors and warnings.
            Logger.Info("Errors:" + Errors + ", Warnings:" + Warnings);
            Logger.Info("Meetings normalized by venue name: " + normalizedByVenue);

            // Read organisations.json.
            var organisationReader = new OrganisationReader();
            var organisations = organisationReader.Read(AppDomain.CurrentDomain.BaseDirectory + "/organisations.json");

            foreach (var organisation in organisations)
                Logger.Info("Total " + organisation.Namespace + " meetings: " + validMeetings.Where(x => x.MeetingTypeNamespace == organisation.Namespace).Count());
            Logger.Info("Total meetings: " + validMeetings.Count());

            // Create statistics CSV files.
            CreateStatisticsCsv(validMeetings, StatisticsFilePath);
            CreateStatisticsCsv(validMeetings, AllStatisticsFilePath);

            // Total response size.
            Logger.Info("Total response size: " + FormatBytes(MeetingScraperBase.TotalResponseSizeBytes));

            // Calculate duration.
            EndTime = DateTime.Now;
            TimeSpan diff = (EndTime - StartTime);
            Logger.Info("Meeting scraper duration: {0:00}:{1:00}:{2:00}", diff.Hours, diff.Minutes, diff.Seconds);
        }

        private static async Task<IEnumerable<Region>> ScrapeRegions(IRegionScraper regionScraper, Organisation organisation, Website website)
        {
            IEnumerable<Region> regions;
            Exception exception = null;
            var retryCount = 0;
            while (retryCount < RetryLimit)
            {
                CancellationTokenSource cts = new CancellationTokenSource(RegionScraperTimeout);
                try
                {
                    Logger.Info("Scraping " + organisation.Namespace + " regions: " + website.Namespace);
                    regions = await regionScraper.Scrape(cts.Token);
                    if (regions.Count() == 0)
                        Logger.Warn("Scraping " + organisation.Namespace + " regions: " + website.Namespace + " produced 0 results");
                    return regions;
                }
                catch (ServiceUnavailableException e)
                {
                    exception = e;
                    Thread.Sleep(ServiceUnavailableTimeout);
                }
                catch (Exception e)
                {
                    exception = e;
                }
                finally
                {
                    cts.Dispose();
                }
            }
            Logger.Error(exception, "Cannot scrape " + organisation.Namespace + " regions: " + website.Namespace);
            return null;
        }

        /*
        private static bool CheckIneternetConnection()
        {
            try
            {
                Ping myPing = new Ping();
                String host = "google.com";
                byte[] buffer = new byte[32];
                int timeout = 1000;
                PingOptions pingOptions = new PingOptions();
                PingReply reply = myPing.Send(host, timeout, buffer, pingOptions);
                return (reply.Status == IPStatus.Success);
            }
            catch (Exception)
            {
                return false;
            }
        }*/

        private static async Task<IEnumerable<Meeting>> ScrapeMeetings(IMeetingScraper meetingScraper, Organisation organisation, Website website, Region region)
        {
            IEnumerable<Meeting> meetings;
            Exception exception = null;
            var retryCount = 0;
            while (retryCount < RetryLimit)
            {
                var cts = new CancellationTokenSource(MeetingScraperTimeout);
                try
                {
                    Logger.Info("Scraping " + organisation.Namespace + " meetings by region: " + website.Namespace + "," + region.Name);
                    if (organisation.Namespace == "AA")
                        MeetingScraper.ScrapeAllPages = true;       
                    meetings = await meetingScraper.Scrape(organisation, region, cts.Token);
                    
                    if (meetings.Count() == 0)
                        Logger.Warn("Scraping " + organisation.Namespace + " mettings by region: " + website.Namespace + "," + region.Name + " produced 0 results");
                    return meetings;
                }
                catch (ServiceUnavailableException e)
                {
                    exception = e;
                    Thread.Sleep(ServiceUnavailableTimeout);
                }
                catch (Exception e)
                {
                    exception = e;
                }
                finally
                {
                    cts.Dispose();
                }
            }
            Logger.Error(exception, "Cannot scrape " + organisation.Namespace + " meetings by region: " + website.Namespace + "," + region.Name);
            return null;
        }
        private static async Task<Meeting> ScrapeMeetingDetails(IMeetingScraper meetingScraper, Organisation organisation, Meeting meeting)
        {
            if (meeting == null)
                return null;

            Exception exception = null;
            var retryCount = 0;
            while (retryCount < RetryLimit)
            {
                var cts = new CancellationTokenSource(MeetingDetailsTimeout);
                try
                {
                    Thread.Sleep(DetailsDelay);
                    Logger.Info("Scraping " + organisation.Namespace + " meeting details: " + meeting.Code);
                    return await meetingScraper.ScrapeDetails(meeting, cts.Token);
                }
                catch (ServiceUnavailableException e)
                {
                    exception = e;
                    Thread.Sleep(ServiceUnavailableTimeout);
                }
                catch (Exception e)
                {
                    exception = e;
                }
                finally
                {
                    cts.Dispose();
                }
            }
            Logger.Error(exception, "Cannot scrape " + organisation.Namespace + " meeting details: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
            return null;
        }

        private static List<Meeting> RemoveInvalidMeetings(List<Meeting> meetings, out List<Meeting> invalidMeetings)
        {
            var toRemove = new List<Meeting>();

            // Remove meetings which are invalid.
            foreach (var meeting in meetings)
            {
                if (!MeetingScraperBase.IsValidMeeting(meeting, out List<string> missingFields))
                {
                    toRemove.Add(meeting);
                    if(missingFields.Contains("Time"))
                        Logger.Warn(MeetingScraperBase.GetInvalidMeetingLog(meeting, missingFields));
                }
            }

            // Remove meetings which don't have a valid organisation.
            var invalidOrganisations = meetings.Where(x => !UseOrganisations.Contains(x.MeetingTypeNamespace)).ToList();
            foreach (var meeting in invalidOrganisations)
            {
                Logger.Warn("Removed meeting with invalid organisation: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
                toRemove.Add(meeting);
            }

            // Log warning for meetings with invalid postcodes.
            foreach (var meeting in toRemove)
                meetings.Remove(meeting);

            invalidMeetings = toRemove;
            return meetings;
        }

        private static async Task<List<Meeting>> ScrapeWhat3Words(IEnumerable<Meeting> meetings)
        {
            // Can be any valid scraper class for the time being as we only cover UK area.
            var organisation = new Organisation() { Namespace = "AA", Name = "Alcoholics Anonymous" };

            // Could be any website scraper as we just need an instance of a scraper to access ScrapeLocation() base method.
            var website = new Website() { Namespace = "GB", GeoLocationNamespace = "UK" };
            var meetingScraper = ScraperFactory.GetMeetingScraper(organisation, website);

            foreach (var meeting in meetings)
            {
                Exception exception = null;
                var retryCount = 0;
                while (retryCount < RetryLimit)
                {
                    try
                    {
                        Logger.Info("Scraping " + meeting.MeetingTypeNamespace + " what3words location: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
                        await meetingScraper.ScrapeWhat3Words(meeting);
                        break;
                    }
                    catch (ServiceUnavailableException e)
                    {
                        exception = e;
                        Thread.Sleep(ServiceUnavailableTimeout);
                    }
                    catch (Exception e)
                    {
                        exception = e;
                    }
                }
                if (exception != null)
                    Logger.Error(exception, "Cannot scrape whats3words location for " + meeting.MeetingTypeNamespace + " meeting " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);

            }
            return meetings.ToList();

        }

        private static async Task<List<Meeting>> ScrapeGeoLocation(IEnumerable<Meeting> meetings)
        {
            // Can be any valid scraper class for the time being as we only cover UK area.
            var organisation = new Organisation() { Namespace = "AA", Name = "Alcoholics Anonymous" };

            // Could be any website scraper as we just need an instance of a scraper to access ScrapeLocation() base method.
            var website = new Website() { Namespace = "GB", GeoLocationNamespace = "UK" };
            var meetingScraper = ScraperFactory.GetMeetingScraper(organisation, website);

            foreach (var meeting in meetings)
            {
                Exception exception = null;
                var retryCount = 0;
                while (retryCount < RetryLimit)
                {
                    try
                    {
                        Logger.Info("Scraping " + meeting.MeetingTypeNamespace + " meeting location: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
                        await meetingScraper.ScrapeLocation(meeting, true);
                        break;
                    }
                    catch (ServiceUnavailableException e)
                    {
                        exception = e;
                        Thread.Sleep(ServiceUnavailableTimeout);
                    }
                    catch (Exception e)
                    {
                        exception = e;
                    }
                }
                if (exception != null)
                    Logger.Error(exception, "Cannot scrape geolocation details for " + meeting.MeetingTypeNamespace + " meeting " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);

            }
            return meetings.ToList();
        }   
        
        private static List<Meeting> RemoveNonUkMeetings(List<Meeting> meetings, out List<Meeting> nonUkMeetings)
        {
            var toRemove = new List<Meeting>();
            foreach (var meeting in meetings)
            {
                if (!String.IsNullOrEmpty(meeting.Postcode) &&
                   (!StringUtil.ContainsFirstPartPostcodeUk(meeting.Postcode).Success && !StringUtil.ContainsPostcodeEirecode(meeting.Postcode).Success))
                {
                    Logger.Warn("Removed meetings with non UK postcode: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
                    toRemove.Add(meeting);
                }
            }

            // Remove meetings which don't have a valid country.
            var invalidCountries = meetings.Where(x => !UseCountries.Contains(x.Country));
            foreach (var meeting in invalidCountries)
            {
                Logger.Warn("Removed meeting with invalid country: " + meeting.Title + "," + meeting.Time + "," + meeting.Day + "," + meeting.Postcode);
                toRemove.Add(meeting);
            }

            // Log warning for meetings with invalid postcodes.
            foreach (var meeting in toRemove)
            {
                meetings.Remove(meeting);
            }

            nonUkMeetings = toRemove;
            return meetings;
        }

        private static List<Meeting> NormalizeLocations(List<Meeting> meetings, out int NormalizedByVenueCount)
        {
            NormalizedByVenueCount = 0;
            var aaMeetings = meetings.Where(x => x.MeetingTypeNamespace == "AA").ToList();
            for (var a = 0; a < aaMeetings.Count; a++)
            {
                for (var b = 0; b < meetings.Count; b++)
                {
                    // Skip null postcodes.
                    if (String.IsNullOrEmpty(aaMeetings[a].Postcode) || String.IsNullOrEmpty(meetings[b].Postcode))
                        continue;

                    // Get first part of postcode substring length.
                    int? postcodeSubStringLength = null;

                    // Get substring length of district part of postcode.
                    if (StringUtil.ContainsPostcodeUk(aaMeetings[a].Postcode) != null &&
                        StringUtil.ContainsPostcodeUk(aaMeetings[a].Postcode).Success)
                    {
                        var firstPartOfPostcodeLength = aaMeetings[a].Postcode.Split(' ')[0].Length;
                        if (firstPartOfPostcodeLength == 2) // First part of postcode before space and the sector.
                            postcodeSubStringLength = 4;
                        if (firstPartOfPostcodeLength == 3)
                            postcodeSubStringLength = 5;
                        if (firstPartOfPostcodeLength == 4)
                            postcodeSubStringLength = 6;
                    }

                    // Match AA postcode location to meeting.
                    if (aaMeetings[a].Postcode == meetings[b].Postcode)
                    {
                        meetings[b].Latitude = aaMeetings[a].Latitude;
                        meetings[b].Longitude = aaMeetings[a].Longitude;
                        meetings[b].Address = aaMeetings[a].Address;
                        meetings[b].Venue = aaMeetings[a].Venue;
                        continue;
                    }
                    else if (postcodeSubStringLength != null && meetings[b].Postcode.Length >= postcodeSubStringLength &&
                             aaMeetings[a].Postcode.Substring(0, postcodeSubStringLength.Value) == meetings[b].Postcode.Substring(0, postcodeSubStringLength.Value)) // Partial postcode match.       
                    {
                        if (String.IsNullOrEmpty(aaMeetings[a].Venue) || String.IsNullOrEmpty(meetings[b].Venue))
                            continue;

                        // Get the shortest and longest venue name.
                        var venues = new string[] { aaMeetings[a].Venue.Trim().ToLower(), meetings[b].Venue.Trim().ToLower() };
                        var shortest = venues.FirstOrDefault(x => x.Length == venues.Min(y => y.Length));
                        var longest = venues.FirstOrDefault(x => x.Length == venues.Max(y => y.Length));

                        // Check if venue names match.
                        if (longest.Contains(shortest))
                        {
                            meetings[b].Latitude = aaMeetings[a].Latitude;
                            meetings[b].Longitude = aaMeetings[a].Longitude;
                            meetings[b].Venue = aaMeetings[a].Venue;
                            meetings[b].Address = aaMeetings[a].Address;
                            meetings[b].Postcode = aaMeetings[a].Postcode;
                            NormalizedByVenueCount++;
                        }
                        continue;
                    }
                }
                Console.WriteLine("Normalizing meeting location: " + meetings[a].Title + "," + meetings[a].Time + "," + meetings[a].Day + "," + meetings[a].Postcode);
            }
            return meetings;
        }


        private static List<Meeting> AssignGuids(List<Meeting> meetings)
        {
            for (var i = 0; i < meetings.Count; i++)
            {
                try
                {
                    if (meetings[i] != null)
                    {
                        meetings[i].Guid = GuidUtil.CreateMeetingGuid(meetings[i]);
                        Console.WriteLine("Assigning GUID to meeting: " + meetings[i].Title + "," + meetings[i].Time + "," + meetings[i].Day + "," + meetings[i].Postcode);
                    }
                }
                catch (Exception e)
                {
                    Logger.Error(e, "Cannot assign GUID to meeting: " + meetings[i].Title + "," + meetings[i].Time + "," + meetings[i].Day + "," + meetings[i].Postcode);
                }
            }
            return meetings;
        }

        private static void WriteMeetingsCsv(List<Meeting> meetings, string filename)
        {
            // Write CSV file.
            var csvConfiguration = new CsvConfiguration(CultureInfo.CurrentCulture);
            if (File.Exists(filename))
                csvConfiguration.HasHeaderRecord = false;

            // Append meetings to a CSV file.
            using (FileStream fs = new FileStream(filename, FileMode.Append, FileAccess.Write))
            {
                using (var sw = new StreamWriter(fs, Encoding.UTF8))
                {
                    // Write regions meetings to CSV.
                    using (var csv = new CsvWriter(sw, csvConfiguration))
                    {
                        csv.WriteRecords(meetings);
                    }
                }
            }
        }

        private static void CreateStatisticsCsv(List<Meeting> validMeetings, string filename)
        {
            var meetingTypes = new string[] { "AA", "CA", "NA" }; //, "OA" };
            var countries = new string[] { "England", "Scotland", "Wales", "Northern Ireland", "Republic of Ireland" };
            var statistics = new List<Statistic>();

            // Get count of each meeting type in each country.
            foreach (var meetingType in meetingTypes)
            {
                foreach (var country in countries)
                {
                    var count = validMeetings.Where(x => x.MeetingTypeNamespace == meetingType && x.Country == country).Count();
                    statistics.Add(new Statistic()
                    {
                        Type = meetingType,
                        Country = country,
                        Total = count,
                        LastUpdated = DateTime.Parse(ScrapeDate)
                    });
                }
            }

            // Create CSV writer configuration.
            var csvConfiguration = new CsvConfiguration(CultureInfo.CurrentCulture);
            if (File.Exists(filename))
                csvConfiguration.HasHeaderRecord = false;

            // Append meetings to a CSV file.
            using (FileStream fs = new FileStream(filename, FileMode.Append, FileAccess.Write))
            {
                using (var sw = new StreamWriter(fs, Encoding.UTF8))
                {
                    // Write statistics to CSV.
                    using (var csvWriter = new CsvWriter(sw, csvConfiguration))
                    {
                        var options = new TypeConverterOptions { Formats = new[] { "yyyy-MM-dd" } };
                        csvWriter.Context.TypeConverterOptionsCache.AddOptions<DateTime>(options);
                        csvWriter.WriteRecords(statistics);
                    }
                }
            }
        }

        private static IProxy GetProxy()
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

        public static void LogMethod(string level)
        {
            // Count error and warn logs.
            if (level == LogLevel.Error.ToString())
                Errors++;
            else if (level == LogLevel.Warn.ToString())
                Warnings++;
        }

        private static string FormatBytes(long bytes)
        {
            string[] Suffix = { "B", "KB", "MB", "GB", "TB" };
            int i;
            double dblSByte = bytes;
            for (i = 0; i < Suffix.Length && bytes >= 1024; i++, bytes /= 1024)
            {
                dblSByte = bytes / 1024.0;
            }

            return String.Format("{0:0.##} {1}", dblSByte, Suffix[i]);
        }

        private static void KillAllChromeProcesses()
        {
            Process[] chromeInstances = Process.GetProcessesByName("chrome");

            foreach (Process p in chromeInstances)
                p.Kill();
        }
    }
}

