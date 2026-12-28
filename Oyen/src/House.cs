using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Windows.Forms;
using static Oyen.HouseMockup;

namespace Oyen;

/// Where things stand in the room for a window of a given size. Everything is measured in "u":
/// one sixth-hundredth of the height, so the furniture grows with the window, and a wider
/// window simply has more floor.
public readonly struct RoomPlan
{
    public readonly float Width, Height, U, FloorY, Scale;
    public readonly RectangleF Walk; // where the cat's feet may be
    public readonly bool Shelf;      // there is room for it between the window and the cat tree

    public RoomPlan(Size client)
    {
        Width = Math.Max(client.Width, 1); Height = Math.Max(client.Height, 1);
        U = Math.Clamp(MathF.Min(Height / 600f, Width / 520f), 0.3f, 3f);
        FloorY = Height - 200 * U;
        Scale = 34 * U;
        Walk = RectangleF.FromLTRB(70 * U, FloorY + 84 * U, Width - 70 * U, Height - 20 * U);
        Shelf = Width >= 800 * U;
    }

    /// The pointer position that makes the cat rest with its feet on a given spot.
    public Vector2 PointerFor(Vector2 feet) => feet + new Vector2(MathF.Cos(1.15f), MathF.Sin(1.15f) * CatBrain.GroundY) * CatBrain.StopDistance * Scale;
}

/// Paints the empty room.
static class HouseRoom
{
    public static void Draw(Graphics g, in RoomPlan p)
    {
        float u = p.U, w = p.Width, fy = p.FloorY;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Fill(g, C(0xF6EBDD), new RectangleF(0, 0, w, fy));
        Fill(g, C(0xEBDCC8), new RectangleF(0, fy - 82 * u, w, 82 * u));
        Fill(g, C(0xDCC9B0), new RectangleF(0, fy - 88 * u, w, 6 * u));
        Fill(g, C(0xD9B68F), new RectangleF(0, fy, w, p.Height - fy));
        using (var plank = new Pen(C(0xC9A47C), 2 * u))
            for (int i = 1; i < 5; i++) g.DrawLine(plank, 0, fy + i * 40 * u, w, fy + i * 40 * u);
        Fill(g, C(0xC39B72), new RectangleF(0, fy, w, 5 * u));

        // The window, on the left
        var l = new HouseMockup.View { G = g, Z = u, X = 0, Y = fy - 400 * u };
        Fill(g, Color.White, l.R(86, 62, 216, 196), 10 * u);
        Fill(g, C(0xBFE3F5), l.R(98, 74, 192, 172), 4 * u);
        Oval(g, C(0xFFE08A), l.Px(250), l.Py(112), 22 * u, 22 * u);
        Oval(g, Color.White, l.Px(150), l.Py(150), 34 * u, 13 * u); Oval(g, Color.White, l.Px(176), l.Py(140), 24 * u, 14 * u);
        Fill(g, C(0x9CCB86), l.R(98, 214, 192, 32));
        Fill(g, Color.White, l.R(190, 74, 8, 172)); Fill(g, Color.White, l.R(98, 156, 192, 8));
        Fill(g, C(0xE9E1D6), l.R(76, 256, 236, 12), 4 * u);

        // Shelf and cat tree, on the right
        var r = new HouseMockup.View { G = g, Z = u, X = w - 980 * u, Y = fy - 400 * u };
        if (p.Shelf)
        {
            Fill(g, C(0xB98B62), r.R(540, 190, 250, 12), 4 * u);
            Fill(g, C(0x9A7150), r.R(560, 202, 8, 22)); Fill(g, C(0x9A7150), r.R(762, 202, 8, 22));
            Fill(g, C(0xD98C5F), r.R(716, 152, 44, 38), 6 * u);
            Oval(g, C(0x7FB77E), r.Px(738), r.Py(132), 30 * u, 24 * u); Oval(g, C(0x6AA56C), r.Px(722), r.Py(118), 14 * u, 18 * u); Oval(g, C(0x6AA56C), r.Px(756), r.Py(120), 13 * u, 16 * u);
            Jar(r, 610, 190, 0);
        }
        Fill(g, C(0x8FB6A0), r.R(800, 438, 150, 16), 7 * u);
        Fill(g, C(0xD6B27C), r.R(862, 160, 26, 280));
        using (var rope = new Pen(C(0xBE9860), 2 * u))
            for (float y = 172; y < 436; y += 12) g.DrawLine(rope, r.Px(862), r.Py(y + 5), r.Px(888), r.Py(y));
        Fill(g, C(0x8FB6A0), r.R(790, 290, 120, 16), 8 * u);
        Fill(g, C(0x8FB6A0), r.R(826, 150, 136, 18), 9 * u);
        Fill(g, C(0x7AA58E), r.R(826, 162, 136, 6), 3 * u);

        // On the floor: bed and bowl at the back, the rug in the middle
        Oval(g, C(0xD9776A), l.Px(190), l.Py(446), 104 * u, 30 * u);
        Oval(g, C(0xF2B9A8), l.Px(190), l.Py(441), 80 * u, 19 * u);
        if (p.Shelf) Bowl(r, 660, 428, 0);
        float rug = MathF.Min(200 * u, w * 0.30f);
        Oval(g, C(0xA9C7D9), w / 2, fy + 132 * u, rug, 46 * u);
        Oval(g, C(0xC2D9E6), w / 2, fy + 132 * u, rug * 0.78f, 33 * u);
    }
}

/// What the cat does by itself at home. It moves an imaginary pointer about the floor at walking
/// pace, and the cat follows that as it follows the real one on the desktop.
public sealed class HomeLife
{
    readonly Random _random;
    Vector2 _spot, _pointer; float _wait, _pace = 3; bool _placed;
    public int Walks; // how often it set off somewhere, for tests

    public HomeLife(int seed = 0) => _random = seed == 0 ? new Random() : new Random(seed);

    /// Where the cat's feet are heading.
    public Vector2 Spot => _spot;

    public Vector2 Step(float dt, in RoomPlan room, CatBrain cat)
    {
        var walk = room.Walk;
        if (!_placed) { _placed = true; _spot = new(walk.Left + walk.Width * 0.5f, walk.Top + walk.Height * 0.55f); _pointer = room.PointerFor(_spot); _wait = 2.5f; }
        if (!walk.Contains(_spot.X, _spot.Y)) { _spot = Inside(walk, _spot); _wait = MathF.Min(_wait, 1); } // the window got smaller
        var goal = room.PointerFor(_spot);
        bool there = Vector2.Distance(_pointer, goal) < 0.5f;
        if (there && cat.Sitting && !cat.Travelling) _wait -= dt;
        if (_wait <= 0)
        {
            double pick = _random.NextDouble();
            if (pick < 0.12) { cat.Button(CatButton.Middle, true); cat.Button(CatButton.Middle, false); _wait = 2 + 3 * _random.NextSingle(); } // a hop on the spot
            else if (pick < 0.20) { cat.Button(_random.Next(2) == 0 ? CatButton.Back : CatButton.Forward, true); _wait = 2 + 3 * _random.NextSingle(); } // a roll
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    var next = new Vector2(walk.Left + walk.Width * _random.NextSingle(), walk.Top + walk.Height * _random.NextSingle());
                    if (i == 7 || Vector2.Distance(next, _spot) > 3 * room.Scale) { _spot = next; break; }
                }
                Walks++;
                _pace = pick > 0.88 ? 9 : 2.4f + 1.4f * _random.NextSingle();          // now and then a dash
                _wait = pick < 0.50 ? 30 + 45 * _random.NextSingle() : 3 + 8 * _random.NextSingle(); // a long rest ends in a nap
            }
            goal = room.PointerFor(_spot);
        }
        var to = goal - _pointer; float d = to.Length(), step = _pace * room.Scale * dt;
        _pointer = d <= step ? goal : _pointer + to / d * step;
        return _pointer;
    }

    static Vector2 Inside(RectangleF r, Vector2 p) => new(Math.Clamp(p.X, r.Left, r.Right), Math.Clamp(p.Y, r.Top, r.Bottom));
}

/// The room with the cat in it, without a window: so it can be tested and drawn into a picture.
sealed class HouseScene : IDisposable
{
    public CatBrain Cat = new();
    public HomeLife Life = new();
    CatPainter _painter; CatStyle _style = CatStyle.Default;
    Canvas _catCanvas, _portalCanvas; Bitmap _room; Size _size; RoomPlan _plan;
    Rectangle _catAt, _dirty;
    Vector2 _feet;
    public Action<Cue> OnCue;

    public RoomPlan Plan => _plan;
    public CatStyle Style { set { if (value == _style && _painter != null) return; _style = value; _painter?.Dispose(); _painter = null; } }

    /// A new visit: the cat comes up out of a portal, or is simply there.
    public void Enter(bool byPortal)
    {
        Cat = new CatBrain { OnCue = c => OnCue?.Invoke(c) }; Life = new HomeLife();
        if (byPortal) Cat.ArriveByPortal();
        _catAt = default;
    }

    /// Advances by dt and returns the part of the window that must be painted again (empty if none).
    public Rectangle Step(float dt, Size client)
    {
        _dirty = Rectangle.Empty;
        if (client.Width < 8 || client.Height < 8) return _dirty;
        if (client != _size || _room == null)
        {
            _size = client; _plan = new RoomPlan(client);
            _room?.Dispose(); _room = new Bitmap(client.Width, client.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(_room)) HouseRoom.Draw(g, _plan);
            _catAt = default; _dirty = new Rectangle(Point.Empty, client);
        }
        _painter ??= new CatPainter(_style);
        Cat.PawReach = _style.PawReach;
        var pointer = Life.Step(dt, _plan, Cat);
        bool changed = Cat.Step(dt, pointer, new RectangleF(0, 0, _plan.Width, _plan.Height), _plan.Scale);
        bool portals = false;
        foreach (var portal in Cat.Portals) portals |= portal.Visible;
        if (portals || _hadPortals) Add(new Rectangle(Point.Empty, client));
        _hadPortals = portals;
        if (!changed && !_catAt.IsEmpty) return _dirty;

        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * _plan.Scale);
        if (_catCanvas == null || _catCanvas.Width != n) { _catCanvas?.Dispose(); _catCanvas = new Canvas(n); }
        _feet = Cat.ScreenPosition;
        var corner = new Point((int)MathF.Floor(_feet.X - n / 2f), (int)MathF.Floor(_feet.Y - n * CatPainter.OriginY));
        _catCanvas.Clear();
        _painter.Paint(_catCanvas, Cat.Pose, _plan.Scale, _feet.X - corner.X, _feet.Y - corner.Y);
        Add(_catAt); _catAt = new Rectangle(corner, new Size(n, n)); Add(_catAt);
        return _dirty;
    }
    bool _hadPortals;

    void Add(Rectangle r) { if (!r.IsEmpty) _dirty = _dirty.IsEmpty ? r : Rectangle.Union(_dirty, r); }

    public void Draw(Graphics g, Rectangle clip)
    {
        if (_room == null) return;
        clip.Intersect(new Rectangle(Point.Empty, _size));
        if (clip.IsEmpty) return;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(_room, clip, clip, GraphicsUnit.Pixel);
        g.CompositingMode = CompositingMode.SourceOver;
        foreach (var portal in Cat.Portals)
        {
            if (!portal.Visible) continue;
            int side = (int)MathF.Ceiling(PortalPainter.CanvasUnits * _plan.Scale);
            if (_portalCanvas == null || _portalCanvas.Width != side) { _portalCanvas?.Dispose(); _portalCanvas = new Canvas(side); }
            var at = portal.ScreenPosition; var corner = new Point((int)MathF.Floor(at.X - side / 2f), (int)MathF.Floor(at.Y - side * PortalPainter.OriginY));
            _portalCanvas.Clear();
            PortalPainter.Paint(_portalCanvas, portal, _plan.Scale, at.X - corner.X, at.Y - corner.Y);
            g.DrawImageUnscaled(_portalCanvas.Bitmap, corner);
        }
        if (_catCanvas != null && !_catAt.IsEmpty) g.DrawImageUnscaled(_catCanvas.Bitmap, _catAt.Location);
    }

    public void Dispose() { _painter?.Dispose(); _catCanvas?.Dispose(); _portalCanvas?.Dispose(); _room?.Dispose(); }
}

/// The cat house as a normal window: resize it, maximise it, or press F11 for the whole screen.
sealed class HouseWindow : Form
{
    public readonly HouseScene Scene = new();
    readonly Timer _timer = new() { Interval = 15 };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Button _carrier = new() { Text = "Carrier", FlatStyle = FlatStyle.System, TabStop = false };
    double _last; bool _suspended, _full; Rectangle _before; FormBorderStyle _border;
    public event Action CarrierWanted, Dismissed;

    public HouseWindow()
    {
        Text = "Oyen's house";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        Controls.Add(_carrier);
        _carrier.Click += (_, _) => CarrierWanted?.Invoke();
        _timer.Tick += (_, _) => Tick();
    }

    /// Stops the animation, for Pause and while a fullscreen app is in front.
    public bool Suspended { set { _suspended = value; Schedule(); } }

    public void MoveIn(bool byPortal)
    {
        if (!IsHandleCreated)
        {
            float k = DeviceDpi / 96f; var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min((int)(900 * k), area.Width - 80), Math.Min((int)(560 * k), area.Height - 120));
            MinimumSize = new Size((int)(380 * k), (int)(300 * k));
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }
        Scene.Enter(byPortal);
        _last = _clock.Elapsed.TotalSeconds;
        Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate(); Schedule(); Invalidate();
    }

    void Schedule() => _timer.Enabled = Visible && !_suspended && WindowState != FormWindowState.Minimized;

    void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds; float dt = (float)(now - _last); _last = now;
        var dirty = Scene.Step(dt, ClientSize);
        if (!dirty.IsEmpty) Invalidate(dirty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Scene.Plan.Width != ClientSize.Width || Scene.Plan.Height != ClientSize.Height) Scene.Step(0, ClientSize); // first picture, or a new size
        Scene.Draw(e.Graphics, e.ClipRectangle);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        float k = DeviceDpi / 96f;
        _carrier.SetBounds(ClientSize.Width - (int)(98 * k), (int)(10 * k), (int)(88 * k), (int)(28 * k));
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Schedule(); Invalidate(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); _last = _clock.Elapsed.TotalSeconds; Schedule(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F11 || (e.KeyCode == Keys.Escape && _full)) { Fullscreen(!_full); e.Handled = true; }
    }

    /// The whole screen, without a frame; F11 or Esc brings the window back.
    public void Fullscreen(bool on)
    {
        if (on == _full) return;
        _full = on;
        if (on)
        {
            _before = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; _border = FormBorderStyle;
            WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.FromControl(this).Bounds;
        }
        else { FormBorderStyle = _border; Bounds = _before; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Dismissed?.Invoke(); } // the cat goes back out
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing) { if (disposing) { _timer.Dispose(); Scene.Dispose(); } base.Dispose(disposing); }
}

/// The carrier without its window.
sealed class CarrierScene : IDisposable
{
    public const float Units = 280; // side of the square picture at 100% display scaling
    public CatBrain Cat = new() { NapAfter = 12 };
    CatPainter _painter; CatStyle _style = CatStyle.Default; bool _fresh = true; Canvas _cat;
    public CatStyle Style { set { if (value == _style && _painter != null) return; _style = value; _painter?.Dispose(); _painter = null; _fresh = true; } }

    public void Enter() { Cat = new CatBrain { NapAfter = 12 }; _fresh = true; }

    /// Advances the cat; true when the picture changed.
    public bool Step(float dt, float k)
    {
        // It sits where it is put: the pointer it follows never moves.
        bool changed = Cat.Step(dt, new Vector2(1000, 1000), new RectangleF(0, 0, 2000, 2000), 44 * k) || _fresh;
        _fresh = false;
        return changed;
    }

    public void Paint(Canvas canvas, float k)
    {
        _painter ??= new CatPainter(_style);
        var g = canvas.Graphics;
        var box = new RectangleF(8 * k, 44 * k, 264 * k, 214 * k);
        Fill(g, C(0x000000, 46), new RectangleF(box.X + 3 * k, box.Y + 8 * k, box.Width, box.Height), 34 * k);
        using (var handle = new Pen(C(0xC9685A), 14 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(handle, box.X + 78 * k, box.Y - 30 * k, 108 * k, 64 * k, 180, 180);
        Fill(g, C(0xEE8E7A), box, 34 * k);
        Fill(g, C(0xF6A795), new RectangleF(box.X + 10 * k, box.Y + 8 * k, box.Width - 20 * k, 28 * k), 14 * k);
        for (int i = 0; i < 4; i++) Fill(g, C(0xC9685A), new RectangleF(box.X + 68 * k + i * 36 * k, box.Y + 18 * k, 22 * k, 7 * k), 3 * k);
        var door = new RectangleF(box.X + 24 * k, box.Y + 44 * k, box.Width - 48 * k, box.Height - 64 * k);
        Fill(g, C(0x5B4038), door, 22 * k);
        var state = g.Save();
        using (var path = Round(door, 22 * k)) g.SetClip(path);
        Fill(g, C(0x8A6A5C), new RectangleF(door.X, door.Bottom - 34 * k, door.Width, 34 * k));
        g.Restore(state);

        // The cat is painted by itself first: its painter needs an empty picture to work on.
        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * 44 * k);
        if (_cat == null || _cat.Width != n) { _cat?.Dispose(); _cat = new Canvas(n); }
        _cat.Clear();
        _painter.Paint(_cat, Cat.Pose, 44 * k, n / 2f, n * CatPainter.OriginY);
        g.DrawImageUnscaled(_cat.Bitmap, (int)(door.X + door.Width / 2 - 4 * k - n / 2f), (int)(door.Bottom - 18 * k - n * CatPainter.OriginY));

        using (var bar = new Pen(C(0xE9E4DC), 5 * k))
        {
            for (float x = door.X + 28 * k; x < door.Right - 10 * k; x += 40 * k) g.DrawLine(bar, x, door.Y + 2 * k, x, door.Bottom - 2 * k);
            g.DrawLine(bar, door.X + 2 * k, door.Y + door.Height * 0.5f, door.Right - 2 * k, door.Y + door.Height * 0.5f);
        }
        using (var path = Round(door, 22 * k)) using (var frame = new Pen(C(0xE9E4DC), 6 * k)) g.DrawPath(frame, path);
        g.Flush();
    }

    public void Dispose() { _painter?.Dispose(); _cat?.Dispose(); }
}

/// The carrier: a small picture that stays on top of other windows. Drag it; double-click opens the house.
sealed class CarrierWindow : LayeredWindow
{
    public readonly CarrierScene Scene = new();
    readonly Timer _timer = new() { Interval = 50 };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly ContextMenuStrip _menu = new();
    Canvas _canvas; double _last; bool _suspended, _shown; Point _grab; bool _dragging, _moved;
    public event Action HouseWanted, OutWanted, Moved;

    protected override bool ClickThrough => false;

    public CarrierWindow()
    {
        Text = "Oyen carrier";
        StartPosition = FormStartPosition.Manual;
        _menu.Items.Add("Open the house", null, (_, _) => HouseWanted?.Invoke());
        _menu.Items.Add("Let the cat out", null, (_, _) => OutWanted?.Invoke());
        _timer.Tick += (_, _) => Tick(false);
    }

    public bool Suspended { set { _suspended = value; Apply(); } }

    /// Shows it. A place of int.MinValue means: bottom right corner of the screen the pointer is on.
    public void MoveIn(int x, int y)
    {
        _ = Handle;
        float k = DeviceDpi / 96f; int side = (int)(CarrierScene.Units * k);
        var at = new Point(x, y);
        bool known = x != int.MinValue;
        if (known) { known = false; foreach (var s in Screen.AllScreens) known |= s.WorkingArea.IntersectsWith(new Rectangle(at, new Size(side, side))); }
        if (!known) { var area = Screen.FromPoint(Cursor.Position).WorkingArea; at = new Point(area.Right - side - (int)(16 * k), area.Bottom - side - (int)(8 * k)); }
        Bounds = new Rectangle(at, new Size(side, side));
        Scene.Enter(); _shown = true; _last = _clock.Elapsed.TotalSeconds;
        Apply();
    }

    public void MoveOut() { _shown = false; Apply(); }

    void Apply()
    {
        bool show = _shown && !_suspended;
        if (show && !Visible) { Show(); Tick(true); }
        if (!show && Visible) Hide();
        _timer.Enabled = show;
    }

    void Tick(bool always)
    {
        double now = _clock.Elapsed.TotalSeconds; float dt = (float)(now - _last); _last = now;
        float k = DeviceDpi / 96f; int side = (int)(CarrierScene.Units * k);
        if (!Scene.Step(dt, k) && !always && !_moved) return;
        _moved = false;
        if (_canvas == null || _canvas.Width != side) { _canvas?.Dispose(); _canvas = new Canvas(side); }
        _canvas.Clear();
        Scene.Paint(_canvas, k);
        var corner = new Win32.POINT { X = Left, Y = Top }; var dims = new Size(side, side); var origin = new Win32.POINT();
        var blend = new Win32.BLEND { Alpha = 255, Format = 1 };
        Win32.UpdateLayeredWindow(Handle, IntPtr.Zero, ref corner, ref dims, _canvas.Dc, ref origin, 0, ref blend, 2);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { _dragging = true; _grab = e.Location; Capture = true; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_dragging) return;
        var p = Cursor.Position;
        Location = new Point(p.X - _grab.X, p.Y - _grab.Y); _moved = true;
        Tick(true);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _dragging) { _dragging = false; Capture = false; Moved?.Invoke(); }
        if (e.Button == MouseButtons.Right) { Win32.SetForegroundWindow(Handle); _menu.Show(Cursor.Position); }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragging = false; Capture = false; HouseWanted?.Invoke(); } }

    protected override void Dispose(bool disposing) { if (disposing) { _timer.Dispose(); _menu.Dispose(); _canvas?.Dispose(); Scene.Dispose(); } base.Dispose(disposing); }
}
