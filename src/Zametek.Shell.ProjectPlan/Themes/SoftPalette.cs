using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using System;

namespace Zametek.Shell.ProjectPlan
{
    /// <summary>
    /// Recolours the Light and Dark palettes of the Semi theme with the brushes of SoftPalette.axaml.
    /// </summary>
    /// <remarks>
    /// The control resources of the Semi theme take the palette brushes with StaticResource, when Semi
    /// loads its own dictionaries, and so a brush of the same key in Application.Resources has no effect.
    /// Each control shares the brush instance of the palette, and so this changes the colour of that
    /// instance. Call it after the application has loaded its styles, and before it shows a window.
    /// </remarks>
    public static class SoftPalette
    {
        public static void Apply(Application application)
        {
            ArgumentNullException.ThrowIfNull(application);

            var palette = (ResourceDictionary)AvaloniaXamlLoader.Load(
                new Uri("avares://Zametek.Shell.ProjectPlan/Themes/SoftPalette.axaml"));

            foreach (ThemeVariant variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                if (!palette.ThemeDictionaries.TryGetValue(variant, out IThemeVariantProvider? provider)
                    || provider is not IResourceDictionary soft)
                {
                    continue;
                }

                foreach (object key in soft.Keys)
                {
                    // Enumeration gives the deferred XAML content: the lookup builds the brush.
                    if (soft.TryGetResource(key, variant, out object? value)
                        && value is ISolidColorBrush source
                        && application.TryGetResource(key, variant, out object? found)
                        && found is SolidColorBrush target)
                    {
                        target.Color = source.Color;
                        target.Opacity = source.Opacity;
                    }
                }
            }
        }
    }
}
