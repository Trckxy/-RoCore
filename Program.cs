using System.Diagnostics;
using System.Globalization;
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
            Console.WriteLine("\n1  Check again\n2  Change renderer\n3  Compare FPS from CSVs\n4  Measure Roblox CPU usage\n5  Check saved renderer, LOD, textures and MSAA");
            Console.Write("Choose a number or press Enter to exit: ");
            string? choice = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(choice)) { interactive = false; return 0; }
            if (choice == "1") { CheckRenderer(); continue; }
            if (choice == "4") return CpuTest.Run();
            if (choice == "5") return ShowRunningSettings();
            if (choice == "3")
            {
                string? first = Prompt("Baseline CSV");
                if (string.IsNullOrEmpty(first)) continue;
                string? second = Prompt("Trial CSV");
                if (string.IsNullOrEmpty(second)) continue;
                return Capture.Compare(first, second);
            }
            if (choice != "2") { Console.WriteLine("Choose 1 through 5."); continue; }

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
    if (args.Length == 1 && args[0] == "settings") return ShowRunningSettings();
    if (args.Length == 2 && args[0] == "settings") return ShowSavedSettings(Path.GetFullPath(args[1]));
    if (args.Length == 3 && args[0] == "compare") return Capture.Compare(args[1], args[2]);
    if (args.Length != 2)
        throw new ArgumentException("Usage: RoCoreTools cpu | RoCoreTools status | RoCoreTools settings [<ClientAppSettings.json path>] | RoCoreTools compare <baseline.csv> <trial.csv> | RoCoreTools <auto|d3d11|vulkan|opengl> <ClientAppSettings.json path>");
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

static int ShowRunningSettings()
{
    var players = Process.GetProcessesByName("RobloxPlayerBeta");
    if (players.Length != 1)
    {
        foreach (var player in players) player.Dispose();
        throw new InvalidOperationException("Open exactly one desktop Roblox Player, or give the full ClientAppSettings.json path.");
    }

    using var running = players[0];
    using var module = running.MainModule;
    string? executable = module?.FileName;
    if (executable == null || running.HasExited)
        throw new InvalidOperationException("Could not identify the running Player. Give the full ClientAppSettings.json path.");
    string? folder = Path.GetDirectoryName(executable);
    if (folder == null)
        throw new InvalidOperationException("Could not locate the running Player's folder.");
    return ShowSavedSettings(Path.Combine(folder, "ClientSettings", "ClientAppSettings.json"), running.StartTime.ToUniversalTime());
}

static int ShowSavedSettings(string path, DateTime? startedUtc = null)
{
    if (!Path.GetFileName(path).Equals("ClientAppSettings.json", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Expected ClientAppSettings.json");

    Console.WriteLine($"Saved graphics requests in {path}");
    FileStream file;
    try { file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); }
    catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
    {
        Console.WriteLine("No local settings file at this path.");
        return 0;
    }

    using (file)
    {
        var bytes = ReadSettings(file);
        using var document = JsonDocument.Parse(JsonWithoutBom(bytes), new JsonDocumentOptions { AllowDuplicateProperties = false });
        var settings = document.RootElement;
        if (settings.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected JSON object.");
        Console.WriteLine($"Saved renderer preference: {SavedRendererPreference(settings)}");

        const string textureEnabled = "DFFlagTextureQualityOverrideEnabled";
        if (!settings.TryGetProperty(textureEnabled, out var toggle))
            Console.WriteLine($"{textureEnabled} = unset");
        else
        {
            Console.WriteLine($"{textureEnabled} = {SavedBoolean(toggle)?.ToString() ?? "invalid boolean"}");
        }

        ReadOnlySpan<string> flags =
        [
            "DFIntTextureQualityOverride",
            "DFIntCSGLevelOfDetailSwitchingDistance",
            "DFIntCSGLevelOfDetailSwitchingDistanceL12",
            "DFIntCSGLevelOfDetailSwitchingDistanceL23",
            "DFIntCSGLevelOfDetailSwitchingDistanceL34",
            "FIntDebugForceMSAASamples"
        ];
        foreach (string flag in flags)
        {
            string result = "unset";
            if (settings.TryGetProperty(flag, out var property))
            {
                int value = 0;
                bool valid = property.ValueKind == JsonValueKind.String
                    ? int.TryParse(property.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                    : property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out value);
                result = valid ? value.ToString(CultureInfo.InvariantCulture) : "invalid integer";
            }
            Console.WriteLine($"{flag} = {result}");
        }
    }
    if (startedUtc is DateTime started && File.GetLastWriteTimeUtc(path) >= started)
        Console.WriteLine("The file changed at or after Player startup. Restart Roblox before testing.");
    Console.WriteLine("These are values saved on disk. The running client may use different settings.");
    return 0;
}

static bool? SavedBoolean(JsonElement value) => value.ValueKind switch
{
    JsonValueKind.True => true,
    JsonValueKind.False => false,
    JsonValueKind.String when bool.TryParse(value.GetString(), out bool enabled) => enabled,
    _ => null
};

static string SavedRendererPreference(JsonElement settings)
{
    string? requested = null;
    bool invalid = false;
    foreach (var (flag, name) in Renderer.Preferences)
    {
        if (!settings.TryGetProperty(flag, out var setting)) continue;
        bool? enabled = SavedBoolean(setting);
        if (enabled == null) invalid = true;
        if (enabled != true) continue;
        if (requested != null) return "conflicting flags";
        requested = name;
    }
    return invalid ? "invalid flag value" : requested ?? "Automatic";
}

static int Apply(string mode, string path)
{
    string? selected = mode.ToLowerInvariant() switch
    {
        "auto" => null,
        "d3d11" => Renderer.Direct3D11Flag,
        "vulkan" => Renderer.VulkanFlag,
        "opengl" => Renderer.OpenGLFlag,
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
    byte[] original = [];
    if (exists)
    {
        using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        original = ReadSettings(input);
    }
    JsonObject settings = exists
        ? JsonNode.Parse(JsonWithoutBom(original).Span, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject ?? throw new InvalidDataException("Expected JSON object")
        : new();
    bool changed = false;
    foreach (var (flag, _) in Renderer.Preferences)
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
            if (!MatchesSettings(path, original))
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

static byte[] ReadSettings(FileStream file)
{
    const int maxSettingsBytes = 4 * 1024 * 1024;
    long size = file.Length;
    if (size > maxSettingsBytes)
        throw new InvalidDataException("ClientAppSettings.json exceeds the 4 MiB limit.");

    byte[] bytes = new byte[(int)size];
    file.ReadExactly(bytes);
    if (file.ReadByte() != -1)
        throw new IOException("Settings changed while reading. Retry.");
    return bytes;
}

static ReadOnlyMemory<byte> JsonWithoutBom(byte[] bytes)
{
    ReadOnlyMemory<byte> json = bytes;
    return json.Span.StartsWith(System.Text.Encoding.UTF8.Preamble) ? json[3..] : json;
}

static bool MatchesSettings(string path, ReadOnlySpan<byte> original)
{
    using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
    if (input.Length != original.Length) return false;

    Span<byte> buffer = stackalloc byte[8192];
    while (!original.IsEmpty)
    {
        int length = Math.Min(original.Length, buffer.Length);
        var chunk = buffer[..length];
        if (input.ReadAtLeast(chunk, length, throwIfEndOfStream: false) != length ||
            !chunk.SequenceEqual(original[..length]))
            return false;
        original = original[length..];
    }
    return input.ReadByte() == -1;
}

static bool Enabled(JsonNode? node) => node is JsonValue value &&
    ((value.TryGetValue<bool>(out bool enabled) && enabled) ||
     (value.TryGetValue<string>(out var text) && bool.TryParse(text, out var parsed) && parsed));
