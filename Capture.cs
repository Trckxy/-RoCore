using System.Globalization;
using Microsoft.VisualBasic.FileIO;

// Offline only. No polling, overlay, or data collection during play.
internal readonly record struct Capture(string Metric, int Count, double Seconds, double P99, double WorstSecondFps)
{
    public double Fps => Count / Seconds;

    internal static Capture Read(string path)
    {
        if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a PresentMon per-frame CSV.");
        using var file = OpenCapture(path);
        const int maxCaptureBytes = 256 * 1024 * 1024;
        if (file.Length > maxCaptureBytes)
            throw new InvalidDataException("Capture exceeds 256 MiB. Record a shorter run.");

        using var csv = new TextFieldParser(file);
        csv.SetDelimiters(",");
        string[] headers = csv.ReadFields() ?? throw new InvalidDataException("Empty capture.");
        int Column(string name)
        {
            int index = -1;
            for (int i = 0; i < headers.Length; i++)
            {
                if (!headers[i].Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                if (index >= 0) throw new InvalidDataException($"Duplicate CSV column: {name}.");
                index = i;
            }
            return index;
        }
        int app = Column("Application"), pid = Column("ProcessID"), chain = Column("SwapChainAddress");
        int time = Column("MsBetweenPresents");
        if (time < 0) time = Column("FrameTime");
        if (app < 0 || time < 0 || pid < 0 || chain < 0)
            throw new InvalidDataException("Use a per-frame export with Application, ProcessID, SwapChainAddress and MsBetweenPresents or FrameTime.");

        var frames = new List<double>();
        double total = 0;
        (string, string)? source = null;
        while (csv.ReadFields() is { } row)
        {
            if (row.Length != headers.Length) throw new InvalidDataException("Incomplete CSV row.");
            if (!Path.GetFileName(row[app]).Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (row[pid].Length == 0 || row[chain].Length == 0)
                throw new InvalidDataException("Roblox frame lacks a process ID or swap chain.");
            source ??= (row[pid], row[chain]);
            if (source.Value != (row[pid], row[chain]))
                throw new InvalidDataException("Multiple Roblox processes or swap chains. Capture one game window.");
            if (frames.Count == 0 && (row[time] is "" or "NA" or "N/A")) continue;
            if (!double.TryParse(row[time], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms)
                || !double.IsFinite(ms) || ms < 0 || ms > 60000)
                throw new InvalidDataException("Invalid frame time.");
            if (frames.Count == 0 && ms == 0) continue;
            if (frames.Count >= 1_000_000) throw new InvalidDataException("Use a shorter capture.");
            frames.Add(ms);
            total += ms;
        }
        if (frames.Count < 100 || total < 10000)
            throw new InvalidDataException("Need 10+ seconds and 100+ Roblox frames. Aim for 60 seconds.");
        double worstSecond = WorstSecond(frames);
        frames.Sort();
        return new(headers[time], frames.Count, total / 1000, frames[(int)Math.Ceiling(frames.Count * .99) - 1], worstSecond);
    }

    private static FileStream OpenCapture(string path)
    {
        try
        {
            return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (IOException ex) when ((ex.HResult & 0xffff) == 32)
        {
            throw new IOException("The CSV is in use. Stop the capture and try again.", ex);
        }
    }

    private static double WorstSecond(List<double> frames)
    {
        const double secondMs = 1000;
        double duration = 0;
        double worstFps = double.PositiveInfinity;
        int start = 0;
        for (int end = 0; end < frames.Count; end++)
        {
            duration += frames[end];
            if (duration < secondMs) continue;

            // Keep the shortest whole-frame window that spans at least one second.
            while (start < end && duration - frames[start] >= secondMs)
                duration -= frames[start++];

            double fps = (end - start + 1) * secondMs / duration;
            worstFps = Math.Min(worstFps, fps);
        }
        return worstFps;
    }

    internal static int Compare(string baseline, string trial)
    {
        var a = Read(baseline);
        var b = Read(trial);
        if (!a.Metric.Equals(b.Metric, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Use the same frame-time metric in both exports.");
        Console.WriteLine($"Baseline  {a.Fps:F1} FPS  |  p99 {a.P99:F2} ms  |  {a.Seconds:F1} s");
        Console.WriteLine($"Trial     {b.Fps:F1} FPS  |  p99 {b.P99:F2} ms  |  {b.Seconds:F1} s");
        Console.WriteLine($"Worst one-second FPS  |  Baseline {a.WorstSecondFps:F1}  |  Trial {b.WorstSecondFps:F1}");
        Console.WriteLine($"Average FPS change: {(b.Fps / a.Fps - 1) * 100:+0.0;-0.0;0.0}%");
        Console.WriteLine("Lower p99 frame time is better. Repeat with the same scene and verify the renderer separately.");
        return 0;
    }
}
