using System.ComponentModel;
using Zametek.Common.ProjectPlan;
using Zametek.Contract.ProjectPlan;
using Zametek.Maths.Graphs;
using Zametek.ViewModel.ProjectPlan;
using Messages = Zametek.Resource.ProjectPlan.Messages;

namespace Zametek.Mcp.ProjectPlan
{
    // The agents' manager of the open plan (see IPlanAgentManager and docs/MCP-PLAN.md). It reads and changes the plan
    // through the same view models as the panels of the desktop: the core, which holds the scenario on show, and the
    // scenario manager, which holds the tree of the scenarios. It runs on the thread pool, as the commands of the panels
    // do, and it follows the rules of ARCHITECTURE.md section 7 as they do.
    public sealed class PlanAgentManager
        : IPlanAgentManager, IDisposable
    {
        #region Fields

        // One call at a time: the core takes changes from many threads, but the order of the changes of two agents would
        // then be a matter of luck.
        private readonly SemaphoreSlim m_Gate = new(1, 1);

        private readonly ICoreViewModel m_CoreViewModel;
        private readonly IProjectScenarioManagerViewModel m_ProjectScenarioManagerViewModel;
        private readonly ISettingService m_SettingService;
        private readonly ISimulationChartManagerViewModel m_SimulationChartManagerViewModel;

        // The label of each scenario that an agent makes.
        public const string AgentLabel = @"agent";

        #endregion

        #region Ctors

        public PlanAgentManager(
            ICoreViewModel coreViewModel,
            IProjectScenarioManagerViewModel projectScenarioManagerViewModel,
            ISettingService settingService,
            ISimulationChartManagerViewModel simulationChartManagerViewModel)
        {
            ArgumentNullException.ThrowIfNull(coreViewModel);
            ArgumentNullException.ThrowIfNull(projectScenarioManagerViewModel);
            ArgumentNullException.ThrowIfNull(settingService);
            ArgumentNullException.ThrowIfNull(simulationChartManagerViewModel);
            m_CoreViewModel = coreViewModel;
            m_ProjectScenarioManagerViewModel = projectScenarioManagerViewModel;
            m_SettingService = settingService;
            m_SimulationChartManagerViewModel = simulationChartManagerViewModel;
        }

        #endregion

        #region IPlanAgentManager Members

        public Task<ProjectState> GetProjectAsync(CancellationToken cancellationToken = default) =>
            RunAsync(BuildProjectState, cancellationToken);

        public Task<ScenarioState> GetScenarioAsync(CancellationToken cancellationToken = default) =>
            RunAsync(BuildScenarioState, cancellationToken);

        public Task<ActivityPage> ListActivitiesAsync(
            ActivityQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            return RunAsync(() => BuildActivityPage(query), cancellationToken);
        }

        public Task<ResourceSettingsModel> GetResourcesAsync(CancellationToken cancellationToken = default) =>
            RunAsync(() => m_CoreViewModel.ResourceSettings, cancellationToken);

        public Task<WorkStreamSettingsModel> GetWorkStreamsAsync(CancellationToken cancellationToken = default) =>
            RunAsync(() => m_CoreViewModel.WorkStreamSettings, cancellationToken);

        public Task<HolidaySettingsModel> GetHolidaysAsync(CancellationToken cancellationToken = default) =>
            RunAsync(() => m_CoreViewModel.HolidaySettings, cancellationToken);

        public Task<MetricsState> GetMetricsAsync(CancellationToken cancellationToken = default) =>
            RunAsync(
                () => new MetricsState(m_CoreViewModel.Metrics, [.. m_CoreViewModel.ResourceMetrics]),
                cancellationToken);

        public Task<SimulationState> GetSimulationAsync(CancellationToken cancellationToken = default) =>
            RunAsync(
                () => new SimulationState(m_CoreViewModel.SimulationSettings, m_CoreViewModel.SimulationSummary),
                cancellationToken);


        public Task<ProjectState> NewProjectAsync(
            string? scenarioName,
            DateOnly? projectStart,
            CancellationToken cancellationToken = default) =>
            RunAsync(() =>
            {
                if (m_ProjectScenarioManagerViewModel.IsProjectUpdated || m_CoreViewModel.IsProjectScenarioUpdated)
                {
                    throw new AgentRuleException(Messages.Message_AgentProjectHasChanges);
                }

                m_ProjectScenarioManagerViewModel.ResetProject();
                Guid scenarioId = m_SettingService.ScenarioId;

                if (!string.IsNullOrWhiteSpace(scenarioName))
                {
                    m_ProjectScenarioManagerViewModel.RenameProjectScenarioNode(scenarioId, scenarioName);
                }

                if (m_ProjectScenarioManagerViewModel.GetNode(scenarioId) is IManagedNodeViewModel node)
                {
                    node.IsAgentEditable = true;
                }

                if (projectStart is DateOnly start)
                {
                    m_CoreViewModel.RequestedProjectStart = ToDateTimeOffset(start);
                    m_CoreViewModel.RunAutoCompile();
                    BuildMetrics();
                }

                return BuildProjectState();
            }, cancellationToken);

        public Task<ProjectState> BranchScenarioAsync(
            string name,
            IReadOnlyList<string>? labels,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new AgentRuleException(Messages.Message_AgentNameNeeded);
            }

            return RunAsync(() =>
            {
                m_ProjectScenarioManagerViewModel.BranchLoadedProjectScenario(name, [AgentLabel, .. labels ?? []]);
                return BuildProjectState();
            }, cancellationToken);
        }

        public Task<ScenarioState> LoadScenarioAsync(
            Guid scenarioId,
            CancellationToken cancellationToken = default) =>
            RunAsync(() =>
            {
                m_ProjectScenarioManagerViewModel.LoadProjectScenario(scenarioId);
                return BuildScenarioState();
            }, cancellationToken);

        public Task<ProjectState> RenameScenarioAsync(
            Guid scenarioId,
            string name,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new AgentRuleException(Messages.Message_AgentNameNeeded);
            }

            return RunAsync(() =>
            {
                RequireAgentEditable(scenarioId);
                m_ProjectScenarioManagerViewModel.RenameProjectScenarioNode(scenarioId, name);
                return BuildProjectState();
            }, cancellationToken);
        }

        public Task<ChangeResult> AddActivitiesAsync(
            IReadOnlyList<ActivityInput> activities,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(activities);
            return ChangeAsync(() => AddActivities(activities), cancellationToken);
        }

        public Task<ChangeResult> UpdateActivitiesAsync(
            IReadOnlyList<ActivityInput> activities,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(activities);
            return ChangeAsync(() => UpdateActivities(activities), cancellationToken);
        }

        public Task<ChangeResult> RemoveActivitiesAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            return ChangeAsync(() =>
            {
                RequireActivities(ids);
                m_CoreViewModel.RemoveManagedActivities(ids);
                return ids;
            }, cancellationToken);
        }

        public Task<ChangeResult> AddMilestoneAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            return ChangeAsync(() =>
            {
                RequireActivities(ids);

                if (m_CoreViewModel.HasCompilationErrors)
                {
                    throw new AgentRuleException(Messages.Message_AgentMilestoneNeedsCompile);
                }

                HashSet<int> before = [.. m_CoreViewModel.RawActivities.Select(x => x.Id)];
                m_CoreViewModel.AddMilestone(ids);
                return [.. m_CoreViewModel.RawActivities.Select(x => x.Id).Where(x => !before.Contains(x))];
            }, cancellationToken);
        }

        public Task<ChangeResult> SaveResourcesAsync(
            IReadOnlyList<ResourceInput> resources,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resources);
            return ChangeAsync(() => SaveResources(resources), cancellationToken);
        }

        public Task<ChangeResult> RemoveResourcesAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            return ChangeAsync(() =>
            {
                ResourceSettingsModel settings = m_CoreViewModel.ResourceSettings;
                RequireIds(ids, settings.Resources.Select(x => x.Id), Messages.Message_AgentNoResource);
                HashSet<int> removed = [.. ids];
                m_CoreViewModel.ResourceSettings = settings with { Resources = [.. settings.Resources.Where(x => !removed.Contains(x.Id))] };
                return ids;
            }, cancellationToken);
        }

        public Task<ChangeResult> SetResourceDefaultsAsync(
            double? defaultUnitCost,
            double? defaultUnitBilling,
            bool? areDisabled,
            CancellationToken cancellationToken = default) =>
            ChangeAsync(() =>
            {
                ResourceSettingsModel settings = m_CoreViewModel.ResourceSettings;
                RequireNotNegative(defaultUnitCost);
                RequireNotNegative(defaultUnitBilling);
                m_CoreViewModel.ResourceSettings = settings with
                {
                    DefaultUnitCost = defaultUnitCost ?? settings.DefaultUnitCost,
                    DefaultUnitBilling = defaultUnitBilling ?? settings.DefaultUnitBilling,
                    AreDisabled = areDisabled ?? settings.AreDisabled,
                };
                return [];
            }, cancellationToken);

        public Task<ChangeResult> SaveWorkStreamsAsync(
            IReadOnlyList<WorkStreamInput> workStreams,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(workStreams);
            return ChangeAsync(() => SaveWorkStreams(workStreams), cancellationToken);
        }

        public Task<ChangeResult> RemoveWorkStreamsAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            return ChangeAsync(() =>
            {
                WorkStreamSettingsModel settings = m_CoreViewModel.WorkStreamSettings;
                RequireIds(ids, settings.WorkStreams.Select(x => x.Id), Messages.Message_AgentNoWorkStream);
                HashSet<int> removed = [.. ids];
                SetWorkStreams(settings with { WorkStreams = [.. settings.WorkStreams.Where(x => !removed.Contains(x.Id))] });
                return ids;
            }, cancellationToken);
        }

        public Task<ChangeResult> SaveHolidaysAsync(
            IReadOnlyList<HolidayInput> holidays,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(holidays);
            return ChangeAsync(() => SaveHolidays(holidays), cancellationToken);
        }

        public Task<ChangeResult> RemoveHolidaysAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            return ChangeAsync(() =>
            {
                HolidaySettingsModel settings = m_CoreViewModel.HolidaySettings;
                RequireIds(ids, settings.Holidays.Select(x => x.Id), Messages.Message_AgentNoHoliday);
                HashSet<int> removed = [.. ids];
                m_CoreViewModel.HolidaySettings = settings with { Holidays = [.. settings.Holidays.Where(x => !removed.Contains(x.Id))] };
                return ids;
            }, cancellationToken);
        }

        public Task<ChangeResult> SetProjectStartAsync(
            DateOnly projectStart,
            CancellationToken cancellationToken = default) =>
            ChangeAsync(() =>
            {
                m_CoreViewModel.RequestedProjectStart = ToDateTimeOffset(projectStart);
                return [];
            }, cancellationToken);

        public Task<ChangeResult> SetCalendarAsync(
            NonWorkingDayMode calendar,
            CancellationToken cancellationToken = default) =>
            ChangeAsync(() =>
            {
                m_CoreViewModel.DisplaySettingsViewModel.NonWorkingDayMode = calendar;
                return [];
            }, cancellationToken);

        public Task<ChangeResult> CompileAsync(CancellationToken cancellationToken = default) =>
            RunAsync(() =>
            {
                int? previousFinishDays = m_CoreViewModel.ProjectFinishDays;
                m_CoreViewModel.RunCompile();
                BuildMetrics();
                return new ChangeResult([], previousFinishDays, BuildScenarioState());
            }, cancellationToken);

        public Task<SimulationState> SetSimulationSettingsAsync(
            SimulationSettingsModel settings,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return RunAsync(() =>
            {
                RequireAgentEditable(m_SettingService.ScenarioId);
                m_CoreViewModel.SimulationSettings = settings;
                return new SimulationState(m_CoreViewModel.SimulationSettings, m_CoreViewModel.SimulationSummary);
            }, cancellationToken);
        }

        public async Task<SimulationState> RunSimulationAsync(CancellationToken cancellationToken = default)
        {
            await m_Gate.WaitAsync(cancellationToken);

            try
            {
                RequireAgentEditable(m_SettingService.ScenarioId);

                if (m_CoreViewModel.HasCompilationErrors || m_CoreViewModel.RawActivities.Count == 0)
                {
                    throw new AgentRuleException(Messages.Message_AgentSimulationNeedsPlan);
                }

                await m_SimulationChartManagerViewModel.RunSimulationAsync(cancellationToken);
                return new SimulationState(m_CoreViewModel.SimulationSettings, m_CoreViewModel.SimulationSummary);
            }
            finally
            {
                m_Gate.Release();
            }
        }

        #endregion

        #region Private Members

        // Runs one call when no other call runs.
        private async Task<T> RunAsync<T>(
            Func<T> call,
            CancellationToken cancellationToken)
        {
            await m_Gate.WaitAsync(cancellationToken);

            try
            {
                return call();
            }
            finally
            {
                m_Gate.Release();
            }
        }

        // Runs one change of the scenario on show, which agents must be allowed to change, and then compiles the plan as a
        // panel does. The change gives the ids that it added or changed.
        private Task<ChangeResult> ChangeAsync(
            Func<IReadOnlyList<int>> change,
            CancellationToken cancellationToken) =>
            RunAsync(() =>
            {
                RequireAgentEditable(m_SettingService.ScenarioId);
                int? previousFinishDays = m_CoreViewModel.ProjectFinishDays;
                IReadOnlyList<int> ids = change();
                m_CoreViewModel.ReviseTrackers();
                m_CoreViewModel.RunAutoCompile();
                BuildMetrics();
                return new ChangeResult(ids, previousFinishDays, BuildScenarioState());
            }, cancellationToken);

        // The metrics of the compile that just ran, built on this thread, as JobRunner builds them. The window builds them
        // too, a moment later, in the cascade that follows each compile; without this, the answer could hold the metrics of
        // the compile before. Nothing is built when the compile did not run (automatic compilation is off).
        private void BuildMetrics()
        {
            if (m_CoreViewModel.HasStaleOutputs)
            {
                return;
            }

            m_CoreViewModel.BuildResourceSeriesSet();
            m_CoreViewModel.BuildNetworkMetrics();
            m_CoreViewModel.BuildRiskMetrics();
            m_CoreViewModel.BuildFinancialMetrics();
        }

        private void RequireAgentEditable(Guid scenarioId)
        {
            IManagedNodeViewModel? node = m_ProjectScenarioManagerViewModel.GetNode(scenarioId);

            if (node is null || node.IsFolder)
            {
                throw new AgentRuleException(string.Format(Messages.Message_AgentNoScenario, scenarioId));
            }

            if (!node.IsAgentEditable)
            {
                throw new AgentRuleException(string.Format(Messages.Message_AgentScenarioReadOnly, node.Name));
            }
        }

        private void RequireActivities(IReadOnlyList<int> ids)
        {
            if (ids.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            RequireIds(ids, m_CoreViewModel.RawActivities.Select(x => x.Id), Messages.Message_AgentNoActivity);
        }

        private static void RequireIds(
            IEnumerable<int> ids,
            IEnumerable<int> existingIds,
            string message)
        {
            HashSet<int> existing = [.. existingIds];

            foreach (int id in ids)
            {
                if (!existing.Contains(id))
                {
                    throw new AgentRuleException(string.Format(message, id));
                }
            }
        }

        private static void RequireNotNegative(double? value)
        {
            if (value < 0.0)
            {
                throw new AgentRuleException(string.Format(Messages.Message_AgentNegative, value));
            }
        }

        // The ids of the inputs: the id that an input gives, or else the next free one after every id that exists or is
        // given.
        private static List<int> AssignIds(
            IEnumerable<int?> givenIds,
            HashSet<int> existingIds)
        {
            HashSet<int> taken = [.. existingIds];
            List<int?> given = [.. givenIds];

            foreach (int id in given.OfType<int>())
            {
                if (id <= 0)
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentIdNotValid, id));
                }
            }

            HashSet<int> seen = [];

            foreach (int id in given.OfType<int>())
            {
                if (!seen.Add(id))
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentIdTwice, id));
                }
            }

            taken.UnionWith(seen);
            int next = taken.Count == 0 ? 1 : taken.Max() + 1;
            return [.. given.Select(x => x ?? next++)];
        }

        private void RequireTargets(ActivityInput input, int id)
        {
            if (input.TargetResources is List<int> resources)
            {
                RequireIds(resources, m_CoreViewModel.ResourceSettings.Resources.Select(x => x.Id), Messages.Message_AgentNoResource);
            }

            if (input.TargetWorkStreams is List<int> workStreams)
            {
                RequireIds(workStreams, m_CoreViewModel.WorkStreamSettings.WorkStreams.Select(x => x.Id), Messages.Message_AgentNoWorkStream);
            }

            if (input.Name is not null && string.IsNullOrWhiteSpace(input.Name))
            {
                throw new AgentRuleException(string.Format(Messages.Message_AgentActivityNameEmpty, id));
            }
        }

        private static void RequireDependencies(
            int id,
            IEnumerable<int>? dependencies,
            HashSet<int> activityIds)
        {
            foreach (int dependency in dependencies ?? [])
            {
                if (dependency == id)
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentDependsOnItself, id));
                }

                if (!activityIds.Contains(dependency))
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentNoDependency, id, dependency));
                }
            }
        }

        private static void RequireEstimates(
            int id,
            int optimistic,
            int mostLikely,
            int pessimistic)
        {
            if (optimistic < 0 || optimistic > mostLikely || mostLikely > pessimistic)
            {
                throw new AgentRuleException(string.Format(Messages.Message_AgentEstimatesNotValid, id, optimistic, mostLikely, pessimistic));
            }
        }

        private List<int> AddActivities(IReadOnlyList<ActivityInput> inputs)
        {
            if (inputs.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            List<IManagedActivityViewModel> current = [.. m_CoreViewModel.RawActivities];
            HashSet<int> existingIds = [.. current.Select(x => x.Id)];

            foreach (int id in inputs.Select(x => x.Id).OfType<int>())
            {
                if (existingIds.Contains(id))
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentActivityExists, id));
                }
            }

            List<int> ids = AssignIds(inputs.Select(x => x.Id), existingIds);
            HashSet<int> allIds = [.. existingIds, .. ids];
            int displayOrder = current.Count == 0 ? 0 : current.Max(x => x.DisplayOrder) + 1;
            List<DependentActivityModel> models = [];

            for (int i = 0; i < inputs.Count; i++)
            {
                ActivityInput input = inputs[i];
                int id = ids[i];

                if (input.Duration is not int mostLikely)
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentDurationNeeded, id));
                }

                int optimistic = input.OptimisticDuration ?? mostLikely;
                int pessimistic = input.PessimisticDuration ?? mostLikely;
                RequireEstimates(id, optimistic, mostLikely, pessimistic);
                RequireTargets(input, id);
                RequireDependencies(id, input.Dependencies, allIds);
                RequireDependencies(id, input.PlanningDependencies, allIds);

                models.Add(new DependentActivityModel
                {
                    Activity = new ActivityModel
                    {
                        Id = id,
                        DisplayOrder = displayOrder + i,
                        Name = input.Name ?? string.Empty,
                        Notes = input.Notes ?? string.Empty,
                        Duration = EstimateHelper.ExpectedDuration(optimistic, mostLikely, pessimistic),
                        MostLikelyDuration = mostLikely,
                        OptimisticDuration = input.OptimisticDuration,
                        PessimisticDuration = input.PessimisticDuration,
                        TargetResources = [.. input.TargetResources ?? []],
                        TargetResourceOperator = input.TargetResourceOperator ?? LogicalOperator.AND,
                        TargetWorkStreams = [.. input.TargetWorkStreams ?? []],
                        HasNoCost = input.HasNoCost ?? false,
                        HasNoBilling = input.HasNoBilling ?? false,
                        HasNoEffort = input.HasNoEffort ?? false,
                        HasNoRisk = input.HasNoRisk ?? false,
                        CanBeRemoved = true,
                    },
                    Dependencies = [.. input.Dependencies ?? []],
                    PlanningDependencies = [.. input.PlanningDependencies ?? []],
                });
            }

            m_CoreViewModel.AddManagedActivities(models);

            // The dates go through the activity, as the grid sets them: it turns them into times of the schedule.
            for (int i = 0; i < inputs.Count; i++)
            {
                if (inputs[i].MinimumEarliestStartDate is not null || inputs[i].MaximumLatestFinishDate is not null)
                {
                    EditActivity(FindActivity(ids[i]), x => SetDateConstraints(x, inputs[i]));
                }
            }

            return ids;
        }

        private List<int> UpdateActivities(IReadOnlyList<ActivityInput> inputs)
        {
            if (inputs.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            HashSet<int> allIds = [.. m_CoreViewModel.RawActivities.Select(x => x.Id)];
            List<(IManagedActivityViewModel Activity, ActivityInput Input)> edits = [];
            HashSet<int> seen = [];

            // Each input is checked before anything changes.
            foreach (ActivityInput input in inputs)
            {
                if (input.Id is not int id)
                {
                    throw new AgentRuleException(Messages.Message_AgentIdNeeded);
                }

                if (!seen.Add(id))
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentIdTwice, id));
                }

                IManagedActivityViewModel activity = FindActivity(id);
                int mostLikely = input.Duration ?? activity.MostLikelyDuration;
                int optimistic = input.OptimisticDuration ?? activity.OwnOptimisticDuration ?? mostLikely;
                int pessimistic = input.PessimisticDuration ?? activity.OwnPessimisticDuration ?? mostLikely;
                RequireEstimates(id, optimistic, mostLikely, pessimistic);
                RequireTargets(input, id);
                RequireDependencies(id, input.Dependencies, allIds);
                RequireDependencies(id, input.PlanningDependencies, allIds);
                edits.Add((activity, input));
            }

            foreach ((IManagedActivityViewModel activity, ActivityInput input) in edits)
            {
                EditActivity(activity, x =>
                {
                    if (input.Name is not null) x.Name = input.Name;
                    if (input.Notes is not null) x.Notes = input.Notes;

                    if (input.Duration is int mostLikely)
                    {
                        x.MostLikelyDuration = mostLikely;
                    }

                    if (input.OptimisticDuration is int optimistic) x.OptimisticDuration = optimistic;
                    if (input.PessimisticDuration is int pessimistic) x.PessimisticDuration = pessimistic;

                    if (input.Dependencies is not null)
                    {
                        x.DependenciesString = string.Join(DependenciesStringValidationRule.Separator, input.Dependencies);
                    }

                    if (input.PlanningDependencies is not null)
                    {
                        x.PlanningDependenciesString = string.Join(DependenciesStringValidationRule.Separator, input.PlanningDependencies);
                    }

                    if (input.HasNoCost is bool hasNoCost) x.HasNoCost = hasNoCost;
                    if (input.HasNoBilling is bool hasNoBilling) x.HasNoBilling = hasNoBilling;
                    if (input.HasNoEffort is bool hasNoEffort) x.HasNoEffort = hasNoEffort;
                    if (input.HasNoRisk is bool hasNoRisk) x.HasNoRisk = hasNoRisk;
                    SetDateConstraints(x, input);
                });
            }

            // The targets go through the core, as the Edit Activities dialog sends them.
            List<UpdateDependentActivityModel> updates =
            [
                .. edits
                    .Where(x => x.Input.TargetResources is not null || x.Input.TargetResourceOperator is not null || x.Input.TargetWorkStreams is not null)
                    .Select(x => new UpdateDependentActivityModel
                    {
                        Id = x.Activity.Id,
                        TargetResources = [.. x.Input.TargetResources ?? []],
                        IsTargetResourcesEdited = x.Input.TargetResources is not null,
                        TargetResourceOperator = x.Input.TargetResourceOperator ?? LogicalOperator.AND,
                        IsTargetResourceOperatorEdited = x.Input.TargetResourceOperator is not null,
                        TargetWorkStreams = [.. x.Input.TargetWorkStreams ?? []],
                        IsTargetWorkStreamsEdited = x.Input.TargetWorkStreams is not null,
                    }),
            ];

            if (updates.Count > 0)
            {
                m_CoreViewModel.UpdateManagedActivities(updates);
            }

            return [.. seen];
        }

        private IManagedActivityViewModel FindActivity(int id) =>
            m_CoreViewModel.RawActivities.FirstOrDefault(x => x.Id == id)
                ?? throw new AgentRuleException(string.Format(Messages.Message_AgentNoActivity, id));

        // An edit of one activity, as a cell of the grid makes it.
        private static void EditActivity(
            IManagedActivityViewModel activity,
            Action<IManagedActivityViewModel> edit)
        {
            var editable = (IEditableObject)activity;
            editable.BeginEdit();
            edit(activity);
            editable.EndEdit();
        }

        private static void SetDateConstraints(
            IManagedActivityViewModel activity,
            ActivityInput input)
        {
            if (input.ClearDateConstraints == true)
            {
                activity.MinimumEarliestStartDateTime = null;
                activity.MaximumLatestFinishDateTime = null;
            }

            if (input.MinimumEarliestStartDate is DateOnly start)
            {
                activity.MinimumEarliestStartDateTime = start.ToDateTime(TimeOnly.MinValue);
            }

            if (input.MaximumLatestFinishDate is DateOnly finish)
            {
                activity.MaximumLatestFinishDateTime = finish.ToDateTime(TimeOnly.MinValue);
            }
        }

        private List<int> SaveResources(IReadOnlyList<ResourceInput> inputs)
        {
            if (inputs.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            ResourceSettingsModel settings = m_CoreViewModel.ResourceSettings;
            Dictionary<int, ResourceModel> resources = settings.Resources.ToDictionary(x => x.Id);
            List<int> ids = AssignIds(inputs.Select(x => x.Id), [.. resources.Keys]);
            HashSet<int> phaseIds = [.. m_CoreViewModel.WorkStreamSettings.WorkStreams.Where(x => x.IsPhase).Select(x => x.Id)];
            int displayOrder = resources.Count == 0 ? 0 : resources.Values.Max(x => x.DisplayOrder) + 1;

            for (int i = 0; i < inputs.Count; i++)
            {
                ResourceInput input = inputs[i];
                int id = ids[i];
                RequireNotNegative(input.UnitCost);
                RequireNotNegative(input.UnitBilling);
                RequireNotNegative(input.FixedCost);
                RequireNotNegative(input.FixedBilling);
                RequireIds(input.InterActivityPhases ?? [], phaseIds, Messages.Message_AgentNoPhase);

                if (!resources.TryGetValue(id, out ResourceModel? resource))
                {
                    if (string.IsNullOrWhiteSpace(input.Name))
                    {
                        throw new AgentRuleException(string.Format(Messages.Message_AgentNameNeededFor, id));
                    }

                    resource = new ResourceModel
                    {
                        Id = id,
                        DisplayOrder = displayOrder++,
                        UnitCost = settings.DefaultUnitCost,
                        UnitBilling = settings.DefaultUnitBilling,
                        ColorFormat = ColorHelper.Random(),
                    };
                }

                resources[id] = resource with
                {
                    Name = input.Name ?? resource.Name,
                    Notes = input.Notes ?? resource.Notes,
                    IsExplicitTarget = input.IsExplicitTarget ?? resource.IsExplicitTarget,
                    IsInactive = input.IsInactive ?? resource.IsInactive,
                    ActivityAllocationType = input.ActivityAllocationType ?? resource.ActivityAllocationType,
                    InterActivityAllocationType = input.InterActivityAllocationType ?? resource.InterActivityAllocationType,
                    UnitCost = input.UnitCost ?? resource.UnitCost,
                    UnitBilling = input.UnitBilling ?? resource.UnitBilling,
                    FixedCost = input.FixedCost ?? resource.FixedCost,
                    FixedBilling = input.FixedBilling ?? resource.FixedBilling,
                    AllocationOrder = input.AllocationOrder ?? resource.AllocationOrder,
                    InterActivityPhases = input.InterActivityPhases is null ? resource.InterActivityPhases : [.. input.InterActivityPhases],
                };
            }

            m_CoreViewModel.ResourceSettings = settings with { Resources = [.. resources.Values.OrderBy(x => x.DisplayOrder)] };
            return ids;
        }

        private List<int> SaveWorkStreams(IReadOnlyList<WorkStreamInput> inputs)
        {
            if (inputs.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            WorkStreamSettingsModel settings = m_CoreViewModel.WorkStreamSettings;
            Dictionary<int, WorkStreamModel> workStreams = settings.WorkStreams.ToDictionary(x => x.Id);
            List<int> ids = AssignIds(inputs.Select(x => x.Id), [.. workStreams.Keys]);
            int displayOrder = workStreams.Count == 0 ? 0 : workStreams.Values.Max(x => x.DisplayOrder) + 1;

            for (int i = 0; i < inputs.Count; i++)
            {
                WorkStreamInput input = inputs[i];
                int id = ids[i];

                if (!workStreams.TryGetValue(id, out WorkStreamModel? workStream))
                {
                    if (string.IsNullOrWhiteSpace(input.Name))
                    {
                        throw new AgentRuleException(string.Format(Messages.Message_AgentNameNeededFor, id));
                    }

                    workStream = new WorkStreamModel
                    {
                        Id = id,
                        DisplayOrder = displayOrder++,
                        ColorFormat = ColorHelper.Random(),
                    };
                }

                workStreams[id] = workStream with
                {
                    Name = input.Name ?? workStream.Name,
                    IsPhase = input.IsPhase ?? workStream.IsPhase,
                };
            }

            SetWorkStreams(settings with { WorkStreams = [.. workStreams.Values.OrderBy(x => x.DisplayOrder)] });
            return ids;
        }

        // Sets the work streams, and takes the work streams that are no longer phases out of the phases of the resources,
        // as the Work Streams panel does when it pushes its work streams into the resources.
        private void SetWorkStreams(WorkStreamSettingsModel workStreamSettings)
        {
            m_CoreViewModel.WorkStreamSettings = workStreamSettings;
            HashSet<int> phaseIds = [.. workStreamSettings.WorkStreams.Where(x => x.IsPhase).Select(x => x.Id)];
            ResourceSettingsModel resourceSettings = m_CoreViewModel.ResourceSettings;

            if (resourceSettings.Resources.Any(x => x.InterActivityPhases.Any(phase => !phaseIds.Contains(phase))))
            {
                m_CoreViewModel.ResourceSettings = resourceSettings with
                {
                    Resources = [.. resourceSettings.Resources.Select(x => x with { InterActivityPhases = [.. x.InterActivityPhases.Where(phaseIds.Contains)] })],
                };
            }
        }

        private List<int> SaveHolidays(IReadOnlyList<HolidayInput> inputs)
        {
            if (inputs.Count == 0)
            {
                throw new AgentRuleException(Messages.Message_AgentNothingGiven);
            }

            HolidaySettingsModel settings = m_CoreViewModel.HolidaySettings;
            Dictionary<int, HolidayModel> holidays = settings.Holidays.ToDictionary(x => x.Id);
            List<int> ids = AssignIds(inputs.Select(x => x.Id), [.. holidays.Keys]);

            for (int i = 0; i < inputs.Count; i++)
            {
                HolidayInput input = inputs[i];
                int id = ids[i];

                if (!holidays.TryGetValue(id, out HolidayModel? holiday))
                {
                    if (string.IsNullOrWhiteSpace(input.Name) || input.StartDate is null)
                    {
                        throw new AgentRuleException(string.Format(Messages.Message_AgentHolidayNeeds, id));
                    }

                    holiday = new HolidayModel { Id = id };
                }

                string rule = input.RecurrencePattern?.Trim() ?? holiday.RecurrencePattern;

                if (!HolidayRuleCheck.IsAllowed(rule))
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentHolidayRuleNotAllowed, id, rule));
                }

                if (HolidayRuleCheck.FindCalendarProblem(rule) is string problem)
                {
                    throw new AgentRuleException(string.Format(Messages.Message_AgentHolidayRuleUnreadable, id, rule, problem));
                }

                holidays[id] = holiday with
                {
                    Name = input.Name ?? holiday.Name,
                    Notes = input.Notes ?? holiday.Notes,
                    StartDateTime = input.StartDate is DateOnly start ? ToDateTimeOffset(start) : holiday.StartDateTime,
                    RecurrencePattern = rule,
                };
            }

            m_CoreViewModel.HolidaySettings = settings with { Holidays = [.. holidays.Values.OrderBy(x => x.Id)] };
            return ids;
        }

        // The start of the day, in the offset of the plan's start, as the date pickers of the panels give it.
        private DateTimeOffset ToDateTimeOffset(DateOnly date) =>
            new(date.ToDateTime(TimeOnly.MinValue), m_CoreViewModel.RequestedProjectStart.Offset);

        private ProjectState BuildProjectState()
        {
            Guid loadedScenarioId = m_SettingService.ScenarioId;

            List<ScenarioNodeState> scenarios =
            [
                .. m_ProjectScenarioManagerViewModel.RawFlattenedNodes.Select(x => new ScenarioNodeState(
                    x.Id,
                    x.ParentId,
                    x.Name,
                    m_ProjectScenarioManagerViewModel.GetNodePath(x.Id),
                    x.IsFolder,
                    x.IsTracked,
                    x.IsAgentEditable,
                    x.Id == loadedScenarioId,
                    [.. x.RawLabels],
                    x.CreatedOn,
                    x.ModifiedOn)),
            ];

            return new ProjectState(
                m_SettingService.ProjectTitle,
                m_SettingService.ProjectDirectory,
                m_ProjectScenarioManagerViewModel.ProjectHasChanges,
                loadedScenarioId,
                scenarios);
        }

        private ScenarioState BuildScenarioState()
        {
            ICoreViewModel core = m_CoreViewModel;

            List<CompilationErrorState> errors =
            [
                .. core.GraphCompilation.CompilationErrors.Select(x => new CompilationErrorState(
                    x.ErrorCode.ToString(),
                    NewLineHelper.NormalizeNewLines(x.ErrorMessage.TrimEnd()))),
            ];

            return new ScenarioState(
                m_SettingService.ScenarioId,
                m_SettingService.ScenarioTitle,
                core.RequestedProjectStart,
                core.ProjectStart,
                core.DisplaySettingsViewModel.NonWorkingDayMode,
                core.ProjectFinishDays,
                core.ProjectFinishDate,
                core.HasCompilationErrors,
                errors,
                core.HasStaleOutputs,
                core.AutoCompile,
                core.IsProjectScenarioUpdated,
                core.RawActivities.Count,
                core.ResourceSettings.Resources.Count,
                core.WorkStreamSettings.WorkStreams.Count,
                core.HolidaySettings.Holidays.Count,
                core.Metrics);
        }

        private ActivityPage BuildActivityPage(ActivityQuery query)
        {
            int limit = Math.Clamp(query.Limit, 1, ActivityQuery.MaximumLimit);
            int offset = Math.Max(0, query.Offset);
            HashSet<int>? ids = query.Ids is null ? null : [.. query.Ids];

            List<ActivityState> matches =
            [
                .. m_CoreViewModel.RawActivities
                    .ToList()
                    .Select(ToActivityState)
                    .Where(x => ids is null || ids.Contains(x.Id))
                    .Where(x => !query.CriticalOnly || x.IsCritical)
                    .Where(x => query.WorkStreamId is not int workStreamId || x.TargetWorkStreams.Contains(workStreamId))
                    .OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.Id),
            ];

            return new ActivityPage(matches.Count, offset, [.. matches.Skip(offset).Take(limit)]);
        }

        // The activity as the panel shows it. The copy holds what the plan holds, taken under the lock of the activity, so
        // that a compile that publishes meanwhile cannot give half of one state and half of another. The effective
        // estimates and the dates are the activity's own, as the grid reads them.
        private static ActivityState ToActivityState(IManagedActivityViewModel activity)
        {
            DependentActivityModel copy = activity.DeepCopy();
            ActivityModel model = copy.Activity;

            return new ActivityState
            {
                Id = model.Id,
                Name = model.Name,
                Notes = model.Notes,
                DisplayOrder = model.DisplayOrder,
                Duration = model.Duration,
                OptimisticDuration = activity.OptimisticDuration,
                MostLikelyDuration = activity.MostLikelyDuration,
                PessimisticDuration = activity.PessimisticDuration,
                Dependencies = Sorted(copy.Dependencies),
                PlanningDependencies = Sorted(copy.PlanningDependencies),
                ResourceDependencies = Sorted(copy.ResourceDependencies),
                Successors = Sorted(copy.Successors),
                TargetResources = Sorted(model.TargetResources),
                TargetResourceOperator = model.TargetResourceOperator,
                TargetWorkStreams = Sorted(model.TargetWorkStreams),
                AllocatedToResources = Sorted(model.AllocatedToResources),
                EarliestStartTime = model.EarliestStartTime,
                LatestStartTime = model.LatestStartTime,
                EarliestFinishTime = model.EarliestFinishTime,
                LatestFinishTime = model.LatestFinishTime,
                FreeSlack = model.FreeSlack,
                TotalSlack = model.TotalSlack,
                IsCritical = model.IsCritical(),
                EarliestStartDate = activity.EarliestStartDateTimeOffset,
                LatestStartDate = activity.LatestStartDateTimeOffset,
                EarliestFinishDate = activity.EarliestFinishDateTimeOffset,
                LatestFinishDate = activity.LatestFinishDateTimeOffset,
                MinimumEarliestStartDate = activity.MinimumEarliestStartDateTime,
                MaximumLatestFinishDate = activity.MaximumLatestFinishDateTime,
                HasNoCost = model.HasNoCost,
                HasNoBilling = model.HasNoBilling,
                HasNoEffort = model.HasNoEffort,
                HasNoRisk = model.HasNoRisk,
                IsHiddenFromCharts = model.IsHiddenFromCharts,
            };
        }

        private static List<int> Sorted(IEnumerable<int> ids) => [.. ids.Order()];

        #endregion

        #region IDisposable Members

        public void Dispose()
        {
            m_Gate.Dispose();
        }

        #endregion
    }
}
