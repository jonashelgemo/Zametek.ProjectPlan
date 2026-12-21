using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Zametek.Mcp.ProjectPlan.Tests
{
    public class AgentSocketHostTests
    {
        private static readonly string[] s_ReadTools =
        [
            @"get_project",
            @"get_scenario",
            @"list_activities",
            @"list_resources",
            @"list_work_streams",
            @"list_holidays",
            @"get_metrics",
            @"get_simulation",
        ];

        private static readonly string[] s_ChangeTools =
        [
            @"new_project",
            @"branch_scenario",
            @"load_scenario",
            @"rename_scenario",
            @"add_activities",
            @"update_activities",
            @"remove_activities",
            @"add_milestone",
            @"save_resources",
            @"remove_resources",
            @"set_resource_defaults",
            @"save_work_streams",
            @"remove_work_streams",
            @"save_holidays",
            @"remove_holidays",
            @"set_project_start",
            @"set_calendar",
            @"compile",
            @"set_simulation_settings",
            @"run_simulation",
        ];

        [Fact]
        public async Task AnAgentOnTheSocketReadsTheOpenPlan()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.Sample);
            string socketPath = SocketPaths.Create();
            await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await host.StartAsync()).ShouldBeTrue();
            await using JsonRpcLineClient client = await ConnectAsync(socketPath);

            JsonElement initialized = await client.InitializeAsync();
            initialized.GetProperty(@"serverInfo").GetProperty(@"name").GetString().ShouldBe(AgentServerOptions.ServerName);
            initialized.GetProperty(@"instructions").GetString().ShouldBe(AgentServerOptions.Instructions);

            JsonElement tools = await client.RequestAsync(@"tools/list");
            List<string> names = [.. tools.GetProperty(@"tools").EnumerateArray().Select(x => x.GetProperty(@"name").GetString()!)];
            names.ShouldBe([.. s_ReadTools, .. s_ChangeTools], ignoreOrder: true);
            List<string> readOnly =
            [
                .. tools.GetProperty(@"tools").EnumerateArray()
                    .Where(x => x.GetProperty(@"annotations").TryGetProperty(@"readOnlyHint", out JsonElement hint) && hint.GetBoolean())
                    .Select(x => x.GetProperty(@"name").GetString()!),
            ];
            readOnly.ShouldBe(s_ReadTools, ignoreOrder: true);

            (JsonElement scenario, bool scenarioFailed) = await client.CallToolAsync(@"get_scenario");
            scenarioFailed.ShouldBeFalse();
            scenario.GetProperty(@"activityCount").GetInt32().ShouldBe(46);

            (JsonElement page, bool pageFailed) = await client.CallToolAsync(@"list_activities", new JsonObject
            {
                [@"ids"] = new JsonArray(1, 2),
            });
            pageFailed.ShouldBeFalse();
            page.GetProperty(@"total").GetInt32().ShouldBe(2);
            page.GetProperty(@"activities")[0].GetProperty(@"targetResourceOperator").GetString().ShouldNotBeNullOrEmpty();
        }

        [Fact]
        public async Task AnAgentThatChangesAScenarioOfTheUserIsToldToBranch()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();
            await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await host.StartAsync()).ShouldBeTrue();
            await using JsonRpcLineClient client = await ConnectAsync(socketPath);
            await client.InitializeAsync();

            JsonObject newActivity() => new()
            {
                [@"activities"] = new JsonArray(new JsonObject { [@"id"] = 10, [@"name"] = @"Build", [@"duration"] = 3, [@"dependencies"] = new JsonArray(1) }),
            };

            (JsonElement refused, bool refusedFailed) = await client.CallToolAsync(@"add_activities", newActivity());
            refusedFailed.ShouldBeTrue();
            refused.GetString().ShouldContain(@"branch_scenario");

            (JsonElement branched, bool branchFailed) = await client.CallToolAsync(@"branch_scenario", new JsonObject { [@"name"] = @"Faster" });
            branchFailed.ShouldBeFalse();
            branched.GetProperty(@"scenarios").EnumerateArray()
                .Single(x => x.GetProperty(@"isLoaded").GetBoolean())
                .GetProperty(@"isAgentEditable").GetBoolean().ShouldBeTrue();

            (JsonElement added, bool addFailed) = await client.CallToolAsync(@"add_activities", newActivity());
            addFailed.ShouldBeFalse();
            added.GetProperty(@"ids")[0].GetInt32().ShouldBe(10);
            added.GetProperty(@"previousFinishDays").GetInt32().ShouldBe(5);
            added.GetProperty(@"scenario").GetProperty(@"finishDays").GetInt32().ShouldBe(8);
        }

        [Fact]
        public async Task OnlyTheUserCanConnectToTheSocket()
        {
            // Windows keeps the access of a socket in its access list, not in a mode.
            if (OperatingSystem.IsWindows())
            {
                return;
            }

            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();
            await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await host.StartAsync()).ShouldBeTrue();

            File.GetUnixFileMode(socketPath).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        [Fact]
        public async Task AStopRemovesTheSocket_AndAStartListensAgain()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();
            await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await host.StartAsync()).ShouldBeTrue();
            await host.StopAsync();

            host.IsListening.ShouldBeFalse();
            File.Exists(socketPath).ShouldBeFalse();

            await host.SetListeningAsync(true);
            host.IsListening.ShouldBeTrue();
            await using JsonRpcLineClient client = await ConnectAsync(socketPath);
            await client.InitializeAsync();
        }

        [Fact]
        public async Task ASecondHostLeavesTheAgentsToTheFirst()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();
            await using var first = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);
            await using var second = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await first.StartAsync()).ShouldBeTrue();
            (await second.StartAsync()).ShouldBeFalse();

            second.IsListening.ShouldBeFalse();
            await using JsonRpcLineClient client = await ConnectAsync(socketPath);
            await client.InitializeAsync();
        }

        [Fact]
        public async Task ASocketThatAKilledApplicationLeftIsRemoved()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();

            SocketPaths.LeaveStale(socketPath);
            File.Exists(socketPath).ShouldBeTrue();
            await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

            (await host.StartAsync()).ShouldBeTrue();
        }

        [Fact]
        public async Task AFileThatIsNotASocketIsLeftAlone()
        {
            await using OpenPlan plan = await OpenPlan.OpenAsync(OpenPlan.TwoScenarios);
            string socketPath = SocketPaths.Create();
            await File.WriteAllTextAsync(socketPath, @"not a socket");

            try
            {
                await using var host = new AgentSocketHost(socketPath, plan.Manager, NullLoggerFactory.Instance);

                (await host.StartAsync()).ShouldBeFalse();
                (await File.ReadAllTextAsync(socketPath)).ShouldBe(@"not a socket");
            }
            finally
            {
                SocketPaths.Remove(socketPath);
            }
        }

        private static async Task<JsonRpcLineClient> ConnectAsync(string socketPath)
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath));
            return new JsonRpcLineClient(new NetworkStream(socket, ownsSocket: true));
        }
    }
}
