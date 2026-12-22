using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// Sets the culture that formats the dates and the numbers (the setting Locale). The culture of the text does not
    /// change, and so the text stays in the language of the application.
    /// </summary>
    /// <remarks>
    /// .NET takes the culture of the system from the language, and on macOS it does not see the region: English (United
    /// States) with the region Norway would format dates as in the United States. macOS formats them as in the region, and
    /// so System does too: it takes a culture of the region from the setting AppleLocale (en_US@rg=nozzzz gives nb-NO).
    /// The setting gives the user the choice.
    /// </remarks>
    public static class Locales
    {
        private static CultureInfo? s_System;

        /// <summary>
        /// The culture that the process had before the first change.
        /// </summary>
        public static CultureInfo System => s_System ??= OperatingSystem.IsMacOS() ? OfRegion(CultureInfo.CurrentCulture, MacRegion()) : CultureInfo.CurrentCulture;

        /// <summary>
        /// The culture of a region that is not the region of the culture: the main language of the region, as macOS formats
        /// dates as in the region. English in Norway (en-NO) would write 01/02/2027, and Norway writes 01.02.2027.
        /// </summary>
        public static CultureInfo OfRegion(CultureInfo culture, string? region)
        {
            if (string.IsNullOrEmpty(region)
                || (culture.Name.Length > 0 && string.Equals(new RegionInfo(culture.Name).TwoLetterISORegionName, region, StringComparison.OrdinalIgnoreCase)))
            {
                return culture;
            }
            CultureInfo[] ofRegion = [.. CultureInfo.GetCultures(CultureTypes.SpecificCultures)
                .Where(x => x.Name.EndsWith($@"-{region}", StringComparison.OrdinalIgnoreCase))];
            if (ofRegion.Length == 0)
            {
                return culture;
            }

            // The language of the user, when the region speaks it: the region has the same name in it as in its own
            // language (United Kingdom in en-GB), and not the name of a foreigner (Norway in en-NO, where it is Norge).
            string nativeName = new RegionInfo(region).NativeName;
            CultureInfo? own = ofRegion.FirstOrDefault(x => x.TwoLetterISOLanguageName == culture.TwoLetterISOLanguageName);
            if (own is not null && new RegionInfo(own.Name).NativeName == nativeName)
            {
                return own;
            }

            // Else a language at home in the region (Norwegian Bokmål in Norway, and not German, at home in Germany).
            return ofRegion
                .OrderBy(x => !string.Equals(HomeRegion(x), region, StringComparison.OrdinalIgnoreCase))
                .ThenBy(x => x.TwoLetterISOLanguageName == culture.TwoLetterISOLanguageName)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .First();
        }

        private static string? HomeRegion(CultureInfo culture)
        {
            try
            {
                string name = CultureInfo.CreateSpecificCulture(culture.TwoLetterISOLanguageName).Name;
                return name.Contains('-') ? new RegionInfo(name).TwoLetterISORegionName : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // The region of the setting AppleLocale, as in en_US@rg=nozzzz, or else null.
        private static string? MacRegion()
        {
            try
            {
                using Process process = Process.Start(new ProcessStartInfo(@"/usr/bin/defaults", [@"read", @"-g", @"AppleLocale"])
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                })!;
                string locale = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(2000);
                return RegionOf(locale);
            }
            catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// The region of a locale of macOS: the region of rg= when it has one (en_US@rg=nozzzz gives NO), else its own
        /// region (nb_NO gives NO).
        /// </summary>
        public static string? RegionOf(string locale)
        {
            int rg = locale.IndexOf(@"rg=", StringComparison.Ordinal);
            if (rg >= 0 && locale.Length >= rg + 5)
            {
                return locale.Substring(rg + 3, 2).ToUpperInvariant();
            }
            string[] parts = locale.Split(@"@")[0].Split(@"_");
            return parts.Length > 1 && parts[^1].Length == 2 ? parts[^1].ToUpperInvariant() : null;
        }

        /// <summary>
        /// Gives the culture of the name to each thread: to the threads that come, and to this one. A name that is empty
        /// or unknown gives the culture of the system.
        /// </summary>
        public static void Apply(string? name)
        {
            CultureInfo culture = Find(name) ?? System;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.CurrentCulture = culture;
        }

        public static CultureInfo? Find(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }
            try
            {
                return CultureInfo.GetCultureInfo(name, predefinedOnly: true);
            }
            catch (CultureNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Today and a number, as the culture writes them: 22.12.2026 · 1 234,5.
        /// </summary>
        public static string Sample(CultureInfo culture) =>
            $@"{DateTime.Today.ToString(@"d", culture)} · {1234.5.ToString(@"N1", culture)}";
    }
}
