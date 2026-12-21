using Zametek.Maths.Graphs;

namespace Zametek.Mcp.ProjectPlan
{
    // An activity as the Activities panel shows it. The durations are in working days. Duration is the one that the
    // schedule uses: the PERT expected duration of the three estimates, rounded to a whole day. The times of the schedule
    // are days from day 0 of the project, and the dates are the same times in the calendar of the plan. They are null
    // until the plan compiles. A critical activity has no total slack.
    public record ActivityState
    {
        public int Id { get; init; }

        public string Name { get; init; } = string.Empty;

        public string Notes { get; init; } = string.Empty;

        public int DisplayOrder { get; init; }

        public int Duration { get; init; }

        public int OptimisticDuration { get; init; }

        public int MostLikelyDuration { get; init; }

        public int PessimisticDuration { get; init; }

        public IReadOnlyList<int> Dependencies { get; init; } = [];

        public IReadOnlyList<int> PlanningDependencies { get; init; } = [];

        // The dependencies that the scheduling of the resources added. They are not the user's, and a compile makes them
        // again.
        public IReadOnlyList<int> ResourceDependencies { get; init; } = [];

        public IReadOnlyList<int> Successors { get; init; } = [];

        public IReadOnlyList<int> TargetResources { get; init; } = [];

        public LogicalOperator TargetResourceOperator { get; init; }

        public IReadOnlyList<int> TargetWorkStreams { get; init; } = [];

        public IReadOnlyList<int> AllocatedToResources { get; init; } = [];

        public int? EarliestStartTime { get; init; }

        public int? LatestStartTime { get; init; }

        public int? EarliestFinishTime { get; init; }

        public int? LatestFinishTime { get; init; }

        public int? FreeSlack { get; init; }

        public int? TotalSlack { get; init; }

        public bool IsCritical { get; init; }

        public DateTimeOffset? EarliestStartDate { get; init; }

        public DateTimeOffset? LatestStartDate { get; init; }

        public DateTimeOffset? EarliestFinishDate { get; init; }

        public DateTimeOffset? LatestFinishDate { get; init; }

        // The constraints of the user: the activity starts on this date or later, and finishes on this date or earlier.
        public DateTime? MinimumEarliestStartDate { get; init; }

        public DateTime? MaximumLatestFinishDate { get; init; }

        public bool HasNoCost { get; init; }

        public bool HasNoBilling { get; init; }

        public bool HasNoEffort { get; init; }

        public bool HasNoRisk { get; init; }

        public bool IsHiddenFromCharts { get; init; }
    }
}
