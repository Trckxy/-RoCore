using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Launcher
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint owner, string message, string title, uint type);

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) return 1;
        // Never forward command-line data to the shell.
        if (args.Length != 0)
            return Fail("For renderer settings and benchmarks, use RoCoreTools.exe.");

        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            string programs = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(programs)) continue;
            string shortcut = Path.Combine(programs, "Roblox", "Roblox Player.lnk");
            if (!File.Exists(shortcut)) continue;
            try
            {
                // Let the installed shortcut handle client updates and startup arguments.
                using var launch = Process.Start(new ProcessStartInfo(shortcut) { UseShellExecute = true });
                return 0;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
            {
                return Fail("Windows could not open the Roblox Player shortcut. Check it in the Start menu.");
            }
        }
        return Fail("Roblox Player shortcut missing. Check the desktop Player installation in your Windows Start menu.");
    }

    private static int Fail(string message)
    {
        MessageBoxW(0, message, "RoCore", 0x30);
        return 1;
    }
}
