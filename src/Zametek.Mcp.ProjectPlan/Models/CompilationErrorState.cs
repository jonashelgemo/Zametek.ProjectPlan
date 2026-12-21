namespace Zametek.Mcp.ProjectPlan
{
    // One error of the compiler: its code (P0010 and so on) and its message, as the Output panel shows them.
    public record CompilationErrorState(
        string Code,
        string Message);
}
