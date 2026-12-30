using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class CpuTest
{
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint pid);

    [DllImport("kernel32.dll")]
    private static extern uint GetActiveProcessorCount(ushort group);

    internal static double Percent(double cpuSeconds, double seconds, uint processors)
    {
        if (cpuSeconds < 0 || seconds <= 0 || processors == 0)
            throw new InvalidOperationException("Invalid CPU sample. Retry the test.");
        return 100 * cpuSeconds / (seconds * processors);
    }

    private static bool InGame(int id)
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
        return foreground == id;
    }

    internal static double Measure(Process player, int seconds, Func<int, bool> focused)
    {
        uint processors = GetActiveProcessorCount(ushort.MaxValue);
        var before = player.TotalProcessorTime;
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i <= seconds; i++)
        {
            if (player.HasExited || !focused(player.Id))
                throw new InvalidOperationException("Roblox lost focus or closed. Retry and keep the game in front.");
            if (i < seconds) Thread.Sleep(1000);
        }
        var used = player.TotalProcessorTime - before;
        var elapsed = Stopwatch.GetElapsedTime(start).TotalSeconds;
        if (elapsed > seconds + 2)
            throw new InvalidOperationException("Measurement interrupted. Please retry.");
        return Percent(used.TotalSeconds, elapsed, processors);
    }

    internal static int Run()
    {
        var players = Process.GetProcessesByName("RobloxPlayerBeta");
        if (players.Length != 1)
        {
            foreach (var process in players) process.Dispose();
            Console.Error.WriteLine("Open exactly one desktop Roblox Player before testing.");
            return 1;
        }
        using var player = players[0];
        Console.WriteLine("Keep your normal FPS limit and graphics. Press Enter, then switch to Roblox within 10 seconds.");
        Console.WriteLine("Stay in the same scene for 45 seconds. Type Q to cancel.");
        if (Console.ReadLine() is not "") return 0;
        Thread.Sleep(10000);
        double result = Measure(player, 30, InGame);
        Console.WriteLine($"Roblox averaged {result:F2}% of system CPU time over 30 seconds.");
        return 0;
    }
}
