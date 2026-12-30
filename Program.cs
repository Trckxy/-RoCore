using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

if (!OperatingSystem.IsWindows()) return 1;
bool interactive = args.Length == 0;
try
{
    if (interactive)
    {
        Console.WriteLine("RoCore  |  Smart Renderer\n");
        Console.WriteLine("1  Check last Roblox session (read only)");
        Console.WriteLine("2  Automatic (clear renderer preferences)");
        Console.WriteLine("3  DirectX 11\n4  Vulkan (experimental)\n5  OpenGL (experimental)\n6  Compare two PresentMon CSVs (optional)\nEnter to exit");
        string? mode = Console.ReadLine()?.Trim() switch
        {
            "1" => "status", "2" => "auto", "3" => "d3d11", "4" => "vulkan", "5" => "opengl", "6" => "compare",
            "" or null => null, _ => throw new ArgumentException("Choose 1 through 6.")
        };
        if (mode is null) return 0;
        if (mode == "status") return Renderer.Status();

        if (mode == "compare")
        {
            Console.Write("Baseline CSV path: ");
            string? first = Console.ReadLine()?.Trim().Trim('"');
            if (string.IsNullOrEmpty(first)) return 0;
            Console.Write("Trial CSV path: ");
            string? second = Console.ReadLine()?.Trim().Trim('"');
            if (string.IsNullOrEmpty(second)) return 0;
            return Capture.Compare(first, second);
        }

        var targets = Renderer.FindTargets();
        if (targets.Count == 0)
            throw new IOException("No desktop Player found. Start Roblox once and close it, or use an explicit settings path.");
        for (int i = 0; i < targets.Count; i++)
            Console.WriteLine($"{i + 1}  {targets[i]}");
        Console.Write($"Choose the installation for {mode} (Enter cancels): ");
        if (!int.TryParse(Console.ReadLine(), out int choice) || choice < 1 || choice > targets.Count)
            return 0;
        args = [mode, targets[choice - 1]];
    }
    if (args.Length == 1 && args[0] == "status") return Renderer.Status();
    if (args.Length == 3 && args[0] == "compare") return Capture.Compare(args[1], args[2]);
    if (args.Length != 2)
        throw new ArgumentException("Usage: RoCore status | RoCore compare <baseline.csv> <trial.csv> | RoCore <auto|d3d11|vulkan|opengl> <ClientAppSettings.json path>");
    return Apply(args[0], Path.GetFullPath(args[1]));
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
finally
{
    if (interactive && !Console.IsInputRedirected)
    {
        Console.Write("Press Enter to close.");
        Console.ReadLine();
    }
}

static int Apply(string mode, string path)
{
    const string prefix = "FFlagDebugGraphicsPrefer";
    string[] flags = [prefix + "D3D11", prefix + "Vulkan", prefix + "OpenGL"];
    string? selected = mode.ToLowerInvariant() switch
    {
        "auto" => null,
        "d3d11" => flags[0],
        "vulkan" => flags[1],
        "opengl" => flags[2],
        _ => throw new ArgumentException("Unknown renderer.")
    };
    if (!Path.GetFileName(path).Equals("ClientAppSettings.json", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Expected ClientAppSettings.json");
    if (Directory.Exists(path) || new FileInfo(path).LinkTarget != null)
        throw new IOException("Choose a regular settings file.");

    var parent = new FileInfo(path).Directory!;
    if (parent.LinkTarget != null)
        throw new IOException("Settings directory is a link. Choose the real path.");
    bool exists = File.Exists(path);
    if (!exists && selected == null)
    {
        Console.WriteLine("No override file. Nothing changed.");
        return 0;
    }
    byte[] original = exists ? File.ReadAllBytes(path) : [];
    ReadOnlySpan<byte> json = original;
    if (json.StartsWith(System.Text.Encoding.UTF8.Preamble)) json = json[3..];
    JsonObject settings = exists
        ? JsonNode.Parse(json, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject ?? throw new InvalidDataException("Expected JSON object")
        : new();
    bool changed = false;
    foreach (string flag in flags)
    {
        if (flag != selected)
            changed |= settings.Remove(flag);
        else if (!Enabled(settings[flag]))
        {
            settings[flag] = settings[flag]?.GetValueKind() == JsonValueKind.String
                ? JsonValue.Create("True") : JsonValue.Create(true);
            changed = true;
        }
    }
    if (!changed)
    {
        Console.WriteLine("Already configured. No files changed.");
        return 0;
    }

    foreach (string name in new[] { "RobloxPlayerBeta", "Bloxstrap" })
    {
        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes) process.Dispose();
        if (processes.Length != 0)
            throw new InvalidOperationException("Close Roblox and Bloxstrap before changing settings.");
    }
    string folder = Path.GetDirectoryName(path)!;
    Directory.CreateDirectory(folder);
    string temp = Path.Combine(folder, Path.GetRandomFileName());
    var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    try
    {
        using (output)
        using (var writer = new Utf8JsonWriter(output, new() { Indented = true }))
            settings.WriteTo(writer);
        if (exists)
        {
            if (!original.AsSpan().SequenceEqual(File.ReadAllBytes(path)))
                throw new IOException("Settings changed while editing. Retry.");
            string backup = path + "." + Guid.NewGuid().ToString("N") + ".bak";
            File.Replace(temp, path, backup);
            Console.WriteLine($"Backup: {backup}");
        }
        else File.Move(temp, path);
    }
    catch
    {
        File.Delete(temp);
        throw;
    }
    Console.WriteLine($"Preference saved: {mode}. Restart Roblox and check the new session with option 1.");
    return 0;
}

static bool Enabled(JsonNode? node) => node is JsonValue value &&
    ((value.TryGetValue<bool>(out bool enabled) && enabled) ||
     (value.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed) && parsed));
