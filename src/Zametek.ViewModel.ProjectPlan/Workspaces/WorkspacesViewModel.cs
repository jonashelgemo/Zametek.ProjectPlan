using ReactiveUI;
using System.Globalization;
using System.Windows.Input;
using Zametek.Contract.ProjectPlan;
using Titles = Zametek.Resource.ProjectPlan.Titles;

namespace Zametek.ViewModel.ProjectPlan
{
    public class WorkspacesViewModel
        : ViewModelBase, IWorkspacesViewModel
    {
        private IWorkspaceViewModel m_SelectedWorkspace;

        public WorkspacesViewModel(
            IProjectScenarioManagerViewModel projectScenarioManagerViewModel,
            IActivitiesManagerViewModel activitiesManagerViewModel,
            IEffortTrackingManagerViewModel effortTrackingManagerViewModel,
            IProgressTrackingManagerViewModel progressTrackingManagerViewModel,
            IMetricManagerViewModel metricManagerViewModel,
            IOutputManagerViewModel outputManagerViewModel,
            IArrowGraphManagerViewModel arrowGraphManagerViewModel,
            IVertexGraphManagerViewModel vertexGraphManagerViewModel,
            IResourceChartManagerViewModel resourceChartManagerViewModel,
            IGanttChartManagerViewModel ganttChartManagerViewModel,
            IEarnedValueChartManagerViewModel earnedValueChartManagerViewModel,
            IScenarioChartManagerViewModel scenarioChartManagerViewModel,
            ISimulationChartManagerViewModel simulationChartManagerViewModel,
            ISimulationManagerViewModel simulationManagerViewModel,
            ISimulationMetricManagerViewModel simulationMetricManagerViewModel,
            IGraphSettingsManagerViewModel graphSettingsManagerViewModel,
            IResourceSettingsManagerViewModel resourceSettingsManagerViewModel,
            IResourceMetricManagerViewModel resourceMetricManagerViewModel,
            IWorkStreamSettingsManagerViewModel workStreamSettingsManagerViewModel,
            IHolidaySettingsManagerViewModel holidaySettingsManagerViewModel)
        {
            Metrics = metricManagerViewModel ?? throw new ArgumentNullException(nameof(metricManagerViewModel));

            // Each workspace answers one question: what is the plan, what does it look like as a network,
            // who does the work, how far along is it, how likely is it to finish on time, how do the
            // variants compare, and how is it set up. The gesture is the position in this list.
            Workspaces =
            [
                Workspace(Titles.Title_WorkspacePlan, @"SemiIconChecklistStroked", 1,
                    Page(Titles.Title_ActivitiesView, activitiesManagerViewModel),
                    Page(Titles.Title_GanttChartView, ganttChartManagerViewModel),
                    Page(Titles.Title_Metrics, metricManagerViewModel),
                    Page(Titles.Title_Output, outputManagerViewModel)),
                Workspace(Titles.Title_WorkspaceGraphs, @"SemiIconFlowChartStroked", 2,
                    Page(Titles.Title_ArrowGraphView, arrowGraphManagerViewModel),
                    Page(Titles.Title_VertexGraphView, vertexGraphManagerViewModel)),
                Workspace(Titles.Title_WorkspaceResources, @"SemiIconUserGroup", 3,
                    Page(Titles.Title_PageResources, resourceSettingsManagerViewModel),
                    Page(Titles.Title_ResourceChartView, resourceChartManagerViewModel),
                    Page(Titles.Title_ResourceMetrics, resourceMetricManagerViewModel)),
                Workspace(Titles.Title_WorkspaceTracking, @"SemiIconLineChartStroked", 4,
                    Page(Titles.Title_PageProgress, progressTrackingManagerViewModel),
                    Page(Titles.Title_PageEffort, effortTrackingManagerViewModel),
                    Page(Titles.Title_PageEarnedValue, earnedValueChartManagerViewModel)),
                Workspace(Titles.Title_WorkspaceRisk, @"SemiIconPulse", 5,
                    Page(Titles.Title_PageSimulation, simulationChartManagerViewModel, simulationManagerViewModel),
                    Page(Titles.Title_SimulationMetrics, simulationMetricManagerViewModel)),
                Workspace(Titles.Title_WorkspaceScenarios, @"SemiIconBranch", 6,
                    Page(Titles.Title_ScenarioChartView, scenarioChartManagerViewModel, projectScenarioManagerViewModel)),
                Workspace(Titles.Title_WorkspaceSettings, @"SemiIconSettingStroked", 7,
                    Page(Titles.Title_PageWorkStreams, workStreamSettingsManagerViewModel),
                    Page(Titles.Title_PageCalendar, holidaySettingsManagerViewModel),
                    Page(Titles.Title_GraphSettingsView, graphSettingsManagerViewModel)),
            ];

            m_SelectedWorkspace = Workspaces[0];
            ((WorkspaceViewModel)m_SelectedWorkspace).IsSelected = true;

            SelectWorkspaceCommand = ReactiveCommand.Create<object?>(SelectWorkspace);
            NextPageCommand = ReactiveCommand.Create(() => MovePage(1));
            PreviousPageCommand = ReactiveCommand.Create(() => MovePage(-1));
            ShowOutputCommand = ReactiveCommand.Create(() => Show(outputManagerViewModel));
        }

        private static WorkspaceViewModel Workspace(string title, string icon, int position, params WorkspacePageViewModel[] pages) =>
            new(title, icon, OperatingSystem.IsMacOS() ? $@"⌘{position}" : $@"Ctrl+{position}", pages);

        private static WorkspacePageViewModel Page(string title, object content, object? side = null) =>
            new(title, content ?? throw new ArgumentNullException(nameof(content)), side);

        public IReadOnlyList<IWorkspaceViewModel> Workspaces { get; }

        public IWorkspaceViewModel SelectedWorkspace
        {
            get => m_SelectedWorkspace;
            set
            {
                if (value is null || ReferenceEquals(value, m_SelectedWorkspace))
                {
                    return;
                }
                ((WorkspaceViewModel)m_SelectedWorkspace).IsSelected = false;
                this.RaiseAndSetIfChanged(ref m_SelectedWorkspace, value);
                ((WorkspaceViewModel)m_SelectedWorkspace).IsSelected = true;
            }
        }

        public IMetricManagerViewModel Metrics { get; }

        public ICommand SelectWorkspaceCommand { get; }

        public ICommand NextPageCommand { get; }

        public ICommand PreviousPageCommand { get; }

        public ICommand ShowOutputCommand { get; }

        public void Show(object tool)
        {
            ArgumentNullException.ThrowIfNull(tool);
            foreach (IWorkspaceViewModel workspace in Workspaces)
            {
                IWorkspacePageViewModel? page = workspace.Pages
                    .FirstOrDefault(x => ReferenceEquals(x.Content, tool) || ReferenceEquals(x.Side, tool));
                if (page is not null)
                {
                    SelectedWorkspace = workspace;
                    workspace.SelectedPage = page;
                    return;
                }
            }
            throw new ArgumentException(@"No workspace has a page with this tool.", nameof(tool));
        }

        private void SelectWorkspace(object? parameter)
        {
            int position = parameter switch
            {
                int i => i,
                string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) => i,
                _ => -1,
            };
            if (position >= 0 && position < Workspaces.Count)
            {
                SelectedWorkspace = Workspaces[position];
            }
        }

        private void MovePage(int step)
        {
            IWorkspaceViewModel workspace = SelectedWorkspace;
            int count = workspace.Pages.Count;
            int index = workspace.Pages.ToList().IndexOf(workspace.SelectedPage);
            workspace.SelectedPage = workspace.Pages[(index + step + count) % count];
        }
    }

    public class WorkspaceViewModel
        : ViewModelBase, IWorkspaceViewModel
    {
        private IWorkspacePageViewModel m_SelectedPage;
        private bool m_IsSelected;

        public WorkspaceViewModel(string title, string icon, string gesture, IReadOnlyList<WorkspacePageViewModel> pages)
        {
            Title = title;
            Icon = icon;
            Gesture = gesture;
            Pages = pages;
            m_SelectedPage = pages[0];
            pages[0].IsSelected = true;
        }

        public string Title { get; }

        public string Icon { get; }

        public string Gesture { get; }

        public bool IsSelected
        {
            get => m_IsSelected;
            set => this.RaiseAndSetIfChanged(ref m_IsSelected, value);
        }

        public IReadOnlyList<IWorkspacePageViewModel> Pages { get; }

        public bool HasManyPages => Pages.Count > 1;

        public IWorkspacePageViewModel SelectedPage
        {
            get => m_SelectedPage;
            set
            {
                if (value is null || ReferenceEquals(value, m_SelectedPage))
                {
                    return;
                }
                ((WorkspacePageViewModel)m_SelectedPage).IsSelected = false;
                this.RaiseAndSetIfChanged(ref m_SelectedPage, value);
                ((WorkspacePageViewModel)m_SelectedPage).IsSelected = true;
            }
        }
    }

    public class WorkspacePageViewModel
        : ViewModelBase, IWorkspacePageViewModel
    {
        private bool m_IsSelected;

        public WorkspacePageViewModel(string title, object content, object? side)
        {
            Title = title;
            Content = content;
            Side = side;
        }

        public string Title { get; }

        public object Content { get; }

        public object? Side { get; }

        public bool HasSide => Side is not null;

        public bool IsSelected
        {
            get => m_IsSelected;
            set => this.RaiseAndSetIfChanged(ref m_IsSelected, value);
        }
    }
}
