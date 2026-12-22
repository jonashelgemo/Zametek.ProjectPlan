using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Splat;
using Zametek.Contract.ProjectPlan;
using Labels = Zametek.Resource.ProjectPlan.Labels;

namespace Zametek.View.ProjectPlan
{
    // The lists of the application (activities, resources, work streams and holidays) work in one way: the page shows
    // an Add button, Cmd+Enter adds a row and puts the cursor in its name, Cmd+Backspace deletes the selected rows and
    // Cmd+I opens the dialog for them.
    public partial class MainView
    {
        private sealed record PageList(
            string One,
            string Many,
            ICommand Add,
            ICommand Delete,
            ICommand Edit,
            ICommand Duplicate,
            ICommand? Insert,
            Func<object, int> IdOf,
            Func<object, string> NameOf);

        private const int c_AddWaitTicks = 60;
        private static readonly TimeSpan s_AddWaitTick = TimeSpan.FromMilliseconds(50);

        private static PageList? ListOf(object? content) => content switch
        {
            IActivitiesManagerViewModel x => new PageList(
                Labels.Label_ItemActivity, Labels.Label_ItemsActivities,
                x.AddManagedActivityCommand, x.RemoveManagedActivitiesCommand, x.EditManagedActivitiesCommand,
                x.DuplicateManagedActivityCommand, x.InsertManagedActivityCommand,
                item => ((IManagedActivityViewModel)item).Id,
                item => ((IManagedActivityViewModel)item).Name ?? string.Empty),
            IResourceSettingsManagerViewModel x => new PageList(
                Labels.Label_ItemResource, Labels.Label_ItemsResources,
                x.AddManagedResourceCommand, x.RemoveManagedResourcesCommand, x.EditManagedResourcesCommand,
                x.DuplicateManagedResourceCommand, null,
                item => ((IManagedResourceViewModel)item).Id,
                item => ((IManagedResourceViewModel)item).Name),
            IWorkStreamSettingsManagerViewModel x => new PageList(
                Labels.Label_ItemWorkStream, Labels.Label_ItemsWorkStreams,
                x.AddManagedWorkStreamCommand, x.RemoveManagedWorkStreamsCommand, x.EditManagedWorkStreamsCommand,
                x.DuplicateManagedWorkStreamCommand, null,
                item => ((IManagedWorkStreamViewModel)item).Id,
                item => ((IManagedWorkStreamViewModel)item).Name),
            IHolidaySettingsManagerViewModel x => new PageList(
                Labels.Label_ItemHoliday, Labels.Label_ItemsHolidays,
                x.AddManagedHolidayCommand, x.RemoveManagedHolidaysCommand, x.EditManagedHolidayCommand,
                x.DuplicateManagedHolidayCommand, null,
                item => ((IManagedHolidayViewModel)item).Id,
                item => ((IManagedHolidayViewModel)item).Name),
            _ => null,
        };

        private PageList? CurrentList() => ListOf(m_ViewModel?.Workspaces.SelectedWorkspace.SelectedPage.Content);

        private bool IsTypingOutsideGrid() =>
            TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox box
            && box.FindAncestorOfType<DataGrid>() is null;

        private DataGrid? CurrentGrid() =>
            this.GetVisualDescendants().OfType<WorkspacePageView>().FirstOrDefault(x => x.IsEffectivelyVisible)?
                .GetVisualDescendants().OfType<DataGrid>().FirstOrDefault(x => x.IsEffectivelyVisible);

        // Delete or Backspace on the selected rows of a list asks, and then deletes them. The grid must have the keyboard,
        // and no cell may be in an edit, so that Backspace in a cell still deletes text. Cmd+Backspace deletes at once.
        private bool CanAskToDelete() =>
            CurrentList() is PageList list
            && list.Delete.CanExecute(null)
            && !IsTyping()
            && CurrentGrid() is DataGrid grid
            && grid.SelectedItems.Count > 0
            && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
            && (focused == grid || focused.FindAncestorOfType<DataGrid>() == grid);

        private async void AskToDelete()
        {
            PageList? list = CurrentList();
            DataGrid? grid = CurrentGrid();
            List<object> rows = grid is null ? [] : [.. grid.SelectedItems.Cast<object>()];
            if (list is null || grid is null || rows.Count == 0
                || Locator.Current.GetService<IDialogService>() is not IDialogService dialogs)
            {
                return;
            }
            string NameOrId(object row) => list.NameOf(row) is { Length: > 0 } name ? $@"“{name}”" : $@"#{list.IdOf(row)}";
            string question = rows.Count == 1
                ? string.Format(CultureInfo.CurrentCulture, Labels.Label_DeleteOneQuestion, list.One, NameOrId(rows[0]))
                : string.Format(CultureInfo.CurrentCulture, Labels.Label_DeleteManyQuestion, rows.Count, list.Many);
            const int shown = 10;
            string names = string.Join(Environment.NewLine, rows.Take(shown).Select(NameOrId))
                + (rows.Count > shown ? $@"{Environment.NewLine}…" : string.Empty);

            if (await dialogs.ShowConfirmationAsync(Labels.Label_DeleteTitle, question, names))
            {
                Execute(list.Delete, null);
            }
            grid.Focus();
        }

        // Runs a command that adds a row to the list of the page. Then it selects the new row and starts the edit of
        // its name, so that the next key the user types names it.
        private void AddRow(ICommand add)
        {
            PageList? list = CurrentList();
            DataGrid? grid = CurrentGrid();
            if (list is null || !add.CanExecute(null))
            {
                return;
            }
            grid?.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            HashSet<int> before = [.. Rows(grid).Select(list.IdOf)];
            add.Execute(null);
            if (grid is null)
            {
                return;
            }

            // The command does its work on the task pool, so the row arrives later.
            int ticks = 0;
            var timer = new DispatcherTimer { Interval = s_AddWaitTick };
            timer.Tick += (_, _) =>
            {
                object? added = Rows(grid).Where(x => !before.Contains(list.IdOf(x))).MaxBy(list.IdOf);
                if (added is null && ++ticks < c_AddWaitTicks)
                {
                    return;
                }
                timer.Stop();
                if (added is not null)
                {
                    EditName(grid, added);
                }
            };
            timer.Start();
        }

        private static IEnumerable<object> Rows(DataGrid? grid) =>
            grid?.ItemsSource?.Cast<object>() ?? [];

        private static void EditName(DataGrid grid, object row)
        {
            DataGridColumn? name = grid.Columns.FirstOrDefault(x => Equals(x.Tag, @"Name"));
            grid.SelectedItem = row;
            if (name is not null)
            {
                grid.CurrentColumn = name;
            }

            // After the grid has taken the new row into its layout: before, it cannot scroll to the row, and a row
            // that is not on the screen cannot start an edit.
            Dispatcher.UIThread.Post(() =>
            {
                grid.ScrollIntoView(row, name);
                grid.Focus();
                if (name is null)
                {
                    return;
                }
                Dispatcher.UIThread.Post(() => StartEdit(grid), DispatcherPriority.Background);
            }, DispatcherPriority.Loaded);
        }

        // Starts the edit of the current cell, and gives the keyboard to its text box with all its text selected, so
        // that what the user types replaces it. A cell that cannot be edited does nothing.
        private static void StartEdit(DataGrid grid)
        {
            if (!grid.BeginEdit())
            {
                return;
            }

            // The text box of the cell in its edit. A text cell has it before the next key, and a number box only makes it
            // when it has its template: then it is looked for again once the grid has laid the cell out.
            if (SelectEditor(grid))
            {
                return;
            }
            Dispatcher.UIThread.Post(() =>
            {
                if (!SelectEditor(grid))
                {
                    Dispatcher.UIThread.Post(() => SelectEditor(grid), DispatcherPriority.Loaded);
                }
            }, DispatcherPriority.Input);
        }

        private static bool SelectEditor(DataGrid grid)
        {
            // The grid gives the keyboard to the control of the cell in its edit: a text box, or a number box with a text box
            // inside it.
            TextBox? box = TopLevel.GetTopLevel(grid)?.FocusManager?.GetFocusedElement() is Visual focused
                && focused.FindAncestorOfType<DataGrid>() == grid
                    ? focused as TextBox ?? focused.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(x => !x.Classes.Contains(@"displayOnly"))
                    : null;

            // A box that the grid has not yet put on the screen cannot take the keyboard: then a later try finds it.
            if (box is null || !box.Focus())
            {
                return false;
            }
            box.SelectAll();
            return true;
        }

        // The keys of the cells work in the grid that has the keyboard, on a cell or in the edit of a cell: a page can have
        // more than one grid, as the timesheets of the effort have. A number box in an edit counts as an edit.
        private DataGrid? GridWithKeyboard(bool editing)
        {
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Visual focused
                || (focused as DataGrid ?? focused.FindAncestorOfType<DataGrid>()) is not DataGrid grid)
            {
                return null;
            }
            bool isEditing = focused is TextBox or Ursa.Controls.NumericUpDown || focused.FindAncestorOfType<Ursa.Controls.NumericUpDown>() is not null;
            return isEditing == editing ? grid : null;
        }

        // Enter on a cell starts its edit.
        private bool CanEditCell() => GridWithKeyboard(editing: false) is DataGrid grid && grid.CurrentColumn is not null;

        private void EditCell()
        {
            if (GridWithKeyboard(editing: false) is DataGrid grid)
            {
                StartEdit(grid);
            }
        }

        // Enter in the edit of a cell keeps the edit, and the cell stays where it is: the grid itself would go down a row.
        private bool CanKeepEdit() => GridWithKeyboard(editing: true) is not null;

        private void KeepEdit()
        {
            if (GridWithKeyboard(editing: true) is DataGrid grid)
            {
                grid.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true);
                grid.Focus();
            }
        }

        // j and k go down and up a row in the same column, as Down and Up do.
        private void MoveRow(Key key)
        {
            if (GridWithKeyboard(editing: false) is DataGrid grid
                && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Avalonia.Interactivity.Interactive focused)
            {
                focused.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key, Source = focused });
            }
        }

        // The actions of the lists for the palette: Add for each list, which also goes to its page, and the actions on
        // the selection for the list of the page that shows.
        private IEnumerable<QuickPickItem> ListItems()
        {
            if (m_ViewModel is null)
            {
                yield break;
            }
            IWorkspacesViewModel workspaces = m_ViewModel.Workspaces;
            KeyModifiers command = CommandModifier;
            PageList? current = CurrentList();

            if (current is not null)
            {
                yield return Item(Labels.Label_AddNamed, current.One, FormatGesture(Key.Enter, command), () => AddRow(current.Add));
                if (current.Insert is ICommand insert)
                {
                    yield return Item(Labels.Label_InsertNamed, current.One, FormatGesture(Key.Enter, command | KeyModifiers.Shift), () => AddRow(insert));
                }
                if (current.Edit.CanExecute(null))
                {
                    yield return Item(Labels.Label_EditSelected, current.Many, FormatGesture(Key.I, command), () => Execute(current.Edit, null));
                }
                if (current.Duplicate.CanExecute(null))
                {
                    yield return Item(Labels.Label_DuplicateNamed, current.One, string.Empty, () => AddRow(current.Duplicate));
                }
                if (current.Delete.CanExecute(null))
                {
                    yield return Item(Labels.Label_DeleteSelected, current.Many, FormatGesture(OperatingSystem.IsMacOS() ? Key.Back : Key.Delete, command), () => Execute(current.Delete, null));
                }
            }

            foreach (IWorkspaceViewModel workspace in workspaces.Workspaces)
            {
                foreach (IWorkspacePageViewModel page in workspace.Pages)
                {
                    if (ListOf(page.Content) is PageList list && list.Add != current?.Add)
                    {
                        yield return Item(Labels.Label_AddNamed, list.One, $@"{workspace.Title} › {page.Title}", () =>
                        {
                            GoTo(workspace, page);
                            // After the page shows, so that its grid can take the new row.
                            Dispatcher.UIThread.Post(() => AddRow(list.Add), DispatcherPriority.Loaded);
                        });
                    }
                }
            }

            static QuickPickItem Item(string format, string noun, string detail, Action run) =>
                new(string.Format(CultureInfo.CurrentCulture, format, noun), detail, _ => run());
        }

        // The Add button of the page header names the list of the page, and shows its key.
        private void UpdateAddButton()
        {
            PageList? list = CurrentList();
            AddButton.IsVisible = list is not null;
            if (list is null)
            {
                return;
            }
            AddButton.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = $@"+ {string.Format(CultureInfo.CurrentCulture, Labels.Label_AddNamed, list.One)}" },
                    new TextBlock { Text = FormatGesture(Key.Enter, CommandModifier), Opacity = 0.7 },
                },
            };
        }

        private void AddButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (CurrentList() is PageList list)
            {
                AddRow(list.Add);
            }
        }

        // The change of the finish, the duration and the cost from the previous compilation, next to their values in
        // the summary: each edit shows at once what it did to the plan. A new project starts again from nothing.
        private int? m_LastDuration;
        private double? m_LastCost;
        private INotifyPropertyChanged? m_WatchedMetrics;

        private void WatchMetrics(IMainViewModel main)
        {
            if (m_WatchedMetrics is not null)
            {
                m_WatchedMetrics.PropertyChanged -= Metrics_PropertyChanged;
            }
            m_WatchedMetrics = main.Workspaces.Metrics as INotifyPropertyChanged;
            if (m_WatchedMetrics is not null)
            {
                m_WatchedMetrics.PropertyChanged += Metrics_PropertyChanged;
            }
            m_LastDuration = main.Workspaces.Metrics.NetworkDuration;
            m_LastCost = main.Workspaces.Metrics.TotalCost;
        }

        private void ForgetMetricChanges()
        {
            if (m_ViewModel is not null)
            {
                m_LastDuration = m_ViewModel.Workspaces.Metrics.NetworkDuration;
                m_LastCost = m_ViewModel.Workspaces.Metrics.TotalCost;
            }
            Dispatcher.UIThread.Post(() =>
            {
                DurationChange.Text = string.Empty;
                CostChange.Text = string.Empty;
            });
        }

        private void Metrics_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (m_ViewModel is null)
            {
                return;
            }
            IMetricManagerViewModel metrics = m_ViewModel.Workspaces.Metrics;
            if (e.PropertyName == nameof(IMetricManagerViewModel.NetworkDuration))
            {
                int? now = metrics.NetworkDuration;
                string text = ChangeText(m_LastDuration, now, @"N0");
                m_LastDuration = now ?? m_LastDuration;
                if (now is not null)
                {
                    Dispatcher.UIThread.Post(() => ShowChange(DurationChange, text));
                }
            }
            else if (e.PropertyName == nameof(IMetricManagerViewModel.TotalCost))
            {
                double? now = metrics.TotalCost;
                string text = ChangeText(m_LastCost, now, @"N0");
                m_LastCost = now ?? m_LastCost;
                if (now is not null)
                {
                    Dispatcher.UIThread.Post(() => ShowChange(CostChange, text));
                }
            }
        }

        private static string ChangeText(double? before, double? now, string format)
        {
            if (before is not double b || now is not double n)
            {
                return string.Empty;
            }
            double change = n - b;
            string number = Math.Abs(change).ToString(format, CultureInfo.CurrentCulture);
            return number == 0.ToString(format, CultureInfo.CurrentCulture) ? string.Empty : change > 0 ? $@"▲{number}" : $@"▼{number}";
        }

        private static void ShowChange(TextBlock block, string text)
        {
            // A compilation that gives the same value again keeps the change of the edit that made it.
            if (text.Length == 0)
            {
                return;
            }
            block.Text = text;
            // Longer and dearer is worse.
            block.Classes.Set(@"worse", text.StartsWith('▲'));
            block.Classes.Set(@"better", text.StartsWith('▼'));
        }
    }
}
