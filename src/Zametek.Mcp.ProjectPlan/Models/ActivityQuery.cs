namespace Zametek.Mcp.ProjectPlan
{
    // Which activities to list. Each filter that is set must match. Offset and Limit take a page of what matches, in the
    // order of the plan.
    public record ActivityQuery
    {
        public const int DefaultLimit = 200;

        public const int MaximumLimit = 1000;

        public IReadOnlyCollection<int>? Ids { get; init; }

        public bool CriticalOnly { get; init; }

        public int? WorkStreamId { get; init; }

        public int Offset { get; init; }

        public int Limit { get; init; } = DefaultLimit;
    }
}
