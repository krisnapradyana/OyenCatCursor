using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Oyen;

/// A paint colour. Compared by reference, so two tints may share a colour.
public sealed class Tint
{
    public Color Color;
    public Tint(Color color) => Color = color;
}

/// A picture in memory that Windows can show directly, with fast anti-aliased capsules and
/// ellipses. Eight pixels at a time are measured against the shape's edge. Text and polygons,
/// which are rare, go through Graphics on the same pixels.
public sealed unsafe class Canvas : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Colors; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO info, int usage, out IntPtr bits, IntPtr section, int offset);

    static readonly Vector256<float> Ramp = Vector256.Create(0.5f, 1.5f, 2.5f, 3.5f, 4.5f, 5.5f, 6.5f, 7.5f), Half = Vector256.Create(0.5f);

    public readonly int Width, Height;
    public readonly IntPtr Dc;
    public readonly Bitmap Bitmap;
    readonly IntPtr _section, _old;
    readonly uint* _pixels;
    Graphics _graphics;

    public Canvas(int size)
    {
        Width = Height = size;
        var info = new BITMAPINFO { Size = 40, Width = size, Height = -size, Planes = 1, Bits = 32 };
        Dc = Win32.CreateCompatibleDC(IntPtr.Zero);
        _section = CreateDIBSection(Dc, ref info, 0, out var bits, IntPtr.Zero, 0);
        if (_section == IntPtr.Zero) throw new OutOfMemoryException("CreateDIBSection failed");
        _old = Win32.SelectObject(Dc, _section);
        _pixels = (uint*)bits;
        Bitmap = new Bitmap(size, size, size * 4, PixelFormat.Format32bppPArgb, bits);
    }

    public Graphics Graphics => _graphics ??= MakeGraphics();

    Graphics MakeGraphics()
    {
        var g = Graphics.FromImage(Bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        return g;
    }

    public ReadOnlySpan<uint> Pixels => new(_pixels, Width * Height);

    public void Clear() => new Span<uint>(_pixels, Width * Height).Clear();

    /// Number of pixels with anything on them below the given line.
    public int CountBelow(int line)
    {
        int n = 0;
        for (int i = Math.Max(0, line) * Width; i < Width * Height; i++) if (_pixels[i] >> 24 > 8) n++;
        return n;
    }

    /// True when anything is painted on the outermost pixels.
    public bool TouchesEdge()
    {
        for (int i = 0, n = Width; i < n; i++)
            if ((_pixels[i] | _pixels[(n - 1) * n + i] | _pixels[i * n] | _pixels[i * n + n - 1]) >> 24 != 0) return true;
        return false;
    }

    /// Two circles joined by their outer tangents.
    public void Capsule(Tint tint, float ax, float ay, float ra, float bx, float by, float rb)
    {
        float dx = bx - ax, dy = by - ay, d = MathF.Sqrt(dx * dx + dy * dy);
        if (d <= MathF.Abs(ra - rb) + 0.01f) // one circle swallows the other
        {
            if (rb > ra) { ax = bx; ay = by; ra = rb; }
            bx = ax; by = ay; rb = ra; dx = 1; dy = 0; d = 1;
        }
        else { dx /= d; dy /= d; }
        bool circle = bx == ax && by == ay;
        float slope = circle ? 0 : (ra - rb) / d, lean = slope / MathF.Sqrt(1 - slope * slope);

        if (!Box(MathF.Min(ax - ra, bx - rb), MathF.Min(ay - ra, by - rb), MathF.Max(ax + ra, bx + rb), MathF.Max(ay + ra, by + rb), out int x0, out int y0, out int x1, out int y1)) return;
        var ink = new Ink(tint.Color);
        Vector256<float> vdx = Vector256.Create(dx), vdy = Vector256.Create(dy), vd = Vector256.Create(d), inv = Vector256.Create(circle ? 0 : 1 / d),
            vlean = Vector256.Create(lean), vra = Vector256.Create(ra), vdr = Vector256.Create(rb - ra), zero = Vector256<float>.Zero, one = Vector256<float>.One;
        for (int y = y0; y < y1; y++)
        {
            var py = Vector256.Create(y + 0.5f - ay);
            for (int x = x0; x < x1; x += 8)
            {
                var px = Vector256.Create(x - ax) + Ramp;
                var along = px * vdx + py * vdy;
                var across = Vector256.Abs(py * vdx - px * vdy);
                var h = Vector256.Min(one, Vector256.Max(zero, (along - vlean * across) * inv)); // nearest point on the axis
                var off = along - h * vd;
                var distance = Vector256.Sqrt(off * off + across * across) - vra - vdr * h;
                Blend(x, y, x1, Vector256.Min(one, Vector256.Max(zero, Half - distance)), ink);
            }
        }
    }

    // ---- Solid parts ----
    // These are painted on a layer of their own that also knows how deep every pixel is. A part is then
    // hidden exactly where another is in front of it, in whatever order they are painted, and where two
    // parts run through each other the border is smooth. Nothing can jump in front from one frame to the next.

    const float Soft = 1.5f, Nothing = -1e30f; // Soft: pixels of depth over which one part takes over from another
    uint[] _layer; float[] _depth;
    int _left, _top, _right, _bottom; // the part of the layer in use

    public void BeginSolids()
    {
        if (_layer == null) { _layer = new uint[Width * Height]; _depth = new float[Width * Height]; Array.Fill(_depth, Nothing); }
        for (int y = _top; y < _bottom; y++) { Array.Clear(_layer, y * Width + _left, _right - _left); Array.Fill(_depth, Nothing, y * Width + _left, _right - _left); }
        _left = Width; _top = Height; _right = _bottom = 0;
    }

    /// Puts the layer on top of the picture.
    public void EndSolids()
    {
        for (int y = _top; y < _bottom; y++)
            for (int i = y * Width + _left, end = y * Width + _right; i < end; i++)
            {
                uint s = _layer[i], a = s >> 24;
                if (a == 0) continue;
                if (a == 255) { _pixels[i] = s; continue; }
                uint d = _pixels[i]; float keep = 1 - a * (1 / 255f);
                _pixels[i] = (uint)((s & 255) + (d & 255) * keep + 0.5f) | (uint)((s >> 8 & 255) + (d >> 8 & 255) * keep + 0.5f) << 8
                           | (uint)((s >> 16 & 255) + (d >> 16 & 255) * keep + 0.5f) << 16 | (uint)(a + (d >> 24) * keep + 0.5f) << 24;
            }
    }

    /// A capsule in space: for each pixel, how much of it is covered and how near the surface is there.
    readonly struct Stick
    {
        public readonly float Ax, Ay; public readonly int X0, Y0, X1, Y1; public readonly bool Any;
        readonly Vector256<float> _dx, _dy, _d, _inv, _lean, _ra, _dr, _az, _dz;

        public Stick(Canvas canvas, float ax, float ay, float az, float ra, float bx, float by, float bz, float rb)
        {
            float dx = bx - ax, dy = by - ay, d = MathF.Sqrt(dx * dx + dy * dy);
            if (d <= MathF.Abs(ra - rb) + 0.01f)
            {
                if (rb > ra) { ax = bx; ay = by; az = bz; ra = rb; }
                bx = ax; by = ay; bz = az; rb = ra; dx = 1; dy = 0; d = 1;
            }
            else { dx /= d; dy /= d; }
            bool circle = bx == ax && by == ay;
            float slope = circle ? 0 : (ra - rb) / d;
            Ax = ax; Ay = ay;
            Any = canvas.Box(MathF.Min(ax - ra, bx - rb), MathF.Min(ay - ra, by - rb), MathF.Max(ax + ra, bx + rb), MathF.Max(ay + ra, by + rb), out X0, out Y0, out X1, out Y1);
            _dx = Vector256.Create(dx); _dy = Vector256.Create(dy); _d = Vector256.Create(d); _inv = Vector256.Create(circle ? 0 : 1 / d);
            _lean = Vector256.Create(slope / MathF.Sqrt(1 - slope * slope)); _ra = Vector256.Create(ra); _dr = Vector256.Create(rb - ra);
            _az = Vector256.Create(az); _dz = Vector256.Create(bz - az);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void At(Vector256<float> px, Vector256<float> py, out Vector256<float> cover, out Vector256<float> z)
        {
            Vector256<float> zero = Vector256<float>.Zero, one = Vector256<float>.One;
            var along = px * _dx + py * _dy;
            var across = Vector256.Abs(py * _dx - px * _dy);
            var h = Vector256.Min(one, Vector256.Max(zero, (along - _lean * across) * _inv));
            var off = along - h * _d;
            var r = _ra + _dr * h;
            var d2 = off * off + across * across;
            cover = Vector256.Min(one, Vector256.Max(zero, Half + r - Vector256.Sqrt(d2)));
            z = _az + _dz * h + Vector256.Sqrt(Vector256.Max(zero, r * r - d2)); // the surface bulges towards the viewer
        }
    }

    void Use(int x0, int y0, int x1, int y1)
    {
        _left = Math.Min(_left, x0); _top = Math.Min(_top, y0); _right = Math.Max(_right, x1); _bottom = Math.Max(_bottom, y1);
    }

    /// A capsule with depth: z is towards the viewer, in pixels. A positive bias lets it win where it
    /// is only just behind something else.
    public void Solid(Tint tint, float ax, float ay, float az, float ra, float bx, float by, float bz, float rb, float bias = 0)
    {
        var s = new Stick(this, ax, ay, az, ra, bx, by, bz, rb);
        if (!s.Any) return;
        Use(s.X0, s.Y0, s.X1, s.Y1);
        var ink = new Ink(tint.Color);
        float* c = stackalloc float[8]; float* zz = stackalloc float[8];
        for (int y = s.Y0; y < s.Y1; y++)
        {
            var py = Vector256.Create(y + 0.5f - s.Ay);
            for (int x = s.X0; x < s.X1; x += 8)
            {
                s.At(Vector256.Create(x - s.Ax) + Ramp, py, out var cover, out var z);
                if (Vector256.EqualsAll(cover, Vector256<float>.Zero)) continue;
                Vector256.Store(cover, c); Vector256.Store(z, zz);
                for (int i = 0, n = Math.Min(8, s.X1 - x), at = y * Width + x; i < n; i++, at++)
                {
                    float k = c[i];
                    if (k <= 0) continue;
                    // In front of what is there: painted over it. Behind: only fills what is still empty.
                    float old = _depth[at], w = Math.Clamp((zz[i] + bias - old) * (1 / Soft) + 0.5f, 0, 1);
                    if (zz[i] > old) _depth[at] = zz[i];
                    if (w >= 1 && k >= 1 && ink.Solid != 0) { _layer[at] = ink.Solid; continue; }
                    uint p = _layer[at];
                    float room = (255 - (p >> 24)) * (1 / 255f) * k, gain = (1 - w) * room + w * k, keep = 1 - w * k * ink.A;
                    if (gain <= 0) continue;
                    _layer[at] = (uint)(ink.B * gain + (p & 255) * keep + 0.5f) | (uint)(ink.G * gain + (p >> 8 & 255) * keep + 0.5f) << 8
                               | (uint)(ink.R * gain + (p >> 16 & 255) * keep + 0.5f) << 16 | (uint)(255 * ink.A * gain + (p >> 24) * keep + 0.5f) << 24;
                }
            }
        }
    }

    /// Recolours what is on the layer at one pixel, as far as it is not behind something else.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void Stain(int at, float amount, float z, in Ink ink)
    {
        amount *= ink.A * Math.Clamp((z - _depth[at]) * (1 / Soft) + 0.5f, 0, 1);
        if (amount <= 0) return;
        uint p = _layer[at];
        float keep = 1 - amount, add = amount * (p >> 24) * (1 / 255f);
        _layer[at] = (uint)(ink.B / ink.A * add + (p & 255) * keep + 0.5f) | (uint)(ink.G / ink.A * add + (p >> 8 & 255) * keep + 0.5f) << 8
                   | (uint)(ink.R / ink.A * add + (p >> 16 & 255) * keep + 0.5f) << 16 | p & 0xFF000000;
    }

    /// A marking in the fur: colours the part of a solid's surface that lies inside an ellipsoid, so it
    /// turns with the body and bends round its edge. u, v and w are the ellipsoid's axes, each divided by its radius in pixels.
    public void Patch(Tint tint, float ax, float ay, float az, float ra, float bx, float by, float bz, float rb, Vector3 centre, Vector3 u, Vector3 v, Vector3 w)
    {
        var s = new Stick(this, ax, ay, az, ra, bx, by, bz, rb);
        float thin = MathF.Sqrt(MathF.Max(u.LengthSquared(), MathF.Max(v.LengthSquared(), w.LengthSquared())));
        float wide = MathF.Sqrt(MathF.Min(u.LengthSquared(), MathF.Min(v.LengthSquared(), w.LengthSquared())));
        if (!s.Any || !(wide > 0) || !float.IsFinite(thin)) return;
        float reach = 1 / wide + 1;
        int x0 = Math.Max(s.X0, (int)MathF.Floor(centre.X - reach)), x1 = Math.Min(s.X1, (int)MathF.Ceiling(centre.X + reach));
        int y0 = Math.Max(s.Y0, (int)MathF.Floor(centre.Y - reach)), y1 = Math.Min(s.Y1, (int)MathF.Ceiling(centre.Y + reach));
        if (x0 >= x1 || y0 >= y1) return;
        var ink = new Ink(tint.Color);
        Vector256<float> ux = Vector256.Create(u.X), uy = Vector256.Create(u.Y), uz = Vector256.Create(u.Z), vx = Vector256.Create(v.X), vy = Vector256.Create(v.Y), vz = Vector256.Create(v.Z),
            wx = Vector256.Create(w.X), wy = Vector256.Create(w.Y), wz = Vector256.Create(w.Z), cz = Vector256.Create(centre.Z), sharp = Vector256.Create(MathF.Max(0.75f, 1 / thin)),
            zero = Vector256<float>.Zero, one = Vector256<float>.One, four = Vector256.Create(4f);
        float* c = stackalloc float[8]; float* zz = stackalloc float[8];
        for (int y = y0; y < y1; y++)
        {
            Vector256<float> py = Vector256.Create(y + 0.5f - s.Ay), qy = Vector256.Create(y + 0.5f - centre.Y);
            for (int x = x0; x < x1; x += 8)
            {
                s.At(Vector256.Create(x - s.Ax) + Ramp, py, out var cover, out var z);
                Vector256<float> qx = Vector256.Create(x - centre.X) + Ramp, qz = z - cz;
                Vector256<float> a = qx * ux + qy * uy + qz * uz, b = qx * vx + qy * vy + qz * vz, d = qx * wx + qy * wy + qz * wz;
                var inside = Vector256.Min(one, Vector256.Max(zero, (one - Vector256.Sqrt(a * a + b * b + d * d)) * sharp + Half)) * Vector256.Min(one, cover * four);
                if (Vector256.EqualsAll(inside, zero)) continue;
                Vector256.Store(inside, c); Vector256.Store(z, zz);
                for (int i = 0, n = Math.Min(8, x1 - x), at = y * Width + x; i < n; i++, at++)
                    if (c[i] > 0) Stain(at, c[i], zz[i] + Soft, ink);
            }
        }
    }

    /// A flat mark, such as an eye, on whatever solid is at depth z. It never reaches beyond the solids.
    public void Mark(Tint tint, float cx, float cy, float rx, float ry, float z)
    {
        if (rx <= 0 || ry <= 0) return;
        float faint = MathF.Min(1, 2 * rx) * MathF.Min(1, 2 * ry);
        rx = MathF.Max(rx, 0.5f); ry = MathF.Max(ry, 0.5f);
        if (!Box(cx - rx, cy - ry, cx + rx, cy + ry, out int x0, out int y0, out int x1, out int y1)) return;
        var ink = new Ink(tint.Color);
        Vector256<float> ix = Vector256.Create(1 / rx), zero = Vector256<float>.Zero, one = Vector256<float>.One, tiny = Vector256.Create(1e-6f), strength = Vector256.Create(faint);
        float* c = stackalloc float[8];
        for (int y = y0; y < y1; y++)
        {
            float v = (y + 0.5f - cy) / ry, gv = v / ry;
            Vector256<float> vv = Vector256.Create(v * v), gg = Vector256.Create(gv * gv);
            for (int x = x0; x < x1; x += 8)
            {
                var u = (Vector256.Create(x - cx) + Ramp) * ix;
                var f = Vector256.Sqrt(u * u + vv);
                var gu = u * ix;
                var cover = Vector256.Min(one, Vector256.Max(zero, Half - f * (f - one) / Vector256.Sqrt(gu * gu + gg + tiny))) * strength;
                if (Vector256.EqualsAll(cover, zero)) continue;
                Vector256.Store(cover, c);
                for (int i = 0, n = Math.Min(8, x1 - x), at = y * Width + x; i < n; i++, at++)
                    if (c[i] > 0) Stain(at, c[i], z, ink);
            }
        }
    }

    /// A flat line on whatever solid is at depth z.
    public void Line(Tint tint, float ax, float ay, float bx, float by, float r, float z)
    {
        var s = new Stick(this, ax, ay, 0, r, bx, by, 0, r);
        if (!s.Any) return;
        var ink = new Ink(tint.Color);
        float* c = stackalloc float[8];
        for (int y = s.Y0; y < s.Y1; y++)
        {
            var py = Vector256.Create(y + 0.5f - s.Ay);
            for (int x = s.X0; x < s.X1; x += 8)
            {
                s.At(Vector256.Create(x - s.Ax) + Ramp, py, out var cover, out _);
                if (Vector256.EqualsAll(cover, Vector256<float>.Zero)) continue;
                Vector256.Store(cover, c);
                for (int i = 0, n = Math.Min(8, s.X1 - x), at = y * Width + x; i < n; i++, at++)
                    if (c[i] > 0) Stain(at, c[i], z, ink);
            }
        }
    }

    public void Circle(Tint tint, float x, float y, float r) => Capsule(tint, x, y, r, x, y, r);

    public void Ellipse(Tint tint, float cx, float cy, float rx, float ry)
    {
        if (rx <= 0 || ry <= 0) return;
        // Slivers thinner than a pixel are drawn a pixel wide but fainter.
        float faint = MathF.Min(1, 2 * rx) * MathF.Min(1, 2 * ry);
        rx = MathF.Max(rx, 0.5f); ry = MathF.Max(ry, 0.5f);
        if (!Box(cx - rx, cy - ry, cx + rx, cy + ry, out int x0, out int y0, out int x1, out int y1)) return;
        var ink = new Ink(tint.Color);
        Vector256<float> ix = Vector256.Create(1 / rx), zero = Vector256<float>.Zero, one = Vector256<float>.One, tiny = Vector256.Create(1e-6f), strength = Vector256.Create(faint);
        for (int y = y0; y < y1; y++)
        {
            float v = (y + 0.5f - cy) / ry, gv = v / ry;
            Vector256<float> vv = Vector256.Create(v * v), gg = Vector256.Create(gv * gv);
            for (int x = x0; x < x1; x += 8)
            {
                var u = (Vector256.Create(x - cx) + Ramp) * ix;
                var f = Vector256.Sqrt(u * u + vv);
                var gu = u * ix;
                var distance = f * (f - one) / Vector256.Sqrt(gu * gu + gg + tiny);
                Blend(x, y, x1, Vector256.Min(one, Vector256.Max(zero, Half - distance)) * strength, ink);
            }
        }
    }

    /// Soft dark ellipse. Must be painted first: it overwrites what is there.
    public void Shadow(float cx, float cy, float rx, float ry, float strength)
    {
        if (!Box(cx - rx, cy - ry, cx + rx, cy + ry, out int x0, out int y0, out int x1, out int y1)) return;
        for (int y = y0; y < y1; y++)
        {
            float v = (y + 0.5f - cy) / ry;
            for (int x = x0; x < x1; x++)
            {
                float u = (x + 0.5f - cx) / rx, k = 1 - (u * u + v * v);
                if (k > 0) _pixels[y * Width + x] = (uint)(255 * strength * MathF.Min(1, 1.6f * k)) << 24;
            }
        }
    }

    /// Erases what is below the front edge of a hole, so something half in it looks cut off by the rim.
    public void CutAtRim(float cx, float cy, float rx, float ry)
    {
        for (int y = Math.Max(0, (int)cy); y < Height; y++)
        {
            float v = (y + 0.5f - cy) / ry;
            float half = v >= 1 ? -1 : rx * MathF.Sqrt(1 - MathF.Max(0, v) * MathF.Max(0, v));
            uint* row = _pixels + y * Width;
            for (int x = 0; x < Width; x++)
            {
                if (row[x] == 0) continue;
                float keep = half < 0 ? 0 : Math.Clamp(half - MathF.Abs(x + 0.5f - cx) + 0.5f, 0, 1);
                if (keep >= 1) continue;
                uint c = row[x];
                row[x] = keep <= 0 ? 0 : (uint)((c & 255) * keep) | (uint)((c >> 8 & 255) * keep) << 8 | (uint)((c >> 16 & 255) * keep) << 16 | (uint)((c >> 24) * keep) << 24;
            }
        }
    }

    readonly struct Ink
    {
        public readonly float A, R, G, B; // premultiplied, 0-255
        public readonly uint Solid;
        public Ink(Color c) { A = c.A / 255f; R = c.R * A; G = c.G * A; B = c.B * A; Solid = c.A == 255 ? (uint)c.ToArgb() : 0; }
    }

    bool Box(float l, float t, float r, float b, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = Math.Max(0, (int)MathF.Floor(l - 1)); y0 = Math.Max(0, (int)MathF.Floor(t - 1));
        x1 = Math.Min(Width, (int)MathF.Ceiling(r + 1)); y1 = Math.Min(Height, (int)MathF.Ceiling(b + 1));
        return x0 < x1 && y0 < y1;
    }

    void Blend(int x, int y, int end, Vector256<float> cover, in Ink ink)
    {
        if (Vector256.EqualsAll(cover, Vector256<float>.Zero)) return;
        uint* p = _pixels + y * Width + x;
        if (ink.Solid != 0 && x + 8 <= end && Vector256.EqualsAll(cover, Vector256<float>.One)) { Vector256.Store(Vector256.Create(ink.Solid), p); return; }
        float* c = stackalloc float[8];
        Vector256.Store(cover, c);
        int n = Math.Min(8, end - x);
        for (int i = 0; i < n; i++)
        {
            float k = c[i];
            if (k <= 0) continue;
            if (k >= 1 && ink.Solid != 0) { p[i] = ink.Solid; continue; }
            uint old = p[i];
            float keep = 1 - k * ink.A;
            p[i] = (uint)(ink.B * k + (old & 255) * keep + 0.5f) | (uint)(ink.G * k + (old >> 8 & 255) * keep + 0.5f) << 8
                 | (uint)(ink.R * k + (old >> 16 & 255) * keep + 0.5f) << 16 | (uint)(255 * ink.A * k + (old >> 24) * keep + 0.5f) << 24;
        }
    }

    public void Dispose()
    {
        _graphics?.Dispose(); Bitmap.Dispose();
        Win32.SelectObject(Dc, _old); Win32.DeleteObject(_section); Win32.DeleteDC(Dc);
    }
}
