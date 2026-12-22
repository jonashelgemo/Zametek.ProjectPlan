using Avalonia.Controls;
using Avalonia.VisualTree;
using Shouldly;
using System.Globalization;
using Xunit;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// The setting Locale formats the dates: the pickers of the summary bar write their dates again at once.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class LocaleTests
    {
        private readonly ApplicationFixture m_Fixture;

        public LocaleTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        private static string TextOf(ApplicationDriver app) =>
            app.Window.GetVisualDescendants().OfType<CalendarDatePicker>().Single(x => x.Name == @"ProjectStartPicker").Text ?? string.Empty;

        [Fact]
        public Task Locale_Given_NorwegianAndThenSystem_Then_TheStartTakesEachFormat() =>
            m_Fixture.RunAsync(async app =>
            {
                CultureInfo norwegian = CultureInfo.GetCultureInfo(@"nb-NO");
                DateTime start = app.Main.ProjectStart.Date;
                try
                {
                    app.Main.Locale = norwegian.Name;
                    await app.SettleAsync();

                    TextOf(app).ShouldBe(start.ToString(@"d", norwegian));
                    CultureInfo.CurrentCulture.Name.ShouldBe(norwegian.Name);
                    app.Main.ProjectStart.Date.ShouldBe(start, @"a new format is no new date");
                }
                finally
                {
                    app.Main.Locale = string.Empty;
                    await app.SettleAsync();
                }

                TextOf(app).ShouldBe(start.ToString(@"d", Locales.System));
                app.Main.ProjectHasChanges.ShouldBeFalse(@"a format is no change to the plan");
            });

        [Theory]
        [InlineData(@"en_US@rg=nozzzz", @"NO")]
        [InlineData(@"nb_NO", @"NO")]
        [InlineData(@"en_GB", @"GB")]
        [InlineData(@"en", null)]
        public void RegionOf_Given_ALocaleOfMacOS_Then_ItGivesTheRegionOfTheFormats(string locale, string? region) =>
            Locales.RegionOf(locale).ShouldBe(region);

        [Theory]
        [InlineData(@"en-US", @"NO", @"nb-NO")]
        [InlineData(@"en-US", @"US", @"en-US")]
        [InlineData(@"en-US", null, @"en-US")]
        [InlineData(@"en-US", @"GB", @"en-GB")]
        public void OfRegion_Given_ARegion_Then_ItTakesTheLanguageOfTheRegion(string culture, string? region, string expected) =>
            Locales.OfRegion(CultureInfo.GetCultureInfo(culture), region).Name.ShouldBe(expected);
    }
}
