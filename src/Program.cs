using Avalonia;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Checks")]
namespace StillFrame;

internal static class Program
{
    [DllImport("user32.dll", EntryPoint="MessageBoxW", ExactSpelling=true, CharSet=CharSet.Unicode)]
    static extern int MessageBox(IntPtr window, string message, string title, uint flags);

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception error)
        {
            var message = "StillFrame could not start. Extract the complete package for your computer and try again.\n\n" +
                error.GetBaseException().Message;
            try
            {
                if (OperatingSystem.IsWindows()) MessageBox(IntPtr.Zero, message, "StillFrame", 16);
                else if (OperatingSystem.IsMacOS())
                {
                    var start = new ProcessStartInfo("/usr/bin/osascript") { UseShellExecute = false };
                    start.ArgumentList.Add("-e");
                    start.ArgumentList.Add("on run a\ndisplay alert \"StillFrame\" message (item 1 of a) as critical\nend run");
                    start.ArgumentList.Add(message);
                    Process.Start(start)?.WaitForExit();
                }
                else Console.Error.WriteLine(message);
            }
            catch { Console.Error.WriteLine(message); }
            return 1;
        }
    }
}
