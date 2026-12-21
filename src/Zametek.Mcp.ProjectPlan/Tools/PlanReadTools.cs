using ModelContextProtocol.Server;
using System.ComponentModel;
using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // The tools that read the open plan. They change nothing, and they read any scenario that is on show. Each one checks
    // its arguments, calls the manager, and gives back what the manager gives, as JSON.
    [McpServerToolType]
    public sealed class PlanReadTools
    {
        #region Fields

        private readonly IPlanAgentManager m_Manager;

        #endregion

        #region Ctors

        public PlanReadTools(IPlanAgentManager manager)
        {
            ArgumentNullException.ThrowIfNull(manager);
            m_Manager = manager;
        }

        #endregion

        #region Tools

        [McpServerTool(Name = "get_project", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The project open in the desktop application: its title, whether it has unsaved changes, the id of the scenario on show, and the tree of its scenarios (each with its id, name, path, tags, and whether it is tracked or on show). Start here.")]
        public Task<ProjectState> GetProjectAsync(CancellationToken cancellationToken) =>
            m_Manager.GetProjectAsync(cancellationToken);

        [McpServerTool(Name = "get_scenario", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The scenario on show: its requested start, day 0 of the schedule, the finish (in working days from day 0 and as a date), the compilation errors if it did not compile, whether the outputs are stale, the counts of activities, resources, work streams and holidays, and the main metrics.")]
        public Task<ScenarioState> GetScenarioAsync(CancellationToken cancellationToken) =>
            m_Manager.GetScenarioAsync(cancellationToken);

        [McpServerTool(Name = "list_activities", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The activities of the scenario on show, in the order of the plan, a page at a time. Each has its three estimates (optimistic, most likely, pessimistic) and the duration the schedule uses, its dependencies and planning dependencies, the dependencies the resource scheduling added, its successors, target resources and work streams, the schedule (earliest and latest start and finish in days from day 0, and as dates), its slack, and whether it is critical. Durations are in working days.")]
        public Task<ActivityPage> ListActivitiesAsync(
            [Description("Only these activity ids. Leave out for all.")] int[]? ids = null,
            [Description("Only the critical activities (no total slack).")] bool criticalOnly = false,
            [Description("Only the activities that target this work stream id.")] int? workStreamId = null,
            [Description("How many matching activities to skip, for the next page.")] int offset = 0,
            [Description("How many activities to give at most (1 to 1000, 200 when left out).")] int? limit = null,
            CancellationToken cancellationToken = default)
        {
            var query = new ActivityQuery
            {
                Ids = ids,
                CriticalOnly = criticalOnly,
                WorkStreamId = workStreamId,
                Offset = offset,
                Limit = limit ?? ActivityQuery.DefaultLimit,
            };

            return m_Manager.ListActivitiesAsync(query, cancellationToken);
        }

        [McpServerTool(Name = "list_resources", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The resources (people and other resources) of the scenario on show, with their costs, billings, allocation rules and phases, and the default unit cost and billing. AreDisabled says that the schedule ignores the resources.")]
        public Task<ResourceSettingsModel> ListResourcesAsync(CancellationToken cancellationToken) =>
            m_Manager.GetResourcesAsync(cancellationToken);

        [McpServerTool(Name = "list_work_streams", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The work streams of the scenario on show. A work stream that is a phase is also a phase of the resources.")]
        public Task<WorkStreamSettingsModel> ListWorkStreamsAsync(CancellationToken cancellationToken) =>
            m_Manager.GetWorkStreamsAsync(cancellationToken);

        [McpServerTool(Name = "list_holidays", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The holidays of the scenario on show: days on which nobody works, for the whole plan. Each has a start date and an optional recurrence rule (iCalendar RRULE).")]
        public Task<HolidaySettingsModel> ListHolidaysAsync(CancellationToken cancellationToken) =>
            m_Manager.GetHolidaysAsync(cancellationToken);

        [McpServerTool(Name = "get_metrics", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The metrics of the scenario on show, as the Metrics panel shows them (risk, cost, billing, margin, effort, network and headcount), and the metrics of each resource.")]
        public Task<MetricsState> GetMetricsAsync(CancellationToken cancellationToken) =>
            m_Manager.GetMetricsAsync(cancellationToken);

        [McpServerTool(Name = "get_simulation", ReadOnly = true, Idempotent = true, OpenWorld = false)]
        [Description("The settings of the Monte Carlo schedule simulation of the scenario on show, and the result of its last run (percentiles of the finish, the chance of meeting the target, the critical paths and the criticality of the activities), or null when it has not run.")]
        public Task<SimulationState> GetSimulationAsync(CancellationToken cancellationToken) =>
            m_Manager.GetSimulationAsync(cancellationToken);

        #endregion
    }
}
