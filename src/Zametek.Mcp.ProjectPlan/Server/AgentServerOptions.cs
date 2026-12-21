using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zametek.Common.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // What each connection's MCP server serves: its name and version, what it tells an agent before the agent asks, and
    // its tools. Each connection gets a server of its own, and they all share the one manager.
    public static class AgentServerOptions
    {
        public const string ServerName = @"projectplan";

        // What an agent reads first, so that it knows how the plan is shaped before it calls a tool.
        public const string Instructions =
            @"These tools work with the project plan that is open in the Zametek ProjectPlan.NET desktop application. "
            + @"The user sees each change in the window at once. A project has scenarios, which are options of the same plan; "
            + @"one of them is on show, and the tools read and change that one. Call get_project first. "
            + @"Durations are in working days. Times of the schedule are days from day 0, the first working day of the plan. "
            + @"An activity's dependencies are the ids of the activities that must finish before it starts. "
            + @"Agents change only a scenario that allows it (isAgentEditable). Before a big change, or to try an option, "
            + @"call branch_scenario: it copies the scenario on show into one that agents may change. new_project starts an "
            + @"empty plan when the open one has no unsaved changes. Nothing is saved until the user saves. "
            + @"To plan from a software architecture (for example an IDesign design from Napkin), the method of IDesign is "
            + @"usual: one activity for each component (client, manager, engine, resource access, resource, utility), and a "
            + @"component depends on the components that it calls or uses; add the activities that are not code, such as "
            + @"requirements, architecture, project design, test plan, test harness, system test and release; give each "
            + @"activity its estimates, its work stream and its resources; add them all in one add_activities call, with the "
            + @"ids that you choose. Then read the critical path (list_activities with criticalOnly) and the metrics, and try "
            + @"options in branches.";

        // The JSON of the answers: camelCase, enums by name, and text as it is.
        public static JsonSerializerOptions JsonOptions { get; } = CreateJsonOptions();

        // The options of one server, with the tools of the given objects: each public method of theirs that has
        // McpServerTool is a tool.
        public static McpServerOptions Create(params object[] toolTargets)
        {
            ArgumentNullException.ThrowIfNull(toolTargets);

            var tools = new McpServerPrimitiveCollection<McpServerTool>();

            foreach (object target in toolTargets)
            {
                foreach (MethodInfo method in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (method.GetCustomAttribute<McpServerToolAttribute>() is null)
                    {
                        continue;
                    }

                    tools.Add(McpServerTool.Create(method, target, new McpServerToolCreateOptions
                    {
                        SerializerOptions = JsonOptions,
                    }));
                }
            }

            return new McpServerOptions
            {
                ServerInfo = new Implementation
                {
                    Name = ServerName,
                    Title = @"ProjectPlan.NET",
                    Version = AppVersion.Text,
                },
                ServerInstructions = Instructions,
                ToolCollection = tools,
            };
        }

        private static JsonSerializerOptions CreateJsonOptions()
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };

            options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true));
            options.MakeReadOnly(populateMissingResolver: true);
            return options;
        }
    }
}
