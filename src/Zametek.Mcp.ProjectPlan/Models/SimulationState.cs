using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // The settings of the schedule simulation of the scenario on show, and what its last run found, or null when it has
    // not run.
    public record SimulationState(
        SimulationSettingsModel Settings,
        SimulationSummaryModel? Result);
}
