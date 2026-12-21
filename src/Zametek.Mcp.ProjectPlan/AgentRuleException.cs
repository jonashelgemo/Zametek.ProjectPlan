namespace Zametek.Mcp.ProjectPlan
{
    // A call that the rules of the agents do not allow, or with arguments that do not fit the plan. Nothing has changed.
    // The message is for the agent: it says what to do instead.
    public sealed class AgentRuleException(string message)
        : Exception(message);
}
