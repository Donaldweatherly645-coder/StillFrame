using System.Runtime.InteropServices;

namespace StillFrame;

internal static class OutputNaming
{
    // Creating the final directory must be exclusive even for simultaneous exports.
    [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", ExactSpelling = true,
        CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateWindows(string path, IntPtr security);

    [DllImport("libc", EntryPoint = "mkdir", SetLastError = true)]
    static extern int CreateUnix(string path, uint mode);

    public static string Create(Options o)
    {
        Directory.CreateDirectory(o.Parent);
        var stem = Path.GetFileNameWithoutExtension(o.Source);
        var interval = o.Seconds ? $"{o.Step}s" : o.Step == 1 ? "All frames" : $"{o.Step}f";
        var name = $"{stem} - Stills {interval} {(o.Png ? "PNG" : "JPG")}";
        for (int i = 1; ; i++)
        {
            string path = Path.Combine(o.Parent, i == 1 ? name : $"{name} ({i})");
            bool windows = OperatingSystem.IsWindows();
            bool created = windows ? CreateWindows(path, IntPtr.Zero) : CreateUnix(path, 511) == 0; // 0777, subject to umask
            if (created) return path;
            int error = Marshal.GetLastPInvokeError();
            if (windows ? error is 80 or 183 : error == 17) continue;
            throw new IOException($"Cannot create {path}. Check permissions and path length (OS error {error}).");
        }
    }
}
