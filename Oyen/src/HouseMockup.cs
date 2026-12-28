using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Oyen;

/// A picture of the planned cat house, for discussion only. Nothing here is used by the running program.
static class HouseMockup
{
    const float W = 980, H = 600, Floor = 400, Unit = 34;
    static readonly Color Ink = Color.FromArgb(70, 52, 46);

    internal static Color C(int rgb, int alpha = 255) => Color.FromArgb(alpha, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255);

    internal static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath(); float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    internal static void Fill(Graphics g, Color c, RectangleF r, float radius = 0)
    {
        using var b = new SolidBrush(c);
        if (radius <= 0) { g.FillRectangle(b, r); return; }
        using var p = Round(r, radius); g.FillPath(b, p);
    }

    internal static void Oval(Graphics g, Color c, float cx, float cy, float rx, float ry) { using var b = new SolidBrush(c); g.FillEllipse(b, cx - rx, cy - ry, rx * 2, ry * 2); }

    static void Cat(Graphics g, CatPainter painter, in Pose pose, float scale, float x, float y)
    {
        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * scale);
        using var canvas = new Canvas(n);
        painter.Paint(canvas, pose, scale, n / 2f, n * CatPainter.OriginY);
        g.DrawImage(canvas.Bitmap, new Rectangle((int)(x - n / 2f), (int)(y - n * CatPainter.OriginY), n, n));
    }

    internal sealed class View
    {
        public Graphics G; public float X, Y, Z = 1;
        public float Px(float x) => X + x * Z;
        public float Py(float y) => Y + y * Z;
        public RectangleF R(float x, float y, float w, float h) => new(Px(x), Py(y), w * Z, h * Z);
    }

    /// jar: 0 = closed, 1 = open, 2 = closed with a clock. kibble: how full the bowl is, 0 to 1.
    static void Room(View v, int jar, float kibble, bool yarn)
    {
        var g = v.G; float z = v.Z;
        Fill(g, C(0xF6EBDD), v.R(0, 0, W, Floor));
        Fill(g, C(0xEBDCC8), v.R(0, 318, W, Floor - 318));
        Fill(g, C(0xDCC9B0), v.R(0, 312, W, 6));
        Fill(g, C(0xD9B68F), v.R(0, Floor, W, H - Floor));
        using (var plank = new Pen(C(0xC9A47C), 2 * z))
            for (int i = 1; i < 5; i++) g.DrawLine(plank, v.Px(0), v.Py(Floor + i * 40), v.Px(W), v.Py(Floor + i * 40));
        Fill(g, C(0xC39B72), v.R(0, Floor, W, 5));

        // Window
        Fill(g, Color.White, v.R(86, 62, 216, 196), 10 * z);
        Fill(g, C(0xBFE3F5), v.R(98, 74, 192, 172), 4 * z);
        Oval(g, C(0xFFE08A), v.Px(250), v.Py(112), 22 * z, 22 * z);
        Oval(g, Color.White, v.Px(150), v.Py(150), 34 * z, 13 * z); Oval(g, Color.White, v.Px(176), v.Py(140), 24 * z, 14 * z);
        Fill(g, C(0x9CCB86), v.R(98, 214, 192, 32));
        Fill(g, Color.White, v.R(190, 74, 8, 172)); Fill(g, Color.White, v.R(98, 156, 192, 8));
        Fill(g, C(0xE9E1D6), v.R(76, 256, 236, 12), 4 * z);

        // Shelf with the kibble jar and a plant
        Fill(g, C(0xB98B62), v.R(540, 190, 250, 12), 4 * z);
        Fill(g, C(0x9A7150), v.R(560, 202, 8, 22)); Fill(g, C(0x9A7150), v.R(762, 202, 8, 22));
        Fill(g, C(0xD98C5F), v.R(716, 152, 44, 38), 6 * z);
        Oval(g, C(0x7FB77E), v.Px(738), v.Py(132), 30 * z, 24 * z); Oval(g, C(0x6AA56C), v.Px(722), v.Py(118), 14 * z, 18 * z); Oval(g, C(0x6AA56C), v.Px(756), v.Py(120), 13 * z, 16 * z);
        Jar(v, 610, 190, jar);

        // Cat tree
        Fill(g, C(0x8FB6A0), v.R(800, 438, 150, 16), 7 * z);
        Fill(g, C(0xD6B27C), v.R(862, 160, 26, 280));
        using (var rope = new Pen(C(0xBE9860), 2 * z))
            for (float y = 172; y < 436; y += 12) g.DrawLine(rope, v.Px(862), v.Py(y + 5), v.Px(888), v.Py(y));
        Fill(g, C(0x8FB6A0), v.R(790, 290, 120, 16), 8 * z);
        Fill(g, C(0x8FB6A0), v.R(826, 150, 136, 18), 9 * z);
        Fill(g, C(0x7AA58E), v.R(826, 162, 136, 6), 3 * z);

        // Bed, rug, bowl, yarn
        Oval(g, C(0xD9776A), v.Px(170), v.Py(486), 112 * z, 40 * z);
        Oval(g, C(0xF2B9A8), v.Px(170), v.Py(480), 86 * z, 26 * z);
        Oval(g, C(0xA9C7D9), v.Px(500), v.Py(512), 190 * z, 50 * z);
        Oval(g, C(0xC2D9E6), v.Px(500), v.Py(512), 150 * z, 36 * z);
        Bowl(v, 690, 474, kibble);
        if (yarn)
        {
            Oval(g, C(0xE77FA0), v.Px(408), v.Py(516), 19 * z, 19 * z);
            using var strand = new Pen(C(0xC65E82), 2 * z);
            g.DrawArc(strand, v.Px(394), v.Py(500), 30 * z, 22 * z, 200, 150); g.DrawArc(strand, v.Px(392), v.Py(508), 32 * z, 24 * z, 180, 160);
            g.DrawBezier(strand, v.Px(424), v.Py(526), v.Px(446), v.Py(540), v.Px(452), v.Py(520), v.Px(474), v.Py(534));
        }
    }

    internal static void Jar(View v, float x, float bottom, int state)
    {
        var g = v.G; float z = v.Z;
        Fill(g, C(0xDDEFF2, 230), v.R(x - 34, bottom - 84, 68, 84), 12 * z);
        Fill(g, C(0xA9724A), v.R(x - 30, bottom - 58, 60, 54), 9 * z);
        using (var bit = new SolidBrush(C(0x8A5836)))
            for (int i = 0; i < 14; i++) g.FillEllipse(bit, v.Px(x - 26 + i * 37 % 50), v.Py(bottom - 54 + i * 23 % 44), 7 * z, 6 * z);
        Fill(g, Color.White, v.R(x - 22, bottom - 44, 44, 26), 5 * z);
        Paw(v, x, bottom - 30, 7, C(0xD9776A));
        if (state == 1) Fill(g, C(0xD9534F), v.R(x + 40, bottom - 16, 62, 16), 6 * z); // the lid lies next to it
        else Fill(g, C(0xD9534F), v.R(x - 38, bottom - 98, 76, 16), 6 * z);
        if (state != 2) return;
        float cx = v.Px(x + 36), cy = v.Py(bottom - 20);
        Oval(g, Color.White, cx, cy, 19 * z, 19 * z);
        using var rim = new Pen(Ink, 3 * z) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawEllipse(rim, cx - 19 * z, cy - 19 * z, 38 * z, 38 * z);
        g.DrawLine(rim, cx, cy, cx, cy - 11 * z); g.DrawLine(rim, cx, cy, cx + 8 * z, cy + 3 * z);
    }

    internal static void Paw(View v, float x, float y, float size, Color c)
    {
        float z = v.Z;
        Oval(v.G, c, v.Px(x), v.Py(y + size * 0.35f), size * 0.8f * z, size * 0.62f * z);
        for (int i = -1; i <= 1; i++) Oval(v.G, c, v.Px(x + i * size * 0.75f), v.Py(y - size * 0.6f - (i == 0 ? size * 0.25f : 0)), size * 0.32f * z, size * 0.38f * z);
    }

    internal static void Bowl(View v, float x, float y, float kibble)
    {
        var g = v.G; float z = v.Z;
        Oval(g, C(0x000000, 28), v.Px(x + 4), v.Py(y + 22), 46 * z, 9 * z);
        if (kibble > 0)
        {
            Oval(g, C(0xA9724A), v.Px(x), v.Py(y - 2), 34 * z, (6 + 12 * kibble) * z);
            using var bit = new SolidBrush(C(0x8A5836));
            for (int i = 0; i < 9; i++) g.FillEllipse(bit, v.Px(x - 26 + i * 29 % 48), v.Py(y - 4 - 10 * kibble + i * 13 % 10), 7 * z, 6 * z);
        }
        using var body = new SolidBrush(C(0x5E9BC4)); using var path = new GraphicsPath();
        path.AddPolygon(new[] { new PointF(v.Px(x - 42), v.Py(y)), new PointF(v.Px(x + 42), v.Py(y)), new PointF(v.Px(x + 32), v.Py(y + 24)), new PointF(v.Px(x - 32), v.Py(y + 24)) });
        g.FillPath(body, path);
        Fill(g, C(0x7DB3D6), v.R(x - 44, y - 4, 88, 9), 4 * z);
        Paw(v, x, y + 12, 5, C(0xDDEFF2));
    }

    internal static void Kibble(View v, float x, float y, int count, float spread)
    {
        using var bit = new SolidBrush(C(0x8A5836)); using var light = new SolidBrush(C(0xA9724A));
        for (int i = 0; i < count; i++)
            v.G.FillEllipse(i % 2 == 0 ? bit : light, v.Px(x + (i * 37 % 23 - 11) * spread), v.Py(y + (i * 53 % 19) * spread * 1.4f), 8 * v.Z, 7 * v.Z);
    }

    static void Hand(Graphics g, float x, float y, int size = 44)
    {
        using var hand = new Bitmap(32, 32);
        using (var hg = Graphics.FromImage(hand)) Cursors.Hand.Draw(hg, new Rectangle(0, 0, 32, 32));
        var old = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(hand, new RectangleF(x - size * 0.3f, y - size * 0.05f, size, size)); g.InterpolationMode = old;
    }

    static void Label(View v, string s, float x, float y)
    {
        using var f = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        var size = v.G.MeasureString(s, f);
        Fill(v.G, C(0xFFFFFF, 235), new RectangleF(v.Px(x) - 10, v.Py(y) - 5, size.Width + 20, size.Height + 10), 14);
        using var b = new SolidBrush(Ink); v.G.DrawString(s, f, b, v.Px(x), v.Py(y));
    }

    static void Arrow(Graphics g, float x, float y, float k)
    {
        var pts = new[] { (0f, 0f), (0, 17), (4, 13.5f), (7, 20), (9.6f, 19), (6.8f, 12.6f), (12, 12.4f) };
        using var path = new GraphicsPath(); path.AddPolygon(Array.ConvertAll(pts, q => new PointF(x + q.Item1 * k, y + q.Item2 * k)));
        using var edge = new Pen(Color.Black, 1.2f * k) { LineJoin = LineJoin.Round };
        g.FillPath(Brushes.White, path); g.DrawPath(edge, path);
    }

    static void Text(Graphics g, string s, float size, FontStyle style, Color c, float x, float y, float width = 0)
    {
        using var f = new Font("Segoe UI", size, style, GraphicsUnit.Pixel); using var b = new SolidBrush(c);
        if (width > 0) g.DrawString(s, f, b, new RectangleF(x, y, width, 200)); else g.DrawString(s, f, b, x, y);
    }

    static void Tile(Graphics g, RectangleF r, string title, string note, float cx, float cy, float zoom, int jar, float kibble, bool yarn, Action<View> extra)
    {
        var picture = new RectangleF(r.X, r.Y, r.Width, r.Height - 74);
        using (var path = Round(picture, 14)) g.SetClip(path);
        var v = new View { G = g, Z = zoom, X = picture.X + picture.Width / 2 - cx * zoom, Y = picture.Y + picture.Height / 2 - cy * zoom };
        Room(v, jar, kibble, yarn); extra(v);
        g.ResetClip();
        using (var path = Round(picture, 14)) using (var edge = new Pen(C(0xB9AFA3), 2)) g.DrawPath(edge, path);
        Text(g, title, 20, FontStyle.Bold, Ink, r.X + 2, picture.Bottom + 8);
        Text(g, note, 15, FontStyle.Regular, C(0x6B5B53), r.X + 2, picture.Bottom + 34, r.Width - 4);
    }

    public static void Sheet(string file)
    {
        using var painter = new CatPainter(CatStyle.Fluff.InCoat("Calico"));
        using var sheet = new Bitmap(1640, 1560); using var g = Graphics.FromImage(sheet);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.Clear(C(0xDEE2E6));
        Text(g, "Oyen 2.0: the cat house (mockup)", 30, FontStyle.Bold, Ink, 30, 18);

        // 1. The house as a window
        Text(g, "House window: resize it, or make it fullscreen", 20, FontStyle.Bold, Ink, 30, 70);
        var win = new RectangleF(30, 104, W, H + 40);
        Fill(g, C(0x000000, 40), new RectangleF(win.X + 4, win.Y + 6, win.Width, win.Height), 12);
        Fill(g, C(0xFBF7F1), win, 12);
        Text(g, "Oyen's house", 16, FontStyle.Regular, Ink, win.X + 44, win.Y + 9);
        Oval(g, C(0xE58F4E), win.X + 24, win.Y + 20, 9, 9);
        Fill(g, C(0xEDE3D6), new RectangleF(win.Right - 262, win.Y + 7, 104, 26), 13); Text(g, "Carrier", 14, FontStyle.Regular, Ink, win.Right - 236, win.Y + 10);
        Text(g, "\u2013      \u25A1      \u2715", 16, FontStyle.Regular, Ink, win.Right - 132, win.Y + 8);
        var room = new View { G = g, X = win.X, Y = win.Y + 40 };
        g.SetClip(new RectangleF(win.X, win.Y + 40, W, H));
        Room(room, 0, 0.5f, true);
        Cat(g, painter, new Pose { Yaw = 2.55f, Crouch = 1, ReachA = 0.6f, LiftA = 0.4f, Dot = new(-60, 10) }, Unit, room.Px(500), room.Py(520));
        g.ResetClip();

        // 2. The carrier
        Text(g, "Carrier: a small window that stays on top", 20, FontStyle.Bold, Ink, 1050, 70);
        var desk = new RectangleF(1050, 104, 560, H + 40);
        using (var sky = new LinearGradientBrush(desk, C(0x3E6FA8), C(0x7FB2D9), 60f)) using (var path = Round(desk, 12)) g.FillPath(sky, path);
        Fill(g, C(0x1F2A36, 215), new RectangleF(desk.X, desk.Bottom - 44, desk.Width, 44));
        for (int i = 0; i < 5; i++) Fill(g, C(0xFFFFFF, 60), new RectangleF(desk.X + 200 + i * 34, desk.Bottom - 34, 24, 24), 5);
        Fill(g, C(0xFFFFFF, 235), new RectangleF(desk.X + 40, desk.Y + 44, 330, 230), 8);
        Fill(g, C(0xE7EBEF), new RectangleF(desk.X + 40, desk.Y + 44, 330, 30), 8);
        for (int i = 0; i < 6; i++) Fill(g, C(0xC9D1D9), new RectangleF(desk.X + 62, desk.Y + 96 + i * 26, i % 3 == 2 ? 180 : 270, 10), 5);
        Arrow(g, desk.X + 250, desk.Y + 186, 1.5f);
        Text(g, "Your normal pointer is back.\nThe cat does not follow it.", 15, FontStyle.Regular, Color.White, desk.X + 40, desk.Y + 290);

        var box = new RectangleF(desk.Right - 300, desk.Bottom - 290, 270, 216);
        Fill(g, C(0x000000, 50), new RectangleF(box.X + 4, box.Y + 8, box.Width, box.Height), 34);
        using (var handle = new Pen(C(0xC9685A), 14) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(handle, box.X + 80, box.Y - 26, 110, 60, 180, 180);
        Fill(g, C(0xEE8E7A), box, 34);
        Fill(g, C(0xF6A795), new RectangleF(box.X + 10, box.Y + 8, box.Width - 20, 30), 18);
        var door = new RectangleF(box.X + 26, box.Y + 44, box.Width - 52, box.Height - 66);
        Fill(g, C(0x5B4038), door, 22);
        using (var path = Round(door, 22)) g.SetClip(path);
        Fill(g, C(0x8A6A5C), new RectangleF(door.X, door.Bottom - 30, door.Width, 30));
        Cat(g, painter, new Pose { Yaw = 1.35f, Sit = 1 }, 46, door.X + door.Width / 2 - 4, door.Bottom - 16);
        using (var bar = new Pen(C(0xE9E4DC), 5))
        {
            for (float x = door.X + 24; x < door.Right - 8; x += 34) g.DrawLine(bar, x, door.Y, x, door.Bottom);
            g.DrawLine(bar, door.X, door.Y + door.Height * 0.5f, door.Right, door.Y + door.Height * 0.5f);
        }
        g.ResetClip();
        using (var path = Round(door, 22)) using (var frame = new Pen(C(0xE9E4DC), 6)) g.DrawPath(frame, path);
        for (int i = 0; i < 4; i++) Fill(g, C(0xC9685A), new RectangleF(box.X + 70 + i * 36, box.Y + 18, 22, 7), 3);
        Text(g, "Drag it anywhere. The cat sits, naps and watches from inside.", 15, FontStyle.Regular, Color.White, desk.X + 40, desk.Bottom - 104, 200);

        // 3. What the cat does by itself
        float top = 790, tw = 380, th = 330, gap = 20;
        Text(g, "At home the cat keeps itself busy", 20, FontStyle.Bold, Ink, 30, top - 36);
        RectangleF At(int i, float y) => new(30 + i * (tw + gap), y, tw, th);
        Tile(g, At(0, top), "Plays", "Yarn, the rug, chasing its tail.", 470, 480, 1.25f, 0, 0, true,
            v => Cat(g, painter, new Pose { Yaw = 2.55f, Crouch = 1, ReachA = 0.6f, LiftA = 0.4f, Dot = new(-60, 10) }, Unit * v.Z, v.Px(500), v.Py(520)));
        Tile(g, At(1, top), "Naps", "In its bed, or in a sunny spot.", 190, 430, 1.25f, 0, 0, false,
            v => Cat(g, painter, new Pose { Yaw = 0.9f, Sit = 1, Nap = 1, Time = 0.4f }, Unit * v.Z, v.Px(170), v.Py(492)));
        Tile(g, At(2, top), "Climbs and jumps", "Up the cat tree, from shelf to shelf.", 810, 262, 0.92f, 0, 0, false,
            v =>
            {
                Cat(g, painter, new Pose { Yaw = 2.2f, Sit = 1 }, Unit * v.Z, v.Px(894), v.Py(160));
                Cat(g, painter, new Pose { Yaw = 0.5f, Stride = 1, Run = 1, Phase = 2.4f, PawsUp = 0.3f }, Unit * v.Z, v.Px(770), v.Py(330));
                using var arc = new Pen(C(0x6B5B53, 150), 3) { DashPattern = new[] { 3f, 3f } };
                g.DrawBezier(arc, v.Px(700), v.Py(430), v.Px(720), v.Py(240), v.Px(800), v.Py(200), v.Px(846), v.Py(282));
            });
        Tile(g, At(3, top), "Eats", "Walks to the bowl when there is food.", 660, 440, 1.3f, 0, 0.6f, false,
            v => Cat(g, painter, new Pose { Yaw = 0.25f, Crouch = 1 }, Unit * v.Z, v.Px(628), v.Py(494)));

        // 4. What you can do
        top += th + 60;
        Text(g, "You can look after it", 20, FontStyle.Bold, Ink, 30, top - 36);
        Tile(g, At(0, top), "Pet it", "Over the cat the pointer becomes a hand. Stroke: it purrs.", 500, 440, 1.5f, 0, 0, false,
            v => { Cat(g, painter, new Pose { Yaw = 1.3f, Sit = 1, Happy = 1, Blink = 1, Time = 0.35f }, Unit * v.Z, v.Px(500), v.Py(512)); Hand(g, v.Px(520), v.Py(424), 54); });
        Tile(g, At(1, top), "1  Take kibble from the jar", "Click the jar on the shelf: a scoop sticks to the pointer.", 650, 138, 1.45f, 1, 0, false,
            v => { Kibble(v, 694, 122, 7, 0.9f); Hand(g, v.Px(696), v.Py(86), 54); Label(v, "4 scoops left", 532, 64); });
        Tile(g, At(2, top), "2  Drop it in the bowl", "The cat notices and comes over to eat.", 650, 420, 1.35f, 1, 0.5f, false,
            v =>
            {
                Cat(g, painter, new Pose { Yaw = 0.5f, Sit = 1, Alert = 1 }, Unit * v.Z, v.Px(560), v.Py(500));
                Kibble(v, 690, 396, 8, 1.3f); Hand(g, v.Px(694), v.Py(352), 54);
            });
        Tile(g, At(3, top), "3  Full after five scoops", "The jar closes and shows a clock: back in 2 to 3 hours.", 650, 138, 1.45f, 2, 0, false,
            v => Label(v, "Full. Back in 2 h 40 min", 532, 64));

        sheet.Save(file);
    }
}
