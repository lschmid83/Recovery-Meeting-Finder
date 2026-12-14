using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Text;

namespace RMF.MeetingWebsiteScraper.Tests
{
    public static class AssertExtensions
    {
        public static void IsNotNullOrEmpty(string field)
        {
            Assert.IsFalse(String.IsNullOrEmpty(field));
        }
    }
}
