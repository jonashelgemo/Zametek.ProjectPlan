namespace Zametek.Mcp.ProjectPlan.Tests
{
    // A path for a socket of a test, short enough for the system: a Unix domain socket has a path of 104 bytes at most on
    // macOS. Each test has its own, and removes it.
    internal static class SocketPaths
    {
        public static string Create() =>
            Path.Combine(Path.GetTempPath(), $@"zpp-{Guid.NewGuid().ToString(@"N")[..12]}.sock");

        // A socket that nothing listens on, as a killed application leaves it. .NET removes the file of a socket that it
        // bound when the socket is closed, and so the file is moved aside while it is closed, and back after.
        public static void LeaveStale(string path)
        {
            string aside = $@"{path}.aside";

            using (var socket = new System.Net.Sockets.Socket(
                System.Net.Sockets.AddressFamily.Unix,
                System.Net.Sockets.SocketType.Stream,
                System.Net.Sockets.ProtocolType.Unspecified))
            {
                socket.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(path));
                File.Move(path, aside);
            }

            File.Move(aside, path);
        }

        public static void Remove(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }
}
