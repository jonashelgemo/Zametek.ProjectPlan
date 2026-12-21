using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using System.Net.Sockets;
using Zametek.ViewModel.ProjectPlan;

namespace Zametek.Mcp.ProjectPlan
{
    // Takes agents on a Unix domain socket that only the user can open (see docs/MCP-PLAN.md). zpp mcp connects an agent to
    // it, and each connection gets an MCP server of its own, over the stream of the connection. The host listens only while
    // the user lets it (Settings > Allow Agent Connections), and the desktop application starts and stops it.
    //
    // The socket follows the rules of zpp serve's (LocalSocketFile): a socket that a killed application left behind is
    // removed, the socket is its user's alone before anything can connect to it, and a socket that another application
    // listens on is left to it - a second window of the application does not take the agents of the first.
    public sealed class AgentSocketHost
        : IAsyncDisposable
    {
        #region Fields

        // How long another application on the socket is given to answer before it is taken for busy rather than gone.
        private static readonly TimeSpan s_AnswerLimit = TimeSpan.FromSeconds(2);

        private const int c_Backlog = 8;

        // One start or stop at a time: the setting can be toggled faster than a start takes.
        private readonly SemaphoreSlim m_Gate = new(1, 1);

        private readonly string m_SocketPath;
        private readonly Func<object[]> m_ToolTargets;
        private readonly ILoggerFactory m_LoggerFactory;
        private readonly ILogger<AgentSocketHost> m_Logger;

        private Socket? m_Listener;
        private CancellationTokenSource? m_Stopping;
        private Task? m_AcceptLoop;
        private readonly List<Task> m_Connections = [];
        private readonly Lock m_ConnectionsLock = new();

        #endregion

        #region Ctors

        public AgentSocketHost(
            string socketPath,
            IPlanAgentManager manager,
            ILoggerFactory loggerFactory)
            : this(
                socketPath,
                () => [new PlanReadTools(manager), new PlanScenarioTools(manager), new PlanEditTools(manager)],
                loggerFactory)
        {
            ArgumentNullException.ThrowIfNull(manager);
        }

        internal AgentSocketHost(
            string socketPath,
            Func<object[]> toolTargets,
            ILoggerFactory loggerFactory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(socketPath);
            ArgumentNullException.ThrowIfNull(toolTargets);
            ArgumentNullException.ThrowIfNull(loggerFactory);
            m_SocketPath = socketPath;
            m_ToolTargets = toolTargets;
            m_LoggerFactory = loggerFactory;
            m_Logger = loggerFactory.CreateLogger<AgentSocketHost>();
        }

        #endregion

        #region Properties

        public string SocketPath => m_SocketPath;

        public bool IsListening => m_Listener is not null;

        #endregion

        #region Public Members

        // Starts or stops the host, as the setting says. A host that is already as it is asked to be stays as it is.
        public async Task SetListeningAsync(bool listen)
        {
            if (listen)
            {
                await StartAsync();
            }
            else
            {
                await StopAsync();
            }
        }

        // Listens on the socket. False, with the reason in the log, when it cannot: another application listens there, or the
        // path cannot be used. A host that cannot listen leaves the application as it is.
        public async Task<bool> StartAsync()
        {
            await m_Gate.WaitAsync();

            try
            {
                if (m_Listener is not null)
                {
                    return true;
                }

                if (!await PrepareAsync())
                {
                    return false;
                }

                var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

                try
                {
                    // Bound, but it takes no connection until it listens: nobody can connect before the socket is the
                    // user's alone.
                    listener.Bind(new UnixDomainSocketEndPoint(m_SocketPath));
                    LocalSocketFile.RestrictToOwner(m_SocketPath);
                    listener.Listen(c_Backlog);
                }
                catch (Exception ex) when (ex is SocketException or IOException or UnauthorizedAccessException)
                {
                    listener.Dispose();
                    TryDelete();
                    m_Logger.LogWarning(ex, "Agents cannot connect: the socket {Socket} cannot be used", m_SocketPath);
                    return false;
                }

                m_Listener = listener;
                m_Stopping = new CancellationTokenSource();
                // On the thread pool, whatever thread starts the host: each agent's calls then run there too, as the
                // commands of the panels do, and never on the UI thread of the caller (ARCHITECTURE.md section 7).
                CancellationToken stopping = m_Stopping.Token;
                m_AcceptLoop = Task.Run(() => AcceptAsync(listener, stopping), CancellationToken.None);
                m_Logger.LogInformation("Agents can connect on {Socket}", m_SocketPath);
                return true;
            }
            finally
            {
                m_Gate.Release();
            }
        }

        // Stops listening, ends each connection, and removes the socket.
        public async Task StopAsync()
        {
            await m_Gate.WaitAsync();

            try
            {
                if (m_Listener is null)
                {
                    return;
                }

                await m_Stopping!.CancelAsync();
                m_Listener.Dispose();
                m_Listener = null;

                Task[] running;

                lock (m_ConnectionsLock)
                {
                    running = [m_AcceptLoop!, .. m_Connections];
                }

                await Task.WhenAll(running.Select(x => x.ContinueWith(static _ => { }, TaskScheduler.Default)));

                m_Stopping.Dispose();
                m_Stopping = null;
                m_AcceptLoop = null;
                TryDelete();
                m_Logger.LogInformation("Agents can no longer connect");
            }
            finally
            {
                m_Gate.Release();
            }
        }

        #endregion

        #region Private Members

        // Makes the path ready: the folder is there, and nothing is at the path but a socket that nothing listens on, which
        // is removed.
        private async Task<bool> PrepareAsync()
        {
            try
            {
                string? folder = Path.GetDirectoryName(m_SocketPath);

                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                if (!File.Exists(m_SocketPath))
                {
                    return true;
                }

                if (await LocalSocketFile.IsServedAsync(m_SocketPath, s_AnswerLimit))
                {
                    m_Logger.LogWarning("Agents cannot connect here: another window of the application takes them on {Socket}", m_SocketPath);
                    return false;
                }

                if (!LocalSocketFile.IsLeftBehind(new FileInfo(m_SocketPath)))
                {
                    m_Logger.LogWarning("Agents cannot connect: {Socket} is a file that is not a socket, and the application does not remove it", m_SocketPath);
                    return false;
                }

                File.Delete(m_SocketPath);
                return true;
            }
            catch (Exception ex) when (ex is SocketException or IOException or UnauthorizedAccessException)
            {
                m_Logger.LogWarning(ex, "Agents cannot connect: the socket {Socket} cannot be used", m_SocketPath);
                return false;
            }
        }

        private async Task AcceptAsync(
            Socket listener,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                Socket client;

                try
                {
                    client = await listener.AcceptAsync(cancellationToken);
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException
                    || (ex is SocketException && cancellationToken.IsCancellationRequested))
                {
                    return;
                }
                catch (SocketException ex)
                {
                    m_Logger.LogWarning(ex, "An agent could not connect");
                    continue;
                }

                Task connection = ServeAsync(client, cancellationToken);

                lock (m_ConnectionsLock)
                {
                    m_Connections.RemoveAll(x => x.IsCompleted);
                    m_Connections.Add(connection);
                }
            }
        }

        // One agent: an MCP server over the stream of its connection, until either side closes it.
        private async Task ServeAsync(
            Socket client,
            CancellationToken cancellationToken)
        {
            m_Logger.LogInformation("An agent connected");

            try
            {
                await using var stream = new NetworkStream(client, ownsSocket: true);
                await using var transport = new StreamServerTransport(stream, stream, AgentServerOptions.ServerName, m_LoggerFactory);
                await using McpServer server = McpServer.Create(transport, AgentServerOptions.Create(m_ToolTargets()), m_LoggerFactory);
                await server.RunAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                // An agent that goes away in the middle of a message is not a fault of the application.
                m_Logger.LogInformation(ex, "An agent's connection ended with an error");
            }

            m_Logger.LogInformation("An agent disconnected");
        }

        private void TryDelete()
        {
            try
            {
                File.Delete(m_SocketPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                m_Logger.LogWarning(ex, "The socket {Socket} could not be removed", m_SocketPath);
            }
        }

        #endregion

        #region IAsyncDisposable Members

        public async ValueTask DisposeAsync()
        {
            await StopAsync();
            m_Gate.Dispose();
        }

        #endregion
    }
}
