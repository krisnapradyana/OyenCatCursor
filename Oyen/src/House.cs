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

    public const float Side = 1.15f, LookingOut = -1.85f; // which way it faces at rest: towards the viewer, or out of the window

    /// The pointer position that makes the cat rest with its feet on a given spot, facing a given way.
    public Vector2 PointerFor(Vector2 feet, float side = Side) => feet + new Vector2(MathF.Cos(side), MathF.Sin(side) * CatBrain.GroundY) * CatBrain.StopDistance * Scale;

    // Places, as positions of the cat's feet.
    public Vector2 Middle => new(Walk.Left + Walk.Width * 0.5f, Walk.Top + Walk.Height * 0.55f);
    public Vector2 Bed => new(190 * U, FloorY + 50 * U);
    public Vector2 SillFoot => new(196 * U, FloorY + 96 * U);
    public Vector2 Sill => new(196 * U, FloorY - 138 * U);
    public Vector2 TreeFoot => new(Width - 262 * U, FloorY + 92 * U);
    public Vector2 TreeLow => new(Width - 130 * U, FloorY - 104 * U);
    public Vector2 TreeTop => new(Width - 86 * U, FloorY - 244 * U);

    // The jar stands on the shelf, or on a small one under the window when the room is narrow.
    public Vector2 Jar => Shelf ? new(Width - 370 * U, FloorY - 210 * U) : new(62 * U, FloorY - 24 * U);        // middle of its foot
    public Vector2 Bowl => Shelf ? new(Width - 320 * U, FloorY + 28 * U) : new(Width - 64 * U, FloorY + 128 * U); // middle of its rim
    public Vector2 Eat => Bowl + new Vector2(-60, 26) * U;
    public const float EatSide = 0.25f;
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
        }
        else
        {
            Fill(g, C(0xB98B62), new RectangleF(12 * u, fy - 24 * u, 104 * u, 9 * u), 4 * u);
            Fill(g, C(0x9A7150), new RectangleF(24 * u, fy - 15 * u, 7 * u, 13 * u)); Fill(g, C(0x9A7150), new RectangleF(96 * u, fy - 15 * u, 7 * u, 13 * u));
        }
        Fill(g, C(0x8FB6A0), r.R(800, 438, 150, 16), 7 * u);
        Fill(g, C(0xD6B27C), r.R(862, 160, 26, 280));
        using (var rope = new Pen(C(0xBE9860), 2 * u))
            for (float y = 172; y < 436; y += 12) g.DrawLine(rope, r.Px(862), r.Py(y + 5), r.Px(888), r.Py(y));
        Fill(g, C(0x8FB6A0), r.R(790, 290, 120, 16), 8 * u);
        Fill(g, C(0x8FB6A0), r.R(826, 150, 136, 18), 9 * u);
        Fill(g, C(0x7AA58E), r.R(826, 162, 136, 6), 3 * u);

        // On the floor: the bed at the back, the rug in the middle
        Oval(g, C(0xD9776A), l.Px(190), l.Py(446), 104 * u, 30 * u);
        Oval(g, C(0xF2B9A8), l.Px(190), l.Py(441), 80 * u, 19 * u);
        float rug = MathF.Min(200 * u, w * 0.30f);
        Oval(g, C(0xA9C7D9), w / 2, fy + 132 * u, rug, 46 * u);
        Oval(g, C(0xC2D9E6), w / 2, fy + 132 * u, rug * 0.78f, 33 * u);
    }
}

/// What the cat does by itself at home. On the floor it moves an imaginary pointer about at walking
/// pace, and the cat follows that as it follows the real one on the desktop. Up on the furniture
/// it is put down where it belongs, and jumps between the places.
public sealed class HomeLife
{
    public enum Act { Stroll, Rest, Bed, Yarn, Tree, Window, Eat }

    readonly Random _random;
    readonly System.Collections.Generic.IEnumerator<int> _script;
    Func<RoomPlan, Vector2> _spot = r => r.Middle;
    float _side = RoomPlan.Side, _pace = 3, _dt;
    Vector2 _pointer; bool _placed, _perched; RoomPlan _room; CatBrain _cat;

    public readonly Yarn Yarn = new();
    public bool YarnMoved;
    public bool Jumping; public Vector2 JumpFeet; public Pose JumpPose;
    public Act Doing = Act.Stroll;
    public readonly int[] Done = new int[7]; // how often each activity was finished, for tests
    public int Walks;
    public Feeding Feeding;            // null: nobody feeds it
    const float ScoopTime = 6;         // seconds to eat one scoop
    float _stroked = 10, _chew; bool _held; bool _eating;

    /// There is food and it is not eating yet: whatever it is doing, it finishes quickly.
    bool Called => !_eating && Feeding is { Bowl: > 0 };

    /// A hand strokes the cat: it stays where it is until a moment after the last stroke.
    public void Stroke() { if (Jumping || _cat == null) return; _stroked = 0; _cat.Stroke(); }

    public HomeLife(int seed = 0) { _random = seed == 0 ? new Random() : new Random(seed); _script = Script().GetEnumerator(); }

    /// Where the cat is drawn.
    public Vector2 Feet(CatBrain cat) => Jumping ? JumpFeet : cat.ScreenPosition;

    public Vector2 Step(float dt, in RoomPlan room, CatBrain cat)
    {
        bool resized = _placed && (room.Width != _room.Width || room.Height != _room.Height);
        _dt = dt; _room = room; _cat = cat;
        if (!_placed)
        {
            _placed = true; _pointer = room.PointerFor(_spot(room), _side);
            Yarn.Position = new(room.Middle.X - 2.4f * room.Scale, (room.Middle.Y + 0.6f * room.Scale) / CatBrain.GroundY);
        }
        if (resized)
        {
            // Everything keeps its place in the room, the cat included.
            _pointer = room.PointerFor(_spot(room), _side);
            if (!cat.Travelling && !Jumping) cat.Place(_spot(room), _side);
        }
        cat.PortalTravel = false; // at home it walks
        _stroked += dt;
        bool held = _stroked < 1.4f && !Jumping && !_eating && !cat.Travelling;
        if (held && !_held && (!cat.Sitting || cat.Yarn != null) && !_perched)
        {
            // Caught on its way or at play: it sits down on the spot, and goes on afterwards.
            _pointer = room.PointerFor(cat.ScreenPosition, _side);
            if (cat.Yarn != null) { cat.Yarn = null; _yarnLater = true; }
        }
        _held = held;
        if (!held && _yarnLater) { cat.Yarn = Yarn; _yarnLater = false; }
        if (!cat.Travelling && !held) _script.MoveNext();
        YarnMoved = Yarn.Step(dt, room.Walk, room.Scale) || resized;

        if (held && !resized) return _pointer;
        var goal = room.PointerFor(_spot(room), _side);
        var to = goal - _pointer; float d = to.Length(), step = _pace * room.Scale * dt;
        _pointer = _perched || d <= step ? goal : _pointer + to / d * step;
        return _pointer;
    }

    bool _yarnLater;
    float Between(float low, float high) => low + (high - low) * _random.NextSingle();

    System.Collections.Generic.IEnumerable<int> Script()
    {
        foreach (var _ in Wait(2.5f)) yield return 0;
        var last = Act.Stroll;
        while (true)
        {
            if (Called)
            {
                Doing = last = Act.Eat;
                foreach (var _ in Meal()) yield return 0;
                Done[(int)Act.Eat]++;
                continue;
            }
            double pick = _random.NextDouble();
            var next = pick < 0.28 ? Act.Stroll : pick < 0.38 ? Act.Rest : pick < 0.54 ? Act.Bed : pick < 0.74 ? Act.Yarn : pick < 0.89 ? Act.Tree : Act.Window;
            if (next == last && next != Act.Stroll) continue;
            Doing = last = next;
            var steps = next switch { Act.Rest => Rest(), Act.Bed => Bed(), Act.Yarn => Play(), Act.Tree => Tree(), Act.Window => Window(), _ => Stroll() };
            foreach (var _ in steps) yield return 0;
            Done[(int)next]++;
        }
    }

    /// Food in the bowl cuts a wait short.
    System.Collections.Generic.IEnumerable<int> Wait(float seconds) { for (float t = 0; t < seconds && !Called; t += _dt) yield return 0; }
    System.Collections.Generic.IEnumerable<int> Finish(float seconds) { for (float t = 0; t < seconds; t += _dt) yield return 0; }

    System.Collections.Generic.IEnumerable<int> Meal()
    {
        _cat.Notice();
        foreach (var _ in Finish(0.7f)) yield return 0;
        _side = RoomPlan.EatSide; _cat.HomeSide = RoomPlan.EatSide;
        foreach (var _ in WalkTo(r => r.Eat, 5)) yield return 0;
        _cat.Place(_room.Eat, RoomPlan.EatSide); _perched = true; // exactly at the bowl
        _cat.NapAfter = 1000; _cat.Eating = _eating = true; _chew = 0.3f;
        while (Feeding is { Bowl: > 0 })
        {
            Feeding.Eat(_dt / ScoopTime);
            if ((_chew -= _dt) <= 0) { _chew = Between(0.45f, 0.75f); _cat.OnCue?.Invoke(Cue.Crunch); }
            yield return 0;
        }
        _cat.Eating = _eating = _perched = false;
        foreach (var _ in Finish(0.4f)) yield return 0;
        _cat.Stroke(); // full and happy
        foreach (var _ in Wait(2)) yield return 0;
        _cat.NapAfter = 20; _side = RoomPlan.Side; _cat.HomeSide = null;
        foreach (var _ in WalkTo(r => r.Eat + new Vector2(-1.6f, 1.2f) * r.Scale, 2.6f)) yield return 0;
    }

    /// Walks to a place on the floor and sits down there.
    System.Collections.Generic.IEnumerable<int> WalkTo(Func<RoomPlan, Vector2> spot, float pace)
    {
        _spot = spot; _pace = pace; Walks++;
        _cat.Nudge();
        for (float t = 0; t < 40; t += _dt)
        {
            if (Vector2.Distance(_pointer, _room.PointerFor(_spot(_room), _side)) < 0.5f && _cat.Sitting) yield break;
            yield return 0;
        }
    }

    /// A spot on the floor, remembered as a share of the floor so it survives resizing.
    Func<RoomPlan, Vector2> OnFloor(Vector2 at)
    {
        var w = _room.Walk; float fx = Math.Clamp((at.X - w.Left) / w.Width, 0, 1), fy = Math.Clamp((at.Y - w.Top) / w.Height, 0, 1);
        return r => new(r.Walk.Left + fx * r.Walk.Width, r.Walk.Top + fy * r.Walk.Height);
    }

    System.Collections.Generic.IEnumerable<int> Stroll()
    {
        int stops = 1 + _random.Next(3);
        for (int i = 0; i < stops; i++)
        {
            Vector2 next = default; var w = _room.Walk;
            for (int tries = 0; tries < 8; tries++)
            {
                next = new(w.Left + w.Width * _random.NextSingle(), w.Top + w.Height * _random.NextSingle());
                if (Vector2.Distance(next, _cat.ScreenPosition) > 3 * _room.Scale) break;
            }
            foreach (var _ in WalkTo(OnFloor(next), _random.NextDouble() < 0.15 ? 9 : Between(2.4f, 3.8f))) yield return 0; // now and then a dash
            foreach (var _ in Wait(Between(2, 6))) yield return 0;
            if (Called) yield break;
            double trick = _random.NextDouble();
            if (trick < 0.20) { _cat.Button(CatButton.Middle, true); _cat.Button(CatButton.Middle, false); }
            else if (trick < 0.32) _cat.Button(_random.Next(2) == 0 ? CatButton.Back : CatButton.Forward, true);
            if (trick < 0.32) foreach (var _ in Finish(Between(1.5f, 3))) yield return 0;
        }
    }

    System.Collections.Generic.IEnumerable<int> Rest()
    {
        _cat.NapAfter = 8;
        foreach (var _ in Wait(Between(25, 55))) yield return 0;
        _cat.NapAfter = 20;
    }

    System.Collections.Generic.IEnumerable<int> Bed()
    {
        foreach (var _ in WalkTo(r => r.Bed, Between(2.2f, 3))) yield return 0;
        if (Called) yield break;
        _cat.NapAfter = 3;
        foreach (var _ in Wait(Between(30, 70))) yield return 0;
        _cat.NapAfter = 20;
        if (Called) yield break;
        foreach (var _ in WalkTo(r => r.Bed + new Vector2(0.6f, 1.9f) * r.Scale, 2.4f)) yield return 0; // steps out of it
    }

    System.Collections.Generic.IEnumerable<int> Play()
    {
        _cat.Nudge();
        _cat.PlayDelay = 0.4f; _cat.PlaySeconds = float.PositiveInfinity; _cat.Yarn = Yarn;
        foreach (var _ in Wait(Between(14, 32))) yield return 0;
        _cat.Yarn = null;
        _spot = OnFloor(_cat.ScreenPosition); _pointer = _room.PointerFor(_spot(_room), _side); // it stays where the game ended
        foreach (var _ in Wait(Between(1.5f, 4))) yield return 0;
    }

    System.Collections.Generic.IEnumerable<int> Tree()
    {
        foreach (var _ in WalkTo(r => r.TreeFoot, Between(2.6f, 3.6f))) yield return 0;
        if (Called) yield break;
        foreach (var _ in Jump(r => r.TreeLow, null, true)) yield return 0;
        foreach (var _ in Wait(Between(1, 3))) yield return 0;
        if (!Called)
        {
            foreach (var _ in Jump(r => r.TreeTop, null, true)) yield return 0;
            _cat.NapAfter = 10;
            foreach (var _ in Wait(Between(15, 45))) yield return 0;
            _cat.NapAfter = 20;
            foreach (var _ in Jump(r => r.TreeLow, null, true)) yield return 0;
        }
        foreach (var _ in Wait(Between(0.6f, 1.5f))) yield return 0;
        foreach (var _ in Jump(r => r.TreeFoot, null, false)) yield return 0;
    }

    System.Collections.Generic.IEnumerable<int> Window()
    {
        foreach (var _ in WalkTo(r => r.SillFoot, Between(2.6f, 3.4f))) yield return 0;
        if (Called) yield break;
        foreach (var _ in Jump(r => r.Sill, RoomPlan.LookingOut, true)) yield return 0;
        _cat.NapAfter = 1000; // it is watching the birds
        foreach (var _ in Wait(Between(15, 40))) yield return 0;
        _cat.NapAfter = 20;
        foreach (var _ in Jump(r => r.SillFoot, null, false)) yield return 0;
    }

    /// One leap from where it sits to another place: crouch, fly, land.
    System.Collections.Generic.IEnumerable<int> Jump(Func<RoomPlan, Vector2> to, float? side, bool perch)
    {
        const float crouch = 0.09f, air = 0.40f, land = 0.14f;
        var from = _cat.ScreenPosition; bool popped = false;
        _cat.Nudge();
        Jumping = true;
        for (float t = 0; t < crouch + air + land; t += _dt)
        {
            var target = to(_room); float a = Math.Clamp((t - crouch) / air, 0, 1), k = a * a * (3 - 2 * a);
            float rise = 0.9f + 0.22f * MathF.Abs(target.Y - from.Y) / _room.Scale;
            JumpFeet = Vector2.Lerp(from, target, k);
            JumpPose = new Pose
            {
                Yaw = target.X >= from.X ? 0.6f : MathF.PI - 0.6f, Phase = 1.2f, NoShadow = a is > 0 and < 1,
                Height = rise * 4 * a * (1 - a) * 0.55f,
                PawsUp = 0.75f * MathF.Sin(MathF.PI * a),
                Sit = t < crouch ? 0.5f * (1 - t / crouch) : 0,
                Stretch = t < crouch ? -0.22f * t / crouch : a < 1 ? 0.12f : -0.22f * (1 - (t - crouch - air) / land),
            };
            if (!popped && t >= crouch) { popped = true; _cat.OnCue?.Invoke(Cue.Pop); }
            yield return 0;
        }
        _cat.OnCue?.Invoke(Cue.Tap);
        Jumping = false; _perched = perch;
        _spot = to; _side = side ?? RoomPlan.Side; _cat.HomeSide = side;
        _cat.Place(to(_room), _side);
        _pointer = _room.PointerFor(to(_room), _side);
    }
}

/// The room with the cat in it, without a window: so it can be tested and drawn into a picture.
sealed class HouseScene : IDisposable
{
    public CatBrain Cat = new();
    public HomeLife Life = new();
    CatPainter _painter; CatStyle _style = CatStyle.Default;
    Canvas _catCanvas, _portalCanvas, _yarnCanvas; Bitmap _room; Size _size; RoomPlan _plan;
    readonly YarnPainter _yarnPainter = new();
    Rectangle _catAt, _yarnAt, _dirty;

    // ---- The hand: petting and feeding ----
    public Feeding Feeding;
    Vector2? _hand; Vector2 _pickedAt; bool _carrying; float _strokes, _falling = -1, _tell;
    readonly Sprite _jar = new(), _bowl = new(), _label = new(), _scoop = new();
    const float FallTime = 0.35f;

    public bool Carrying => _carrying;

    bool OverCat(Vector2 at)
    {
        if (Life.Jumping || Cat.Travelling || Cat.IsGone) return false;
        var d = (at - Life.Feet(Cat)) / _plan.Scale;
        float x = d.X / 1.05f, y = (d.Y + 0.95f) / 1.15f;
        return x * x + y * y < 1;
    }
    bool OverJar(Vector2 at) { var d = (at - _plan.Jar) / _plan.U; return Feeding != null && d.X is > -44 and < 58 && d.Y is > -106 and < 6; }
    bool OverBowl(Vector2 at) { var d = (at - _plan.Bowl) / _plan.U; return d.X is > -58 and < 58 && d.Y is > -46 and < 34; }

    /// Whether the pointer should be a hand here.
    public bool Hand => _carrying || (_hand is { } at && (OverCat(at) || (OverJar(at) && Feeding.Left > 0)));

    /// The pointer moved, or left the window (null).
    public void Hover(Vector2? at)
    {
        if (at is { } now && _hand is { } was && !_carrying && OverCat(now) && OverCat(was))
        {
            _strokes += Vector2.Distance(now, was) / _plan.Scale;
            if (_strokes > 2.3f) { _strokes = 1.9f; Life.Stroke(); } // a real stroke, not just passing by
        }
        _hand = at;
    }

    public void Press(Vector2 at)
    {
        _hand = at;
        if (_carrying) { if (OverBowl(at)) Drop(); else _carrying = false; return; } // beside the bowl: back into the jar
        if (OverCat(at)) { Life.Stroke(); return; }
        if (!OverJar(at)) return;
        if (Feeding.Left == 0) { _tell = 4; return; }
        _carrying = true; _pickedAt = at; OnCue?.Invoke(Cue.Crunch);
    }

    /// Clicking twice and dragging both work.
    public void Release(Vector2 at)
    {
        _hand = at;
        if (!_carrying) return;
        if (OverBowl(at)) Drop(); else if (!OverJar(at) && Vector2.Distance(at, _pickedAt) > 12 * _plan.U) _carrying = false;
    }

    void Drop() { _carrying = false; if (Feeding.Drop()) { _falling = 0; _tell = 4; OnCue?.Invoke(Cue.Crunch); } }

    /// A small picture that is only drawn again when what it shows has changed.
    sealed class Sprite : IDisposable
    {
        public Bitmap Picture; public Rectangle At; object _shows;
        public void Set(HouseScene scene, object shows, RectangleF at, Action<HouseMockup.View> draw)
        {
            if (Equals(shows, _shows)) return;
            _shows = shows; scene.Add(At); Picture?.Dispose(); Picture = null; At = default;
            if (shows == null) return;
            At = Rectangle.FromLTRB((int)MathF.Floor(at.Left), (int)MathF.Floor(at.Top), (int)MathF.Ceiling(at.Right), (int)MathF.Ceiling(at.Bottom));
            Picture = new Bitmap(At.Width, At.Height, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(Picture); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            draw(new HouseMockup.View { G = g, Z = scene._plan.U, X = -At.X, Y = -At.Y });
            scene.Add(At);
        }
        public void Move(HouseScene scene, Point to) { if (Picture == null || At.Location == to) return; scene.Add(At); At.Location = to; scene.Add(At); }
        public void Draw(Graphics g, Rectangle clip) { if (Picture != null && At.IntersectsWith(clip)) g.DrawImageUnscaled(Picture, At.Location); }
        public void Dispose() => Picture?.Dispose();
    }

    void StepFood(float dt)
    {
        _strokes = MathF.Max(0, _strokes - 0.8f * dt); _tell = MathF.Max(0, _tell - dt);
        if (_falling >= 0 && (_falling += dt) > FallTime) _falling = -1;
        float u = _plan.U; var jar = _plan.Jar / u; var bowl = _plan.Bowl / u;
        RectangleF Box(Vector2 at, float l, float t, float r, float b) => RectangleF.FromLTRB((at.X + l) * u, (at.Y + t) * u, (at.X + r) * u, (at.Y + b) * u);
        bool over = _hand is { } h && OverJar(h) && !_carrying;
        int state = Feeding == null ? 0 : Feeding.Left == 0 ? 2 : _carrying || over ? 1 : 0;
        _jar.Set(this, (state, _size), Box(jar, -42, -102, 106, 4), v => HouseMockup.Jar(v, jar.X, jar.Y, state));
        float food = Feeding == null ? 0 : MathF.Max(0, Feeding.Bowl - (_falling >= 0 ? 1 : 0));
        int level = food <= 0 ? 0 : (int)MathF.Ceiling(MathF.Min(1, food / 3) * 14);
        _bowl.Set(this, (level, _size), Box(bowl, -48, -26, 56, 34), v => HouseMockup.Bowl(v, bowl.X, bowl.Y, level / 14f));

        string text = Feeding == null ? null : _carrying ? "Drop it in the bowl" : over || _tell > 0 ? Feeding.Label : null;
        float size = MathF.Max(13, 15 * u), wide = text == null ? 0 : text.Length * size * 0.56f + 24;
        var place = new RectangleF(Math.Clamp(jar.X * u - wide / 2, 4, MathF.Max(4, _plan.Width - wide - 4)), (jar.Y - 104) * u - size * 2, wide, size * 1.9f);
        _label.Set(this, text == null ? null : (text, _size), place, v =>
        {
            var r = new RectangleF(0.5f, 0.5f, wide - 1, size * 1.9f - 1);
            HouseMockup.Fill(v.G, C(0xFFFFFF, 240), r, r.Height / 2 - 1);
            using var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel); using var ink = new SolidBrush(C(0x46342E));
            using var middle = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            v.G.DrawString(text, font, ink, r, middle);
        });

        // The scoop hangs under the hand; when it is let go, the kibble falls into the bowl.
        bool falling = _falling >= 0;
        object scoop = !_carrying && !falling ? null : (_carrying, _size);
        _scoop.Set(this, scoop, new RectangleF(0, 0, 64 * u, 52 * u), v =>
        {
            if (_carrying)
            {
                using var handle = new Pen(C(0x5E9BC4), 7 * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                v.G.DrawLine(handle, 40 * u, 26 * u, 58 * u, 12 * u);
                HouseMockup.Kibble(v, 22, 8, 9, 0.75f);
                using var cup = new SolidBrush(C(0x7DB3D6)); v.G.FillPie(cup, 4 * u, 2 * u, 42 * u, 42 * u, 0, 180);
            }
            else HouseMockup.Kibble(v, 28, 8, 9, 1.1f);
        });
        if (_carrying && _hand is { } hand) _scoop.Move(this, new Point((int)(hand.X - 26 * u), (int)(hand.Y + 14 * u)));
        if (falling) { float k = _falling / FallTime; _scoop.Move(this, new Point((int)(_plan.Bowl.X - 32 * u), (int)(_plan.Bowl.Y - (78 - 50 * k * k) * u))); }
    }
    Vector2 _feet;
    public Action<Cue> OnCue;

    public RoomPlan Plan => _plan;
    public CatStyle Style { set { if (value == _style && _painter != null) return; _style = value; _painter?.Dispose(); _painter = null; } }

    /// A new visit: the cat comes up out of a portal, or is simply there.
    public void Enter(bool byPortal)
    {
        Cat = new CatBrain { OnCue = c => OnCue?.Invoke(c) }; Life = new HomeLife();
        if (byPortal) Cat.ArriveByPortal();
        _catAt = default; _hand = null; _carrying = false; _falling = -1; _tell = 0;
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
            _catAt = _yarnAt = default; _dirty = new Rectangle(Point.Empty, client);
        }
        _painter ??= new CatPainter(_style);
        Cat.PawReach = _style.PawReach;
        Life.Feeding = Feeding;
        var pointer = Life.Step(dt, _plan, Cat);
        StepFood(dt);
        bool changed = Life.Jumping || Cat.Step(dt, pointer, new RectangleF(0, 0, _plan.Width, _plan.Height), _plan.Scale);
        if (Life.YarnMoved || _yarnAt.IsEmpty)
        {
            int side = YarnPainter.CanvasSize(_plan.Scale);
            if (_yarnCanvas == null || _yarnCanvas.Width != side) { _yarnCanvas?.Dispose(); _yarnCanvas = new Canvas(side); }
            var at = Life.Yarn.ScreenPosition; var where = new Point((int)MathF.Floor(at.X - side / 2f), (int)MathF.Floor(at.Y - side * YarnPainter.OriginY));
            _yarnCanvas.Clear();
            _yarnPainter.Paint(_yarnCanvas, Life.Yarn, _plan.Scale, at.X - where.X, at.Y - where.Y);
            Add(_yarnAt); _yarnAt = new Rectangle(where, new Size(side, side)); Add(_yarnAt);
        }
        bool portals = false;
        foreach (var portal in Cat.Portals) portals |= portal.Visible;
        if (portals || _hadPortals) Add(new Rectangle(Point.Empty, client));
        _hadPortals = portals;
        if (!changed && !_catAt.IsEmpty) return _dirty;

        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * _plan.Scale);
        if (_catCanvas == null || _catCanvas.Width != n) { _catCanvas?.Dispose(); _catCanvas = new Canvas(n); }
        _feet = Life.Feet(Cat);
        var corner = new Point((int)MathF.Floor(_feet.X - n / 2f), (int)MathF.Floor(_feet.Y - n * CatPainter.OriginY));
        _catCanvas.Clear();
        _painter.Paint(_catCanvas, Life.Jumping ? Life.JumpPose : Cat.Pose, _plan.Scale, _feet.X - corner.X, _feet.Y - corner.Y);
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
        _jar.Draw(g, clip);
        // Whichever stands lower in the room is in front.
        bool bowlInFront = _plan.Bowl.Y + 24 * _plan.U > _feet.Y;
        if (!bowlInFront) _bowl.Draw(g, clip);
        bool yarnInFront = Life.Yarn.ScreenPosition.Y > _feet.Y;
        if (!yarnInFront && _yarnCanvas != null && !_yarnAt.IsEmpty) g.DrawImageUnscaled(_yarnCanvas.Bitmap, _yarnAt.Location);
        if (_catCanvas != null && !_catAt.IsEmpty) g.DrawImageUnscaled(_catCanvas.Bitmap, _catAt.Location);
        if (yarnInFront && _yarnCanvas != null && !_yarnAt.IsEmpty) g.DrawImageUnscaled(_yarnCanvas.Bitmap, _yarnAt.Location);
        if (bowlInFront) _bowl.Draw(g, clip);
        _scoop.Draw(g, clip); _label.Draw(g, clip);
    }

    public void Dispose() { _painter?.Dispose(); _catCanvas?.Dispose(); _portalCanvas?.Dispose(); _yarnCanvas?.Dispose(); _room?.Dispose(); _jar.Dispose(); _bowl.Dispose(); _label.Dispose(); _scoop.Dispose(); }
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

    void Touch(Action act) { if (_suspended) return; act(); Cursor = Scene.Hand ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Touch(() => Scene.Hover(new(e.X, e.Y))); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Touch(() => Scene.Hover(null)); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Touch(() => Scene.Press(new(e.X, e.Y))); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left) Touch(() => Scene.Release(new(e.X, e.Y))); }

    void Schedule() => _timer.Enabled = Visible && !_suspended && WindowState != FormWindowState.Minimized;

    void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds; float dt = (float)(now - _last); _last = now;
        var dirty = Scene.Step(dt, ClientSize);
        if (!dirty.IsEmpty) Invalidate(dirty);
        var pointer = Scene.Hand ? Cursors.Hand : Cursors.Default; // the cat may have walked away from under it
        if (Cursor != pointer) Cursor = pointer;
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
