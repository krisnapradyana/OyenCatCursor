using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace Oyen;

/// Draws the cat: a 3D skeleton of tapered limbs, turned to any angle and painted flat.
/// Axes: X = forward, Y = up, Z = the cat's side. One unit is roughly a body length.
public sealed class CatPainter : IDisposable
{
    public const float CanvasUnits = 6.4f, OriginY = 0.70f;

    // Skeleton points. Each pose fills all of them, so any two poses can be mixed.
    // Pairs are [name] for the -Z side and [name + 1] for the +Z side.
    const int Pelvis = 0, Chest = 1, Head = 2, Shoulder = 3, Hip = 5, Front = 7, Back = 9, Tail1 = 11, Tail2 = 12, Tail3 = 13,
        Girth = 14, // pelvis radius, chest radius, ear size
        Look = 15,  // head turn, head tilt
        Count = 16;

    struct Limb { public Vector3 A, B; public float Ra, Rb, Depth, Bias; public int Order; public Tint Fill; }

    static readonly float CosTilt = MathF.Cos(CatBrain.Tilt), SinTilt = MathF.Sin(CatBrain.Tilt);
    static readonly Color Ink = Color.FromArgb(46, 32, 28), Paper = Color.FromArgb(255, 249, 238);

    readonly CatStyle _style;
    readonly Tint _outline = new(Paper), _fur, _head, _shade, _stripe, _cream, _paw, _tip,
        _patch = new(Color.FromArgb(236, 146, 66)),
        _eye = new(Ink), _glint = new(Color.White), _nose = new(Color.FromArgb(214, 96, 100)),
        _mouth = new(Color.FromArgb(150, 44, 52)), _fade = new(Color.Black),
        _case = new(Color.FromArgb(84, 100, 132)), _caseSide = new(Color.FromArgb(58, 70, 98)), _key = new(Color.FromArgb(240, 236, 226)), _pressed = new(Color.FromArgb(246, 160, 72));
    readonly List<Limb> _face = new(); // cheeks and tufts, drawn together with the head
    readonly Tint[] _legTint = { new(Ink), new(Ink), new(Ink), new(Ink), new(Ink), new(Ink) }; // four legs, and two arms drawn again
    int _legs;
    const float MarkLift = 0.35f; // how far in front of a face mark something must be to hide it
    readonly Vector3[] _tail = new Vector3[9];

    public CatPainter(CatStyle style = null)
    {
        _style = style ?? CatStyle.Default;
        var c = _style.Coat;
        _fur = new(c.Fur); _head = new(c.Head); _shade = new(c.Shade); _stripe = new(c.Mark); _cream = new(c.Light); _paw = new(c.Paw ?? c.Light); _tip = new(c.Tip ?? c.Light);
    }
    readonly StringFormat _centred = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    readonly FontFamily _family = new("Segoe UI");
    readonly List<Limb> _limbs = new();
    readonly Vector3[] _rig = new Vector3[Count], _other = new Vector3[Count];

    float _c, _s, _scale, _cx, _cy, _floor, _wide, _tall, _pivot, _drop, _rollC, _rollS;
    Quaternion _tumble;
    Vector3 _forward, _up, _side; // head axes
    Canvas _canvas;
    Limb _snout;

    /// Painted position of each joint, for tests.
    public Vector2 Joint(int i) { var p = Project(_rig[i]); return new(p.X, p.Y); }
    public const int JointCount = Tail3 + 1;

    public void Paint(Canvas canvas, in Pose p, float scale, float cx, float cy)
    {
        if (p.Away) return;
        _canvas = canvas; _scale = scale; _cx = cx; _floor = cy;
        _cy = cy - p.Height * scale * CosTilt;
        _tall = 1 + p.Stretch; _wide = 1 / MathF.Sqrt(_tall);
        _c = MathF.Cos(p.Yaw); _s = MathF.Sin(p.Yaw);
        _rollC = MathF.Cos(p.Roll); _rollS = MathF.Sin(p.Roll);

        BuildRig(p);
        Fit();
        if (p.Type > 0) Type(p);
        // Whole-body rotation: onto its back when dizzy, head over heels as a ball.
        _tumble = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -p.Spin * p.Ball)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 2.45f * p.Dizzy * p.FallSide);
        _pivot = 0.75f - 0.25f * p.Ball;
        _drop = -0.40f * p.Dizzy;

        float turn = _rig[Look].X, tilt = _rig[Look].Y;
        _forward = new(MathF.Cos(turn) * MathF.Cos(tilt), MathF.Sin(tilt), MathF.Sin(turn) * MathF.Cos(tilt));
        _side = new(-MathF.Sin(turn), 0, MathF.Cos(turn));
        _up = Vector3.Cross(_side, _forward);

        Vector3 pelvis = _rig[Pelvis], chest = _rig[Chest], head = _rig[Head];
        _limbs.Clear(); _face.Clear(); _legs = 0;
        float headR = _style.HeadR, k = headR / 0.43f;
        var body = Part(pelvis, _rig[Girth].X, chest, _rig[Girth].Y, _fur);
        Add(chest, _style.Neck, head, _style.Neck + 0.02f, _fur);
        var skull = Part(head, headR, head + _forward * 0.05f - _up * 0.02f, headR - 0.01f, _head);
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1, ear = _rig[Girth].Z;
            var brush = _style.Coat.Markings == Markings.Calico ? (i == 0 ? _patch : _stripe) : _style.DarkEars ? _stripe : _head;
            var from = head + _up * _style.EarRoot * k + _side * side * _style.EarAt * k;
            var tip = head + (_up * _style.EarTip + _side * side * _style.EarOut) * ear - _forward * 0.05f;
            Add(from, _style.EarBase, tip, _style.EarRound, brush);
            if (_style.Cheek > 0)
            {
                var cheek = head + _side * side * (headR - _style.Cheek * 0.62f) - _up * headR * 0.36f + _forward * headR * 0.22f;
                AddFace(cheek, _style.Cheek, cheek, _style.Cheek, _head);
                if (_style.Fluffy)
                    for (int t = 0; t < 2; t++)
                        AddFace(cheek, 0.17f, cheek + _side * side * (0.36f - 0.10f * t) + _up * (-0.06f - 0.22f * t) - _forward * 0.10f, 0.03f, _head);
            }
            Leg(_rig[Shoulder + i], (_rig[Shoulder] + _rig[Shoulder + 1]) / 2, 0.15f * _style.Body, _rig[Front + i]);
            Leg(_rig[Hip + i], (_rig[Hip] + _rig[Hip + 1]) / 2, (0.18f + 0.07f * p.Sit) * _style.Body, _rig[Back + i]);
        }
        BuildTail(pelvis);

        // Muzzle
        Limb snout = _snout = default;
        bool nosed = _style.Snout > 0;
        if (nosed)
        {
            var root = head + _forward * headR * 0.45f - _up * headR * 0.46f;
            snout = new Limb { A = Project(root), B = Project(head + _forward * (headR + _style.Snout) - _up * headR * 0.42f), Ra = _style.SnoutR * 1.1f, Rb = _style.SnoutR * 0.72f, Fill = _cream };
            _snout = snout;
        }

        if (p.Height >= 0 && !p.NoShadow) PaintShadow(pelvis, chest, p.Height);
        float rim = 0.085f * _scale;
        bool boardInFront = _s > -0.1f; // the cat faces the viewer
        if (p.Belt > 0) PaintBelt(p, rim);
        if (p.Type > 0 && !boardInFront) PaintKeyboard(p, rim);
        Capsule(body, _outline, rim); Capsule(skull, _outline, rim);
        foreach (var l in _limbs) Capsule(l, _outline, rim);
        foreach (var l in _face) Capsule(l, _outline, rim);
        if (nosed) Capsule(snout, _outline, rim);

        // Every part knows how deep it is, so the order below does not decide what hides what. The body
        // and the head go first only so that their markings can be painted straight onto them.
        canvas.BeginSolids();
        Solid(body); PaintCoat(pelvis, chest, body);
        Solid(skull);
        foreach (var f in _face) Solid(f);
        if (nosed) Solid(snout);
        PaintFace(head, p, skull);
        _limbs.Sort(static (a, b) => a.Depth != b.Depth ? a.Depth.CompareTo(b.Depth) : a.Order.CompareTo(b.Order));
        foreach (var l in _limbs) Solid(l);
        canvas.EndSolids();
        if (p.Type > 0 && boardInFront)
        {
            PaintKeyboard(p, rim);
            // The arms again, on top of the keyboard.
            for (int i = 0; i < 2; i++)
            {
                _legs = 4 + i;
                var (upper, lower) = Arm(_rig[Shoulder + i], (_rig[Shoulder] + _rig[Shoulder + 1]) / 2, 0.15f * _style.Body, _rig[Front + i]);
                Capsule(lower, _outline, rim * 0.6f);
                // Only the lower half of the upper arm, so it never covers the chin.
                upper.A = Vector3.Lerp(upper.A, upper.B, 0.5f); upper.Ra = (upper.Ra + upper.Rb) / 2;
                Capsule(upper, upper.Fill, 0); Capsule(lower, lower.Fill, 0);
            }
        }
        if (p.Rim > 0) canvas.CutAtRim(cx, cy, Portal.Radius * p.Rim * scale, Portal.Radius * Portal.Flat * p.Rim * scale);
        PaintEffects(p, head);
    }

    /// Adapts a pose, written for the default body, to this style. Heights are measured from
    /// the underside of each part, so everything that rested on the ground still does.
    void Fit()
    {
        var st = _style;
        if (st.Name == CatStyle.Classic.Name) return;
        float bodyX = _rig[Girth].X * st.Body, bodyY = _rig[Girth].Y * st.Body;
        float X(float x) { float inner = Math.Clamp(x, -0.6f, 0.6f); return inner * st.Length + (x - inner); }
        Vector3 Core(Vector3 v, float was, float now) => new(X(v.X), now + (v.Y - was) * st.Height, v.Z);

        Vector3 oldPelvis = _rig[Pelvis], oldChest = _rig[Chest];
        _rig[Pelvis] = Core(oldPelvis, _rig[Girth].X, bodyX);
        _rig[Chest] = Core(oldChest, _rig[Girth].Y, bodyY);
        for (int i = 0; i < 2; i++)
        {
            _rig[Shoulder + i] = _rig[Chest] + (_rig[Shoulder + i] - oldChest) * st.Body;
            _rig[Hip + i] = _rig[Pelvis] + (_rig[Hip + i] - oldPelvis) * st.Body;
            foreach (int foot in stackalloc[] { Front + i, Back + i })
            {
                var f = _rig[foot];
                _rig[foot] = new(X(f.X), st.Paw + (f.Y - 0.10f) * st.Height, f.Z * st.Body);
            }
        }
        var h = _rig[Head];
        _rig[Head] = new(X(h.X), st.HeadR + (h.Y - 0.43f) * (0.35f + 0.65f * st.Height), h.Z);
        for (int i = Tail1; i <= Tail3; i++)
        {
            var t = _rig[i];
            float r = i == Tail1 ? st.TailR.X : i == Tail2 ? st.TailR.Y : st.TailR.Z;
            _rig[i] = new(X(t.X), r + (t.Y - 0.10f) * (0.3f + 0.7f * st.Height), t.Z * st.Body);
        }
        _rig[Tail2] = _rig[Tail1] + (_rig[Tail2] - _rig[Tail1]) * st.TailLength;
        _rig[Tail3] = _rig[Tail2] + (_rig[Tail3] - _rig[Tail2]) * st.TailLength;
        _rig[Girth].X = bodyX; _rig[Girth].Y = bodyY;
    }

    // ---- Keyboard ----

    const float BoardTop = 0.17f, BoardWide = 0.62f, BoardDeep = 0.19f;
    float _board, _boardSize; Vector3 _boardAt; // how far out it is, its size, and its centre on the ground

    /// Puts the keyboard in front of the cat and both paws on it. Works on the fitted skeleton,
    /// so the paws land on the keys with every design.
    void Type(in Pose p)
    {
        _board = p.Type * p.Type * (3 - 2 * p.Type);
        _boardSize = float.Lerp(0.3f, 1, _board);
        float reach = 0.6f * _style.Length + 0.42f;
        _boardAt = new(float.Lerp(0.30f, reach, _board), 0.20f * (1 - _board) + 0.20f * MathF.Sin(_board * MathF.PI), 0);
        float free = (1 - p.Ball) * (1 - p.Dizzy) * (1 - p.PawsUp) * MathF.Min(1, p.Type * 3);
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1, press = i == 1 ? p.KeyA : p.KeyB, at = i == 1 ? p.AtA : p.AtB;
            var paw = _boardAt + new Vector3(0, BoardTop + _style.Paw * 0.8f + 0.20f * (1 - press) * _board, (side * 0.31f + at * 0.15f) * _boardSize);
            _rig[Front + i] = Vector3.Lerp(_rig[Front + i], paw, free * (1 - (i == 1 ? p.ReachA : p.ReachB)));
        }
        var lean = new Vector3(0.08f, -0.03f - 0.02f * (p.KeyA + p.KeyB), 0) * _board * free;
        _rig[Chest] += lean; _rig[Head] += lean * 1.4f; _rig[Shoulder] += lean; _rig[Shoulder + 1] += lean;
        _rig[Look].Y -= 0.16f * _board * free;
    }

    void PaintKeyboard(in Pose p, float rim)
    {
        Limb Bar(float x, float z0, float z1, float y, float r) => new()
        {
            A = Project(_boardAt + new Vector3(x, y, z0) * _boardSize), B = Project(_boardAt + new Vector3(x, y, z1) * _boardSize), Ra = r * _boardSize, Rb = r * _boardSize,
        };
        void Slab(float y, Tint fill, float grow) { for (int i = -2; i <= 2; i++) Capsule(Bar(i * BoardDeep / 2, -BoardWide, BoardWide, y, 0.09f), fill, grow); }
        Slab(0.05f, _outline, rim); Slab(BoardTop - 0.05f, _outline, rim);
        Slab(0.05f, _caseSide, 0); Slab(BoardTop - 0.05f, _case, 0);
        for (int row = 0; row < 3; row++)
        {
            float x = (1 - row) * 0.17f;
            if (row == 2) { Capsule(Bar(x, -0.26f, 0.26f, BoardTop, 0.050f), _key, 0); for (int s = -1; s <= 1; s += 2) Capsule(Bar(x, s * 0.52f, s * 0.52f, BoardTop, 0.055f), _key, 0); continue; }
            for (int k = 0; k < 6; k++)
            {
                float z = (k - 2.5f) * 0.21f;
                bool down = row == 1 && ((p.KeyA > 0.3f && MathF.Abs(z - 0.31f - p.AtA * 0.15f) < 0.11f) || (p.KeyB > 0.3f && MathF.Abs(z + 0.31f - p.AtB * 0.15f) < 0.11f));
                Capsule(Bar(x, z - 0.02f, z + 0.02f, down ? BoardTop - 0.03f : BoardTop, down ? 0.075f : 0.058f), down ? _pressed : _key, 0);
            }
        }
    }

    /// The treadmill: a flat belt on the ground under the feet, with marks that run backwards.
    void PaintBelt(in Pose p, float rim)
    {
        float size = p.Belt * p.Belt * (3 - 2 * p.Belt), half = (0.62f * _style.Length + 0.62f) * size, wide = 0.36f * _style.Body + 0.08f;
        Limb Bar(float x0, float x1, float z0, float z1, float y, float r) => new() { A = Project(new(x0, y, z0)), B = Project(new(x1, y, z1)), Ra = r, Rb = r };
        void Slab(float y, Tint fill, float grow) { for (int i = -3; i <= 3; i++) Capsule(Bar(-half, half, i * wide / 3, i * wide / 3, y, 0.11f * size), fill, grow); }
        Slab(-0.05f, _outline, rim); Slab(0, _outline, rim);
        Slab(-0.05f, _caseSide, 0); Slab(0, _case, 0);
        for (int k = 0; k < 5; k++)
        {
            float x = half - Fraction(p.BeltAt + k / 5f) * 2 * half, edge = MathF.Min(x + half, half - x) / 0.18f;
            Capsule(Bar(x, x, -wide * 0.85f, wide * 0.85f, 0.03f, 0.032f * size), Fade(_key.Color, 0.55f * Math.Clamp(edge, 0, 1) * p.Belt), 0);
        }
    }

    /// A smooth curve through the tail joints.
    void BuildTail(Vector3 pelvis)
    {
        if (_style.Puff)
        {
            var at = pelvis + new Vector3(-_rig[Girth].X * 0.95f, 0.10f, 0);
            float size = _style.HeadR * 0.40f;
            Add(at, size, at + new Vector3(-0.06f, 0.03f, 0), size * 0.9f, _tip);
            return;
        }
        var root = pelvis + Vector3.Normalize(_rig[Tail1] - pelvis) * (_rig[Girth].X * 0.8f);
        Vector3 a = _rig[Tail1], b = _rig[Tail2], c = _rig[Tail3];
        int n = _tail.Length - 1;
        for (int i = 0; i <= n; i++)
        {
            float t = i * 3f / n;
            _tail[i] = t <= 1 ? CatmullRom(root * 2 - a, root, a, b, t) : t <= 2 ? CatmullRom(root, a, b, c, t - 1) : CatmullRom(a, b, c, c * 2 - b, t - 2);
        }
        float R(float t) => t < 0.55f ? float.Lerp(_style.TailR.X, _style.TailR.Y, t / 0.55f) : float.Lerp(_style.TailR.Y, _style.TailR.Z, (t - 0.55f) / 0.45f);
        bool rings = _style.Detailed && _style.Coat.Markings == Markings.Tabby;
        for (int i = 0; i < n; i++)
        {
            var fill = i >= n - 2 ? _style.Coat.Markings == Markings.Calico ? _stripe : _tip : rings && i % 2 == 1 ? _stripe : _fur;
            Add(_tail[i], R(i / (float)n), _tail[i + 1], R((i + 1) / (float)n) * (i == n - 3 ? 0.85f : 1), fill, i >= n - 2 ? 0.02f : 0); // ends just inside the tip, so the tip starts with a clean edge
        }
    }

    static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
        0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

    // ---- Poses ----

    void BuildRig(in Pose p)
    {
        Stand(p);
        Mix(Sit, p.Sit, p);
        Mix(Crouch, p.Crouch, p);
        Mix(Eat, p.Eat, p);
        Mix(PawsUp, p.PawsUp, p);
        Mix(Nap, p.Nap, p);
        Swat(1, p.LiftA, p.ReachA);
        Swat(0, p.LiftB, p.ReachB);
        Mix(Ball, p.Ball, p);
        Mix(Dizzy, p.Dizzy, p);
        _rig[Look].Y += 0.35f * p.Meow;
        if (p.Happy > 0)
        {
            float wiggle = 0.10f * p.Happy * MathF.Sin(p.Time * 16);
            for (int i = Chest; i <= Head; i++) _rig[i].Z += wiggle * i;
        }
    }

    void Mix(Action<Vector3[], Pose> pose, float amount, in Pose p)
    {
        if (amount <= 0) return;
        pose(_other, p);
        for (int i = 0; i < Count; i++) _rig[i] = Vector3.Lerp(_rig[i], _other[i], amount);
    }

    static void Pair(Vector3[] r, int joint, float x, float y, float z) { r[joint] = new(x, y, -z); r[joint + 1] = new(x, y, z); }

    static void Core(Vector3[] r, Vector3 pelvis, Vector3 chest, Vector3 head, float pelvisR = 0.30f, float chestR = 0.31f, float ears = 1, float turn = 0, float tilt = 0)
    {
        r[Pelvis] = pelvis; r[Chest] = chest; r[Head] = head;
        r[Girth] = new(pelvisR, chestR, ears); r[Look] = new(turn, tilt, 0);
        Pair(r, Shoulder, chest.X + 0.02f, chest.Y - 0.12f, 0.17f);
        Pair(r, Hip, pelvis.X, pelvis.Y - 0.06f, 0.17f);
    }

    static void Tail(Vector3[] r, Vector3 a, Vector3 b, Vector3 c) { r[Tail1] = a; r[Tail2] = b; r[Tail3] = c; }

    void Stand(in Pose p)
    {
        var r = _rig;
        float run = p.Run, sin = MathF.Sin(p.Phase), stretch = 0.16f * run * sin;
        float bob = 0.05f * p.Stride * MathF.Abs(MathF.Cos(p.Phase)) + 0.08f * run;
        Core(r, new(-0.52f - stretch, 0.70f + bob, 0), new(0.40f + stretch, 0.76f + bob, 0), new(0.80f + stretch, 1.20f + bob - 0.14f * run, 0));
        float swing = p.Stride * (0.27f + 0.28f * run);
        for (int i = 0; i < 2; i++)
        {
            // Walk: diagonal pairs move together. Run: front pair, then back pair.
            float side = i * 2 - 1;
            float front = p.Phase + (i == 1 ? MathF.PI * (1 - run) + 0.5f * run : 0);
            float back = p.Phase + (i == 1 ? 0.5f * run : MathF.PI * (1 - run)) + MathF.PI * run;
            r[Front + i] = new(0.42f + stretch + MathF.Sin(front) * swing, 0.10f + Lift(front, p), side * 0.18f);
            r[Back + i] = new(-0.52f - stretch + MathF.Sin(back) * swing, 0.10f + Lift(back, p), side * 0.19f);
        }
        float sway = 0.22f * p.Stride * sin * (1 - run);
        Tail(r, new(-1.05f - stretch, 1.10f - 0.12f * run, sway * 0.4f), new(-1.12f - stretch - 0.35f * run, 1.55f - 0.32f * run, sway),
            new(-0.98f - stretch - 0.75f * run, 1.86f - 0.52f * run, sway * 1.4f));
    }

    static void Sit(Vector3[] r, Pose p)
    {
        Core(r, new(-0.34f, 0.40f, 0), new(0.10f, 0.86f, 0), new(0.30f, 1.42f, 0), 0.36f);
        Pair(r, Hip, -0.34f, 0.34f, 0.23f);
        Pair(r, Front, 0.36f, 0.10f, 0.14f);
        Pair(r, Back, 0.05f, 0.10f, 0.33f);
        Tail(r, new(-0.72f, 0.12f, 0.22f), new(-0.45f, 0.10f + 0.06f * MathF.Abs(p.Tail), 0.62f), new(-0.02f - 0.10f * MathF.Abs(p.Tail), 0.10f + 0.22f * MathF.Abs(p.Tail), 0.68f + 0.16f * p.Tail));
    }

    static void Crouch(Vector3[] r, Pose p)
    {
        // Chest down, rear up, both paws on the pointer; the back legs keep walking.
        float step = 0.16f * p.Stride * MathF.Sin(p.Phase);
        Core(r, new(-0.58f, 0.76f, 0), new(0.28f, 0.44f, 0), new(0.66f - 0.12f * p.Hold, 0.74f + 0.20f * p.Hold, 0), tilt: -0.10f);
        Pair(r, Front, 1.18f + 0.34f * p.Hold, 0.10f + 0.28f * p.Hold, 0.17f + 0.03f * p.Hold); // arms out, paws on the yarn
        r[Back] = new(-0.60f + step, 0.10f, -0.21f); r[Back + 1] = new(-0.60f - step, 0.10f, 0.21f);
        Tail(r, new(-0.98f, 1.22f, 0), new(-0.98f, 1.66f, 0.10f), new(-0.80f, 1.96f, 0.18f));
    }

    static void Eat(Vector3[] r, Pose p)
    {
        // On all fours, the head over the rim of the bowl, nodding as it chews.
        float chew = 0.05f * MathF.Sin(p.Time * 11);
        Core(r, new(-0.50f, 0.68f, 0), new(0.36f, 0.68f, 0), new(0.90f, 0.98f + chew, 0), tilt: -0.50f + chew);
        Pair(r, Front, 0.42f, 0.10f, 0.18f);
        Pair(r, Back, -0.50f, 0.10f, 0.20f);
        Tail(r, new(-0.98f, 0.72f, 0), new(-1.36f, 0.80f, 0.12f), new(-1.62f, 1.08f, 0.20f + 0.10f * MathF.Sin(p.Time * 2)));
    }

    static void PawsUp(Vector3[] r, Pose p)
    {
        Core(r, new(-0.20f, 0.52f, 0), new(0.00f, 1.02f, 0), new(0.12f, 1.52f, 0), 0.34f);
        Pair(r, Shoulder, 0.04f, 1.10f, 0.22f);
        Pair(r, Front, 0.26f, 1.62f, 0.78f);
        Pair(r, Back, 0.02f, 0.10f, 0.24f);
        Tail(r, new(-0.62f, 0.30f, 0.10f), new(-0.95f, 0.40f, 0.22f), new(-1.15f, 0.70f, 0.30f));
    }

    static void Nap(Vector3[] r, Pose p)
    {
        float breath = 0.025f * MathF.Sin(p.Time * 2.2f);
        Core(r, new(-0.34f, 0.34f, 0), new(0.18f, 0.34f + breath, 0), new(0.52f, 0.42f, 0.05f), 0.37f + breath, 0.35f, tilt: -0.12f);
        Pair(r, Hip, -0.30f, 0.28f, 0.22f);
        Pair(r, Shoulder, 0.25f, 0.25f, 0.18f);
        Pair(r, Front, 0.62f, 0.10f, 0.20f);
        Pair(r, Back, -0.02f, 0.10f, 0.34f);
        Tail(r, new(-0.70f, 0.12f, 0.30f), new(-0.38f, 0.11f, 0.68f), new(0.12f, 0.11f, 0.74f));
    }

    static void Ball(Vector3[] r, Pose p)
    {
        Core(r, new(-0.12f, 0.50f, 0), new(0.10f, 0.50f, 0), new(0.20f, 0.56f, 0), 0.47f, 0.45f, 0.86f, tilt: -0.35f);
        Pair(r, Shoulder, 0.22f, 0.34f, 0.18f);
        Pair(r, Hip, -0.15f, 0.34f, 0.20f);
        Pair(r, Front, 0.36f, 0.20f, 0.16f);
        Pair(r, Back, 0.08f, 0.14f, 0.22f);
        Tail(r, new(-0.42f, 0.24f, 0.12f), new(-0.16f, 0.12f, 0.20f), new(0.12f, 0.14f, 0.16f));
    }

    static void Dizzy(Vector3[] r, Pose p)
    {
        // Built standing, with legs hanging down; the body rotation puts it on its back.
        float w = 0.10f * MathF.Sin(p.Time * 7), toViewer = -p.FallSide;
        Core(r, new(-0.48f, 0.75f, 0), new(0.42f, 0.75f, 0), new(1.00f, 0.86f, 0), turn: toViewer * 0.75f);
        r[Front] = new(0.46f + w, 0.05f, -0.20f); r[Front + 1] = new(0.40f - w, 0.05f, 0.20f);
        r[Back] = new(-0.42f - w, 0.05f, -0.20f); r[Back + 1] = new(-0.50f + w, 0.05f, 0.20f);
        Tail(r, new(-0.98f, 0.88f, 0), new(-1.40f, 0.98f, 0.05f), new(-1.80f, 0.98f, 0.10f));
    }

    void Swat(int paw, float lift, float reach)
    {
        if (reach <= 0) return;
        float side = paw * 2 - 1;
        var target = Vector3.Lerp(new(1.16f, 0.12f, side * 0.05f), new(0.92f, 1.00f, side * 0.24f), lift);
        _rig[Front + paw] = Vector3.Lerp(_rig[Front + paw], target, reach);
        // Lean into it.
        var lean = new Vector3(0.12f, -0.05f, 0) * reach;
        _rig[Chest] += lean; _rig[Head] += lean * 1.4f; _rig[Shoulder + paw] += lean;
        _rig[Look].Y -= 0.12f * reach;
    }

    static float Lift(float phase, in Pose p) => MathF.Max(0, MathF.Cos(phase)) * 0.17f * p.Stride;

    // ---- Body parts ----

    void Leg(Vector3 hip, Vector3 middle, float radius, Vector3 foot)
    {
        var ankle = Vector3.Lerp(hip, foot, 0.72f);
        Add(hip, radius, ankle, _style.Leg * 0.85f, LegTint(hip, middle)); // ends just inside the paw, so the paw has a clean round top
        Add(ankle, _style.Leg, foot, _style.Paw, _paw, 0.03f);
    }

    /// Legs on the far side are darker. The colour changes gradually as the cat turns.
    Tint LegTint(Vector3 hip, Vector3 middle)
    {
        float far = Math.Clamp((View(middle).Z - View(hip).Z) / 0.06f, 0, 1); far = far * far * (3 - 2 * far);
        Color a = _fur.Color, b = _shade.Color;
        var tint = _legTint[_legs++];
        tint.Color = Color.FromArgb((int)(a.R + (b.R - a.R) * far + 0.5f), (int)(a.G + (b.G - a.G) * far + 0.5f), (int)(a.B + (b.B - a.B) * far + 0.5f));
        return tint;
    }

    (Limb Upper, Limb Lower) Arm(Vector3 shoulder, Vector3 middle, float radius, Vector3 foot)
    {
        var ankle = Vector3.Lerp(shoulder, foot, 0.72f);
        Vector3 a = Project(shoulder), b = Project(ankle), c = Project(foot);
        return (new() { A = a, B = b, Ra = radius, Rb = _style.Leg, Fill = LegTint(shoulder, middle) }, new() { A = b, B = c, Ra = _style.Leg, Rb = _style.Paw, Fill = _paw });
    }

    void AddFace(Vector3 a, float ra, Vector3 b, float rb, Tint fill) => _face.Add(new Limb { A = Project(a), B = Project(b), Ra = ra, Rb = rb, Fill = fill });

    void PaintFace(Vector3 head, in Pose p, in Limb skull)
    {
        var coat = _style.Coat;
        bool quiet = _style.Detailed; // no nose or muzzle: the eyes do all the talking
        if (coat.Markings == Markings.Calico)
        {
            Spot(skull, head, -0.62f, 0.62f, 0.24f, 0.20f, _patch);
            Spot(skull, head, 0.66f, 0.58f, 0.22f, 0.22f, _stripe);
        }
        if (coat.Markings == Markings.Spots) Spot(skull, head, 0.66f, 0.18f, 0.27f, 0.31f, _stripe);
        if (!quiet) for (int side = -1; side <= 1; side += 2) Mark(head, side * 0.42f, -0.30f, 0.13f, 0.10f, _cream);
        if (p.Meow > 0.02f && _style.Snout == 0) Mark(head, 0, -0.42f, 0.10f * p.Meow, 0.13f * p.Meow, _mouth);
        if (!quiet) Mark(head, 0, -0.12f, 0.055f, 0.04f, _nose);

        if (_snout.Fill != null && Direction(_forward).Z > -0.05f) // not when the nose points away
        {
            float facing = MathF.Max(0.45f, Direction(_forward).Z), r = _style.SnoutR * _scale, tip = _snout.B.Z * _scale + r + 1;
            if (p.Meow > 0.02f) _canvas.Mark(_mouth, _snout.B.X, _snout.B.Y + r * 0.75f, r * 0.62f * p.Meow * facing, r * 0.75f * p.Meow, tip);
            _canvas.Mark(_eye, _snout.B.X, _snout.B.Y - r * 0.28f, r * 0.55f * facing, r * 0.40f, tip);
        }

        float open = 1 - MathF.Max(p.Blink, MathF.Max(p.Happy, p.Nap));
        for (int side = -1; side <= 1; side += 2)
        {
            float at = side * (_style.Snout > 0 ? 0.66f : quiet ? 0.56f : 0.52f), up = _style.Snout > 0 ? 0.14f : quiet ? -0.04f : 0.08f;
            if (p.Dizzy > 0.5f)
                for (int k = -1; k <= 1; k += 2) Curve(head, 4, 0.036f, _eye, t => (at + (t - 0.5f) * 0.32f, up + k * (t - 0.5f) * 0.32f));
            else if (open > 0.3f) Eye(head, at, up, open);
            else
            {
                float bend = p.Happy > 0.5f ? 0.16f : -0.13f;
                Curve(head, 8, 0.032f, _eye, t => (at + (t - 0.5f) * 0.46f, up + bend * (1 - MathF.Pow(2 * t - 1, 2)) - bend / 2));
            }
        }
        if (coat.Markings == Markings.Tabby)
            for (int i = -1; i <= 1; i++) Spot(skull, head, i * 0.38f, 0.78f, 0.032f, i == 0 ? 0.11f : 0.08f, _stripe);
    }

    void Eye(Vector3 head, float at, float up, float open)
    {
        if (_style.Eyes == Eyes.Dots)
        {
            Mark(head, at, up, 0.085f, 0.105f * open, _eye);
            if (open > 0.8f) Mark(head, at - 0.06f, up + 0.10f, 0.028f, 0.028f, _glint);
            return;
        }
        // Wide open and round: a pale rim around a dark eye.
        float z = _style.EyeSize;
        Mark(head, at, up, 0.142f * z, 0.150f * z * open, _cream);
        Mark(head, at, up, 0.100f * z, 0.108f * z * open, _eye);
    }

    Vector3 HeadNormal(float around, float up) => _forward * (MathF.Cos(up) * MathF.Cos(around)) + _up * MathF.Sin(up) + _side * (MathF.Cos(up) * MathF.Sin(around));

    /// A flat mark on the head surface. It narrows as it turns away and vanishes round the side.
    void Mark(Vector3 head, float around, float up, float halfWidth, float halfHeight, Tint brush)
    {
        var n = HeadNormal(around, up);
        float facing = Direction(n).Z;
        if (facing < 0.08f) return;
        var at = Project(head + _forward * 0.05f + n * (_style.HeadR - 0.02f));
        float k = _style.HeadR / 0.43f, w = halfWidth * k * _scale * MathF.Min(1, facing * 1.5f), h = halfHeight * k * _scale;
        _canvas.Mark(brush, at.X, at.Y, w, h, (at.Z + MarkLift) * _scale);
    }

    /// A marking in the fur of the head. It turns with the head and bends round its edge.
    void Spot(in Limb skull, Vector3 head, float around, float up, float halfWidth, float halfHeight, Tint brush)
    {
        var n = HeadNormal(around, up);
        var across = Vector3.Normalize(Vector3.Cross(_up, n));
        float k = _style.HeadR / 0.43f;
        Stain(skull, brush, head + _forward * 0.05f + n * (_style.HeadR - 0.02f), across, halfWidth * k * 1.1f, Vector3.Cross(n, across), halfHeight * k * 1.1f, n, 0.3f * k);
    }

    /// Colours the part of a limb's surface that lies inside an ellipsoid: centre, axes and radii in cat space.
    void Stain(in Limb on, Tint brush, Vector3 centre, Vector3 a, float ra, Vector3 b, float rb, Vector3 c, float rc)
    {
        var at = Project(centre);
        _canvas.Patch(brush, on.A.X, on.A.Y, on.A.Z * _scale, on.Ra * _scale, on.B.X, on.B.Y, on.B.Z * _scale, on.Rb * _scale,
            new(at.X, at.Y, at.Z * _scale), Axis(a, ra), Axis(b, rb), Axis(c, rc));
    }

    Vector3 Axis(Vector3 direction, float radius) { var d = Direction(direction); return new Vector3(d.X, -d.Y, d.Z) / (radius * _scale); }

    /// A line drawn on the head surface.
    void Curve(Vector3 head, int steps, float halfThickness, Tint brush, Func<float, (float Around, float Up)> path)
    {
        Vector3? last = null;
        for (int i = 0; i <= steps; i++)
        {
            var (around, up) = path(i / (float)steps);
            var n = HeadNormal(around, up);
            if (Direction(n).Z < 0.05f) { last = null; continue; }
            var q = Project(head + _forward * 0.05f + n * (_style.HeadR - 0.02f));
            if (last is { } prev) _canvas.Line(brush, prev.X, prev.Y, q.X, q.Y, halfThickness * _scale, (MathF.Max(prev.Z, q.Z) + MarkLift) * _scale);
            last = q;
        }
    }

    /// Stripes and patches on the body. They are part of the fur: they turn with the body and bend round its edge.
    void PaintCoat(Vector3 pelvis, Vector3 chest, in Limb body)
    {
        var marks = _style.Coat.Markings;
        if (marks is not (Markings.Tabby or Markings.Calico or Markings.Spots)) return;
        var along = Vector3.Normalize(chest - pelvis);
        var side = Vector3.Normalize(Vector3.Cross(along, Vector3.UnitY));
        var up = Vector3.Cross(side, along);
        if (marks == Markings.Tabby)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = 0.12f + i * 0.30f, r = float.Lerp(_rig[Girth].X, _rig[Girth].Y, t);
                var on = Vector3.Lerp(pelvis, chest, t);
                if (_rig[Girth].X > 0.42f * _style.Body) on += along * (i - 1) * 0.16f; // spread out on the ball
                Stain(body, _stripe, on + up * r * 0.75f, along, 0.05f, up, 0.4f * r, side, 0.8f * r); // a band over the back, thinner at its ends
            }
            return;
        }
        Patch(body, 0.10f, 0.35f, 0.24f, _patch); Patch(body, 0.72f, -0.45f, 0.21f, _stripe); Patch(body, 0.35f, -1.0f, 0.17f, _patch); Patch(body, 0.80f, 0.9f, 0.18f, _patch); Patch(body, 0.38f, 1.2f, 0.14f, _stripe);
        void Patch(in Limb body, float t, float angle, float size, Tint brush)
        {
            var n = up * MathF.Cos(angle) + side * MathF.Sin(angle);
            float r = size * 1.15f;
            Stain(body, marks == Markings.Spots ? _stripe : brush, Vector3.Lerp(pelvis, chest, t) + n * float.Lerp(_rig[Girth].X, _rig[Girth].Y, t), Vector3.UnitX, r, Vector3.UnitY, r, Vector3.UnitZ, r);
        }
    }

    void PaintShadow(Vector3 pelvis, Vector3 chest, float height)
    {
        float ax = pelvis.X * _c, ay = pelvis.X * _s * SinTilt, bx = chest.X * _c, by = chest.X * _s * SinTilt;
        float r = 0.62f * _scale / (1 + 0.5f * height), w = r + MathF.Abs(ax - bx) / 2 * _scale, h = r * 0.5f + MathF.Abs(ay - by) / 2 * _scale;
        _canvas.Shadow(_cx + ((ax + bx) / 2 + 0.16f) * _scale, _floor + (ay + by) / 2 * _scale, w, h, 0.20f / (1 + height));
    }

    // ---- Effects ----

    void PaintEffects(in Pose p, Vector3 head)
    {
        if (p.Impact > 0)
            for (int i = 0; i < 7; i++)
            {
                float a = i * MathF.Tau / 7 + 0.3f, near = 0.20f + 0.28f * p.Impact, far = near + 0.17f * (1 - p.Impact) + 0.02f;
                var o = new Vector3(_cx + p.Dot.X, _floor + p.Dot.Y, 0);
                var d = new Vector3(MathF.Cos(a), MathF.Sin(a) * 0.75f, 0) * _scale;
                var l = new Limb { A = o + d * near, B = o + d * far, Ra = 0.035f, Rb = 0.035f };
                Capsule(l, Fade(Paper, 1 - p.Impact), 0.05f * _scale);
                Capsule(l, Fade(Ink, 1 - p.Impact), 0);
            }

        var top = Project(head);
        float x = top.X, y = top.Y - (0.32f + _style.HeadR + _style.Headroom) * _scale;
        if (p.Alert > 0.02f) Word("!", x, y - 0.25f * _scale, 0.95f * _scale * p.Alert, p.Alert);
        if (p.Happy > 0)
            for (int i = 0; i < 3; i++)
            {
                float t = Fraction(p.Time * 0.75f + i / 3f);
                Shape(x + ((i - 1) * 0.62f + 0.10f * MathF.Sin(p.Time * 5 + i)) * _scale, y - (0.1f + t * 0.9f) * _scale,
                    0.20f * _scale, Color.FromArgb(232, 84, 96), p.Happy * MathF.Min(1, (1 - t) * 2), HeartPoint);
            }
        if (p.Dizzy > 0)
            for (int i = 0; i < 4; i++)
            {
                float a = p.Time * 3.2f + i * MathF.PI / 2;
                Shape(x + MathF.Cos(a) * 0.72f * _scale, y + MathF.Sin(a) * 0.24f * _scale, 0.17f * _scale, Color.FromArgb(250, 196, 60), p.Dizzy, StarPoint);
            }
        if (p.Busy > 0)
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.PI / 4, age = Fraction(p.Time * 1.1f - i / 8f), r = 0.065f * _scale;
                float px = x + MathF.Cos(a) * 0.26f * _scale, py = y - 0.30f * _scale + MathF.Sin(a) * 0.26f * _scale;
                Dot(px, py, r + 0.05f * _scale, Fade(Paper, p.Busy));
                Dot(px, py, r, Fade(Ink, p.Busy * (0.2f + 0.8f * (1 - age))));
            }
        if (p.Nap > 0.6f)
            for (int i = 0; i < 2; i++)
            {
                float t = Fraction(p.Time * 0.35f + i / 2f);
                Word("z", x + (0.30f + 0.35f * t) * _scale, y + (0.15f - 0.95f * t) * _scale, (0.40f + 0.22f * t) * _scale, MathF.Min(1, MathF.Min(t * 5, (1 - t) * 3)) * (p.Nap - 0.6f) * 2.5f);
            }
        if (p.Meow > 0.02f)
        {
            float s = _scale * p.Meow * (1 + 0.16f * p.Pop), by = y - 0.72f * _scale, w = 1.34f * s, h = 0.46f * s;
            var fill = Fade(Color.White, p.Meow); _canvas.Ellipse(fill, x, by, w, h);
            Dot(x + 0.20f * s, by + 0.52f * s, 0.10f * s, fill);
            using var pen = new Pen(Color.FromArgb((int)(255 * p.Meow), Ink), MathF.Max(1, 0.06f * s));
            _canvas.Graphics.DrawEllipse(pen, x - w, by - h, 2 * w, 2 * h);
            _canvas.Graphics.DrawEllipse(pen, x + 0.10f * s, by + 0.42f * s, 0.20f * s, 0.20f * s);
            using var path = new GraphicsPath();
            path.AddString(Says(p.Loud), _family, (int)FontStyle.Bold, 0.56f * s, new PointF(x, by), _centred);
            Fill(Fade(Ink, p.Meow), g => { using var b = new SolidBrush(_fade.Color); g.FillPath(b, path); });
        }
    }

    int _shouted = -1; string _says;

    string Says(float loud)
    {
        int percent = (int)MathF.Round(loud * 100);
        if (percent != _shouted) { _shouted = percent; _says = Shout(_style.Says, loud); }
        return _says;
    }

    /// The call, spelled as loud as the volume: each letter stands for an equal share of the volume, and
    /// is a capital once the volume has reached it. For "meow": meow! Meow! MEow! MEOw! MEOW!
    public static string Shout(string word, float loud)
    {
        int letters = 0; foreach (char c in word) if (char.IsLetter(c)) letters++;
        int capitals = Math.Clamp((int)MathF.Round(loud * 100) * letters / 100, 0, letters);
        return string.Create(word.Length, (word, capitals), static (to, from) =>
        {
            for (int i = 0, seen = 0; i < to.Length; i++)
            {
                char c = from.word[i];
                to[i] = !char.IsLetter(c) ? c : seen++ < from.capitals ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
            }
        });
    }

    void Word(string text, float x, float y, float size, float alpha)
    {
        using var path = new GraphicsPath();
        path.AddString(text, _family, (int)FontStyle.Bold, size, new PointF(x, y), _centred);
        using var pen = new Pen(Color.FromArgb((int)(255 * Math.Clamp(alpha, 0, 1)), Paper), 0.14f * _scale) { LineJoin = LineJoin.Round };
        _canvas.Graphics.DrawPath(pen, path);
        Fill(Fade(Ink, alpha), g => { using var b = new SolidBrush(_fade.Color); g.FillPath(b, path); });
    }

    void Fill(Tint _, Action<Graphics> draw) => draw(_canvas.Graphics);

    void Dot(float x, float y, float r, Tint brush) => _canvas.Circle(brush, x, y, r);

    void Shape(float x, float y, float size, Color color, float alpha, Func<int, Vector2> point)
    {
        Span<PointF> pts = stackalloc PointF[20];
        for (int i = 0; i < 20; i++) { var q = point(i); pts[i] = new(x + q.X * size, y + q.Y * size); }
        using var pen = new Pen(Color.FromArgb((int)(255 * Math.Clamp(alpha, 0, 1)), Paper), 0.12f * _scale) { LineJoin = LineJoin.Round };
        var array = pts.ToArray();
        _canvas.Graphics.DrawPolygon(pen, array);
        Fill(Fade(color, alpha), g => { using var b = new SolidBrush(_fade.Color); g.FillPolygon(b, array); });
    }

    static Vector2 StarPoint(int i)
    {
        int corner = i / 2; // ten corners, each used twice
        float a = corner * MathF.PI / 5 - MathF.PI / 2, r = corner % 2 == 0 ? 1 : 0.48f;
        return new(MathF.Cos(a) * r, MathF.Sin(a) * r);
    }

    static Vector2 HeartPoint(int i)
    {
        float t = i * MathF.Tau / 20, s = MathF.Sin(t);
        return new(s * s * s, -(13 * MathF.Cos(t) - 5 * MathF.Cos(2 * t) - 2 * MathF.Cos(3 * t) - MathF.Cos(4 * t)) / 16);
    }

    Tint Fade(Color c, float alpha) { _fade.Color = Color.FromArgb((int)(255 * Math.Clamp(alpha, 0, 1)), c); return _fade; }
    static float Fraction(float t) => t - MathF.Floor(t);

    // ---- Geometry ----

    void Add(Vector3 a, float ra, Vector3 b, float rb, Tint fill, float bias = 0) => _limbs.Add(Part(a, ra, b, rb, fill, bias));

    /// bias: how far behind something else, in cat units, this part still shows on top of it.
    Limb Part(Vector3 a, float ra, Vector3 b, float rb, Tint fill, float bias = 0) => new()
    {
        A = Project(a), B = Project(b), Ra = ra, Rb = rb, Fill = fill, Bias = bias, Order = _limbs.Count,
        Depth = (View(a).Z + View(b).Z) / 2 + MathF.Max(ra, rb) * 0.5f,
    };

    void Solid(in Limb l) => _canvas.Solid(l.Fill, l.A.X, l.A.Y, l.A.Z * _scale, l.Ra * _scale, l.B.X, l.B.Y, l.B.Z * _scale, l.Rb * _scale, l.Bias * _scale);

    /// Two circles joined by their outer tangents.
    void Capsule(in Limb l, Tint brush, float grow)
    {
        _canvas.Capsule(brush, l.A.X, l.A.Y, l.Ra * _scale + grow, l.B.X, l.B.Y, l.Rb * _scale + grow);
    }

    /// Cat space to camera space: X right, Y up, Z towards the viewer.
    Vector3 View(Vector3 v)
    {
        var pivot = new Vector3(0, _pivot, 0);
        v = Vector3.Transform(v - pivot, _tumble) + pivot;
        v.Y += _drop;
        return Tumble(Camera(v), RollPivot);
    }

    /// The sideways tumble turns the whole picture around the middle of the curled-up cat.
    const float RollPivot = 0.44f;
    Vector3 Tumble(Vector3 q, float pivot)
    {
        if (_rollS == 0 && _rollC == 1) return q;
        float y = q.Y - pivot;
        return new(q.X * _rollC + y * _rollS, y * _rollC - q.X * _rollS + pivot, q.Z);
    }

    Vector3 Direction(Vector3 n) => Tumble(Camera(Vector3.Transform(n, _tumble)), 0);

    Vector3 Camera(Vector3 v)
    {
        float x = v.X * _c - v.Z * _s, z = v.X * _s + v.Z * _c;
        return new(x, v.Y * CosTilt - z * SinTilt, z * CosTilt + v.Y * SinTilt);
    }

    Vector3 Project(Vector3 v) { var q = View(v); return new(_cx + q.X * _wide * _scale, _cy - q.Y * _tall * _scale, q.Z); }

    public void Dispose()
    {
        _centred.Dispose(); _family.Dispose();
    }
}
