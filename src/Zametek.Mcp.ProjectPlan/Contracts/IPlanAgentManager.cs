using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // What an agent can do with the plan that is open in the desktop application. The tools of the MCP server call this,
    // and nothing else: it holds the rules of the work, and it calls the view models exactly as the panels of the
    // desktop do. It never reads or writes a file.
    //
    // The calls run one at a time. A second call waits for the first, so that the changes of two agents do not mix.
    public interface IPlanAgentManager
    {
        // The project: its title, whether it has changes that are not saved, and the tree of its scenarios.
        Task<ProjectState> GetProjectAsync(CancellationToken cancellationToken = default);

        // The scenario on show: its start and finish, whether it compiled, and its main metrics.
        Task<ScenarioState> GetScenarioAsync(CancellationToken cancellationToken = default);

        // The activities of the scenario on show, in the order of the plan, a page at a time.
        Task<ActivityPage> ListActivitiesAsync(ActivityQuery query, CancellationToken cancellationToken = default);

        Task<ResourceSettingsModel> GetResourcesAsync(CancellationToken cancellationToken = default);

        Task<WorkStreamSettingsModel> GetWorkStreamsAsync(CancellationToken cancellationToken = default);

        Task<HolidaySettingsModel> GetHolidaysAsync(CancellationToken cancellationToken = default);

        // The metrics of the scenario on show, and of each of its resources.
        Task<MetricsState> GetMetricsAsync(CancellationToken cancellationToken = default);

        // The settings of the schedule simulation of the scenario on show, and its last result, if it has one.
        Task<SimulationState> GetSimulationAsync(CancellationToken cancellationToken = default);

        // The scenarios. A call that breaks a rule throws an AgentRuleException, and changes nothing.

        // An empty project in the place of the open one, only when the open one has no unsaved changes. Agents may change
        // its base scenario.
        Task<ProjectState> NewProjectAsync(string? scenarioName, DateOnly? projectStart, CancellationToken cancellationToken = default);

        // A copy of the scenario on show, with the label "agent" and the labels given, which agents may change. It is shown.
        Task<ProjectState> BranchScenarioAsync(string name, IReadOnlyList<string>? labels, CancellationToken cancellationToken = default);

        Task<ScenarioState> LoadScenarioAsync(Guid scenarioId, CancellationToken cancellationToken = default);

        // Only a scenario that agents may change.
        Task<ProjectState> RenameScenarioAsync(Guid scenarioId, string name, CancellationToken cancellationToken = default);

        // The changes. Each one changes the scenario on show, which agents must be allowed to change, and then compiles it
        // as the panels do.

        Task<ChangeResult> AddActivitiesAsync(IReadOnlyList<ActivityInput> activities, CancellationToken cancellationToken = default);

        Task<ChangeResult> UpdateActivitiesAsync(IReadOnlyList<ActivityInput> activities, CancellationToken cancellationToken = default);

        Task<ChangeResult> RemoveActivitiesAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken = default);

        Task<ChangeResult> AddMilestoneAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken = default);

        Task<ChangeResult> SaveResourcesAsync(IReadOnlyList<ResourceInput> resources, CancellationToken cancellationToken = default);

        Task<ChangeResult> RemoveResourcesAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken = default);

        Task<ChangeResult> SetResourceDefaultsAsync(double? defaultUnitCost, double? defaultUnitBilling, bool? areDisabled, CancellationToken cancellationToken = default);

        Task<ChangeResult> SaveWorkStreamsAsync(IReadOnlyList<WorkStreamInput> workStreams, CancellationToken cancellationToken = default);

        Task<ChangeResult> RemoveWorkStreamsAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken = default);

        Task<ChangeResult> SaveHolidaysAsync(IReadOnlyList<HolidayInput> holidays, CancellationToken cancellationToken = default);

        Task<ChangeResult> RemoveHolidaysAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken = default);

        Task<ChangeResult> SetProjectStartAsync(DateOnly projectStart, CancellationToken cancellationToken = default);

        // Which days are not working days: none, the weekends, or the holidays of the scenario (CustomCalendar).
        Task<ChangeResult> SetCalendarAsync(NonWorkingDayMode calendar, CancellationToken cancellationToken = default);

        // Compiles the scenario on show, also when automatic compilation is off. It changes no input, and so it needs no
        // permission.
        Task<ChangeResult> CompileAsync(CancellationToken cancellationToken = default);

        Task<SimulationState> SetSimulationSettingsAsync(SimulationSettingsModel settings, CancellationToken cancellationToken = default);

        // Runs the simulation and waits for its result.
        Task<SimulationState> RunSimulationAsync(CancellationToken cancellationToken = default);
    }
}
