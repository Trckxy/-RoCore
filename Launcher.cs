using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class Launcher
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint owner, string message, string title, uint type);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowExW(nint parent, nint after, string? className, string title);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint id);

    [DllImport("user32.dll")]
    private static extern int IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern int IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern int ShowWindowAsync(nint window, int command);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int SetForegroundWindow(nint window);

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, int inheritHandle, uint id);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern int QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, ref char path, ref int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellExecuteInfo
    {
        public uint Size;
        public uint Mask;
        public nint Window;
        public nint Verb;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string File;
        public nint Parameters;
        public nint Directory;
        public int Show;
        public nint Instance;
        public nint IdList;
        public nint Class;
        public nint ClassKey;
        public uint HotKey;
        public nint IconOrMonitor;
        public nint Process;
    }

    [DllImport("shell32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int ShellExecuteExW(ref ShellExecuteInfo info);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(nint reserved, uint flags);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();

    private enum Resume { Missing, Requested, Failed }
    private enum ShortcutLaunch { Failed, Opened, Cancelled }

    // Avoid a process list scan on a normal cold launch. A title alone is not enough.
    private static Resume ResumePlayer()
    {
        nint window = 0;
        // A hidden or unrelated window can have the same title. Bound retries
        // in case windows keep changing order during the search.
        var fallback = Resume.Missing;
        for (int i = 0; i < 16; i++)
        {
            window = FindWindowExW(0, window, null, "Roblox");
            if (window == 0) break;
            var result = TryResume(window);
            if (result == Resume.Requested) return result;
            if (result == Resume.Failed) fallback = Resume.Failed;
        }
        return fallback;
    }

    private static Resume TryResume(nint window)
    {
        if (IsWindowVisible(window) == 0 ||
            GetWindowThreadProcessId(window, out uint id) == 0) return Resume.Missing;
        try
        {
            const uint queryLimitedInformation = 0x1000;
            using var player = OpenProcess(queryLimitedInformation, 0, id);
            if (player.IsInvalid || !IsPlayer(player) || !StillOwned(window, id))
                return Resume.Missing;
            const int restore = 9;
            bool minimized = IsIconic(window) != 0;
            if (!minimized && GetForegroundWindow() == window) return Resume.Requested;
            if (minimized && ShowWindowAsync(window, restore) == 0)
            {
                if (!StillOwned(window, id)) return Resume.Missing;
                if (IsIconic(window) != 0) return Resume.Failed;
            }
            if (!StillOwned(window, id)) return Resume.Missing;
            // Windows can flash the taskbar instead of transferring focus.
            SetForegroundWindow(window);
            return StillOwned(window, id) ? Resume.Requested : Resume.Missing;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return Resume.Missing; // The window may have closed during the lookup.
        }
    }

    private static bool IsPlayer(SafeProcessHandle player)
    {
        Span<char> path = stackalloc char[512];
        int size = path.Length;
        if (QueryFullProcessImageNameW(player, 0, ref MemoryMarshal.GetReference(path), ref size) == 0)
        {
            const int insufficientBuffer = 122;
            if (Marshal.GetLastPInvokeError() != insufficientBuffer) return false;

            // Use the same process handle for paths that need a larger buffer.
            path = new char[32768];
            size = path.Length;
            if (QueryFullProcessImageNameW(player, 0, ref MemoryMarshal.GetReference(path), ref size) == 0)
                return false;
        }
        return Path.GetFileName(path[..size]).Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase);
    }

    private static bool StillOwned(nint window, uint id) =>
        GetWindowThreadProcessId(window, out uint owner) != 0 && owner == id;

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) return 1;
        // Never forward command-line data to the shell.
        if (args.Length != 0)
            return Fail("For renderer settings and benchmarks, use RoCoreTools.exe.");

        switch (ResumePlayer())
        {
            case Resume.Requested: return 0;
            case Resume.Failed: return Fail("Roblox is running, but Windows couldn't restore it. Select Roblox on the taskbar.");
        }

        ReadOnlySpan<Environment.SpecialFolder> folders = [Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms];
        bool shortcutFailed = false;
        foreach (var folder in folders)
        {
            string programs = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(programs)) continue;
            string shortcut = Path.Combine(programs, "Roblox", "Roblox Player.lnk");
            if (!File.Exists(shortcut)) continue;
            // Let the installed shortcut handle client updates and startup arguments.
            switch (LaunchShortcut(shortcut))
            {
                case ShortcutLaunch.Opened: return 0;
                case ShortcutLaunch.Cancelled: return 1;
            }
            shortcutFailed = true;
        }
        return Fail(shortcutFailed
            ? "Windows could not open the Roblox Player shortcut. Check it in the Start menu."
            : "Roblox Player shortcut missing. Check the desktop Player installation in your Windows Start menu.");
    }

    private static ShortcutLaunch LaunchShortcut(string shortcut)
    {
        const uint apartmentThreaded = 0x2;
        const uint disableOle1Dde = 0x4;
        if (CoInitializeEx(0, apartmentThreaded | disableOle1Dde) < 0) return ShortcutLaunch.Failed;

        try
        {
            const uint noAsync = 0x100;
            const uint noErrorUi = 0x400;
            const int showNormal = 1;
            // Finish shell handoff before exiting. No child process handle is needed.
            var info = new ShellExecuteInfo
            {
                Size = (uint)Marshal.SizeOf<ShellExecuteInfo>(),
                Mask = noAsync | noErrorUi,
                File = shortcut,
                Show = showNormal
            };
            if (ShellExecuteExW(ref info) != 0) return ShortcutLaunch.Opened;
            const int cancelled = 1223;
            return Marshal.GetLastPInvokeError() == cancelled
                ? ShortcutLaunch.Cancelled
                : ShortcutLaunch.Failed;
        }
        finally
        {
            CoUninitialize();
        }
    }

    private static int Fail(string message)
    {
        MessageBoxW(0, message, "RoCore", 0x30);
        return 1;
    }
}
