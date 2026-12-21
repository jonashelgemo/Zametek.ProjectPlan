namespace Zametek.Common.ProjectPlan
{
    [Serializable]
    public record ProjectScenarioNodeModel
    {
        public Guid Id { get; init; }

        public Guid ParentId { get; init; }

        public ProjectScenarioNodeType NodeType { get; init; }

        public string Name { get; init; } = string.Empty;

        public DateTimeOffset CreatedOn { get; init; }

        public DateTimeOffset ModifiedOn { get; init; }

        public bool IsTracked { get; init; }

        // Agents may change the scenario through the MCP server (docs/MCP-PLAN.md). Only the user turns it on or off; a
        // scenario that an agent makes starts with it on.
        public bool IsAgentEditable { get; init; }
    }
}