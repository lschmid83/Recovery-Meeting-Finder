using GalaSoft.MvvmLight;
using GalaSoft.MvvmLight.Command;
using RMF.MeetingWebsiteScraper.Properties;
using System.Windows;
using System.Windows.Input;
using RMF.MeetingWebsiteScraper.Scrapers;
using System.Collections.ObjectModel;
using RMF.MeetingWebsiteScraper.Models;
using System;
using System.Linq;
using RMF.MeetingWebsiteScraper.Dialogs;
using RMF.MeetingWebsiteScraper.Files;

namespace WebsiteScanner.ViewModels
{
    public class OptionViewModel : ViewModelBase
    {
        public string OutputFolder { get; set; }

        public ICommand FolderBrowserCommand
        {
            get
            {
                return new RelayCommand(() =>
                {
                    folderBrowserDialog.SelectedPath = OutputFolder;
                    if (folderBrowserDialog.ShowDialog(Application.Current.MainWindow) == System.Windows.Forms.DialogResult.OK)
                    {
                        OutputFolder = folderBrowserDialog.SelectedPath;
                        RaisePropertyChanged("OutputFolder");
                    }
                });
            }
        }

        public ObservableCollection<Organisation> Organisations { get; set; }

        private Organisation selectedOrganisation;
        public Organisation SelectedOrganisation
        {
            get { return selectedOrganisation; }
            set
            {
                selectedOrganisation = value;
                RaisePropertyChanged("SelectedOrganisation");
            }
        }

        public int ConnectionTimeout { get; set; }

        public string IpAddress { get; set; }

        public int Port { get; set; }

        public string Username { get; set; }

        public string Password { get; set; }

        public ICommand OkButtonCommand
        {
            get { return new RelayCommand<Window>(SaveChanges); }
        }

        public ICommand CancelButtonCommand
        {
            get { return new RelayCommand<Window>(Cancel); }
        }

        private readonly IFolderBrowserDialog folderBrowserDialog;

        private readonly IOrganisationReader organisationReader;

        public OptionViewModel(IFolderBrowserDialog folderBrowserDialog, IOrganisationReader organisationReader)
        {
            this.folderBrowserDialog = folderBrowserDialog;
            this.organisationReader = organisationReader;

            OutputFolder = Settings.Default.OutputFolder;

            Organisations = new ObservableCollection<Organisation>(this.organisationReader
                .Read(AppDomain.CurrentDomain.BaseDirectory + "organisations.json"));
            
            SelectedOrganisation = Organisations.Where(x => x.Name == Settings.Default.Organisation).FirstOrDefault();

            ConnectionTimeout = Settings.Default.ConnectionTimeout;
            IpAddress = Settings.Default.ProxyIP;
            Port = Settings.Default.ProxyPort;      
            Username = Settings.Default.ProxyUsername;
            Password = Settings.Default.ProxyPassword;
        }

        private void SaveChanges(Window window)
        {
            Settings.Default.OutputFolder = OutputFolder;
            Settings.Default.Organisation = SelectedOrganisation.Name;
            Settings.Default.ConnectionTimeout = ConnectionTimeout;
            Settings.Default.ProxyIP = IpAddress;
            Settings.Default.ProxyPort = Port;
            Settings.Default.ProxyUsername = Username;
            Settings.Default.ProxyPassword = Password;
            Settings.Default.Save();

            CloseWindow(window, true);
        }

        private void Cancel(Window window)
        {
            CloseWindow(window, false);
        }

        private void CloseWindow(Window window, bool? dialogResult)
        {
            if (window != null)
            {
                window.DialogResult = dialogResult;
                window.Close();
            }           
        }
    }
}
