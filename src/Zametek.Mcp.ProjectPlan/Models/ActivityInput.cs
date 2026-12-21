using System.ComponentModel;
using Zametek.Maths.Graphs;

namespace Zametek.Mcp.ProjectPlan
{
    // An activity to add, or the members of an activity to change. A member that is left out (null) is not changed, and a
    // new activity takes the default of the panel for it. A list replaces the list that the activity had.
    public record ActivityInput
    {
        [Description("The id of the activity. To add: leave out for the next free id, or give a new id so that other activities of the same call can depend on it. To change: the id of the activity.")]
        public int? Id { get; init; }

        [Description("The name.")]
        public string? Name { get; init; }

        [Description("Notes, as free text.")]
        public string? Notes { get; init; }

        [Description("The most likely duration in working days. A new activity needs it. 0 makes a milestone.")]
        public int? Duration { get; init; }

        [Description("The optimistic duration in working days (0 <= optimistic <= duration). Leave out to follow the most likely duration.")]
        public int? OptimisticDuration { get; init; }

        [Description("The pessimistic duration in working days (duration <= pessimistic). Leave out to follow the most likely duration.")]
        public int? PessimisticDuration { get; init; }

        [Description("The ids of the activities that must finish before this one starts.")]
        public List<int>? Dependencies { get; init; }

        [Description("Planning dependencies: ids of activities that must finish first, which the schedule keeps but the arrow graph does not show as logic.")]
        public List<int>? PlanningDependencies { get; init; }

        [Description("The ids of the resources that may do the activity. Empty means any resource that is not an explicit target.")]
        public List<int>? TargetResources { get; init; }

        [Description("How the target resources combine: AND, OR or ACTIVE, as in the Activities panel. AND when left out.")]
        public LogicalOperator? TargetResourceOperator { get; init; }

        [Description("The ids of the work streams of the activity.")]
        public List<int>? TargetWorkStreams { get; init; }

        [Description("The activity starts on this date or later (YYYY-MM-DD).")]
        public DateOnly? MinimumEarliestStartDate { get; init; }

        [Description("The activity should finish on this date or earlier (YYYY-MM-DD).")]
        public DateOnly? MaximumLatestFinishDate { get; init; }

        [Description("True removes both dates above from the activity.")]
        public bool? ClearDateConstraints { get; init; }

        [Description("The activity costs nothing.")]
        public bool? HasNoCost { get; init; }

        [Description("The activity is not billed.")]
        public bool? HasNoBilling { get; init; }

        [Description("The activity adds no effort.")]
        public bool? HasNoEffort { get; init; }

        [Description("The activity adds no risk to the risk metrics.")]
        public bool? HasNoRisk { get; init; }
    }
}
