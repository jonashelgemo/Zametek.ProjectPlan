using System.Globalization;
using System.Net.Sockets;
using Zametek.ViewModel.ProjectPlan;

namespace Zametek.ProjectPlan.CommandLine
{
    // zpp mcp: connects an agent to the plan that is open in the desktop application (see docs/MCP-PLAN.md). An agent such
    // as Claude Code starts it and speaks MCP on its standard input and output. zpp mcp copies the bytes to the socket of
    // the desktop application and back, until either side closes, and reads none of them: the desktop application runs the
    // MCP server itself. Thus there is no second protocol between zpp and the desktop to keep in step.
    //
    // As a run sent to a server, it never builds the engine: it loads nothing of the view models but the place of the
    // socket.
    internal static class AgentBridge
    {
        public const string Command = @"mcp";

        private const string c_SocketOption = @"--socket";

        // How zpp mcp is used, shown by zpp mcp --help. Each line fits a terminal 80 columns wide.
        public static IReadOnlyList<string> Usage { get; } =
        [
            @"USAGE:",
            @"  zpp mcp [--socket <path>]",
            string.Empty,
            @"Connects an agent (MCP) to the plan that is open in the desktop application.",
            @"An agent starts it and speaks MCP on its standard input and output, e.g.",
            @"  claude mcp add projectplan -- zpp mcp",
            string.Empty,
            @"The desktop application takes agents only when Settings > Allow Agent",
            @"Connections (MCP) is on. --socket names another socket than the one in the",
            @"folder of the settings. zpp mcp exits with code 0 when either side closes,",
            @"2 when its arguments cannot be used, and 5 when no application takes agents.",
        ];

        public static async Task<ExitCode> RunAsync(
            string[] args,
            IJobConsole console,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(console);

            string? socketPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case @"--help" or @"-h":
                        foreach (string line in Usage)
                        {
                            await console.WriteLineAsync(line);
                        }

                        return ExitCode.Success;
                    case c_SocketOption when i + 1 < args.Length && socketPath is null:
                        socketPath = args[++i];
                        break;
                    default:
                        await console.WriteErrorLineAsync(string.Format(CultureInfo.CurrentCulture, Resource.ProjectPlan.Messages.Message_AgentBridgeArgumentNotValid, args[i]));
                        return ExitCode.UsageError;
                }
            }

            await using Stream input = Console.OpenStandardInput();
            await using Stream output = Console.OpenStandardOutput();

            return await RunAsync(
                socketPath ?? SettingFileHelper.DefaultAgentSocketLocation(),
                input,
                output,
                console,
                cancellationToken);
        }

        // The pipe, between the given streams and the socket. What comes from the input goes to the socket, and what comes
        // from the socket goes to the output, each as it arrives. When the input ends, the socket is told that nothing more
        // comes, and the pipe ends when the application closes its end.
        internal static async Task<ExitCode> RunAsync(
            string socketPath,
            Stream input,
            Stream output,
            IJobConsole console,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(socketPath);
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(console);

            using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

            try
            {
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken);
            }
            catch (SocketException ex)
            {
                await console.WriteErrorLineAsync(string.Format(CultureInfo.CurrentCulture, Resource.ProjectPlan.Messages.Message_AgentBridgeNoDesktop, socketPath, ex.Message));
                return ExitCode.ServerFailure;
            }

            await using var stream = new NetworkStream(socket, ownsSocket: false);
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            Task toApplication = CopyAsync(input, stream, stopping.Token)
                .ContinueWith(_ => ShutdownSend(socket), TaskScheduler.Default);
            Task toAgent = CopyAsync(stream, output, stopping.Token);

            // The application closes its end when the agent's input has ended, or when it stops: either way, the pipe is done.
            await toAgent;
            await stopping.CancelAsync();
            await toApplication;
            return ExitCode.Success;
        }

        // Copies each chunk as it arrives, and flushes it, so that a message is not held back until more come.
        private static async Task CopyAsync(
            Stream from,
            Stream to,
            CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[16 * 1024];

            try
            {
                int read;

                while ((read = await from.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await to.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    await to.FlushAsync(cancellationToken);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
            {
                // The other side went away, or the pipe is done: there is nothing more to copy.
            }
        }

        private static void ShutdownSend(Socket socket)
        {
            try
            {
                socket.Shutdown(SocketShutdown.Send);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                // The application closed the connection first.
            }
        }
    }
}
