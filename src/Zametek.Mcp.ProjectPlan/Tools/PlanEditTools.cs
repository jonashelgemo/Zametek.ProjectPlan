using ModelContextProtocol.Server;
using System.ComponentModel;
using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // The tools that change the scenario on show. Agents may change it only when it allows agents (isAgentEditable in
    // get_project); otherwise call branch_scenario first. Each change checks all of its input before it changes anything,
    // compiles the plan when automatic compilation is on, and answers with the ids, the finish before the change and the
    // scenario after it.
    [McpServerToolType]
    public sealed class PlanEditTools
    {
        private readonly IPlanAgentManager m_Manager;

        public PlanEditTools(IPlanAgentManager manager)
        {
            ArgumentNullException.ThrowIfNull(manager);
            m_Manager = manager;
        }

        [McpServerTool(Name = "add_activities", Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Adds activities, at the end of the plan. Give the ids yourself so that the activities of one call can depend on each other. Each needs a duration; the dependencies may name activities of the plan or of this call.")]
        public Task<ChangeResult> AddActivitiesAsync(
            [Description("The activities to add.")] List<ActivityInput> activities,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.AddActivitiesAsync(activities, cancellationToken));

        [McpServerTool(Name = "update_activities", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Changes activities. Each needs its id; only the members that are given change, and a list replaces the list that the activity had (for example all of its dependencies).")]
        public Task<ChangeResult> UpdateActivitiesAsync(
            [Description("The changes, one for each activity.")] List<ActivityInput> activities,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.UpdateActivitiesAsync(activities, cancellationToken));

        [McpServerTool(Name = "remove_activities", Destructive = true, Idempotent = false, OpenWorld = false)]
        [Description("Removes activities, and takes them out of the dependencies of the others.")]
        public Task<ChangeResult> RemoveActivitiesAsync(
            [Description("The ids of the activities.")] int[] ids,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RemoveActivitiesAsync(ids, cancellationToken));

        [McpServerTool(Name = "add_milestone", Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Adds a milestone (an activity of 0 days) after the given activities, and moves the activities that depended on them to depend on the milestone. The plan must compile.")]
        public Task<ChangeResult> AddMilestoneAsync(
            [Description("The ids of the activities that the milestone follows.")] int[] ids,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.AddMilestoneAsync(ids, cancellationToken));

        [McpServerTool(Name = "save_resources", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Adds or changes resources (people and other resources). A resource with the id of one that exists changes it; any other is added.")]
        public Task<ChangeResult> SaveResourcesAsync(
            [Description("The resources.")] List<ResourceInput> resources,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SaveResourcesAsync(resources, cancellationToken));

        [McpServerTool(Name = "remove_resources", Destructive = true, Idempotent = false, OpenWorld = false)]
        [Description("Removes resources, and takes them out of the targets of the activities.")]
        public Task<ChangeResult> RemoveResourcesAsync(
            [Description("The ids of the resources.")] int[] ids,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RemoveResourcesAsync(ids, cancellationToken));

        [McpServerTool(Name = "set_resource_defaults", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets the default unit cost and billing (for new resources, and for work that no resource covers), and whether the schedule ignores the resources.")]
        public Task<ChangeResult> SetResourceDefaultsAsync(
            [Description("The default cost of one day of work.")] double? defaultUnitCost = null,
            [Description("The default billing of one day of work.")] double? defaultUnitBilling = null,
            [Description("True: the schedule ignores the resources.")] bool? areDisabled = null,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SetResourceDefaultsAsync(defaultUnitCost, defaultUnitBilling, areDisabled, cancellationToken));

        [McpServerTool(Name = "save_work_streams", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Adds or changes work streams, by the rules of save_resources. A work stream that is a phase can be a phase of indirect resources.")]
        public Task<ChangeResult> SaveWorkStreamsAsync(
            [Description("The work streams.")] List<WorkStreamInput> workStreams,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SaveWorkStreamsAsync(workStreams, cancellationToken));

        [McpServerTool(Name = "remove_work_streams", Destructive = true, Idempotent = false, OpenWorld = false)]
        [Description("Removes work streams, and takes them out of the activities and the phases of the resources.")]
        public Task<ChangeResult> RemoveWorkStreamsAsync(
            [Description("The ids of the work streams.")] int[] ids,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RemoveWorkStreamsAsync(ids, cancellationToken));

        [McpServerTool(Name = "save_holidays", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Adds or changes holidays, by the rules of save_resources. A holiday is a day on which nobody works, for the whole plan; its rule can repeat it, for example a closure of two weeks. Holidays count only when the calendar is CustomCalendar (set_calendar). The plan has no time off for one person.")]
        public Task<ChangeResult> SaveHolidaysAsync(
            [Description("The holidays.")] List<HolidayInput> holidays,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SaveHolidaysAsync(holidays, cancellationToken));

        [McpServerTool(Name = "remove_holidays", Destructive = true, Idempotent = false, OpenWorld = false)]
        [Description("Removes holidays.")]
        public Task<ChangeResult> RemoveHolidaysAsync(
            [Description("The ids of the holidays.")] int[] ids,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RemoveHolidaysAsync(ids, cancellationToken));

        [McpServerTool(Name = "set_project_start", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets the start of the project. Day 0 of the schedule is the first working day on it or after it.")]
        public Task<ChangeResult> SetProjectStartAsync(
            [Description("The start (YYYY-MM-DD).")] DateOnly projectStart,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SetProjectStartAsync(projectStart, cancellationToken));

        [McpServerTool(Name = "set_calendar", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets which days are not working days. None: every day is a working day. Weekends: Saturday and Sunday are not, and the holidays have no effect. CustomCalendar: only the holidays are not working days, so add a weekly holiday FREQ=WEEKLY;BYDAY=SA,SU for the weekends.")]
        public Task<ChangeResult> SetCalendarAsync(
            [Description("None, Weekends or CustomCalendar.")] NonWorkingDayMode calendar,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SetCalendarAsync(calendar, cancellationToken));

        [McpServerTool(Name = "compile", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Compiles the scenario on show: the schedule, the resources and the metrics. The changes compile by themselves when automatic compilation is on; call this when it is off.")]
        public Task<ChangeResult> CompileAsync(CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.CompileAsync(cancellationToken));

        [McpServerTool(Name = "set_simulation_settings", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Sets the settings of the Monte Carlo simulation of the scenario on show. Read them with get_simulation, change the members, and give them all back.")]
        public Task<SimulationState> SetSimulationSettingsAsync(
            [Description("All the settings, as get_simulation gives them.")] SimulationSettingsModel settings,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.SetSimulationSettingsAsync(settings, cancellationToken));

        [McpServerTool(Name = "run_simulation", Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Runs the Monte Carlo simulation of the scenario on show, and answers with its result: percentiles of the finish, the chance of meeting the target, and the criticality of the activities. It can take some seconds.")]
        public Task<SimulationState> RunSimulationAsync(CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RunSimulationAsync(cancellationToken));
    }
}
