using RMF.MeetingWebsiteScraper.Utils;
using System.Windows;
using System.Windows.Forms;

namespace RMF.MeetingWebsiteScraper.Dialogs
{
public class FolderBrowserDialog : IFolderBrowserDialog
{
    public string SelectedPath { get; set; }

    public DialogResult ShowDialog(Window owner)
    {
        var folderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            SelectedPath = SelectedPath
        };

        var result = folderBrowserDialog.ShowDialog(new Wpf32Window(owner));
        SelectedPath = folderBrowserDialog.SelectedPath;

        return result;
    }
}
}
