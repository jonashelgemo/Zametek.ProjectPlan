using Avalonia;
using Avalonia.Controls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// Sets the size of the text: it scales each font size resource of the theme by the size over the default size.
    /// </summary>
    /// <remarks>
    /// The controls take these resources with DynamicResource, and so a new value in Application.Resources changes
    /// them while the application runs. The first call keeps the value of each resource at the default size.
    /// </remarks>
    public static class FontSizes
    {
        private static readonly string[] s_Keys =
        [
            // AppResources.axaml.
            @"DefaultFontSize", @"TextBlockFontSize", @"ListBoxItemCheckFontSize", @"ButtonDefaultFontSize", @"SmallFontSize",
            // The Semi theme.
            @"SemiFontSizeRegular", @"SemiFontSizeSmall", @"SemiFontSizeHeader", @"CheckBoxFontSize", @"RadioButtonFontSize",
            @"MenuFlyoutFontSize", @"ToggleButtonDefaultFontSize", @"HyperlinkButtonFontSize", @"CalendarItemWeekDayNameFontSize",
            @"LabelTagFontSize", @"TextBlockCodeFontSize",
        ];

        private static Dictionary<string, double>? s_Defaults;

        public static void Apply(Application application, double size)
        {
            ArgumentNullException.ThrowIfNull(application);
            s_Defaults ??= s_Keys
                .Select(key => (key, found: application.TryGetResource(key, null, out object? value) ? value : null))
                .Where(x => x.found is double)
                .ToDictionary(x => x.key, x => (double)x.found!);

            double scale = size / Common.ProjectPlan.AppSettingsModel.DefaultFontSize;
            foreach ((string key, double value) in s_Defaults)
            {
                application.Resources[key] = Math.Round(value * scale);
            }
        }
    }
}
