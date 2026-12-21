using Avalonia.Platform;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Zametek.ProjectPlan.Desktop
{
    /// <summary>
    /// macOS takes the icon of the Dock from the app bundle. The application runs as a plain executable (from a
    /// publish, or with dotnet run), and so the Dock shows the generic icon of an executable. This gives the Dock the
    /// icon of the application, through NSApplication.
    /// </summary>
    internal static class MacDockIcon
    {
        private const string c_ObjectiveC = @"/usr/lib/libobjc.A.dylib";
        private const string c_Icon = @"avares://projectplandotnet/Assets/zpp.png";

        public static void Apply()
        {
            if (!OperatingSystem.IsMacOS())
            {
                return;
            }

            byte[] bytes;
            using (Stream stream = AssetLoader.Open(new Uri(c_Icon)))
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                bytes = memory.ToArray();
            }

            GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                // NSData copies the bytes, so the pin can end after this call.
                IntPtr data = Send(Class(@"NSData"), Selector(@"dataWithBytes:length:"), pin.AddrOfPinnedObject(), (nuint)bytes.Length);
                IntPtr image = Send(Send(Class(@"NSImage"), Selector(@"alloc")), Selector(@"initWithData:"), data);
                if (image == IntPtr.Zero)
                {
                    return;
                }
                IntPtr application = Send(Class(@"NSApplication"), Selector(@"sharedApplication"));
                Send(application, Selector(@"setApplicationIconImage:"), image);
                // The application keeps its own reference to the image.
                Send(image, Selector(@"release"));
            }
            finally
            {
                pin.Free();
            }
        }

        [DllImport(c_ObjectiveC, EntryPoint = @"objc_getClass")]
        private static extern IntPtr Class(string name);

        [DllImport(c_ObjectiveC, EntryPoint = @"sel_registerName")]
        private static extern IntPtr Selector(string name);

        [DllImport(c_ObjectiveC, EntryPoint = @"objc_msgSend")]
        private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

        [DllImport(c_ObjectiveC, EntryPoint = @"objc_msgSend")]
        private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr argument);

        [DllImport(c_ObjectiveC, EntryPoint = @"objc_msgSend")]
        private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr bytes, nuint length);
    }
}
