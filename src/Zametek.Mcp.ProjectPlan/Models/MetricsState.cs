using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // The metrics of the scenario on show, as the Metrics panel shows them, and those of each resource.
    public record MetricsState(
        MetricsModel Project,
        IReadOnlyList<ResourceMetricsModel> Resources);
}
