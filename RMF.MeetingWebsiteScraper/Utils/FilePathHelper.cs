using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace RMF.MeetingWebsiteScraper.Utils
{
    public static class FilePathHelper
    {
        public static string GetCallerFilePath([CallerFilePath] string callerPath = default)
        {
            return callerPath;
        }

        public static DirectoryInfo TryGetSolutionDirectoryInfo(string currentPath = null)
        {
            var directory = new DirectoryInfo(
                currentPath ?? Directory.GetCurrentDirectory());
            while (directory != null && !directory.GetFiles("*.sln").Any())
            {
                directory = directory.Parent;
            }
            return directory;
        }

        public static string GetHeadlessBrowserPath()
        {
            return @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        }
    }
}
