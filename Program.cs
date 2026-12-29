using System.Text.Json;
using System.Text.Json.Nodes;

if (args.Length != 2 || !OperatingSystem.IsWindows())
{
    Console.WriteLine("Usage (Windows): RoCore <auto|d3d11|vulkan|opengl> <ClientAppSettings.json path>");
    return 1;
}
string[] flags = ["FFlagDebugGraphicsPreferD3D11", "FFlagDebugGraphicsPreferVulkan", "FFlagDebugGraphicsPreferOpenGL"];
int selected = Array.IndexOf(new[] {"auto", "d3d11", "vulkan", "opengl"}, args[0].ToLowerInvariant());
if (selected < 0) return 1;
string? temp = null;
try
{
    string path = Path.GetFullPath(args[1]);
    if (!Path.GetFileName(path).Equals("ClientAppSettings.json", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Expected ClientAppSettings.json");
    bool exists = File.Exists(path);
    string? original = exists ? File.ReadAllText(path) : null;
    JsonObject settings = original is null ? new() :
        JsonNode.Parse(original) as JsonObject ?? throw new InvalidDataException("Expected JSON object");
    foreach (string flag in flags) settings.Remove(flag);
    if (selected > 0) settings[flags[selected - 1]] = true;
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    File.WriteAllText(temp, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    if (exists)
        File.Replace(temp, path, path + "." + Guid.NewGuid().ToString("N") + ".bak");
    else
        File.Move(temp, path);
    Console.WriteLine("Renderer preference saved. Restart Roblox and verify actual renderer. Existing settings preserved except renderer preferences.");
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
