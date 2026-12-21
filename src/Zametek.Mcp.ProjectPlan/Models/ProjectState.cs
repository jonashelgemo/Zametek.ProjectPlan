namespace Zametek.Mcp.ProjectPlan
{
    // The project that is open in the desktop application, as an agent sees it.
    public record ProjectState(
        string Title,
        string Directory,
        // Whether the project has changes that nobody has saved. Only the user saves.
        bool HasUnsavedChanges,
        Guid LoadedScenarioId,
        IReadOnlyList<ScenarioNodeState> Scenarios);
}
