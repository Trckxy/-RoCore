# RoCore 0.4.3 | Windows x64

## Play

For a signed release, use **RoCore-win-x64-signed** from a trusted [Windows build](https://github.com/Trckxy/-RoCore/actions/workflows/renderer.yml). Verify the publisher in the extracted executable's Properties → Digital Signatures before opening it. Leave blocked downloads blocked. If a visible or minimized window titled Roblox belongs to RobloxPlayerBeta, RoCore asks Windows to restore or focus it and exits without launching the shortcut again. Windows may flash the taskbar instead. This only skips redundant launch work and does not reduce in-game CPU time. If no matching window is found, it opens the registered Start menu shortcut under Programs → Roblox → Roblox Player and exits. Only errors show a dialog. The desktop Player is required. Custom shortcuts, Store installs and third-party launchers are outside this launch path.

RoCore leaves current graphics preferences in place. If you have already tuned the active client, Roblox can use those preferences as usual. An update may reset version-specific settings. Launching alone has no proven FPS benefit. RoCore does not change Windows priorities, install services, lower quality or force a renderer. Routine builds are labeled **-unsigned**. Only a successful signing job produces **-signed** downloads. Keep Windows protections enabled.

## Optional geometry LOD experiment

[ClientAppSettings.json](presets/lod/ClientAppSettings.json) requests earlier detail transitions for eligible distant geometry. Roblox [documents automatic detail](https://create.roblox.com/docs/reference/engine/enums/RenderFidelity) at 250 and 500 studs. This trial uses 200 and 400 for the first two [allowlisted CSG distances](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569). [Closer second transition](presets/lod-closer/ClientAppSettings.json) keeps the first request at 200 and moves the second to 300. This isolates one change for testing on integrated graphics. Eligible distant geometry may switch detail earlier, with more visible changes in silhouettes. Both are manual presets and touch only the same two geometry keys. Roblox documents automatic render fidelity separately from the FastFlag implementation, so the observed transition distances may differ from the requested values.

1. For the desktop Player, locate RobloxPlayerBeta.exe through Task Manager → Open file location. Close Roblox before editing. Use the ClientSettings folder beside that executable, creating the folder if needed.
2. If ClientAppSettings.json is absent, copy the preset there. If it exists, back it up outside ClientSettings and merge only the two keys into its JSON object, replacing existing values without duplicating keys. Skip the edit if unsure. The settings apply across experiences in this Player version. Updates can change the folder.
3. On Intel N97, compare your original settings, 200/400, and 200/300 at the same manual graphics level in the 4–7 range. Restart Roblox after each change. Use the same view and movement route on a Bakon Classic Plus map with distant geometry. Keep the renderer, resolution, and FPS cap fixed. Compare FPS and p99 frame time, then repeat the original settings to check for drift. Check silhouettes and detail jumps on the route. The menu may show little difference. Keep the trial only if the improvement repeats and distant detail still looks acceptable.
4. If frame times are high, check GPU Busy in [Intel PresentMon](https://game.intel.com/gb/intel-presentmon/) in a separate diagnostic run. If GPU Busy drops but p99 is similar, the scene may still be limited by another part of the frame. Compare before changing a second setting.
5. To undo, close Roblox. Remove only the file you added or restore the original two values from backup, deleting keys that were previously absent. Preserve any later unrelated edits. The renderer reset in Tools leaves LOD alone.

## Optional LOD presets with texture quality

Both presets use the 200/400 geometry LOD. They enable Roblox's [allowlisted texture override](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569) and differ only in the requested texture level.

| Preset | Geometry LOD | Texture level |
| --- | --- | --- |
| [High textures](presets/lod-textures-high/ClientAppSettings.json) | 200 / 400 | 3 |
| [Medium textures](presets/lod-textures-medium/ClientAppSettings.json) | 200 / 400 | 2 |

Choose one file from the **RoCore-graphics-presets** artifact or the links above. Follow the LOD installation steps and merge the four keys if a settings file already exists. Restart Roblox after each swap. Compare at the same graphics level, renderer, resolution, scene, and FPS cap. Use the regular 200/400 preset without the texture override keys when you want Roblox to choose texture quality. For rollback, restore the prior values of the four edited keys and remove any of those keys that were absent before the experiment.

## Optional 2× MSAA experiment

[2× MSAA preset](presets/msaa-2x/ClientAppSettings.json) requests two anti-aliasing samples through Roblox's [allowlisted flag](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569). It changes only the MSAA request. Depending on the client and renderer, Roblox may already select two samples or fewer, or may disregard the request. Inspect edges in motion and use measurements to decide whether to keep it.

The **RoCore-graphics-presets** artifact in [Windows builds](https://github.com/Trckxy/-RoCore/actions/workflows/renderer.yml) packages this file and the two LOD presets in separate folders. Use one experiment at a time. Each folder has its own ClientAppSettings.json.

1. In Bakon Classic Plus, use manual graphics level 6 and hold the renderer, fullscreen mode, resolution and FPS cap fixed. Record normal FPS, the lowest recurring dip and roughly how often it happens during a 60-second route.
2. Confirm the active install through Task Manager → RobloxPlayerBeta.exe → Open file location. Close Roblox and copy or merge only the new preset's key into the ClientSettings folder there. Back up any existing JSON first. For an MSAA-only trial, restore any LOD changes from earlier trials before starting.
3. Restart Roblox, confirm Task Manager still opens the same version folder and inspect ClientSettings/ClientAppSettings.json there to confirm the requested value is present. A saved value shows what was requested. Look for an observable difference in edge smoothing and compare the same route twice.
4. Restore the prior value or remove the key if it was absent originally. Repeat your stock run before choosing a preset. A dip that still reaches the same FPS at the same interval remains open even if normal FPS improves.

With Roblox open, choose **5** in RoCoreTools or run `RoCoreTools.exe settings`. The tool checks the settings file beside the one running desktop Player and prints the saved renderer preference, LOD, texture override and MSAA values. For a backend comparison, use option **1** for the logged renderer hint and option **5** to check the saved preference. Mark a run inconclusive if those disagree or the log is unclear. For the combined LOD presets, check that the texture override is enabled and the texture level is 3 (High) or 2 (Medium). If Roblox is closed or the running executable cannot be identified, run `RoCoreTools.exe settings "<full path to ClientAppSettings.json>"` to inspect a specific file. A saved override is a request to Roblox. Use the same route and observe the effect before treating it as a performance change.

## Test CPU usage

Open one desktop Roblox Player and wait for the scene to load. Open **RoCoreTools.exe** and choose **4**. This optional test works without renderer detection. You can also run `RoCoreTools.exe cpu`.

1. Press Enter and return to the game within 10 seconds. Leave it in front for 45 seconds. The tool measures 30 seconds after the initial delay.
2. Return to Tools to see average Roblox CPU usage. Keep the FPS limit and graphics unchanged.

The tool reads process CPU time twice and divides the difference by elapsed time and active logical processors. It checks focus once per second for 30 seconds and exits the measurement if the game loses focus. The result is the Player's share of system CPU time, which can differ from Task Manager. It never writes settings.

## Optional performance testing

Download **RoCoreTools-win-x64-signed** separately only if you want to compare renderers or manage preferences. The launcher runs independently. The tools can request a renderer and compare captures, but cannot guarantee Roblox uses a preference or determine which renderer is best without measurements.

1. After playing Roblox, open RoCoreTools.exe for an automatic read-only check. Press **1** to refresh or Enter to exit. Check the timestamp. This reads the newest desktop Player log locally, even if the game is closed. If it suggests DirectX 11, skip a redundant DirectX 11 trial.
2. Close Roblox and Bloxstrap before switching. Open RoCoreTools again. Choose **2** to change renderer, then **1** for Automatic, **2** for DirectX 11, **3** for Vulkan or **4** for OpenGL. Alternative backends are experimental. Pick the correct numbered path to apply, or press Enter to cancel. For multiple versions, check the running Player's file location in Task Manager before closing it. Use the folder containing that exact RobloxPlayerBeta.exe. Only select Bloxstrap if you launch through it.
3. Restart Roblox. Play the same scene, then reopen RoCoreTools. Check that the log is from this run. If the hint hasn't changed or is unknown, leave the comparison unconfirmed. New client versions may change the folder or log format.

Discovery checks version folders under the current user's local Roblox installation and the default Bloxstrap install with Bloxstrap.exe present. No Studio or Store app support. For custom installations supply a full settings path.

## Undo

Choosing **2**, then **1** and confirming the installation removes only RoCore's three renderer keys. It preserves other settings. Existing files get a uniquely named .bak beside the original on changes. To restore the exact previous file, close the game and launcher, save a copy of any newer edits and copy the relevant backup over ClientAppSettings.json. A first-time file has no backup. Automatic leaves other flags alone even if they affect rendering.

RoCore checks running processes before writing and rechecks the original bytes before replacement. Avoid editing the file concurrently. Another writer could still replace it during the final step.

## Compare the same scene

Use the Bakon Play menu or another repeatable scene. Keep the camera, quality, resolution, FPS cap and recording settings fixed. Warm up for 60 seconds and observe for 60 seconds. Compare a baseline, a different renderer and a repeat baseline. Treat the typical FPS you see as an estimate. Repeat small differences. Discard crashes, visual glitches and unclear switches. Confirm any consistent gain in actual gameplay before keeping the setting.

Option **3** compares two optional [Intel PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) per-frame exports offline. Paste the baseline path first, then the trial. Use comma-delimited files with Application, ProcessID, SwapChainAddress and MsBetweenPresents (preferred) or FrameTime in milliseconds. Use the same metric for each file. Capture one RobloxPlayerBeta.exe process and swap chain, at least 100 samples and 10 seconds. Stop the recording before comparing. RoCoreTools accepts per-frame CSVs up to 256 MiB.

FPS equals the count of measured intervals divided by total seconds. The 99th percentile (p99) is the nearest-rank frame time. Lower p99 means shorter slow frames. Worst one-second FPS is the lowest rate over a rolling window of whole frame intervals spanning at least one second. A single long freeze can also lower that number. Compare the averages and slow periods across repeat runs. CSV data alone cannot identify the renderer or prove stability.

## Command line

```powershell
.\RoCoreTools.exe status
.\RoCoreTools.exe vulkan "C:\path\to\ClientSettings\ClientAppSettings.json"
.\RoCoreTools.exe auto "C:\path\to\ClientSettings\ClientAppSettings.json"
.\RoCoreTools.exe compare "baseline.csv" "trial.csv"
```

Use the actual settings path. A missing file is created when applying a specific preference. RoCoreTools reads or edits settings files up to 4 MiB. Exit codes are 0 for success, 1 for errors and 2 for unknown log evidence. Status reads up to 50,000 lines or 4 Mi decoded characters for graphics markers and never prints raw logs. It reports unknown if either limit cuts off the scan before the end of the log. Status reports unknown if the latest logs tie or if any discovered settings file is as new as or newer than the log's creation or last update. This conservative check can include another installed version. Restart the Player and check again. Custom paths outside discovery are not checked for freshness. A marker can reflect initialization before a fallback.

Build with the .NET 10 SDK using `dotnet build -c Release`. For the native Windows executable, install the Visual Studio C++ desktop build tools and run `dotnet publish -c Release -r win-x64 -p:PublishAot=true`. Add `-p:ToolsBuild=true` to build the optional tools. CI uses a stand-in shortcut for launch tests. CI tests discovery and logs with synthetic fixtures and exercises the published executable against temporary files. Manual workflow runs also compare 20 warm launches each of the native and trimmed builds, alternating the order on one Windows runner. This measures RoCore checking an unchanged file and exiting, independent of Roblox load times.

[Roblox FastFlag allowlist](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569) · [Player log locations](https://en.help.roblox.com/hc/en-us/articles/360016022492-How-to-Retrieve-Roblox-Studio-Logs)

## Windows signing setup for maintainers

A maintainer with an existing [Microsoft Artifact Signing Public Trust profile](https://learn.microsoft.com/azure/artifact-signing/quickstart) can enable release signing. The service requires identity validation and may incur charges. Review the publisher name that will be public. Never submit keys, passwords or identity documents to the repository.

1. In GitHub Settings → Environments, configure **windows-signing**. Restrict deployments to the main branch only, protect the workflow on main, and require a trusted reviewer where available. Do this before granting Azure access.
2. Configure [Azure workload federation](https://github.com/Azure/artifact-signing-action/blob/main/docs/OIDC.md) for the environment. Use issuer `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange` and subject `repo:Trckxy/-RoCore:environment:windows-signing` (match GitHub casing). Grant the application only **Artifact Signing Certificate Profile Signer** on the chosen profile.
3. Set these GitHub environment variables under **windows-signing**.

| Variable | Value |
| --- | --- |
| AZURE_CLIENT_ID | Application client ID |
| AZURE_TENANT_ID | Directory ID |
| AZURE_SUBSCRIPTION_ID | Subscription ID |
| SIGNING_ENDPOINT | Regional service URL copied from the signing account |
| SIGNING_ACCOUNT | Signing account name |
| SIGNING_PROFILE | Public Trust certificate profile name |
| SIGNING_PUBLISHER | Exact certificate subject simple name, including case |

4. Review the main commit. In Actions → Renderer tests → Run workflow, select main and enable signing. The signing job receives the two tested executables from that run. Both must pass Windows signature, publisher and timestamp checks before either signed artifact uploads. The job logs the final SHA-256 hashes. Failed signing leaves only the unsigned build outputs.

Signing identifies the publisher and protects file integrity. Chrome or Windows may still warn about a signed download.
