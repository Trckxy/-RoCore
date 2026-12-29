# RoCore 0.1.0 (prototype)

Lightweight Windows Roblox renderer preference experiment. Requires .NET 8.
Close Roblox and Bloxstrap before editing. Build with `dotnet build`.
Run with `dotnet run -- auto "C:\path\to\ClientAppSettings.json"` (or d3d11, vulkan, opengl).
Use the settings file managed by your launcher; launchers may overwrite preferences.
Renderer flags are experimental and may be ignored by Roblox. No automatic benchmarking or GPU detection yet. Existing files receive uniquely named backups. Auto removes the three renderer preferences; it does not restore an entire backup. No background service, injection or executable modification.
Compare identical scenes and graphics settings before claiming FPS gains.
