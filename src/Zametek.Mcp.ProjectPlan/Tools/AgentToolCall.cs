using ModelContextProtocol;

namespace Zametek.Mcp.ProjectPlan
{
    // Turns a refusal of the manager or of a view model into an error that the agent reads. The SDK hides the message of
    // any other exception.
    internal static class AgentToolCall
    {
        public static async Task<T> RunAsync<T>(Func<Task<T>> call)
        {
            try
            {
                return await call();
            }
            catch (Exception ex) when (ex is AgentRuleException or InvalidOperationException or ArgumentException)
            {
                throw new McpException(ex.Message, ex);
            }
        }
    }
}
