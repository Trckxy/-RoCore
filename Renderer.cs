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
        FileInfo? log = Directory.Exists(folder)
            ? new DirectoryInfo(folder).EnumerateFiles("*_Player_*.log").MaxBy(file => file.LastWriteTimeUtc)
            : null;
        if (log == null)
        {
            Console.WriteLine("Unknown renderer. No desktop Player log found.");
            return 2;
        }

        Console.WriteLine($"Latest Player log updated {log.LastWriteTime:g} (local time)");
        using var file = File.Open(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        var matches = new HashSet<string>();
        const string marker = "[FLog::Graphics] ";
        for (int i = 0; i < 5000 && reader.ReadLine() is string line; i++)
        {
            int index = line.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0) continue;
            var message = line.AsSpan(index + marker.Length);
            if (message.StartsWith("D3D11 Adapter:", StringComparison.OrdinalIgnoreCase))
                matches.Add("DirectX 11");
            else if (message.StartsWith("Vulkan: swapchain images ", StringComparison.OrdinalIgnoreCase))
                matches.Add("Vulkan");
            else if (message.StartsWith("GL Renderer:", StringComparison.OrdinalIgnoreCase))
                matches.Add("OpenGL");
        }
        if (matches.Count != 1)
        {
            Console.WriteLine("Unknown renderer. Missing or conflicting graphics markers.");
            return 2;
        }
        Console.WriteLine($"Log suggests {matches.Single()}. Check the timestamp before comparing FPS.");
        return 0;
    }
}
