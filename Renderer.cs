internal static class Renderer
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    internal const string Direct3D11Flag = "FFlagDebugGraphicsPreferD3D11";
    internal const string VulkanFlag = "FFlagDebugGraphicsPreferVulkan";
    internal const string OpenGLFlag = "FFlagDebugGraphicsPreferOpenGL";

    internal static readonly (string Flag, string Name)[] Preferences =
    [
        (Direct3D11Flag, "DirectX 11"),
        (VulkanFlag, "Vulkan"),
        (OpenGLFlag, "OpenGL")
    ];

    internal static List<string> FindTargets(string? root = null)
    {
        root ??= Local;
        var targets = new List<string>();
        string versions = Path.Combine(root, "Roblox", "Versions");
        if (Directory.Exists(versions))
        {
            foreach (string dir in Directory.EnumerateDirectories(versions, "version-*"))
            {
                if (File.Exists(Path.Combine(dir, "RobloxPlayerBeta.exe")))
                    targets.Add(Path.Combine(dir, "ClientSettings", "ClientAppSettings.json"));
            }
        }
        string blox = Path.Combine(root, "Bloxstrap");
        if (File.Exists(Path.Combine(blox, "Bloxstrap.exe")))
            targets.Add(Path.Combine(blox, "Modifications", "ClientSettings", "ClientAppSettings.json"));
        targets.Sort(StringComparer.OrdinalIgnoreCase);
        return targets;
    }

    // Only inspect the latest desktop Player log. Do not print raw log data.
    internal static int Status(string? root = null)
    {
        root ??= Local;
        string folder = Path.Combine(root, "Roblox", "logs");
        FileInfo? log = null;
        bool tied = false;
        if (Directory.Exists(folder))
        {
            foreach (var candidate in new DirectoryInfo(folder).EnumerateFiles("*_Player_*.log"))
            {
                if (log == null || candidate.LastWriteTimeUtc > log.LastWriteTimeUtc)
                {
                    log = candidate;
                    tied = false;
                }
                else if (candidate.LastWriteTimeUtc == log.LastWriteTimeUtc) tied = true;
            }
        }
        if (log == null)
        {
            Console.WriteLine("Unknown renderer. No desktop Player log found.");
            return 2;
        }

        if (tied)
        {
            Console.WriteLine("Unknown renderer. Multiple Player logs have the same latest timestamp.");
            return 2;
        }
        Console.WriteLine($"Last Roblox log: {log.LastWriteTime:g}");
        // An older session may still be appending after a settings change.
        foreach (var target in FindTargets(root))
        {
            if (!File.Exists(target)) continue;
            var changed = File.GetLastWriteTimeUtc(target);
            if (changed < log.CreationTimeUtc && changed < log.LastWriteTimeUtc) continue;
            Console.WriteLine("Unknown renderer. A detected settings file may have changed since this session started.");
            Console.WriteLine("Restart Roblox, join a game and check again.");
            return 2;
        }
        using var file = File.Open(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        string? found = null;
        int graphicsLines = 0;
        var lines = new LogLines(reader, stackalloc char[8192]);
        int scanned = 0;
        for (; scanned < LogLineLimit && lines.Next(out var line); scanned++)
        {
            int index = line.IndexOf(ChannelPrefix, StringComparison.OrdinalIgnoreCase);
            if (index < 0 || !line[index..].StartsWith(marker, StringComparison.OrdinalIgnoreCase)) continue;
            graphicsLines++;
            var message = line[(index + marker.Length)..].TrimStart();
            string current;
            if (message.StartsWith("D3D11 Adapter:", StringComparison.OrdinalIgnoreCase))
                current = "DirectX 11";
            else if (message.StartsWith("Vulkan: swapchain images ", StringComparison.OrdinalIgnoreCase))
                current = "Vulkan";
            else if (message.StartsWith("GL Renderer:", StringComparison.OrdinalIgnoreCase))
                current = "OpenGL";
            else continue;

            if (found != null && found != current)
            {
                Console.WriteLine("Unknown renderer. Conflicting graphics markers.");
                return 2;
            }
            found = current;
        }
        if (lines.LimitReached || (scanned == LogLineLimit && lines.HasMore()))
        {
            Console.WriteLine("Unknown renderer. The Player log exceeded the scan limit.");
            return 2;
        }
        if (found == null)
        {
            Console.WriteLine(graphicsLines == 0
                ? "Unknown renderer. No graphics entries found. Join a game and check again."
                : "Unknown renderer. Graphics entries found, but no clear renderer name.");
            return 2;
        }
        Console.WriteLine($"Likely renderer: {found}");
        return 0;
    }

    private const int LogLineLimit = 50_000;
    internal const int LogCharacterLimit = 4 * 1024 * 1024;
    private const string ChannelPrefix = "[FLog::";
    private const string marker = "[FLog::Graphics]";

    // Reuse one buffer for normal lines. Preserve the remainder across reads.
    private ref struct LogLines(StreamReader reader, Span<char> storage)
    {
        private readonly Span<char> buffer = storage;
        private int start, end;
        private bool afterCr;
        private int remainingBudget = LogCharacterLimit;
        public bool LimitReached { get; private set; }

        public bool HasMore()
        {
            // A final CRLF counts as one separator, including across buffer fills.
            if (start < end)
            {
                if (!afterCr || buffer[start] != '\n' || start + 1 < end) return true;
            }
            else if (afterCr && reader.Peek() == '\n')
            {
                reader.Read();
            }
            return reader.Peek() >= 0;
        }

        public bool Next(out ReadOnlySpan<char> line)
        {
            while (true)
            {
                if (afterCr && start < end)
                {
                    if (buffer[start] == '\n') start++;
                    afterCr = false;
                }
                var remaining = buffer[start..end];
                int split = remaining.IndexOfAny('\r', '\n');
                if (split >= 0)
                {
                    line = remaining[..split];
                    afterCr = remaining[split] == '\r';
                    start += split + 1;
                    return true;
                }

                if (remaining.Length == buffer.Length)
                {
                    // Keep the first channel even on long lines. A message may quote
                    // another channel, but only the original channel identifies the entry.
                    int index = remaining.IndexOf(ChannelPrefix, StringComparison.OrdinalIgnoreCase);
                    if (index < 0)
                        remaining = remaining[^(ChannelPrefix.Length - 1)..];
                    else
                    {
                        remaining = remaining[index..];
                        if (remaining.Length >= marker.Length)
                        {
                            if (!remaining.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                                remaining = remaining[..marker.Length];
                            else
                            {
                                var message = remaining[marker.Length..].TrimStart();
                                int keep = Math.Min(message.Length, 32);
                                marker.AsSpan().CopyTo(buffer);
                                message[..keep].CopyTo(buffer[marker.Length..]);
                                remaining = buffer[..(marker.Length + keep)];
                            }
                        }
                    }
                }

                remaining.CopyTo(buffer);
                start = 0;
                if (remainingBudget == 0 && reader.Peek() >= 0)
                {
                    LimitReached = true;
                    line = default;
                    return false;
                }
                int capacity = Math.Min(buffer.Length - remaining.Length, remainingBudget);
                int read = reader.ReadBlock(buffer.Slice(remaining.Length, capacity));
                remainingBudget -= read;
                end = remaining.Length + read;
                if (read > 0) continue;

                line = buffer[..end];
                end = 0;
                return !line.IsEmpty;
            }
        }
    }
}
