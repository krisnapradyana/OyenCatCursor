using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Windows.Forms;

namespace Oyen;

/// Oyen.exe              run the cat
/// Oyen.exe --quit       ask the running cat to quit
/// Oyen.exe --pause      pause or resume the running cat
/// Oyen.exe --set size=Large coat=Calico   change settings, also of a running cat
/// Oyen.exe --demo 10    animate along a made-up path for 10 seconds; the mouse is not touched
/// Oyen.exe --still 10   same, with a pointer that never moves (for measuring idle CPU)
/// Oyen.exe --nap 10     like --still, but falls asleep almost at once
/// Oyen.exe --log        run the cat and print the events it reacts to
/// Oyen.exe --watchdog N (internal) wait for process N to end, then restore the cursor
static class Program
{
    const string MutexName = @"Local\OyenCat", QuitName = @"Local\OyenCatQuit", PauseName = @"Local\OyenCatPause", ReloadName = @"Local\OyenCatReload";

    [STAThread]
    static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "";
        if (mode == "--watchdog") return Watch(int.Parse(args[1]));
        if (mode == "--selftest") return SelfTest.Run(args[1]);
        if (mode == "--designs") { SelfTest.Designs(args[1]); return 0; }
        if (mode == "--layers") { SelfTest.Layers(args[1], true); return 0; }
        if (mode == "--middle") { SelfTest.MiddleSheet(args[1]); return 0; }
        if (mode == "--roll") { SelfTest.RollSheet(args[1]); return 0; }
        if (mode == "--meow") { SelfTest.MeowSheet(args[1]); return 0; }
        if (mode == "--typing") { SelfTest.TypingSheet(args[1]); return 0; }
        if (mode == "--sounds") { SelfTest.Sounds(args[1]); return 0; }
        if (mode == "--icon") { SelfTest.IconFile(args[1]); return 0; }
        if (mode == "--set") return ChangeSettings(args);
        if (mode is "--quit" or "--pause")
        {
            if (!EventWaitHandle.TryOpenExisting(mode == "--quit" ? QuitName : PauseName, out var running)) return 1;
            using (running) running.Set();
            return 0;
        }
        double demo = mode is "--demo" or "--still" or "--nap" ? double.Parse(args[1], CultureInfo.InvariantCulture) : 0;

        using var mutex = new Mutex(true, MutexName, out bool first);
        if (!first) return 0; // already running
        try { RunCat(demo, mode is "--still" or "--nap", mode == "--log", mode == "--nap"); }
        catch (Exception e)
        {
            Win32.RestoreCursors();
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "oyen-error.log"), e.ToString());
            throw;
        }
        return 0;
    }

    static int ChangeSettings(string[] args)
    {
        var s = Settings.Load(Settings.DefaultPath);
        for (int i = 1; i < args.Length; i++)
        {
            var part = args[i].Split('=', 2);
            var property = typeof(Settings).GetProperty(part[0], System.Reflection.BindingFlags.IgnoreCase | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (part.Length < 2 || property == null) return 2;
            try { property.SetValue(s, Convert.ChangeType(part[1], property.PropertyType)); } catch (FormatException) { return 2; }
        }
        if (!s.Save(Settings.DefaultPath)) return 1;
        if (EventWaitHandle.TryOpenExisting(ReloadName, out var running)) using (running) running.Set();
        return 0;
    }

    static void RunCat(double demoSeconds, bool still, bool log, bool sleepy)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        Win32.RestoreCursors(); // clean up in case an earlier run was cut short

        var settings = Settings.Load(Settings.DefaultPath);
        bool paused = false, fullscreen = false, hidden = false;
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName);
        using var pause = new EventWaitHandle(false, EventResetMode.AutoReset, PauseName);
        using var reload = new EventWaitHandle(false, EventResetMode.AutoReset, ReloadName);
        using var overlay = new Overlay(still ? _ => new Vector2(960, 540) : demoSeconds > 0 ? DemoPath : null) { Log = log, NapAfter = sleepy ? 0.5f : 20f };
        var watchdog = StartWatchdog(); // must exist before the cursor changes
        void ApplyCursor() { if (!hidden) Win32.UseDotCursor(overlay.DeviceDpi / 96f); }

        TrayMenu menu = null;
        using var tray = new NotifyIcon { Text = "Oyen" };

        // Pausing and fullscreen apps both hide the cat and bring the normal arrow back.
        void UpdateVisibility()
        {
            menu.Paused = paused;
            tray.Text = paused ? "Oyen (paused)" : fullscreen ? "Oyen (hidden: fullscreen app)" : "Oyen";
            if (hidden == (paused || fullscreen)) return;
            hidden = !hidden;
            overlay.SetPaused(hidden);
            if (hidden) Win32.RestoreCursors(); else ApplyCursor();
        }
        void TogglePause() { paused = !paused; UpdateVisibility(); }
        void ApplySettings()
        {
            overlay.SetLook(settings.Style(), settings.SizeFactor());
            Sound.SetLevel(settings.SoundLevel(), settings.Style().Voice, settings.KeyboardKind());
            overlay.PortalTravel = settings.PortalTravel;
            overlay.TypeAlong = settings.TypeAlong;
            overlay.PlayDelay = settings.DelaySeconds();
            overlay.PlaySeconds = settings.PlaySeconds();
            overlay.SetYarn(settings.Yarn && demoSeconds == 0);
            var old = tray.Icon;
            tray.Icon = MakeIcon(settings.Style());
            old?.Dispose();
            menu.Sync();
        }
        string keyboard = settings.Keyboard;
        void Changed()
        {
            ApplySettings();
            if (settings.Keyboard != keyboard) { keyboard = settings.Keyboard; Sound.Preview(); } // let the new keyboard be heard
            if (!settings.Save(Settings.DefaultPath)) tray.ShowBalloonTip(4000, "Oyen", "Could not save settings: the program folder is read-only.", ToolTipIcon.Warning);
        }
        void SetAutoStart(bool on)
        {
            try { AutoStart.Set(on); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            { tray.ShowBalloonTip(4000, "Oyen", "Windows did not allow changing the startup list.", ToolTipIcon.Warning); }
        }

        menu = new TrayMenu(settings, Changed, TogglePause, Application.ExitThread, () => AutoStart.Get(), SetAutoStart);
        using var menuOwner = menu;
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => TogglePause();
        ApplySettings();
        overlay.SystemChanged += ApplyCursor;
        overlay.Start();
        ApplyCursor();
        tray.Visible = true;

        var started = Stopwatch.StartNew();
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        var volume = new Volume();
        int ticks = 0;
        bool wasFullscreen = false;
        timer.Tick += (_, _) =>
        {
            if (quit.WaitOne(0) || (demoSeconds > 0 && started.Elapsed.TotalSeconds > demoSeconds)) { Application.ExitThread(); return; }
            ticks++;
            if (volume.Changed()) // looked at ten times a second, so quick presses are each noticed
            {
                float level = volume.Muted ? 0 : volume.Level;
                overlay.Tell($"volume {level:P0}", b => b.VolumeChanged(level));
            }
            if (pause.WaitOne(0)) TogglePause();
            if (reload.WaitOne(0)) { settings.CopyFrom(Settings.Load(Settings.DefaultPath)); ApplySettings(); }
            if (ticks % 5 == 0)
            {
                // Two checks in a row must agree, so switching windows does not make it flicker.
                bool now = settings.HideInFullscreen && Win32.IsFullscreenAppActive();
                if (now == wasFullscreen && now != fullscreen) { fullscreen = now; UpdateVisibility(); }
                wasFullscreen = now;
            }
            if (watchdog.HasExited) { watchdog.Dispose(); watchdog = StartWatchdog(); }
        };
        timer.Start();
        try { Application.Run(); }
        finally
        {
            tray.Visible = false;
            overlay.StopLoop();
            Win32.RestoreCursors();
            Sound.SetLevel(0);
        }
        if (demoSeconds > 0) Console.WriteLine($"demo fps {overlay.Frames / started.Elapsed.TotalSeconds:F1}");
    }

    static Process StartWatchdog()
    {
        var start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false, CreateNoWindow = true };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("--watchdog");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        return Process.Start(start);
    }

    static int Watch(int pid)
    {
        try { using var cat = Process.GetProcessById(pid); cat.WaitForExit(); }
        catch (ArgumentException) { } // already gone
        // If a new cat has already started, the cursor belongs to it.
        if (Mutex.TryOpenExisting(MutexName, out var other)) { other.Dispose(); return 0; }
        return Win32.RestoreCursors() ? 0 : 1;
    }

    static Vector2? DemoPath(double t) => new Vector2(960 + 600 * MathF.Sin((float)t * 1.7f), 520 + 300 * MathF.Sin((float)t * 2.3f));

    static Icon MakeIcon(CatStyle style)
    {
        using var face = TrayMenu.Face(style);
        IntPtr h = face.GetHicon();
        using var borrowed = Icon.FromHandle(h);
        var copy = (Icon)borrowed.Clone();
        Win32.DestroyIcon(h);
        return copy;
    }
}
