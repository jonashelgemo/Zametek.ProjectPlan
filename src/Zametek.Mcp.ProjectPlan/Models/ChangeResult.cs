namespace Zametek.Mcp.ProjectPlan
{
    // What a change did: the ids that it added or changed, the finish before it, and the scenario after it (compiled, when
    // automatic compilation is on).
    public record ChangeResult(
        IReadOnlyList<int> Ids,
        int? PreviousFinishDays,
        ScenarioState Scenario);
}
