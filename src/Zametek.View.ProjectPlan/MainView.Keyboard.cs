using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Splat;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Input;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;
using Labels = Zametek.Resource.ProjectPlan.Labels;
using Menus = Zametek.Resource.ProjectPlan.Menus;
using Themes = Zametek.Resource.ProjectPlan.Themes;

namespace Zametek.View.ProjectPlan
{
    // The keyboard of the main view: one list of commands gives both the shortcuts and the command palette, so that
    // the palette shows each shortcut and is the list of them. Shortcuts use Cmd on macOS and Ctrl elsewhere.
    public partial class MainView
    {
        private sealed record AppCommand(
            string Title,
            Action Run,
            Key Key = Key.None,
            KeyModifiers Modifiers = KeyModifiers.None,
            Func<bool>? IsAvailable = null);

        private List<AppCommand> m_Commands = [];
        private bool m_IsListWatchSetUp;

        private static KeyModifiers CommandModifier =>
            OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

        private void SetUpKeyboard(IMainViewModel main)
        {
            DataGridKeyboard.Register();
            m_Commands = BuildCommands(main);
            ShowGesturesInMenu();
            RemoveHandler(KeyDownEvent, MainView_KeyDown);
            AddHandler(KeyDownEvent, MainView_KeyDown, RoutingStrategies.Tunnel);
            WorkspaceList.KeyDown -= WorkspaceList_KeyDown;
            WorkspaceList.KeyDown += WorkspaceList_KeyDown;
            UpdateAddButton();
            if (m_IsListWatchSetUp)
            {
                return;
            }
            m_IsListWatchSetUp = true;
            WorkspaceList.SelectionChanged += (_, _) => UpdateAddButton();
            PageTabs.SelectionChanged += (_, _) => UpdateAddButton();
            WatchMetrics(main);
            if (main is INotifyPropertyChanged notifying)
            {
                string project = ProjectOf(main);
                notifying.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(IMainViewModel.ProjectTitle) && ProjectOf(main) != project)
                    {
                        project = ProjectOf(main);
                        ForgetMetricChanges();
                    }
                };
            }
        }

        // The title without the mark of unsaved edits: another project, or another scenario, starts the changes again.
        private static string ProjectOf(IMainViewModel main) => main.ProjectTitle.TrimEnd('*', ' ');

        private List<AppCommand> BuildCommands(IMainViewModel main)
        {
            IWorkspacesViewModel workspaces = main.Workspaces;
            KeyModifiers command = CommandModifier;
            KeyModifiers commandShift = command | KeyModifiers.Shift;
            bool isMac = command == KeyModifiers.Meta;
            List<AppCommand> commands = [];

            void Add(string title, ICommand target, Key key = Key.None, KeyModifiers modifiers = KeyModifiers.None, object? parameter = null) =>
                commands.Add(new AppCommand(title, () => Execute(target, parameter), key, modifiers));

            // The places.
            for (int position = 0; position < workspaces.Workspaces.Count; position++)
            {
                IWorkspaceViewModel workspace = workspaces.Workspaces[position];
                commands.Add(new AppCommand(
                    string.Format(CultureInfo.CurrentCulture, Labels.Label_GoTo, workspace.Title),
                    () => GoTo(workspace, null),
                    Key.D1 + position,
                    command));
            }
            foreach (IWorkspaceViewModel workspace in workspaces.Workspaces.Where(x => x.HasManyPages))
            {
                foreach (IWorkspacePageViewModel page in workspace.Pages)
                {
                    commands.Add(new AppCommand(
                        string.Format(CultureInfo.CurrentCulture, Labels.Label_GoTo, $@"{workspace.Title} › {page.Title}"),
                        () => GoTo(workspace, page)));
                }
            }
            // As Finder and Mail do it on macOS.
            commands.Add(new AppCommand(Labels.Label_ToggleSidebar, ToggleSidebar, Key.S, isMac ? KeyModifiers.Control | KeyModifiers.Meta : KeyModifiers.Control | KeyModifiers.Alt));
            Add(Labels.Label_NextPage, workspaces.NextPageCommand, Key.Tab, KeyModifiers.Control);
            Add(Labels.Label_PreviousPage, workspaces.PreviousPageCommand, Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            Add(Labels.Label_NextPage, workspaces.NextPageCommand, Key.PageDown, command);
            Add(Labels.Label_PreviousPage, workspaces.PreviousPageCommand, Key.PageUp, command);

            // The file.
            Add(Menus.Menu_Open, main.OpenProjectFileCommand, Key.O, command);
            Add(Menus.Menu_Save, main.SaveProjectFileCommand, Key.S, command);
            Add(Menus.Menu_SaveAs, main.SaveAsProjectFileCommand, Key.S, commandShift);
            Add(Menus.Menu_Import, main.ImportProjectScenarioFileCommand);
            Add(Menus.Menu_Export, main.ExportProjectScenarioFileCommand);
            Add(Menus.Menu_Close, main.CloseProjectCommand, Key.W, command);

            // The history of the edits. A text box that has the keyboard keeps Cmd+Z for its own text.
            if (Locator.Current.GetService<IUndoViewModel>() is IUndoViewModel undo)
            {
                Func<bool> notTyping = () => !IsTyping();
                commands.Add(new AppCommand(Labels.Label_Undo, () => Execute(undo.UndoCommand, null), Key.Z, command, () => notTyping() && undo.CanUndo));
                commands.Add(new AppCommand(Labels.Label_Redo, () => Execute(undo.RedoCommand, null), Key.Z, commandShift, () => notTyping() && undo.CanRedo));
                if (!isMac)
                {
                    commands.Add(new AppCommand(Labels.Label_Redo, () => Execute(undo.RedoCommand, null), Key.Y, command, () => notTyping() && undo.CanRedo));
                }
            }

            // The plan.
            Add(Menus.Menu_Compile, main.CompileCommand, Key.F5);
            Add(Menus.Menu_AutoCompile, main.ToggleAutoCompileCommand);
            Add(Menus.Menu_TransitiveReduction, main.TransitiveReductionCommand);

            // The lists. The keys work on the list of the page that shows, and Cmd+Enter also works while a cell of
            // it is being edited: it ends that edit, so that the next row follows at once.
            Func<bool> canAdd = () => CurrentList() is not null && !IsTypingOutsideGrid();
            Func<bool> canChange = () => CurrentList() is not null && !IsTyping();
            commands.Add(new AppCommand(string.Empty, () => AddRow(CurrentList()!.Add), Key.Enter, command, canAdd));
            commands.Add(new AppCommand(string.Empty, () => AddRow(CurrentList()!.Insert!), Key.Enter, commandShift, () => CurrentList()?.Insert is not null && canAdd()));
            commands.Add(new AppCommand(string.Empty, () => Execute(CurrentList()!.Delete, null), isMac ? Key.Back : Key.Delete, command, canChange));
            commands.Add(new AppCommand(string.Empty, () => Execute(CurrentList()!.Edit, null), Key.I, command, canChange));
            commands.Add(new AppCommand(string.Empty, AskToDelete, Key.Delete, KeyModifiers.None, CanAskToDelete));
            commands.Add(new AppCommand(string.Empty, AskToDelete, Key.Back, KeyModifiers.None, CanAskToDelete));

            // The cells: Enter edits the cell and Enter again keeps the edit; j and k go down and up, as Down and Up do.
            // Tab, Shift+Tab, Left and Right go sideways, as the grid does it.
            commands.Add(new AppCommand(string.Empty, EditCell, Key.Enter, KeyModifiers.None, CanEditCell));
            commands.Add(new AppCommand(string.Empty, KeepEdit, Key.Enter, KeyModifiers.None, CanKeepEdit));
            commands.Add(new AppCommand(string.Empty, () => MoveRow(Key.Down), Key.J, KeyModifiers.None, () => GridWithKeyboard(editing: false) is not null));
            commands.Add(new AppCommand(string.Empty, () => MoveRow(Key.Up), Key.K, KeyModifiers.None, () => GridWithKeyboard(editing: false) is not null));

            if (Activities(workspaces) is IActivitiesManagerViewModel activities)
            {
                Func<bool> onActivities = () => IsActivitiesPage(workspaces);
                commands.Add(new AppCommand(Labels.Label_EditDependencies, () => OpenDependencyPicker(workspaces, activities), Key.E, command));
                commands.Add(new AppCommand(Menus.Menu_AddMilestone, () => AddRow(activities.AddMilestoneCommand), IsAvailable: onActivities));
                commands.Add(new AppCommand(Menus.Menu_RenumberActivities, () => Execute(activities.RenumberActivitiesCommand, null), IsAvailable: onActivities));
                commands.Add(new AppCommand(Menus.Menu_ResetEstimates, () => Execute(activities.ResetEstimatesCommand, null), IsAvailable: onActivities));
            }

            if (workspaces.Workspaces.SelectMany(x => x.Pages).Select(x => x.Content).OfType<IGanttChartManagerViewModel>().FirstOrDefault() is IGanttChartManagerViewModel gantt)
            {
                commands.Add(new AppCommand(Labels.Label_ToggleGanttOrder, () => Execute(
                    gantt.ChangeGroupByModeCommand,
                    gantt.GroupByMode == GroupByMode.WorkStream ? GroupByMode.None : GroupByMode.WorkStream)));
            }

            // The scenarios.
            commands.AddRange(ScenarioCommands(workspaces, command));

            // The view.
            Add(Menus.Menu_ShowDates, main.ToggleShowDatesCommand, Key.D, command);
            Add(Menus.Menu_UseClassicDates, main.ToggleUseClassicDatesCommand, Key.D, commandShift);
            Add(Menus.Menu_HideCost, main.ToggleHideCostCommand, Key.C, commandShift);
            Add(Menus.Menu_HideBilling, main.ToggleHideBillingCommand, Key.B, commandShift);
            foreach ((string name, NonWorkingDayMode mode) in new[]
            {
                (Menus.Menu_NonWorkingDaysNone, NonWorkingDayMode.None),
                (Menus.Menu_NonWorkingDaysWeekends, NonWorkingDayMode.Weekends),
                (Menus.Menu_NonWorkingDaysCustomCalendar, NonWorkingDayMode.CustomCalendar),
            })
            {
                Add(string.Format(CultureInfo.CurrentCulture, Labels.Label_NonWorkingDaysNamed, name), main.ChangeNonWorkingDayModeCommand, parameter: mode);
            }
            foreach (string theme in new[]
            {
                Themes.Theme_Default, Themes.Theme_Light, Themes.Theme_Dark, Themes.Theme_GruvboxDark, Themes.Theme_Aquatic,
                Themes.Theme_Desert, Themes.Theme_Dusk, Themes.Theme_NightSky,
            })
            {
                Add(string.Format(CultureInfo.CurrentCulture, Labels.Label_ThemeNamed, theme), main.ChangeThemeCommand, parameter: theme);
            }
            // The keys of the text size are as in browsers. MainView_KeyDown gives the keys + and - by the character they
            // type, so they work on each layout, with or without Shift.
            Add(Menus.Menu_IncreaseFontSize, main.IncreaseFontSizeCommand, Key.Add, command);
            Add(string.Empty, main.IncreaseFontSizeCommand, Key.Add, commandShift);
            Add(Menus.Menu_DecreaseFontSize, main.DecreaseFontSizeCommand, Key.Subtract, command);
            Add(Menus.Menu_ResetFontSize, main.ResetFontSizeCommand, Key.D0, command);
            commands.Add(new AppCommand(Labels.Label_ChangeLocale, () => OpenLocalePicker(main)));
            Add(Menus.Menu_SaveLayout, main.SaveLayoutCommand, Key.L, command);
            Add(Menus.Menu_ResetLayout, main.ResetLayoutCommand);
            Add(Menus.Menu_KeepRecoveryCopy, main.ToggleKeepRecoveryCopyCommand);
            Add(Menus.Menu_AutoSave, main.ToggleAutoSaveCommand);
            if (CanHostAgents)
            {
                Add(Menus.Menu_AllowAgentConnections, main.ToggleAllowAgentConnectionsCommand);
            }

            // The help.
            Add(Menus.Menu_Documentation, main.OpenDocumentationCommand);
            Add(Menus.Menu_ReportIssue, main.OpenReportIssueCommand);
            Add($@"{Menus.Menu_About} {Labels.Label_AppName}", main.OpenAboutCommand);

            // The palette itself, last: it is not a choice in its own list.
            commands.Add(new AppCommand(string.Empty, OpenPalette, Key.K, command));
            commands.Add(new AppCommand(string.Empty, OpenPalette, Key.P, commandShift));
            return commands;
        }

        private static void Execute(ICommand command, object? parameter)
        {
            if (command.CanExecute(parameter))
            {
                command.Execute(parameter);
            }
        }

        private static IActivitiesManagerViewModel? Activities(IWorkspacesViewModel workspaces) =>
            workspaces.Workspaces.SelectMany(x => x.Pages).Select(x => x.Content).OfType<IActivitiesManagerViewModel>().FirstOrDefault();

        private static bool IsActivitiesPage(IWorkspacesViewModel workspaces) =>
            workspaces.SelectedWorkspace.SelectedPage.Content is IActivitiesManagerViewModel;

        private bool IsTyping() =>
            TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox;

        private void MainView_KeyDown(object? sender, KeyEventArgs e)
        {
            if (QuickPick.IsOpen || e.Key == Key.None)
            {
                return;
            }
            Key key = e.KeyModifiers.HasFlag(CommandModifier)
                ? e.KeySymbol switch { "+" or "=" => Key.Add, "-" => Key.Subtract, _ => e.Key }
                : e.Key;
            AppCommand? match = m_Commands.FirstOrDefault(x =>
                x.Key == key
                && x.Modifiers == e.KeyModifiers
                && (x.IsAvailable?.Invoke() ?? true));
            if (match is not null)
            {
                e.Handled = true;
                match.Run();
            }
        }

        // Enter or Right on a workspace of the sidebar goes into its page.
        private void WorkspaceList_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Enter or Key.Right)
            {
                e.Handled = true;
                FocusPage();
            }
        }

        private void GoTo(IWorkspaceViewModel workspace, IWorkspacePageViewModel? page)
        {
            if (m_ViewModel is null)
            {
                return;
            }
            m_ViewModel.Workspaces.SelectedWorkspace = workspace;
            if (page is not null)
            {
                workspace.SelectedPage = page;
            }
            FocusPage();
        }

        // Each region of .NET, with today and a number as it writes them, so that the user sees the format they choose.
        private void OpenLocalePicker(IMainViewModel main)
        {
            QuickPickItem Item(string title, CultureInfo culture, string name)
            {
                var item = new QuickPickItem(title, $@"{culture.Name} · {Locales.Sample(culture)}", _ => main.Locale = name)
                {
                    IsChecked = string.Equals(main.Locale, name, StringComparison.OrdinalIgnoreCase),
                };
                return item;
            }

            List<QuickPickItem> items = [Item(Labels.Label_LocaleSystem, Locales.System, string.Empty)];
            items.AddRange(CultureInfo.GetCultures(CultureTypes.SpecificCultures)
                .OrderBy(x => x.EnglishName, StringComparer.CurrentCulture)
                .Select(x => Item(x.EnglishName, x, x.Name)));
            QuickPick.Open(string.Empty, Labels.Label_LocaleWatermark, Labels.Label_LocaleHint, items, stayOpen: false);
        }

        private void LocaleMenuItem_Click(object? sender, RoutedEventArgs e)
        {
            if (m_ViewModel is not null)
            {
                OpenLocalePicker(m_ViewModel);
            }
        }

        // A hidden sidebar cannot keep the keyboard, so the page takes it.
        private void ToggleSidebar()
        {
            Sidebar.IsVisible = !Sidebar.IsVisible;
            if (!Sidebar.IsVisible)
            {
                FocusPage();
            }
        }

        // Gives the keyboard to the page on show: to its grid or tree when it has one, else to its first input.
        private void FocusPage()
        {
            Dispatcher.UIThread.Post(() =>
            {
                WorkspacePageView? page = this.GetVisualDescendants().OfType<WorkspacePageView>().FirstOrDefault(x => x.IsEffectivelyVisible);
                if (page is null)
                {
                    return;
                }
                List<InputElement> inputs = [.. page.GetVisualDescendants().OfType<InputElement>().Where(x => x.Focusable && x.IsEffectivelyVisible && x.IsEffectivelyEnabled)];
                InputElement? target = inputs.FirstOrDefault(x => x is DataGrid or TreeView or ListBox) ?? inputs.FirstOrDefault();
                target?.Focus(NavigationMethod.Tab);
            }, DispatcherPriority.Loaded);
        }

        private void OpenPalette()
        {
            List<QuickPickItem> items =
            [
                .. ListItems(),
                .. m_Commands
                    .Where(x => !string.IsNullOrEmpty(x.Title) && (x.IsAvailable?.Invoke() ?? true))
                    .GroupBy(x => x.Title)
                    .Select(x => x.First())
                    .Select(x => new QuickPickItem(x.Title, FormatGesture(x.Key, x.Modifiers), _ => x.Run())),
            ];
            QuickPick.Open(string.Empty, Labels.Label_PaletteWatermark, Labels.Label_PaletteHint, items, stayOpen: false);
        }

        // The dependencies of the selected activities, found by name: Enter adds or removes the one under the cursor.
        private void OpenDependencyPicker(IWorkspacesViewModel workspaces, IActivitiesManagerViewModel activities)
        {
            IReadOnlyList<IManagedActivityViewModel> selected = activities.GetSelectedActivities();
            if (selected.Count == 0)
            {
                // Nothing to give dependencies to: show the grid, where a row can be selected.
                GoTo(workspaces.Workspaces.First(x => x.Pages.Any(p => p.Content == activities)),
                    workspaces.Workspaces.SelectMany(x => x.Pages).First(p => p.Content == activities));
                return;
            }

            HashSet<int> selectedIds = [.. selected.Select(x => x.Id)];
            List<QuickPickItem> items = [];
            foreach (IManagedActivityViewModel activity in activities.Activities.Where(x => !selectedIds.Contains(x.Id)).OrderBy(x => x.Id))
            {
                int id = activity.Id;
                string name = string.IsNullOrWhiteSpace(activity.Name) ? $@"#{id}" : activity.Name;
                items.Add(new QuickPickItem(name, id.ToString(CultureInfo.CurrentCulture), item =>
                {
                    activities.ToggleDependencyOfSelectedActivities(id);
                    item.IsChecked = activities.SelectedActivitiesDependOn(id);
                })
                {
                    IsChecked = activities.SelectedActivitiesDependOn(id),
                });
            }

            string heading = selected.Count == 1
                ? string.Format(CultureInfo.CurrentCulture, Labels.Label_DependenciesOf, $@"{selected[0].Id} {selected[0].Name}")
                : string.Format(CultureInfo.CurrentCulture, Labels.Label_DependenciesOfMany, selected.Count);
            QuickPick.Open(heading, Labels.Label_DependencyWatermark, Labels.Label_DependencyHint, items, stayOpen: true);
        }

        private void ShowGesturesInMenu()
        {
            KeyModifiers command = CommandModifier;
            OpenMenuItem.InputGesture = new KeyGesture(Key.O, command);
            SaveMenuItem.InputGesture = new KeyGesture(Key.S, command);
            SaveAsMenuItem.InputGesture = new KeyGesture(Key.S, command | KeyModifiers.Shift);
            CloseMenuItem.InputGesture = new KeyGesture(Key.W, command);
            ShowDatesMenuItem.InputGesture = new KeyGesture(Key.D, command);
            ClassicDatesMenuItem.InputGesture = new KeyGesture(Key.D, command | KeyModifiers.Shift);
            HideCostMenuItem.InputGesture = new KeyGesture(Key.C, command | KeyModifiers.Shift);
            HideBillingMenuItem.InputGesture = new KeyGesture(Key.B, command | KeyModifiers.Shift);
            SaveLayoutMenuItem.InputGesture = new KeyGesture(Key.L, command);
            CompileMenuItem.InputGesture = new KeyGesture(Key.F5);
            IncreaseFontSizeMenuItem.InputGesture = new KeyGesture(Key.Add, command);
            DecreaseFontSizeMenuItem.InputGesture = new KeyGesture(Key.Subtract, command);
            ResetFontSizeMenuItem.InputGesture = new KeyGesture(Key.D0, command);
        }

        // As the menus of the platform write a shortcut: ⇧⌘S on macOS, Ctrl+Shift+S elsewhere.
        private static string FormatGesture(Key key, KeyModifiers modifiers)
        {
            if (key == Key.None)
            {
                return string.Empty;
            }
            string name = key switch
            {
                >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(CultureInfo.InvariantCulture),
                Key.Enter => OperatingSystem.IsMacOS() ? "↩" : "Enter",
                Key.Back => "⌫",
                Key.Add => "+",
                Key.Subtract => "-",
                Key.Tab => OperatingSystem.IsMacOS() ? "⇥" : "Tab",
                Key.PageDown => "PgDn",
                Key.PageUp => "PgUp",
                _ => key.ToString(),
            };
            if (OperatingSystem.IsMacOS())
            {
                var text = new StringBuilder();
                if (modifiers.HasFlag(KeyModifiers.Control)) text.Append('⌃');
                if (modifiers.HasFlag(KeyModifiers.Alt)) text.Append('⌥');
                if (modifiers.HasFlag(KeyModifiers.Shift)) text.Append('⇧');
                if (modifiers.HasFlag(KeyModifiers.Meta)) text.Append('⌘');
                return text.Append(name).ToString();
            }
            List<string> parts = [];
            if (modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
            if (modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
            if (modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
            if (modifiers.HasFlag(KeyModifiers.Meta)) parts.Add("Win");
            parts.Add(name);
            return string.Join('+', parts);
        }
    }
}
