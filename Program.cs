using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

if (!OperatingSystem.IsWindows()) return 1;
bool interactive = args.Length == 0;
try
{
    if (interactive)
    {
        Console.WriteLine("RoCore Tools\n");
        CheckRenderer();
        while (true)
        {
            Console.WriteLine("\n1  Check again\n2  Change renderer\n3  Compare FPS from CSVs\n4  Measure Roblox CPU usage");
            Console.Write("Choose a number or press Enter to exit: ");
            string? choice = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(choice)) { interactive = false; return 0; }
            if (choice == "1") { CheckRenderer(); continue; }
            if (choice == "4") return CpuTest.Run();
            if (choice == "3")
            {
                string? first = Prompt("Baseline CSV");
                if (string.IsNullOrEmpty(first)) continue;
                string? second = Prompt("Trial CSV");
                if (string.IsNullOrEmpty(second)) continue;
                return Capture.Compare(first, second);
            }
            if (choice != "2") { Console.WriteLine("Choose 1 through 4."); continue; }

            Console.WriteLine("\n1  Automatic (remove preferences)\n2  DirectX 11\n3  Vulkan (experimental)\n4  OpenGL (experimental)");
            Console.Write("Renderer number or Enter to go back: ");
            string? mode = Console.ReadLine()?.Trim() switch
            {
                "1" => "auto", "2" => "d3d11", "3" => "vulkan", "4" => "opengl", _ => null
            };
            if (mode == null) continue;
            var targets = Renderer.FindTargets();
            if (targets.Count == 0)
                throw new IOException("No desktop Player found. Start Roblox once or specify the settings file on the command line.");
            for (int i = 0; i < targets.Count; i++)
                Console.WriteLine($"{i + 1}  {targets[i]}");
            Console.Write($"Type the installation number to apply {mode}, or Enter to cancel: ");
            if (int.TryParse(Console.ReadLine(), out int number) && number >= 1 && number <= targets.Count)
                return Apply(mode, targets[number - 1]);
        }
    }
    if (args.Length == 1 && args[0] == "cpu") return CpuTest.Run();
    if (args.Length == 1 && args[0] == "status") return Renderer.Status();
    if (args.Length == 3 && args[0] == "compare") return Capture.Compare(args[1], args[2]);
    if (args.Length != 2)
        throw new ArgumentException("Usage: RoCoreTools cpu | RoCoreTools status | RoCoreTools compare <baseline.csv> <trial.csv> | RoCoreTools <auto|d3d11|vulkan|opengl> <ClientAppSettings.json path>");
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

static void CheckRenderer()
{
    try { Renderer.Status(); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        Console.WriteLine("Can't read the Player log. Close Roblox and check again.");
    }
}

static string? Prompt(string label)
{
    Console.Write($"{label} path or Enter to go back: ");
    return Console.ReadLine()?.Trim().Trim('"');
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
    Console.WriteLine($"Preference saved: {mode}. Restart Roblox, then reopen RoCoreTools.");
    return 0;
}

static bool Enabled(JsonNode? node) => node is JsonValue value &&
    ((value.TryGetValue<bool>(out bool enabled) && enabled) ||
     (value.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed) && parsed));
