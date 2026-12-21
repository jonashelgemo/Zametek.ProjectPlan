using Avalonia;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// Gives the application resource whose key is the value, such as the geometry of an icon.
    /// </summary>
    public sealed class ResourceKeyConverter
        : IValueConverter
    {
        public static readonly ResourceKeyConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is not null && Application.Current?.TryGetResource(value, Application.Current.ActualThemeVariant, out object? resource) == true
                ? resource
                : null;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
