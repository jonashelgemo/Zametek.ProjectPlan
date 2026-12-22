using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// Delete or Backspace on the selected rows of a list asks, and deletes the rows only when the answer is yes.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class DeleteKeyTests
    {
        private readonly ApplicationFixture m_Fixture;

        public DeleteKeyTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        private async Task<DataGrid> SelectRowsAsync(ApplicationDriver app, params int[] ids)
        {
            await app.ShowTabAsync(app.Activities);
            DataGrid grid = app.Window.GetVisualDescendants().OfType<DataGrid>()
                .First(x => x.IsEffectivelyVisible && x.DataContext == app.Activities);
            grid.SelectedItems.Clear();
            foreach (object row in grid.ItemsSource!.Cast<object>().Where(x => ids.Contains(((Contract.ProjectPlan.IManagedActivityViewModel)x).Id)))
            {
                grid.SelectedItems.Add(row);
            }
            grid.Focus();
            await app.SettleAsync();
            return grid;
        }

        [Theory]
        [InlineData(PhysicalKey.Delete)]
        [InlineData(PhysicalKey.Backspace)]
        public Task Key_Given_TwoSelectedRowsAndYes_Then_BothGo(PhysicalKey key) =>
            m_Fixture.RunAsync(async app =>
            {
                int before = app.Core.RawActivities.Count;
                int[] ids = [.. app.Core.RawActivities.Select(x => x.Id).Take(2)];
                await SelectRowsAsync(app, ids);
                app.Dialogs.Confirmations.Clear();

                app.Window.KeyPressQwerty(key, RawInputModifiers.None);
                await app.UntilAsync(() => app.Core.RawActivities.Count == before - 2, @"the two activities deleted");

                app.Dialogs.Confirmations.ShouldHaveSingleItem().ShouldContain(@"2");
                app.Core.RawActivities.ShouldNotContain(x => ids.Contains(x.Id));
            });

        [Fact]
        public Task Key_Given_ASelectedRowAndNo_Then_ItStays() =>
            m_Fixture.RunAsync(async app =>
            {
                int before = app.Core.RawActivities.Count;
                await SelectRowsAsync(app, app.Core.RawActivities.First().Id);
                app.Dialogs.Confirmations.Clear();
                app.Dialogs.ConfirmationAnswer = false;
                try
                {
                    app.Window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
                    await app.SettleAsync();
                }
                finally
                {
                    app.Dialogs.ConfirmationAnswer = true;
                }

                app.Dialogs.Confirmations.ShouldHaveSingleItem();
                app.Core.RawActivities.Count.ShouldBe(before);
            });
    }
}
