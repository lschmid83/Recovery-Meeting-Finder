using System;
using System.Text.RegularExpressions;

namespace RMF.MeetingWebsiteScraper.Utils
{
    public class StringUtil
    {
        public static string StripHTML(string input)
        {
            return Regex.Replace(input, "<.*?>", String.Empty);
        }

        public static Match ContainsPostcodeUk(string input)
        {
            if(input == null)
                return null;

            var postcodeRegex = new Regex(@"([Gg][Ii][Rr] 0[Aa]{2})|((([A-Za-z][0-9]{1,2})|" + 
                @"(([A-Za-z][A-Ha-hJ-Yj-y][0-9]{1,2})|(([A-Za-z][0-9][A-Za-z])|" + 
                @"([A-Za-z][A-Ha-hJ-Yj-y][0-9][A-Za-z]?))))\s?[0-9][A-Za-z]{2})");
            var postcodeMatch = postcodeRegex.Match(input);

            return postcodeMatch;
        }

        public static Match ContainsFirstPartPostcodeUk(string input)
        {
            if (input == null)
                return null;

            var postcodeRegex = new Regex(@"([Gg][Ii][Rr] 0[Aa]{2})|((([A-Za-z][0-9]{1,2})|" +
                @"(([A-Za-z][A-Ha-hJ-Yj-y][0-9]{1,2}))))");
            var postcodeMatch = postcodeRegex.Match(input);

            return postcodeMatch;
        }

        public static Match ContainsPostcodeEirecode(string input)
        {
            if (input == null)
                return null;

            var postcodeRegex = new Regex(@"([AC-FHKNPRTV-Y]{1}[0-9]{2}|D6W)[ ]?[0-9AC-FHKNPRTV-Y]{4}");
            var postcodeMatch = postcodeRegex.Match(input);

            return postcodeMatch;
        }

        public static string NormalizeUkPostcode(string postcode)
        {
            // Remove end and start spaces.
            postcode = postcode.Trim();

            // Removes in middle spaces.
            postcode = postcode.Replace(" ", "");

            // Normalize postcode.
            switch (postcode.Length)
            {
                // Add space after 2 characters if length is 5 .
                case 5: postcode = postcode.Insert(2, " "); break;
                // Add space after 3 characters if length is 6.
                case 6: postcode = postcode.Insert(3, " "); break;
                // Add space after 4 characters if length is 7.
                case 7: postcode = postcode.Insert(4, " "); break;
                default: break;
            }
            return postcode.ToUpper();
        }

        public static string NormalizeEircodePostcode(string postcode)
        {
            // Remove end and start spaces.
            postcode = postcode.Trim();

            // Removes in middle spaces.
            postcode = postcode.Replace(" ", "");

            // Normalize postcode.
            postcode = postcode.Substring(0, 3) + " " + postcode.Substring(3, postcode.Length - 3);

            return postcode.ToUpper();
        }

        public static string RemoveNewLineTabs(string input)
        {
            input = input.Replace("\r", string.Empty).
                Replace("\n", string.Empty).
                Replace("\t", string.Empty);
            return input;
        }

        public static string ShorthandWeekdayToLong(string input)
        {
            if (input == "Mon")
                return "Monday";
            else if (input == "Tue")
                return "Tuesday";
            else if (input == "Wed")
                return "Wednesday";
            else if (input == "Thu")
                return "Thursday";
            else if (input == "Fri")
                return "Friday";
            else if (input == "Sat")
                return "Saturday";
            else if (input == "Sun")
                return "Sunday";
            else
                return null;
        }
    }
}
