using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;
using Zametek.Common.ProjectPlan;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// The two buttons above the Gantt chart switch it between the timeline and the work streams, and show which order it has.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class GanttOrderToggleTests
    {
        private readonly ApplicationFixture m_Fixture;

        public GanttOrderToggleTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        private static RadioButton Toggle(ApplicationDriver app, string name) =>
            app.Window.GetVisualDescendants().OfType<RadioButton>().First(x => x.Name == name && x.IsEffectivelyVisible);

        private static void Click(ApplicationDriver app, Control control)
        {
            Point centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), app.Window)!.Value;
            app.Window.MouseDown(centre, MouseButton.Left);
            app.Window.MouseUp(centre, MouseButton.Left);
        }

        [Fact]
        public Task Buttons_Given_AClick_Then_TheChartChangesItsOrder() =>
            m_Fixture.RunAsync(async app =>
            {
                GroupByMode before = app.Gantt.GroupByMode;
                try
                {
                    await app.ShowTabAsync(app.Gantt);

                    Click(app, Toggle(app, @"GanttByWorkStreamButton"));
                    await app.UntilAsync(() => app.Gantt.GroupByMode == GroupByMode.WorkStream, @"the work streams");
                    Toggle(app, @"GanttByWorkStreamButton").IsChecked.ShouldBe(true);
                    Toggle(app, @"GanttTimelineButton").IsChecked.ShouldBe(false);

                    Click(app, Toggle(app, @"GanttTimelineButton"));
                    await app.UntilAsync(() => app.Gantt.GroupByMode == GroupByMode.None, @"the timeline");
                    Toggle(app, @"GanttTimelineButton").IsChecked.ShouldBe(true);

                    // Grouped by resource, from the menu, neither button is on.
                    app.Gantt.GroupByMode = GroupByMode.Resource;
                    await app.SettleAsync();
                    Toggle(app, @"GanttTimelineButton").IsChecked.ShouldBe(false);
                    Toggle(app, @"GanttByWorkStreamButton").IsChecked.ShouldBe(false);
                }
                finally
                {
                    app.Gantt.GroupByMode = before;
                    await app.SettleAsync();
                }
            });
    }
}
