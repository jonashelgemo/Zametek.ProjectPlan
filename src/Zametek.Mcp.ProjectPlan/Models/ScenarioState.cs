using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // The scenario on show. ProjectStart is day 0 of the schedule: the first working day on RequestedProjectStart or after
    // it. The finish is in days from day 0, and as a date. A plan that did not compile has its errors here, and its
    // outputs are those of its last compile that worked. HasStaleOutputs says that the plan changed after its outputs. The
    // calendar says which days are not working days: none, the weekends, or the holidays (CustomCalendar).
    public record ScenarioState(
        Guid Id,
        string Name,
        DateTimeOffset RequestedProjectStart,
        DateTimeOffset ProjectStart,
        NonWorkingDayMode Calendar,
        int? FinishDays,
        DateOnly? FinishDate,
        bool HasCompilationErrors,
        IReadOnlyList<CompilationErrorState> CompilationErrors,
        bool HasStaleOutputs,
        bool AutoCompile,
        bool HasUnsavedChanges,
        int ActivityCount,
        int ResourceCount,
        int WorkStreamCount,
        int HolidayCount,
        MetricsModel Metrics);
}
