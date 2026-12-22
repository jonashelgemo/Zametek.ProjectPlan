using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using System;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// Recolours the Light and Dark palettes of the Semi theme: with the brushes of SoftPalette.axaml, and for the theme
    /// Gruvbox Dark with the brushes of Gruvbox.axaml over its Dark palette.
    /// </summary>
    /// <remarks>
    /// The control resources of the Semi theme take the palette brushes with StaticResource, when Semi
    /// loads its own dictionaries, and so a brush of the same key in Application.Resources has no effect.
    /// Each control shares the brush instance of the palette, and so this changes the colour of that
    /// instance. Call it after the application has loaded its styles, and before it shows a window. Call it
    /// again on each change of the theme: Gruvbox.axaml has the same keys as the Dark palette of
    /// SoftPalette.axaml, and so the soft palette puts back each colour that Gruvbox changed.
    /// </remarks>
    public static class Palettes
    {
        private static ResourceDictionary? s_Soft;
        private static ResourceDictionary? s_Gruvbox;

        public static void Apply(Application application, string? theme = null)
        {
            ArgumentNullException.ThrowIfNull(application);

            s_Soft ??= Load(@"SoftPalette.axaml");
            Copy(s_Soft, application);
            if (theme == Resource.ProjectPlan.Themes.Theme_GruvboxDark)
            {
                s_Gruvbox ??= Load(@"Gruvbox.axaml");
                Copy(s_Gruvbox, application);
            }
        }

        private static ResourceDictionary Load(string file) =>
            (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri($@"avares://Zametek.View.ProjectPlan/Themes/{file}"));

        private static void Copy(ResourceDictionary palette, Application application)
        {
            foreach (ThemeVariant variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                if (!palette.ThemeDictionaries.TryGetValue(variant, out IThemeVariantProvider? provider)
                    || provider is not IResourceDictionary colours)
                {
                    continue;
                }

                foreach (object key in colours.Keys)
                {
                    // Enumeration gives the deferred XAML content: the lookup builds the brush.
                    if (colours.TryGetResource(key, variant, out object? value)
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
