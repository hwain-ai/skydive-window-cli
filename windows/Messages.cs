using System;
using System.Globalization;

internal static class Messages {
    internal static string Pick(string ko,string en) {
        string lang=Environment.GetEnvironmentVariable("SKYDIVE_LANG");
        if(!String.Equals(lang,"ko",StringComparison.OrdinalIgnoreCase) &&
           !String.Equals(lang,"en",StringComparison.OrdinalIgnoreCase))
            lang=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return String.Equals(lang,"ko",StringComparison.OrdinalIgnoreCase)?ko:en;
    }
}
