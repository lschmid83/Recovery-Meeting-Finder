using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.Command;
using Microsoft.EntityFrameworkCore.Query.Internal;
using MihaZupan;
using NLog;
using PuppeteerSharp;
using RestSharp;
using RMF.MeetingWebsiteScraper.Dialogs;
using RMF.MeetingWebsiteScraper.Files;
using RMF.MeetingWebsiteScraper.Models;
using RMF.MeetingWebsiteScraper.Properties;
using RMF.MeetingWebsiteScraper.Scrapers;
using RMF.MeetingWebsiteScraper.Utils;
using RMF.MeetingWebsiteScraper.WebServices;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RMF.MeetingWebsiteScraper.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        public string AppTitle { get { return "Meeting Website Scraper"; } }

        public CancellationTokenSource meetingCancellationTokenSource = new CancellationTokenSource();
        public CancellationTokenSource regionCancellationTokenSource = new CancellationTokenSource();

        private bool Scraping = false;

        public ObservableCollection<Organisation> Organisations { get; set; }

        private Organisation selectedOrganisation;
        public Organisation SelectedOrganisation
        {
            get { return selectedOrganisation; }
            set
            {
                // Set selected organisation.
                selectedOrganisation = value;
                RaisePropertyChanged("SelectedOrganisation");

                // Set first country as current selection.
                SelectedWebsite = selectedOrganisation.Websites[0];
                RaisePropertyChanged("SelectedWebsite");
            }
        }

        private DateTime selectedDate;
        public DateTime SelectedDate {

            get { return selectedDate;  }
            set
            {
                // Set selected date and update output path.
                selectedDate = value;
                RaisePropertyChanged("SelectedDate");
                UpdateOutputPath();
            }
        }

        public ObservableCollection<Website> Countries { get; set; }

        public int SelectedCountryIndex { get; set; }

        private Website selectedWebsite;
        public Website SelectedWebsite
        {
            get { return selectedWebsite; }
            set
            {
                // Cancel all async await tasks.
                regionCancellationTokenSource.Cancel();

                // Set selected country.
                selectedWebsite = value;
                RaisePropertyChanged("Selected");

                // Scrape region data.
                _ = GetRegions();
            }
        }

        public ObservableCollection<Region> Regions { get; set; }

        private Region selectedRegion;
        public Region SelectedRegion
        {
            get { return selectedRegion; }
            set
            {
                if (value != null)
                {
                    if(Scraping)
                        meetingCancellationTokenSource.Cancel();

                    // Set selected region and update output path.
                    selectedRegion = value;
                    UpdateOutputPath();
                    RaisePropertyChanged("SelectedRegion");

                    _ = GetMeetings();
                }
            }
        }

        public string OutputPath { get; set; }

        public ICommand SaveFileCommand
        {
            get
            {
                return new RelayCommand(() =>
                {
                    // Display the Save As File dialog.
                    saveFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    saveFileDialog.Filter = "CSV Files | *.csv";
                    saveFileDialog.DefaultExt = "csv";
                    if(saveFileDialog.ShowDialog(Application.Current.MainWindow) == true)
                    {
                        OutputPath = saveFileDialog.FileName;
                        RaisePropertyChanged("OutputPath");
                    }
                });
            }
        }

        public ICommand AboutApplication
        {
            get
            {
                return new RelayCommand(() =>
                {
                    MessageBox.Show("This application scrapes websites for recovery meeting information " +
                                    "and exports to an Excel spredsheet.\n\n" +
                                    "© 2021-2023 Citex Software - Lawrence Schmid", "About Meeting Website Scraper");
                });
            }
        }

        public ICommand ExitApplication
        {
            get
            {
                return new RelayCommand(() =>
                {
                    Application.Current.Shutdown();
                });
            }
        }

        public ICommand ShowOptionsWindow
        {
            get
            {
                return new RelayCommand(() =>
                {
                    // Display options window.
                    var optionWin = new OptionWindow();
                    optionWin.ShowDialog();
                    UpdateOutputPath();

                    // Set scraper proxy.
                    scraperFactory.Proxy = GetProxy();

                    // Scrape meeting data.
                    _ = GetMeetings();
                });
            }
        }

        public ObservableCollection<Meeting> Meetings { get; set; }

        public string StatusText { get; set; }

        private bool statusProgressVisible;
        public Visibility StatusProgressVisible {
            get { return statusProgressVisible ? Visibility.Visible : Visibility.Collapsed; }
        }

        private bool scrapeGeoLocations;
        public bool ScrapeGeoLocations {
            get { return scrapeGeoLocations; }
            set
            {
                // Set download additional data flag and refresh meeting data.
                scrapeGeoLocations = value;
                Settings.Default.ScrapeGeoLocations = scrapeGeoLocations;

                if(!UnitTesting)
                    Settings.Default.Save();

                _ = GetMeetings();
            }

        }

        private bool removeInvalidMeetings;
        public bool RemoveInvalidMeetings
        {
            get { return removeInvalidMeetings; }
            set
            {
                // Set download additional data flag and refresh meeting data.
                removeInvalidMeetings = value;
                Settings.Default.RemoveInvalidMeetings = removeInvalidMeetings;
              
                if(!UnitTesting)
                    Settings.Default.Save();

                _ = GetMeetings();
            }

        }

        private bool downloadAdditionalData;
        public bool DownloadAdditionalData
        {
            get { return downloadAdditionalData; }
            set
            {
                // Set download additional data flag and refresh meeting data.
                downloadAdditionalData = value;
                Settings.Default.DownloadAdditionalData = downloadAdditionalData;

                if(!UnitTesting)
                    Settings.Default.Save();

                _ = GetMeetings();
            }

        }

        private string resultsLimit;
        public string ResultsLimit
        {
            get { return resultsLimit; }
            set
            {
                // Set download additional data flag and refresh meeting data.
                resultsLimit = value;
                Settings.Default.ResultsLimit = resultsLimit;

                if(!UnitTesting)
                    Settings.Default.Save();

                _ = GetMeetings();
            }

        }

        public ICommand SaveButtonCommand
        {
            get { return new RelayCommand<DataGrid>(ExportDataGridToExcel); }
        }

        private readonly IOrganisationReader organisationReader;

        private readonly IScraperFactory scraperFactory;

        private readonly ISaveFileDialog saveFileDialog;

        private readonly ILogger logger = LogManager.GetCurrentClassLogger();

        public static bool UnitTesting = false;

        public MainViewModel(IOrganisationReader organisationReader,
            IScraperFactory scraperFactory,
            ISaveFileDialog saveFileDialog)

        {
            // Initialize dependencies.
            this.organisationReader = organisationReader;
            this.scraperFactory = scraperFactory;
            this.saveFileDialog = saveFileDialog;

            // Only scrape first page of AA data.
            //Scrapers.AA.GB.MeetingScraper.ScrapeAllPages = false;

            // Set scraper proxy.
            scraperFactory.Proxy = GetProxy();
            scraperFactory.ConnectionTimeout = Settings.Default.ConnectionTimeout;

            // Set default date.
            SelectedDate = DateTime.Now;

            // Set options based on applications settings.
            ScrapeGeoLocations = Settings.Default.ScrapeGeoLocations;
            RemoveInvalidMeetings = Settings.Default.RemoveInvalidMeetings;
            DownloadAdditionalData = Settings.Default.DownloadAdditionalData;
            ResultsLimit = Settings.Default.ResultsLimit;

            // Read organisations.json.
            try
            {
                Organisations = new ObservableCollection<Organisation>(this.organisationReader
                    .Read(AppDomain.CurrentDomain.BaseDirectory + "organisations.json"));
                SelectedOrganisation = Organisations.Where(x => x.Name == Settings.Default.Organisation).FirstOrDefault();
            }
            catch(Exception e)
            {
                var error = "Cannot read organisations.json. Please check file exists and is not corrupted.";
                logger.Error(e, error);
                SetErrorText(error);
                return;
            }

            // Set default folder.
            if(string.IsNullOrEmpty(Settings.Default.OutputFolder))
                Settings.Default.OutputFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            // Display status text and progress bar while downloading.
            SetProgressVisibility(true);

        }

        public async Task<IEnumerable<Region>> GetRegions()
        {
            // Options have not been selected.
            if (SelectedOrganisation == null || SelectedWebsite == null)
                return null;

            SetProgressVisibility(true);

            // Reset cancellation token.
            regionCancellationTokenSource = new CancellationTokenSource();

            // Set Region ComboBox to display loading text.
            var loadingRegion = new List<Region> { new Region { Name = "Loading..." } };
            Regions = new ObservableCollection<Region>(loadingRegion);
            RaisePropertyChanged("Regions");
            SelectedRegion = loadingRegion[0];
            RaisePropertyChanged("SelectedRegion");

            try
            {
                // Scrape regions.
                var regionScraper = scraperFactory.GetRegionScraper(SelectedOrganisation, SelectedWebsite);
                var regions = await regionScraper.Scrape(regionCancellationTokenSource.Token);

                // Initliaze Regions collection with region data.
                Regions = new ObservableCollection<Region>(regions);
                RaisePropertyChanged("Regions");

                // Set first region as selection.
                SelectedRegion = Regions[0];
                RaisePropertyChanged("SelectedRegion");

                // Cancellation requested return empty meeting list.
                if (regionCancellationTokenSource.IsCancellationRequested)
                {
                    Regions = new ObservableCollection<Region>();
                    RaisePropertyChanged("Regions");

                    StatusText = String.Empty;
                    RaisePropertyChanged("StatusText");

                    SetProgressVisibility(false);

                    return regions;
                }
            }
            catch (Exception e)
            {
                if (e.Message != "The operation was canceled.")
                {
                    var error = "Cannot scrape region data. Please check internet connection and proxy settings.";
                    logger.Error(e, error);
                    SetErrorText(error);
                }
                else
                {
                    StatusText = String.Empty;
                    RaisePropertyChanged("StatusText");
                    SetProgressVisibility(false);
                }
            }

            return Regions;
        }
        public async Task<IEnumerable<Meeting>> GetMeetings()
        {
            // Region hasn't been selected.
            if (selectedRegion == null || selectedRegion.Name == "Loading...")
                return null;

            SetProgressVisibility(true);

            // Wait until task cancellation complete.
            while (meetingCancellationTokenSource.IsCancellationRequested)
            {
                await Task.Delay(25);
            }

            // Reset cancellation token.
            meetingCancellationTokenSource = new CancellationTokenSource();

            Scraping = true;

            try
            {
                // Scrape meeting data.
                var meetingScraper = scraperFactory.GetMeetingScraper(SelectedOrganisation, SelectedWebsite);
                var meetings = await meetingScraper.Scrape(SelectedOrganisation, SelectedRegion, meetingCancellationTokenSource.Token);

                var total = meetings.Count();
                var count = 0;
                var resultsLimit = !String.IsNullOrEmpty(ResultsLimit) ? int.Parse(ResultsLimit) : 0;
                if (resultsLimit > 0)
                    meetings = meetings.Take(resultsLimit);

                var meetingList = meetings.ToList();

                // Download additional data.   
                if (Settings.Default.DownloadAdditionalData)
                {
                    for(var i = 0; i < meetingList.Count(); i++)
                    {
                        // Scrape meeting details.
                        try
                        {
                            if (SelectedWebsite.HasDetailsPage)
                            {
                                // Use list as ScrapeDetails can return null.
                                meetingList[i] = await meetingScraper.ScrapeDetails(meetingList[i], meetingCancellationTokenSource.Token);
                            }
                        }
                        catch (Exception e)
                        {
                            logger.Error(e, "Cannot scrape meeting details.");
                        }

                        // Scrape meeting geolocation.                       
                        if (ScrapeGeoLocations)
                        {
                            try
                            {
                                meetingList[i] = await meetingScraper.ScrapeLocation(meetingList[i], false);
                                meetingList[i] = await meetingScraper.ScrapeWhat3Words(meetingList[i]);
                            }
                            catch (Exception e)
                            {
                                logger.Error(e, "Cannot scrape GeoLocation details.");
                            }
                        }

                        StatusText = "Scraping " + count + " of " + total;
                        RaisePropertyChanged("StatusText");
                        count++;

                        if (meetingCancellationTokenSource.IsCancellationRequested)
                            break;
                    }
                    
                    meetingList.RemoveAll(item => item == null);
                    meetings = meetingList;
                   
                }

                // Cancellation requested return empty meeting list.
                if(meetingCancellationTokenSource.IsCancellationRequested)
                {
                    Meetings = new ObservableCollection<Meeting>();
                    RaisePropertyChanged("Meetings");

                    StatusText = String.Empty;
                    RaisePropertyChanged("StatusText");

                    count = 0;
                    total = 0;

                    SetProgressVisibility(false);

                    meetingCancellationTokenSource = new CancellationTokenSource();

                    Scraping = false;

                    return meetings;
                }

                // Assign GUID.
                foreach (var meeting in meetings)
                    meeting.Guid = GuidUtil.CreateMeetingGuid(meeting);

                // Check if meetings are valid.
                var validMeetings = new List<Meeting>();
                if (RemoveInvalidMeetings)
                {
                    foreach (var meeting in meetings)
                    {
                        if (MeetingScraperBase.IsValidMeeting(meeting, out List<string> missingFields, DownloadAdditionalData, ScrapeGeoLocations))
                            validMeetings.Add(meeting);
                        else
                            logger.Warn(MeetingScraperBase.GetInvalidMeetingLog(meeting, missingFields));
                    }
                }
                else
                    validMeetings = meetings.ToList();

                // Sort meetings by title.
                validMeetings.OrderBy(x => x.Title).ToList();

                // Initialize Meetings collection with meeting data.
                Meetings = new ObservableCollection<Meeting>(validMeetings);
                RaisePropertyChanged("Meetings");

                SetProgressVisibility(false);
            }
            catch(Exception e)
            {
                var error = "Cannot scrape meeting data. Please check internet connection and proxy settings.";
                logger.Error(e, error);
                SetErrorText(error);
            }

            Scraping = false;
            return Meetings;
        }

        private void SetProgressVisibility(bool visible)
        {
            if(visible)
            {
                // Display status progress bar.
                statusProgressVisible = true;
                RaisePropertyChanged("StatusProgressVisible");

                // Set status text.
                StatusText = "Downloading...";
                RaisePropertyChanged("StatusText");

                // Clear meeting DataGrid.
                Meetings = new ObservableCollection<Meeting>();
                RaisePropertyChanged("Meetings");
            }
            else
            {
                // Set status text.
                StatusText = "Found " + Meetings.Count() + " meetings.";
                RaisePropertyChanged("StatusText");

                // Hide progress bar.
                statusProgressVisible = false;
                RaisePropertyChanged("StatusProgressVisible");
            }
        }

        private void SetErrorText(string text)
        {
            // Set status text.
            StatusText = text;
            RaisePropertyChanged("StatusText");

            // Hide progress bar.
            statusProgressVisible = false;
            RaisePropertyChanged("StatusProgressVisible");
        }
         
        public void UpdateOutputPath()
        {
            // Options have not been selected.
            if (SelectedOrganisation == null || SelectedWebsite == null || SelectedRegion == null || SelectedDate == null)
                return;

            // Construct output path.
            OutputPath = Settings.Default.OutputFolder + @"\" + SelectedOrganisation.Name + @"\" + 
                SelectedWebsite.Name + @"\" + SelectedRegion.Name.Replace(" ", "-") + "-" + SelectedDate.ToString("dd-MM-yyyy") + ".csv";
            RaisePropertyChanged("OutputPath");
        }

        public void ExportDataGridToExcel(DataGrid dataGrid)
        {
            // Select all contents of DataGrid.
            dataGrid.SelectAllCells();
            
            // Copy DataGrid contents to the Clipboard including headers.
            dataGrid.ClipboardCopyMode = DataGridClipboardCopyMode.IncludeHeader;
            ApplicationCommands.Copy.Execute(null, dataGrid);

            // Unselect contents of DataGrid.
            dataGrid.UnselectAllCells();

            // Get the clipboard data as a CSV string.
            var csv = (string)Clipboard.GetData(DataFormats.CommaSeparatedValue);

            // Create the ouput folder dir and write the CSV to a file.
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            File.AppendAllText(OutputPath, csv, Encoding.UTF8);
        }

        private Proxy GetProxy()
        {
            var proxy = new Proxy()
            {
                Ip = Settings.Default.ProxyIP,
                Port = Settings.Default.ProxyPort,
                Username = Settings.Default.ProxyUsername,
                Password = Settings.Default.ProxyPassword
            };
            return proxy;
        }
    }
}
