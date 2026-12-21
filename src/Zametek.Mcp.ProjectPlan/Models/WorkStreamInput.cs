using System.ComponentModel;

namespace Zametek.Mcp.ProjectPlan
{
    // A work stream to add or change, by the rules of ResourceInput.
    public record WorkStreamInput
    {
        [Description("The id. Leave out to add a work stream with the next free id.")]
        public int? Id { get; init; }

        [Description("The name. A new work stream needs it.")]
        public string? Name { get; init; }

        [Description("The work stream is a phase: indirect resources can work in it.")]
        public bool? IsPhase { get; init; }
    }
}
