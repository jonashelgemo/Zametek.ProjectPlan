using System;
using System.Globalization;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// Sets the culture that formats the dates and the numbers (the setting Locale). The culture of the text does not
    /// change, and so the text stays in the language of the application.
    /// </summary>
    /// <remarks>
    /// .NET takes the culture of the system from the language, and on macOS it does not see the region: English (United
    /// States) with the region Norway formats dates as in the United States. The setting gives the user the choice.
    /// </remarks>
    public static class Locales
    {
        private static CultureInfo? s_System;

        /// <summary>
        /// The culture that the process had before the first change.
        /// </summary>
        public static CultureInfo System => s_System ??= CultureInfo.CurrentCulture;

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
