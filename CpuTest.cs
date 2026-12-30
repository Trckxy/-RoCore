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

    private static double? Round(Process player, string label)
    {
        Console.WriteLine($"{label}: press Enter here, then switch to Roblox within 10 seconds.");
        Console.WriteLine("Stay on the same scene for 45 seconds, then return here. Type Q to cancel.");
        if (Console.ReadLine() is not "") return null;
        Thread.Sleep(10000);
        double result = Measure(player, 30, InGame);
        Console.WriteLine($"{label}: Roblox averaged {result:F2}% of system CPU time over 30 seconds.");
        return result;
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
        Console.WriteLine("Let the game finish loading. Keep the camera and graphics quality fixed.");
        double? baseline = Round(player, "Current settings");
        if (baseline == null) return 0;
        Console.WriteLine("In Roblox Settings, note your old Maximum Frame Rate and try a lower cap.");
        Console.WriteLine("Try 120 if currently above 120, or 60 if above 60. Close Settings and return here.");
        double? trial = Round(player, "Lower cap");
        if (trial == null) return 0;
        double saved = baseline.Value - trial.Value;
        Console.WriteLine($"Roblox CPU change: {-saved:+0.00;-0.00;0.00} percentage points.");
        Console.WriteLine(saved > 0
            ? "CPU time decreased this run. Repeat and keep the cap only if gameplay still feels good."
            : "No CPU saving this run. Restore your previous cap in Roblox Settings.");
        return 0;
    }
}
