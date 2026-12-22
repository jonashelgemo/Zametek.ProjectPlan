using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// The name of an activity with its own colour shows in the hue of that colour, light on a dark theme and dark on a light
    /// theme. The other names keep the colour of the theme.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class ActivityTextColourTests
    {
        private readonly ApplicationFixture m_Fixture;

        public ActivityTextColourTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        private static async Task<(TextBox Coloured, TextBox Plain)> NamesAsync(ApplicationDriver app, IManagedActivityViewModel coloured, IManagedActivityViewModel plain)
        {
            await app.ShowTabAsync(app.Activities);
            List<TextBox> boxes = [.. app.Window.GetVisualDescendants().OfType<TextBox>().Where(x => x.Classes.Contains(@"displayOnly") && x.IsEffectivelyVisible)];
            return (boxes.First(x => x.DataContext == coloured && x.Text == coloured.Name), boxes.First(x => x.DataContext == plain && x.Text == plain.Name));
        }

        [Theory]
        [InlineData(@"Dark")]
        [InlineData(@"Light")]
        public Task Name_Given_AnActivityWithItsOwnColour_Then_ItShowsInThatHueAndIsReadable(string variant) =>
            m_Fixture.RunAsync(async app =>
            {
                ThemeVariant theme = variant == @"Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                ThemeVariant? before = Application.Current!.RequestedThemeVariant;
                IManagedActivityViewModel[] activities = [.. app.Activities.Activities.Where(x => !string.IsNullOrEmpty(x.Name)).Take(2)];
                IManagedActivityViewModel coloured = activities[0];
                IManagedActivityViewModel plain = activities[1];
                try
                {
                    Application.Current.RequestedThemeVariant = theme;
                    plain.OverrideColor = false;
                    coloured.ColorFormat = new ColorFormatModel { A = 255, R = 0x9C, G = 0xCA, B = 0xE8 };
                    coloured.OverrideColor = true;

                    (TextBox colouredBox, TextBox plainBox) = await NamesAsync(app, coloured, plain);

                    HslColor hsl = colouredBox.Foreground.ShouldBeOfType<SolidColorBrush>().Color.ToHsl();
                    hsl.H.ShouldBe(204, 3, @"the hue of the colour");
                    if (theme == ThemeVariant.Dark)
                    {
                        hsl.L.ShouldBeGreaterThanOrEqualTo(ActivityTextBrushConverter.DarkMinLightness - 0.01);
                    }
                    else
                    {
                        hsl.L.ShouldBeLessThanOrEqualTo(ActivityTextBrushConverter.LightMaxLightness + 0.01);
                    }
                    // A name without a colour has the text colour of the theme: light on dark, dark on light, never black on dark.
                    double plainLightness = plainBox.Foreground.ShouldBeAssignableTo<ISolidColorBrush>()!.Color.ToHsl().L;
                    if (theme == ThemeVariant.Dark)
                    {
                        plainLightness.ShouldBeGreaterThan(0.5);
                    }
                    else
                    {
                        plainLightness.ShouldBeLessThan(0.5);
                    }
                }
                finally
                {
                    coloured.OverrideColor = false;
                    Application.Current.RequestedThemeVariant = before;
                    await app.SettleAsync();
                }
            });
    }
}
