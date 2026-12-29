using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Threading;
using System.Windows.Forms;

namespace Oyen;

/// A transparent window that floats above everything and never takes the focus.
abstract class LayeredWindow : Form
{
    protected virtual bool ClickThrough => true;

    protected LayeredWindow() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x08000000 | (ClickThrough ? 0x20 : 0); // layered, topmost, tool window, no activate
            return p;
        }
    }
}

/// Shows a portal. It lies under the cat and the yarn, and is empty most of the time.
sealed class PortalWindow : LayeredWindow { public PortalWindow() { Text = "Oyen portal"; } }

/// The ball of yarn. Its coloured pixels can be grabbed and thrown; clicks beside it pass through.
sealed class YarnWindow : LayeredWindow
{
    public volatile Yarn Yarn;
    public YarnWindow() { Text = "Oyen yarn"; }
    protected override bool ClickThrough => false;

    // Only the press matters here. From then on the animation thread carries the ball,
    // because mouse messages can arrive late or stop halfway through a drag.
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || Yarn is not { } y) return;
        Win32.GetCursorPos(out var p);
        lock (y) y.Grab(new(p.X, p.Y / CatBrain.GroundY));
    }
}

/// The transparent, click-through window and the thread that animates it.
sealed class Overlay : LayeredWindow
{
    readonly YarnWindow _yarnWindow = new();
    readonly PortalWindow[] _portalWindows = { new(), new() };
    public volatile bool PortalTravel = true;
    public volatile bool TypeAlong;
    volatile bool _wantYarn;

    /// Puts out the ball of yarn, or takes it away.
    public void SetYarn(bool on)
    {
        _wantYarn = on;
        if (!on) _yarnWindow.Hide(); else if (_running.IsSet) _yarnWindow.Show();
    }

    const float BaseScale = 22f; // pixels per cat unit at 100% display scaling

    readonly Func<double, Vector2?> _fakeCursor; // demo mode only: moves the cat, never the mouse
    sealed record Look(CatStyle Style, float Size);
    volatile Look _look = new(CatStyle.Default, 1);
    CatPainter _painter;
    readonly ManualResetEventSlim _running = new(true);
    Thread _thread;
    volatile bool _stop, _systemChanged;
    public event Action SystemChanged;
    public event Action WindowsChanged; // an app went fullscreen or left it, or the screens changed
    public int Frames;
    public float NapAfter = 20f;
    public volatile float PlayDelay = 3;
    public volatile float PlaySeconds = float.PositiveInfinity;
    public bool Log; // print what the cat reacts to
    readonly ConcurrentQueue<Action<CatBrain>> _events = new();

    volatile Action _onGone;
    public volatile bool ArriveByPortal; // the next time it is shown, it comes up out of a portal

    /// The cat jumps into a portal; then is called, on the window's thread, once it is gone.
    public void SendHome(Action then) { _onGone = then; _leave = true; }
    volatile bool _leave;

    /// Passes something that happened to the cat. Safe from any thread.
    public void Tell(string what, Action<CatBrain> action)
    {
        if (!_running.IsSet) return;
        if (Log) Console.WriteLine(what);
        _events.Enqueue(action);
    }

    /// Changes design, coat and size. Takes effect on the next frame.
    public void SetLook(CatStyle style, float size) => _look = new Look(style, size);

    CatBrain NewBrain() => new() { NapAfter = NapAfter, OnCue = Sound.Play };

    void OnMouse(CatBrain brain, int buttons, float wheel)
    {
        for (int i = 0; i < 5; i++)
            for (int up = 0; up < 2; up++)
            {
                if ((buttons >> (2 * i + up) & 1) == 0) continue;
                if (Log) Console.WriteLine($"{(CatButton)i} {(up == 0 ? "down" : "up")}");
                brain.Button((CatButton)i, up == 0);
            }
        if (wheel == 0) return;
        if (Log) Console.WriteLine("scroll");
        brain.Scroll(wheel);
    }

    public Overlay(Func<double, Vector2?> fakeCursor = null)
    {
        _fakeCursor = fakeCursor;
        Text = "Oyen";
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg == Win32.ShellMessage && (int)m.WParam == 2) || m.Msg == 0x7E) WindowsChanged?.Invoke();
        // Settings or display changes can make Windows reload the normal arrow.
        if ((m.Msg == 0x1A || m.Msg == 0x7E) && !_systemChanged)
        {
            _systemChanged = true;
            BeginInvoke(() => { _systemChanged = false; SystemChanged?.Invoke(); });
        }
    }

    public void Start()
    {
        Show();
        var handle = Handle;
        var yarn = _yarnWindow.Handle;
        foreach (var w in _portalWindows) w.Show();
        IntPtr[] portals = { _portalWindows[0].Handle, _portalWindows[1].Handle };
        _thread = new Thread(() => Loop(handle, yarn, portals)) { IsBackground = true, Name = "Cat" };
        _thread.Start();
    }

    public void SetPaused(bool paused)
    {
        if (paused) { _leave = false; _onGone = null; _running.Reset(); Hide(); _yarnWindow.Hide(); foreach (var w in _portalWindows) w.Hide(); }
        else { Show(); foreach (var w in _portalWindows) w.Show(); if (_wantYarn) _yarnWindow.Show(); _running.Set(); }
    }

    public void StopLoop() { _stop = true; _running.Set(); _thread?.Join(1000); }

    void Loop(IntPtr window, IntPtr yarnWindow, IntPtr[] portalWindows)
    {
        var brain = NewBrain();
        Look look = null;
        var clock = Stopwatch.StartNew();
        double last = 0, topmostAt = 0, busyAt = 0;
        float lastScale = 0;
        Canvas canvas = null, yarnCanvas = null, portalCanvas = null;
        var portalShown = new bool[2];
        var yarnPainter = new YarnPainter();
        bool yarnInFront = false, orderKnown = false;
        bool real = _fakeCursor == null;
        IntPtr listener = real ? Win32.CreateMouseListener() : IntPtr.Zero;
        if (real) Win32.ListenToMouse(listener, true);
        Action<int, float> onMouse = (buttons, wheel) => OnMouse(brain, buttons, wheel);
        Action onKey = () => brain.Key();
        bool keys = false; // listening to key presses
        while (!_stop)
        {
            if (!_running.IsSet)
            {
                if (real) Win32.ListenToMouse(listener, false);
                if (keys) { Win32.ListenToKeys(listener, false); keys = false; }
                _running.Wait();
                if (real) Win32.ListenToMouse(listener, true);
                _events.Clear();
                brain = NewBrain();
                if (ArriveByPortal) { ArriveByPortal = false; brain.ArriveByPortal(); }
                last = clock.Elapsed.TotalSeconds;
                lastScale = 0;
            }
            if (look != _look)
            {
                look = _look;
                _painter?.Dispose();
                _painter = new CatPainter(look.Style);
                lastScale = 0; // redraw even if the cat is resting
            }
            if (_leave) { _leave = false; brain.Leave(); }
            double now = clock.Elapsed.TotalSeconds;

            Win32.GetCursorPos(out var p);
            if (_fakeCursor?.Invoke(now) is { } f) { p.X = (int)f.X; p.Y = (int)f.Y; }
            var monitor = Win32.MonitorFromPoint(p, 2);
            var info = new Win32.MONITORINFO { Size = 40 };
            Win32.GetMonitorInfoW(monitor, ref info);
            if (Win32.GetDpiForMonitor(monitor, 0, out int dpi, out _) != 0) dpi = 96;
            float scale = BaseScale * look.Size * dpi / 96f;
            var r = info.Monitor;
            if (real && keys != TypeAlong) { keys = !keys; Win32.ListenToKeys(listener, keys); }
            if (real) Win32.ReadInput(onMouse, onKey);
            while (_events.TryDequeue(out var tell)) tell(brain);
            if (real && now > busyAt) { busyAt = now + 0.1; brain.SetBusy(Win32.IsBusyCursor()); }

            // Yarn
            bool yarnChanged = false;
            if (_wantYarn != (brain.Yarn != null))
            {
                brain.Yarn = _wantYarn ? new Yarn { Position = new(p.X + 5 * scale, p.Y / CatBrain.GroundY), Velocity = new(7 * scale, 0) } : null;
                _yarnWindow.Yarn = brain.Yarn;
                yarnChanged = true; orderKnown = false;
            }
            var yarn = brain.Yarn;
            if (yarn != null) Monitor.Enter(yarn);
            bool changed;
            try
            {
            brain.PawReach = look.Style.PawReach;
            brain.PlaySeconds = PlaySeconds;
            brain.PlayDelay = PlayDelay;
            brain.PortalTravel = PortalTravel;
            if (yarn is { Held: true } && !Win32.IsMainButtonDown()) yarn.Release();
            changed = brain.Step((float)(now - last), new(p.X, p.Y), RectangleF.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), scale);
            if (yarn != null)
            {
                var pointer = new Vector2(p.X, p.Y / CatBrain.GroundY);
                if (yarn.Held) yarn.Carry(brain.YarnSpot, pointer, (float)(now - last)); // after the cat moved, so it never lags behind the paws
                var spot = new Win32.POINT { X = (int)yarn.ScreenPosition.X, Y = (int)yarn.ScreenPosition.Y };
                var room = new Win32.MONITORINFO { Size = 40 };
                Win32.GetMonitorInfoW(Win32.MonitorFromPoint(spot, 2), ref room);
                yarnChanged |= yarn.Step((float)(now - last), RectangleF.FromLTRB(room.Work.Left, room.Work.Top, room.Work.Right, room.Work.Bottom), scale, pointer);
            }
            last = now;
            if (yarn != null && (yarnChanged || scale != lastScale))
            {
                int side = YarnPainter.CanvasSize(scale);
                if (yarnCanvas == null || yarnCanvas.Width != side) { yarnCanvas?.Dispose(); yarnCanvas = new Canvas(side); }
                Present(yarnWindow, yarnCanvas, yarn.ScreenPosition, YarnPainter.OriginY, (x, y) => yarnPainter.Paint(yarnCanvas, yarn, scale, x, y));
            }
            }
            finally { if (yarn != null) Monitor.Exit(yarn); }

            if (_onGone is { } gone && brain.IsGone && !brain.Portals[0].Visible) { _onGone = null; BeginInvoke(gone); }

            // Whichever stands lower on the screen is in front.
            // Portals, on the floor below everything else
            for (int i = 0; i < 2; i++)
            {
                var portal = brain.Portals[i];
                if (!portal.Visible && !portalShown[i]) continue;
                changed = true;
                int side = (int)MathF.Ceiling(PortalPainter.CanvasUnits * scale);
                if (portalCanvas == null || portalCanvas.Width != side) { portalCanvas?.Dispose(); portalCanvas = new Canvas(side); }
                if (portal.Visible && !portalShown[i]) Win32.SetWindowPos(portalWindows[i], yarn == null || yarnInFront ? window : yarnWindow, 0, 0, 0, 0, 0x4013);
                Present(portalWindows[i], portalCanvas, portal.ScreenPosition, PortalPainter.OriginY, (x, y) => { if (portal.Visible) PortalPainter.Paint(portalCanvas, portal, scale, x, y); });
                portalShown[i] = portal.Visible; // when it is over, one last empty picture
            }

            // In the paws, the cat is, so the paws show on top of the ball.
            // Side by side, they keep the order they have, so they do not keep changing places.
            float lower = yarn == null ? 0 : yarn.ScreenPosition.Y - brain.ScreenPosition.Y, margin = 0.12f * scale;
            bool front = yarn is { Held: false } && lower > (!orderKnown ? 0 : yarnInFront ? -margin : margin);
            if (yarn != null && (!orderKnown || front != yarnInFront))
            {
                yarnInFront = front; orderKnown = true;
                Win32.SetWindowPos(yarnInFront ? window : yarnWindow, yarnInFront ? yarnWindow : window, 0, 0, 0, 0, 0x4013);
            }
            if (now > topmostAt)
            {
                topmostAt = now + 2;
                // Keep place, size and focus; do not wait for the window. Only the one in front is raised, and
                // the other is then put right behind it, so the two are never in the wrong order, not even for one frame.
                IntPtr ahead = yarn != null && yarnInFront ? yarnWindow : window;
                Win32.SetWindowPos(ahead, new IntPtr(-1), 0, 0, 0, 0, 0x4013);
                if (yarn != null) Win32.SetWindowPos(yarnInFront ? window : yarnWindow, ahead, 0, 0, 0, 0, 0x4013);
            }
            if (!changed && scale == lastScale)
            {
                if (yarnChanged) { Frames++; WaitForFrame(clock); continue; }
                Thread.Sleep(brain.Napping ? 30 : 15); continue; // resting: only watch the pointer
            }

            int size = (int)MathF.Ceiling(CatPainter.CanvasUnits * scale);
            if (canvas == null || canvas.Width != size) { canvas?.Dispose(); canvas = new Canvas(size); }
            lastScale = scale;
            Present(window, canvas, brain.ScreenPosition, CatPainter.OriginY, (x, y) => _painter.Paint(canvas, brain.Pose, scale, x, y));
            Frames++;
            WaitForFrame(clock);
        }
        canvas?.Dispose();
        yarnCanvas?.Dispose();
        portalCanvas?.Dispose();
        _painter?.Dispose();
        if (keys) Win32.ListenToKeys(listener, false);
        if (real) { Win32.ListenToMouse(listener, false); Win32.DestroyWindow(listener); }
    }

    static void WaitForFrame(Stopwatch clock)
    {
        long before = clock.ElapsedMilliseconds;
        if (Win32.DwmFlush() != 0 || clock.ElapsedMilliseconds == before) Thread.Sleep(4); // screen off or no vsync
    }

    /// Paints a square picture and shows it with its standing point at the given screen position.
    static void Present(IntPtr window, Canvas canvas, Vector2 stand, float originY, Action<float, float> paint)
    {
        int size = canvas.Width;
        var at = stand - new Vector2(size / 2f, size * originY);
        var corner = new Win32.POINT { X = (int)MathF.Floor(at.X), Y = (int)MathF.Floor(at.Y) };
        canvas.Clear();
        paint(size / 2f + at.X - corner.X, size * originY + at.Y - corner.Y);
        var dims = new Size(size, size);
        var origin = new Win32.POINT();
        var blend = new Win32.BLEND { Alpha = 255, Format = 1 };
        Win32.UpdateLayeredWindow(window, IntPtr.Zero, ref corner, ref dims, canvas.Dc, ref origin, 0, ref blend, 2);
    }
}
