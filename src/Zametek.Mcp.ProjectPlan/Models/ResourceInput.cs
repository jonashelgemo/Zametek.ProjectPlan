using System.ComponentModel;
using Zametek.Common.ProjectPlan;
using Zametek.Maths.Graphs;

namespace Zametek.Mcp.ProjectPlan
{
    // A resource to add or change. A resource with the id of a resource that exists changes it, and the members that are
    // left out (null) stay as they are. Any other resource is added, with the defaults of the panel.
    public record ResourceInput
    {
        [Description("The id. Leave out to add a resource with the next free id.")]
        public int? Id { get; init; }

        [Description("The name. A new resource needs it.")]
        public string? Name { get; init; }

        [Description("Notes, as free text.")]
        public string? Notes { get; init; }

        [Description("The resource works only on the activities that name it as a target.")]
        public bool? IsExplicitTarget { get; init; }

        [Description("The schedule does not use the resource.")]
        public bool? IsInactive { get; init; }

        [Description("How the resource takes the activities: Direct, Indirect or Other, as in the Resources panel.")]
        public ActivityAllocationType? ActivityAllocationType { get; init; }

        [Description("How the resource is allocated between activities: None, Direct or Indirect, as in the Resources panel.")]
        public InterActivityAllocationType? InterActivityAllocationType { get; init; }

        [Description("The cost of one day of work. A new resource takes the default unit cost.")]
        public double? UnitCost { get; init; }

        [Description("The billing of one day of work. A new resource takes the default unit billing.")]
        public double? UnitBilling { get; init; }

        [Description("A cost that does not depend on the days of work.")]
        public double? FixedCost { get; init; }

        [Description("A billing that does not depend on the days of work.")]
        public double? FixedBilling { get; init; }

        [Description("The order in which the schedule allocates the resources (lower first).")]
        public int? AllocationOrder { get; init; }

        [Description("The ids of the work streams that are phases in which an indirect resource works.")]
        public List<int>? InterActivityPhases { get; init; }
    }
}
