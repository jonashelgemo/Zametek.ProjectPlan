using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Zametek.Mcp.ProjectPlan
{
    // The tools that make, show and name scenarios. A scenario is an option of the plan. Agents change only the scenarios
    // that allow it, and branch_scenario makes one.
    [McpServerToolType]
    public sealed class PlanScenarioTools
    {
        private readonly IPlanAgentManager m_Manager;

        public PlanScenarioTools(IPlanAgentManager manager)
        {
            ArgumentNullException.ThrowIfNull(manager);
            m_Manager = manager;
        }

        [McpServerTool(Name = "new_project", Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Starts a new, empty project in the window, in the place of the open one. Only when the open project has no unsaved changes; otherwise ask the user to save or close it. Agents may change the base scenario of the new project. The user saves it.")]
        public Task<ProjectState> NewProjectAsync(
            [Description("The name of the base scenario. Leave out for the default name.")] string? scenarioName = null,
            [Description("The start of the project (YYYY-MM-DD). Leave out for today.")] DateOnly? projectStart = null,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.NewProjectAsync(scenarioName, projectStart, cancellationToken));

        [McpServerTool(Name = "branch_scenario", Destructive = false, Idempotent = false, OpenWorld = false)]
        [Description("Copies the scenario on show, with its edits, into a new scenario next to it, which agents may change, and shows it. Use it before a big change, and to try an option. The copy gets the tag 'agent'.")]
        public Task<ProjectState> BranchScenarioAsync(
            [Description("The name of the new scenario. A number is added when the name is taken.")] string name,
            [Description("More tags for the new scenario.")] string[]? tags = null,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.BranchScenarioAsync(name, tags, cancellationToken));

        [McpServerTool(Name = "load_scenario", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Shows another scenario in the window. The tools then read and change that one. The scenario on show keeps its edits.")]
        public Task<ScenarioState> LoadScenarioAsync(
            [Description("The id of the scenario, from get_project.")] Guid scenarioId,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.LoadScenarioAsync(scenarioId, cancellationToken));

        [McpServerTool(Name = "rename_scenario", Destructive = false, Idempotent = true, OpenWorld = false)]
        [Description("Renames a scenario that agents may change.")]
        public Task<ProjectState> RenameScenarioAsync(
            [Description("The id of the scenario, from get_project.")] Guid scenarioId,
            [Description("The new name. No other scenario in the same folder may have it.")] string name,
            CancellationToken cancellationToken = default) =>
            AgentToolCall.RunAsync(() => m_Manager.RenameScenarioAsync(scenarioId, name, cancellationToken));
    }
}
