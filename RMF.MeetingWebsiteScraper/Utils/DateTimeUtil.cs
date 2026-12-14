using System;

namespace RMF.MeetingWebsiteScraper.Utils
{
    public class DateTimeUtil
    {
        public static string ConvertTimeToDuration(TimeSpan timespan)
        {
            var duration = string.Empty;

            if (timespan.Hours > 0) { 
                if (timespan.Hours > 1)
                    duration = timespan.Hours + "hrs";
                else
                    duration = timespan.Hours + "hr";

                if (timespan.Minutes > 0)
                    duration += " ";
            }

            if (timespan.Minutes > 1)
                duration += timespan.Minutes + "mins";
            else if (timespan.Minutes == 1)
                duration += timespan.Minutes + "min";
                                  
            return duration;
        }
    }
}
