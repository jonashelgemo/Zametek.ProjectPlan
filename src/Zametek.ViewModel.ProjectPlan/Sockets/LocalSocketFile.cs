using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Zametek.ViewModel.ProjectPlan
{
    // The rules for the file of a Unix domain socket that only its user may use: zpp serve listens on one when it is told
    // to, and the desktop application listens on one for agents. Each host says a failure in its own words, and so this
    // throws what the system throws.
    //
    // A socket is the access control of the server that listens on it, so no user but the one who runs the server may
    // connect to it. Linux and macOS keep a socket to its mode, but Windows gives it the access that its folder has, which
    // in a folder like C:\tmp is the access of every user who signs in.
    public static class LocalSocketFile
    {
        // Leaves the socket at the path to the user who runs the server: nobody else can connect to it. On Windows that is
        // its access list with that user alone in it and nothing inherited from its folder; elsewhere it is its mode, 600.
        // Where this cannot be done, it throws the IOException or the UnauthorizedAccessException of the system.
        public static void RestrictToOwner(string socket)
        {
            ArgumentNullException.ThrowIfNull(socket);

            if (OperatingSystem.IsWindows())
            {
                RestrictToCurrentUser(socket);
            }
            else
            {
                File.SetUnixFileMode(socket, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        // Whether a server listens on the socket: yes if one answers, or does not answer in time, and no if the system says
        // that nothing listens there - which it says of a socket left behind, and of a file that is not a socket at all.
        // Anything else that the system says, such as that this user may not connect to it, is no answer: the
        // SocketException is thrown, rather than taken for a socket to remove.
        public static async Task<bool> IsServedAsync(
            string socket,
            TimeSpan answerLimit,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(socket);

            using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            // A limit of nothing has run out already, whatever the system would have said.
            if (answerLimit > TimeSpan.Zero)
            {
                limit.CancelAfter(answerLimit);
            }
            else
            {
                await limit.CancelAsync();
            }

            try
            {
                await probe.ConnectAsync(new UnixDomainSocketEndPoint(socket), limit.Token);
                return true;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
            {
                return false;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return true;
            }
        }

        // Whether the file is what a server that was killed leaves behind: empty, and, where the system says what kind of
        // file it is, a socket - which on Windows is a reparse point that is no link. Elsewhere there is no telling an empty
        // file from a socket without a native call, so an empty file is taken for one.
        public static bool IsLeftBehind(FileInfo file)
        {
            ArgumentNullException.ThrowIfNull(file);

            return file.Length == 0
                && (!OperatingSystem.IsWindows()
                    || (file.Attributes.HasFlag(FileAttributes.ReparsePoint) && file.LinkTarget is null));
        }

        [SupportedOSPlatform("windows")]
        private static void RestrictToCurrentUser(string socket)
        {
            using WindowsIdentity user = WindowsIdentity.GetCurrent();

            // A new access list rather than the socket's own, which has its folder's entries: the user, with all access,
            // and protected from inheriting any other.
            var security = new FileSecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(
                user.User ?? throw new InvalidOperationException(),
                FileSystemRights.FullControl,
                AccessControlType.Allow));

            new FileInfo(socket).SetAccessControl(security);
        }
    }
}
