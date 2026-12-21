using Shouldly;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace Zametek.ProjectPlan.CommandLine.Tests
{
    public class AgentBridgeTests
        : IDisposable
    {
        private readonly string m_Socket = Path.Combine(Path.GetTempPath(), $@"zpp-mcp-{Guid.NewGuid():N}"[..20] + @".sock");

        [Fact]
        public async Task TheBytesOfTheAgentReachTheApplication_AndItsAnswerReachesTheAgent()
        {
            using Socket listener = SocketFiles.ListenOn(m_Socket);

            // The application: it reads what the agent sends until the agent is done, and answers with it.
            Task application = Task.Run(async () =>
            {
                using Socket connection = await listener.AcceptAsync();
                await using var stream = new NetworkStream(connection);
                using var received = new MemoryStream();
                await stream.CopyToAsync(received);
                await stream.WriteAsync(Encoding.UTF8.GetBytes("answer:" + Encoding.UTF8.GetString(received.ToArray())));
            });

            var console = new RecordingJobConsole();
            using var input = new MemoryStream(Encoding.UTF8.GetBytes("{\"jsonrpc\":\"2.0\"}\n"));
            using var output = new MemoryStream();

            ExitCode exitCode = await AgentBridge.RunAsync(m_Socket, input, output, console);
            await application;

            exitCode.ShouldBe(ExitCode.Success);
            Encoding.UTF8.GetString(output.ToArray()).ShouldBe("answer:{\"jsonrpc\":\"2.0\"}\n");
            console.Calls.ShouldBeEmpty();
        }

        [Fact]
        public async Task WithNoApplicationOnTheSocket_ItSaysHowToTurnTheAgentsOn()
        {
            var console = new RecordingJobConsole();

            ExitCode exitCode = await AgentBridge.RunAsync(m_Socket, new MemoryStream(), new MemoryStream(), console);

            exitCode.ShouldBe(ExitCode.ServerFailure);
            RecordingJobConsole.Call call = console.Calls.ShouldHaveSingleItem();
            call.Method.ShouldBe(nameof(IJobConsole.WriteErrorLineAsync));
            call.Text.ShouldContain(m_Socket);
            call.Text.ShouldContain(@"Allow Agent Connections");
        }

        [Fact]
        public async Task AnArgumentItDoesNotTakeIsAUsageError()
        {
            var console = new RecordingJobConsole();

            ExitCode exitCode = await AgentBridge.RunAsync([@"--verbose"], console);

            exitCode.ShouldBe(ExitCode.UsageError);
            console.Calls.ShouldHaveSingleItem().Text.ShouldContain(@"--verbose");
        }

        [Fact]
        public async Task HelpPrintsItsUsage()
        {
            var console = new RecordingJobConsole();

            ExitCode exitCode = await AgentBridge.RunAsync([@"--help"], console);

            exitCode.ShouldBe(ExitCode.Success);
            console.Calls.Select(x => x.Text).ShouldBe(AgentBridge.Usage);
        }

        [Fact]
        public async Task ZppMcpIsACommandOfZpp()
        {
            var console = new RecordingJobConsole();

            // The help of zpp mcp, through zpp's own entry point: whatever the case of the word, as for serve.
            int exitCode = await Program.MainAsync([@"MCP", @"--help"], new Dictionary<string, string>());

            exitCode.ShouldBe((int)ExitCode.Success);
        }

        public void Dispose()
        {
            File.Delete(m_Socket);
        }
    }
}
