internal static class Renderer
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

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
        Console.WriteLine($"Player log created {log.CreationTime:G}, updated {log.LastWriteTime:G} (local time)");
        // An older session may still be appending after a settings change.
        foreach (var target in FindTargets(root))
        {
            if (!File.Exists(target)) continue;
            var changed = File.GetLastWriteTimeUtc(target);
            if (changed < log.CreationTimeUtc && changed < log.LastWriteTimeUtc) continue;
            Console.WriteLine("Unknown renderer. A detected settings file may have changed since this session started.");
            Console.WriteLine("Restart Roblox, join a game and check option 1 again.");
            return 2;
        }
        using var file = File.Open(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        string? found = null;
        const string marker = "[FLog::Graphics] ";
        for (int i = 0; i < 5000 && reader.ReadLine() is string line; i++)
        {
            int index = line.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0) continue;
            var message = line.AsSpan(index + marker.Length);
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
        if (found == null)
        {
            Console.WriteLine("Unknown renderer. Missing graphics markers.");
            return 2;
        }
        Console.WriteLine($"Log suggests {found}. Check the timestamp before comparing FPS.");
        return 0;
    }
}
