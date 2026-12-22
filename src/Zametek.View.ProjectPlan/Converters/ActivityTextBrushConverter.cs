using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using System;
using System.Collections.Generic;
using System.Globalization;
using Zametek.Common.ProjectPlan;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// The text colour of an activity with its own colour: the hue of that colour, with a lightness that is readable on the
    /// background of the theme. Inputs: OverrideColor, ColorFormat, the theme variant and the brush of the text around it.
    /// An activity without its own colour takes the brush around it: a binding without a value would give the default of
    /// the property, which is black.
    /// </summary>
    public class ActivityTextBrushConverter
        : IMultiValueConverter
    {
        // Lightness and saturation limits that keep the contrast with the backgrounds of the themes above 4.5:1.
        public const double DarkMinLightness = 0.72;
        public const double LightMaxLightness = 0.36;
        public const double MaxSaturation = 0.65;

        public static Color Readable(Color color, bool isDark)
        {
            HslColor hsl = color.ToHsl();
            double saturation = Math.Min(hsl.S, MaxSaturation);
            double lightness = isDark ? Math.Max(hsl.L, DarkMinLightness) : Math.Min(hsl.L, LightMaxLightness);
            return HslColor.ToRgb(hsl.H, saturation, lightness, 1.0);
        }

        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            object? around = values.Count > 3 && values[3] is IBrush brush ? brush : AvaloniaProperty.UnsetValue;
            if (values is not [true, ColorFormatModel format, ThemeVariant variant, ..]
                || format.A == 0)
            {
                return around;
            }
            Color color = ViewModel.ProjectPlan.ColorHelper.ColorFormatToAvaloniaColor(format);
            return new SolidColorBrush(Readable(color, variant == ThemeVariant.Dark));
        }
    }
}
