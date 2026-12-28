using System;
using System.Drawing;
using System.Numerics;

namespace Oyen;

/// A ball of yarn on the desktop. Positions are in the cat's ground coordinates (see CatBrain).
/// The mouse and the animation use it from different threads, so lock it.
public sealed class Yarn
{
    public const float Radius = 0.52f; // cat units
    const float Friction = 1.5f, Bounce = 0.65f, MaxSpeed = 40f;

    public Vector2 Position, Velocity; // pixels, and pixels per second
    public Quaternion Turn = Quaternion.CreateFromYawPitchRoll(0.4f, 0.7f, 0);
    public Vector2 Tail = new(-1, 0.3f); // where the loose end trails, unit-ish
    public bool Held;

    /// How far from the ball's middle a press still grabs it, in pixels. Generous, so small sizes stay easy.
    public static float GrabRadius(float scale) => MathF.Max(Radius * 1.35f * scale, 22f);

    public Vector2 ScreenPosition => new(Position.X, Position.Y * CatBrain.GroundY);

    public void Push(Vector2 velocity) => Velocity = velocity;

    Vector2 _offset, _hand, _throw;
    Vector2? _carried;

    /// Picks the ball up. The pointer is in ground coordinates here and below.
    public void Grab(Vector2 pointer) { Held = true; Velocity = _throw = default; _hand = pointer; _offset = new(float.NaN); }

    /// Keeps the held ball at the paws. Call once per frame, after the cat has moved.
    /// The pointer only decides how hard it is thrown.
    public void Carry(Vector2 paws, Vector2 pointer, float dt)
    {
        dt = Math.Clamp(dt, 0.0005f, 0.05f);
        if (float.IsNaN(_offset.X)) _offset = Position - paws; // slides over from where it lay
        _offset *= MathF.Exp(-16 * dt);
        _throw = Vector2.Lerp(_throw, (pointer - _hand) / dt, 1 - MathF.Exp(-22 * dt));
        _hand = pointer;
        _carried = Position;
        Position = paws + _offset;
    }

    /// Lets go. A moving hand throws it.
    public void Release() { Held = false; Velocity = _throw; }

    /// Returns true when it moved.
    public bool Step(float dt, RectangleF area, float scale, Vector2? pointer = null)
    {
        dt = Math.Clamp(dt, 0.0005f, 0.05f);
        var before = _carried ?? Position;
        _carried = null;
        if (!Held)
        {
            float speed = Velocity.Length();
            if (speed > MaxSpeed * scale) Velocity *= MaxSpeed * scale / speed;
            if (speed < 0.15f * scale) Velocity = default;
            Position += Velocity * dt;
            // It slows down when the pointer comes close, so it can be caught.
            bool near = pointer is { } at && Vector2.Distance(at, Position) < 3.5f * scale;
            Velocity *= MathF.Exp(-(near ? 9f : Friction) * dt);
        }
        // Stay on the screen, bouncing off its edges.
        float r = Radius * scale, up = 2 * r * MathF.Cos(CatBrain.Tilt);
        Edge(ref Position.X, ref Velocity.X, area.Left + r, area.Right - r);
        Edge(ref Position.Y, ref Velocity.Y, (area.Top + up) / CatBrain.GroundY, (area.Bottom - 0.3f * r) / CatBrain.GroundY);

        var moved = Position - before;
        float distance = moved.Length();
        if (distance < 0.001f) return false;
        var axis = Vector3.Normalize(new Vector3(moved.Y, 0, -moved.X)); // rolls about the line across its path
        Turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, distance / r) * Turn);
        Tail += (-moved / distance - Tail) * (1 - MathF.Exp(-distance / (0.8f * scale)));
        return true;
    }

    static void Edge(ref float at, ref float velocity, float low, float high)
    {
        if (at < low) { at = low; velocity = MathF.Abs(velocity) * Bounce; }
        else if (at > high) { at = high; velocity = -MathF.Abs(velocity) * Bounce; }
    }
}

public sealed class YarnPainter
{
    public const float OriginY = 0.62f;
    public static int CanvasSize(float scale) => (int)MathF.Ceiling(MathF.Max(3.7f * scale, 2.7f * Yarn.GrabRadius(scale)));
    static readonly Tint Touch = new(Color.FromArgb(2, 0, 0, 0));
    static readonly Tint Rim = new(Color.FromArgb(255, 249, 238)), Wool = new(Color.FromArgb(222, 92, 102)), Dark = new(Color.FromArgb(184, 62, 78)), Light = new(Color.FromArgb(240, 132, 138));
    static readonly float Cos = MathF.Cos(CatBrain.Tilt), Sin = MathF.Sin(CatBrain.Tilt);
    static readonly (Vector3 Axis, float Offset, bool Dark)[] Strands =
    {
        (new(0, 1, 0), 0.0f, true), (new(0, 1, 0), 0.42f, false), (new(0, 1, 0), -0.42f, true),
        (new(1, 0.2f, 0.3f), 0.25f, false), (new(1, 0.2f, 0.3f), -0.2f, true), (new(0.3f, 0.2f, 1), 0.35f, true), (new(0.3f, 0.2f, 1), -0.3f, false),
    };

    /// (cx, cy) is where the ball touches the ground.
    public void Paint(Canvas canvas, Yarn yarn, float scale, float cx, float cy)
    {
        float r = Yarn.Radius * scale, my = cy - r * Cos;
        canvas.Shadow(cx + 0.12f * scale, cy, r * 1.35f, r * 0.75f, 0.20f);

        // An invisible ring that catches the mouse: Windows ignores only fully transparent pixels.
        canvas.Circle(Touch, cx, my, Yarn.GrabRadius(scale));

        // Loose end, lying on the ground.
        Span<Vector2> end = stackalloc Vector2[7];
        var along = yarn.Tail; var across = new Vector2(-along.Y, along.X);
        for (int i = 0; i < end.Length; i++)
        {
            float t = i / 6f;
            var g = along * (0.3f + 0.95f * t) + across * 0.13f * MathF.Sin(t * 6.5f);
            end[i] = new(cx + g.X * scale, cy + g.Y * Sin * scale);
        }
        for (int i = 1; i < end.Length; i++) canvas.Capsule(Rim, end[i - 1].X, end[i - 1].Y, 0.10f * scale, end[i].X, end[i].Y, 0.10f * scale);
        for (int i = 1; i < end.Length; i++) canvas.Capsule(Wool, end[i - 1].X, end[i - 1].Y, 0.045f * scale, end[i].X, end[i].Y, 0.045f * scale);

        canvas.Circle(Rim, cx, my, r + 0.085f * scale);
        canvas.Circle(Wool, cx, my, r);
        foreach (var (rawAxis, offset, dark) in Strands)
        {
            var axis = Vector3.Normalize(rawAxis);
            var a = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            var b = Vector3.Cross(axis, a);
            float ring = MathF.Sqrt(1 - offset * offset), px = 0, py = 0; bool on = false;
            for (int i = 0; i <= 20; i++)
            {
                float t = i * MathF.Tau / 20;
                var v = Vector3.Transform(axis * offset + (a * MathF.Cos(t) + b * MathF.Sin(t)) * ring, yarn.Turn);
                float z = v.Z * Cos + v.Y * Sin;
                if (z < 0.12f) { on = false; continue; }
                float x = cx + v.X * r * 0.94f, y = my - (v.Y * Cos - v.Z * Sin) * r * 0.94f;
                if (on) canvas.Capsule(dark ? Dark : Light, px, py, 0.028f * scale, x, y, 0.028f * scale);
                px = x; py = y; on = true;
            }
        }
    }
}
