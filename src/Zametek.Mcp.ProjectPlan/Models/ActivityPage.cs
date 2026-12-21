namespace Zametek.Mcp.ProjectPlan
{
    // A page of the activities that match a query, and how many match in all.
    public record ActivityPage(
        int Total,
        int Offset,
        IReadOnlyList<ActivityState> Activities);
}
