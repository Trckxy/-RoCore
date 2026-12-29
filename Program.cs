using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

if (args.Length != 2 || !OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("Usage (Windows): RoCore <auto|d3d11|vulkan|opengl> <ClientAppSettings.json path>");
    return 1;
}
const string prefix = "FFlagDebugGraphicsPrefer";
string[] flags = [prefix + "D3D11", prefix + "Vulkan", prefix + "OpenGL"];
string? selected = args[0].ToLowerInvariant() switch
{
    "auto" => null,
    "d3d11" => flags[0],
    "vulkan" => flags[1],
    "opengl" => flags[2],
    _ => ""
};
if (selected == "")
{
    Console.Error.WriteLine("Unknown renderer.");
    return 1;
}
string? temp = null;
try
{
    string path = Path.GetFullPath(args[1]);
    if (!Path.GetFileName(path).Equals("ClientAppSettings.json", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Expected ClientAppSettings.json");
    foreach (string name in new[] { "RobloxPlayerBeta", "Bloxstrap" })
    {
        var processes = Process.GetProcessesByName(name);
        try
        {
            if (processes.Length > 0)
                throw new InvalidOperationException("Close Roblox and Bloxstrap before changing settings.");
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }
    bool exists = File.Exists(path);
    JsonObject settings;
    if (exists)
    {
        using var input = File.OpenRead(path);
        settings = JsonNode.Parse(input) as JsonObject ?? throw new InvalidDataException("Expected JSON object");
    }
    else settings = new();

    bool IsEnabled(string flag) => settings[flag] is JsonValue value &&
        ((value.TryGetValue<bool>(out bool enabled) && enabled) ||
         (value.TryGetValue<string>(out string? text) && bool.TryParse(text, out bool parsed) && parsed));
    if (flags.All(flag => flag == selected ? IsEnabled(flag) : !settings.ContainsKey(flag)))
    {
        Console.WriteLine("Renderer preference already set. No files changed.");
        return 0;
    }
    JsonObject snapshot = (JsonObject)settings.DeepClone();
    foreach (string flag in flags)
    {
        if (flag != selected)
            settings.Remove(flag);
        else if (!IsEnabled(flag))
            settings[flag] = true;
    }
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        JsonSerializer.Serialize(output, settings, new JsonSerializerOptions { WriteIndented = true });
    if (exists)
    {
        using (var current = File.OpenRead(path))
        {
            if (!JsonNode.DeepEquals(snapshot, JsonNode.Parse(current)))
                throw new IOException("Settings changed during the operation. Retry after closing the launcher.");
        }
        File.Replace(temp, path, path + "." + Guid.NewGuid().ToString("N") + ".bak");
    }
    else
        File.Move(temp, path);
    temp = null;
    Console.WriteLine("Renderer preference saved. Restart Roblox and verify actual renderer.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
finally
{
    if (temp is not null) try { File.Delete(temp); } catch (IOException) {} catch (UnauthorizedAccessException) {}
}
