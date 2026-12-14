using System.Windows;
using System.Windows.Forms;

namespace RMF.MeetingWebsiteScraper.Dialogs
{
    public interface IFolderBrowserDialog
    {
        string SelectedPath { get; set; }

        DialogResult ShowDialog(Window owner);

    }
}
