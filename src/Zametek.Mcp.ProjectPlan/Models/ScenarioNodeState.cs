namespace Zametek.Mcp.ProjectPlan
{
    // A node of the tree of the scenarios: a scenario, or a folder that holds scenarios. The path is the names of the
    // folders above it and its own name, with " > " between them, as the scenario chart names a scenario. Agents may change
    // only a scenario that is agent-editable.
    public record ScenarioNodeState(
        Guid Id,
        Guid ParentId,
        string Name,
        string Path,
        bool IsFolder,
        bool IsTracked,
        bool IsAgentEditable,
        bool IsLoaded,
        IReadOnlyList<string> Tags,
        DateTimeOffset CreatedOn,
        DateTimeOffset ModifiedOn);
}
