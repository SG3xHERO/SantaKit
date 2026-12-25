using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

/// <summary>
/// Starts a test game on the second monitor, behind everything else, without taking the keyboard or mouse from whoever is working.
/// </summary>
public static class QuietWindow
{
    const string MonitorKey = "UnitySelectMonitor_h17969598"; // where Unity remembers the monitor to start on
    const string SavedKey = "SantaKitMonitorBefore";          // the player's own choice, while we borrow the setting
    const int ExtendedStyle = -20, NoActivate = 0x08000000;

    public static Process Start(string exe, string args, string folder, int slot, string company)
    {
        int second = 0;
        for (int i = 0; i < Screen.AllScreens.Length; i++)
            if (!Screen.AllScreens[i].Primary) second = i;
        if (second == 0) return Launch(exe, args, folder, slot);

        // Several test games can start at once. Only the first one saves the player's choice, and whoever is done first puts it back.
        using (var settings = Registry.CurrentUser.CreateSubKey(@"Software\" + company + @"\Long Live Santa!"))
        using (var turn = new Mutex(false, "SantaKitMonitor"))
        {
            WaitFor(turn);
            try
            {
                if (settings.GetValue(SavedKey) == null) settings.SetValue(SavedKey, (settings.GetValue(MonitorKey) ?? "").ToString());
                settings.SetValue(MonitorKey, second, RegistryValueKind.DWord);
            }
            finally { turn.ReleaseMutex(); }
            try { return Launch(exe, args, folder, slot); }
            finally
            {
                WaitFor(turn);
                try { PutMonitorBack(settings); }
                finally { turn.ReleaseMutex(); }
            }
        }
    }

    static void PutMonitorBack(RegistryKey settings)
    {
        var saved = settings.GetValue(SavedKey) as string;
        if (saved == null) return;
        if (saved == "") settings.DeleteValue(MonitorKey, false);
        else settings.SetValue(MonitorKey, int.Parse(saved), RegistryValueKind.DWord);
        settings.DeleteValue(SavedKey, false);
    }

    static void WaitFor(Mutex turn)
    {
        try { turn.WaitOne(); }
        catch (AbandonedMutexException) { } // the other run was closed. It is our turn all the same
    }

    static Process Launch(string exe, string args, string folder, int slot)
    {
        var inFront = WindowInUse();
        var startup = new StartupInfo { flags = 1, show = 4 }; // show it, but do not make it the active window
        startup.size = Marshal.SizeOf(startup);
        ProcessInfo info;
        if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, folder, ref startup, out info))
            throw new Exception("Could not start the game");
        var process = Process.GetProcessById(info.processId);
        var keepOpen = process.Handle; // so that its exit code can still be read later
        CloseHandle(info.thread);
        CloseHandle(info.process);

        var screen = Screen.PrimaryScreen;
        foreach (var s in Screen.AllScreens)
            if (!s.Primary) screen = s;

        // The game tries to come to the front while it starts. Hand the focus back each time.
        var clock = Stopwatch.StartNew();
        var game = IntPtr.Zero;
        while (clock.ElapsedMilliseconds < 5000 && !process.HasExited)
        {
            if (game == IntPtr.Zero) game = GameWindowOf(info.processId);
            if (game != IntPtr.Zero)
            {
                if (GetForegroundWindow() == game) SetForegroundWindow(inFront);
                if (clock.ElapsedMilliseconds > 1500 && process.Responding) // these calls wait for the game, which is busy at first
                {
                    int style = GetWindowLong(game, ExtendedStyle);
                    if ((style & NoActivate) == 0) SetWindowLong(game, ExtendedStyle, style | NoActivate);
                    Box at;
                    GetWindowRect(game, out at);
                    if (!screen.Bounds.Contains(at.left, at.top))
                        SetWindowPos(game, (IntPtr)1, screen.WorkingArea.X + slot * 60, screen.WorkingArea.Y + slot * 40, 0, 0, 0x4011);
                }
            }
            Thread.Sleep(5);
        }
        return process;
    }

    static IntPtr GameWindowOf(int processId)
    {
        var found = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            int id;
            GetWindowThreadProcessId(window, out id);
            if (id != processId || !IsGame(window)) return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    // The window somebody is working in, and not another test game that is just starting.
    static IntPtr WindowInUse()
    {
        var front = GetForegroundWindow();
        if (!IsGame(front)) return front;
        var next = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindowTextLength(window) == 0 || IsGame(window)) return true;
            next = window;
            return false;
        }, IntPtr.Zero);
        return next;
    }

    static bool IsGame(IntPtr window)
    {
        var name = new StringBuilder(40);
        GetClassName(window, name, 40);
        return name.ToString() == "UnityWndClass";
    }

    // ---- Windows ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int size;
        public string reserved, desktop, title;
        public int x, y, width, height, columns, rows, fill, flags;
        public short show, reserved2;
        public IntPtr reserved3, input, output, error;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process, thread; public int processId, threadId; }

    [StructLayout(LayoutKind.Sequential)]
    struct Box { public int left, top, right, bottom; }

    delegate bool EachWindow(IntPtr window, IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder line, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string folder, ref StartupInfo s, out ProcessInfo p);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr data);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int max);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box box);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
