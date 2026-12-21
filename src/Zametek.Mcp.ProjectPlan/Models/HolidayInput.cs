using System.ComponentModel;

namespace Zametek.Mcp.ProjectPlan
{
    // A holiday to add or change, by the rules of ResourceInput. A holiday is a day on which nobody works, for the whole
    // plan; a rule of recurrence repeats it (vacations of a team, a closure).
    public record HolidayInput
    {
        [Description("The id. Leave out to add a holiday with the next free id.")]
        public int? Id { get; init; }

        [Description("The name. A new holiday needs it.")]
        public string? Name { get; init; }

        [Description("Notes, as free text.")]
        public string? Notes { get; init; }

        [Description("The first day (YYYY-MM-DD). A new holiday needs it.")]
        public DateOnly? StartDate { get; init; }

        [Description("An iCalendar RRULE that repeats the day, for example FREQ=DAILY;COUNT=10 for ten days in a row, or FREQ=YEARLY for each year. Empty for one day.")]
        public string? RecurrencePattern { get; init; }
    }
}
