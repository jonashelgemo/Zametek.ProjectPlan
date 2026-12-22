using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Shouldly;
using Xunit;
using Zametek.Contract.ProjectPlan;

namespace Zametek.View.ProjectPlan.Tests
{
    /// <summary>
    /// The cells of a list from the keyboard: Enter edits the cell, Enter again keeps the edit on the same row, and j and k
    /// go down and up in the same column.
    /// </summary>
    [Collection(ApplicationCollection.Name)]
    public class CellKeysTests
    {
        private readonly ApplicationFixture m_Fixture;

        public CellKeysTests(ApplicationFixture fixture)
        {
            m_Fixture = fixture;
        }

        private static IFocusManager Focus(ApplicationDriver app) => app.Window.FocusManager!;

        private static async Task<DataGrid> NameCellAsync(ApplicationDriver app, int row)
        {
            await app.ShowTabAsync(app.Activities);
            DataGrid grid = app.Window.GetVisualDescendants().OfType<DataGrid>()
                .First(x => x.IsEffectivelyVisible && x.DataContext == app.Activities);
            grid.SelectedIndex = row;
            grid.CurrentColumn = grid.Columns.First(x => Equals(x.Tag, @"Name"));
            grid.Focus();
            await app.SettleAsync();
            return grid;
        }

        [Fact]
        public Task Enter_Given_ACell_Then_ItEditsAndEnterAgainKeepsTheEdit() =>
            m_Fixture.RunAsync(async app =>
            {
                DataGrid grid = await NameCellAsync(app, 0);
                var activity = (IManagedActivityViewModel)grid.SelectedItem!;
                string before = activity.Name;
                try
                {
                    app.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    await app.UntilAsync(() => Focus(app).GetFocusedElement() is TextBox, @"the edit of the cell");

                    app.Window.KeyTextInput(@"Renamed by keys");
                    app.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    await app.SettleAsync();

                    activity.Name.ShouldBe(@"Renamed by keys");
                    Focus(app).GetFocusedElement().ShouldNotBeOfType<TextBox>(@"the edit is over");
                    grid.SelectedIndex.ShouldBe(0, @"the row stays");
                }
                finally
                {
                    activity.Name = before;
                    await app.SettleAsync();
                }
            });

        [Fact]
        public Task JAndK_Given_ACell_Then_TheyGoDownAndUpInTheSameColumn() =>
            m_Fixture.RunAsync(async app =>
            {
                DataGrid grid = await NameCellAsync(app, 1);
                DataGridColumn column = grid.CurrentColumn!;

                app.Window.KeyPressQwerty(PhysicalKey.J, RawInputModifiers.None);
                await app.SettleAsync();
                grid.SelectedIndex.ShouldBe(2);
                grid.CurrentColumn.ShouldBe(column);

                app.Window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.None);
                app.Window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.None);
                await app.SettleAsync();
                grid.SelectedIndex.ShouldBe(0);
                grid.CurrentColumn.ShouldBe(column);
            });
    }
}
