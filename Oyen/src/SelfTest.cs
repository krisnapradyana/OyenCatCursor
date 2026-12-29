using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;

namespace Oyen;

/// Movement and drawing checks that need neither the mouse nor the desktop.
static class SelfTest
{
    static int _failed;
    static readonly RectangleF Screen = new(0, 0, 1920, 1080);
    const float S = 22, Dt = 1 / 74f;

    static void Check(string name, bool ok, string detail = "")
    {
        if (!ok) _failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}  {detail}");
    }

    static float Gap(CatBrain b, Vector2 c)
    {
        var d = c - b.ScreenPosition; d.Y /= CatBrain.GroundY;
        return d.Length() / S;
    }

    static bool Run(CatBrain b, Vector2 c, float seconds, float dt = Dt)
    {
        bool changed = false;
        for (float t = 0; t < seconds; t += dt) changed = b.Step(dt, c, Screen, S);
        return changed;
    }

    /// All checks, or only one part of them, so that the parts can run at the same time (see tests/selftest.ps1).
    public static readonly string[] Parts = { "basic", "layers", "typing", "yarn", "house", "care", "reactions", "speed" };
    public static int Run(string sheet, string part = null)
    {
        if (part != null && Array.IndexOf(Parts, part) < 0) return 2;
        bool On(string name) => part == null || part == name;
        string Picture(string name) => System.IO.Path.ChangeExtension(sheet, null) + $"-{name}.png";
        using var painter = new CatPainter();
        if (On("basic")) { Basic(painter, sheet); Phase3(System.IO.Path.GetDirectoryName(sheet)); }
        if (On("speed")) Speed(painter);
        if (On("layers"))
        {
            float pop = Layers(null, false);
            Check("no part jumps in front of another while turning", pop < 48, $"at most {pop:F0} pixels change between two steps; while walking it was 82 before parts had depth");
        }
        if (On("typing")) Typing(Picture("typing"));
        if (On("yarn")) Play(painter, Picture("yarn"));
        if (On("house")) { ComingAndGoing(); Home(Picture("house")); }
        if (On("care")) Care(Picture("care"));
        if (On("reactions")) Reactions(painter, Picture("reactions"));
        Console.WriteLine(_failed == 0 ? "ALL PASSED" : $"{_failed} FAILED");
        return _failed;
    }

    static void Basic(CatPainter painter, string sheet)
    {
        var cat = new CatBrain();
        Run(cat, new(300, 300), 3);
        Check("sits when the pointer rests", cat.Sitting);
        int redraws = 0, frames = (int)(15 / Dt);
        for (int i = 0; i < frames; i++) if (cat.Step(Dt, new(300, 300), Screen, S)) redraws++;
        Check("resting cat rarely needs a redraw", redraws < frames * 0.25f, $"{100f * redraws / frames:F0}% of frames");

        var rest = cat.ScreenPosition;
        for (int i = 0; i < 100; i++) cat.Step(Dt, new(300 + i % 4, 300 + i % 3), Screen, S);
        Check("small movements do not disturb it", cat.Sitting && cat.ScreenPosition == rest);

        float worst = 0, top = 0;
        for (float x = 300; x < 1500; x += 1500 * Dt) { cat.Step(Dt, new(x, 300), Screen, S); worst = MathF.Max(worst, Gap(cat, new(x, 300))); top = MathF.Max(top, cat.Pose.Run); }
        Check("keeps up at 1500 px/s", worst < 8, $"worst gap {worst * S:F0} px");
        Check("runs when fast", top > 0.9f);

        foreach (var dt in new[] { 1 / 240f, 1 / 60f, 1 / 20f })
            foreach (var c in new Vector2[] { new(800, 900), new(2, 500), new(1919, 1079), new(900, 1), new(0, 0) })
            {
                var b = new CatBrain(); Run(b, new(960, 540), 1, dt); Run(b, c, 5, dt);
                Check($"settles at {c} dt {dt:F3}", b.Sitting && MathF.Abs(Gap(b, c) - CatBrain.StopDistance) < 0.05f, $"gap {Gap(b, c):F2}");
            }

        var jumpy = new CatBrain(); var rng = new Random(1); bool finite = true;
        for (int i = 0; i < 20000; i++)
        {
            jumpy.Step((float)rng.NextDouble() * 0.2f, new(rng.Next(-3000, 3000), rng.Next(-2000, 2000)), Screen, S);
            finite &= float.IsFinite(jumpy.ScreenPosition.X + jumpy.ScreenPosition.Y + jumpy.Pose.Yaw + jumpy.Pose.Phase);
        }
        Check("random jumps never break the maths", finite);

        foreach (var style in CatStyle.All)
        {
        using var dressed = new CatPainter(style);
        bool clipped = false;
        foreach (var scale in new[] { 22f, 33f })
            foreach (var (stride, run, sit) in new[] { (0f, 0f, 0f), (1f, 0f, 0f), (1f, 1f, 0f), (0f, 0f, 1f), (0f, 0f, .5f) })
                for (int i = 0; i < 96; i++)
                {
                    int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * scale);
                    using var canvas = new Canvas(n);
                    dressed.Paint(canvas, new Pose { Yaw = i * MathF.Tau / 24, Phase = i / 24 * MathF.PI / 2, Stride = stride, Run = run, Sit = sit }, scale, n / 2f, n * CatPainter.OriginY);
                    clipped |= canvas.TouchesEdge();
                }
        Check($"{style.Name}: always fits its window", !clipped);
        }

        const int cell = 230;
        using (var bmp = new Bitmap(8 * cell, 4 * cell))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(120, 140, 150));
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < 8; i++)
                    Stamp(g, painter, new Pose { Yaw = i * MathF.PI / 4, Phase = i * 0.8f, Stride = row is 1 or 2 ? 1 : 0, Run = row == 2 ? 1 : 0, Sit = row == 3 ? 1 : 0 }, 60, (i + .5f) * cell, (row + .74f) * cell);
            bmp.Save(sheet);
        }
    }

    /// Draws every design in the same poses, and every coat.
    public static void Designs(string folder)
    {
        const int cell = 200, left = 20, head = 34;
        var poses = new Pose[]
        {
            new() { Yaw = 1.0f, Sit = 1 }, new() { Yaw = 1.57f, Sit = 1 }, new() { Yaw = 0.55f, Stride = 1, Phase = 0.9f }, new() { Yaw = 0.05f, Stride = 1, Run = 1, Phase = 1.3f },
            new() { Yaw = -2.1f }, new() { Yaw = 1.0f, Nap = 1, Sit = 1, Time = 1 }, new() { Yaw = 2.2f, Sit = 1, PawsUp = 1 }, new() { Yaw = 0.35f, Dizzy = 1, FallSide = 1, Time = 1 },
        };
        using var title = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        foreach (var (file, styles) in new[] { ("cat-designs.png", CatStyle.Cats), ("animals.png", CatStyle.Animals) })
        {
            using var bmp = new Bitmap(left + (poses.Length + 1) * cell, styles.Length * (cell + head));
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(120, 140, 150));
            for (int row = 0; row < styles.Length; row++)
            {
                using var painter = new CatPainter(styles[row]);
                float top = row * (cell + head);
                for (int i = 0; i < poses.Length; i++) Stamp(g, painter, poses[i], 56, left + (i + .5f) * cell, top + head + .80f * cell);
                float x = left + poses.Length * cell; // real size, on a light and a dark background
                g.FillRectangle(Brushes.WhiteSmoke, x, top + head, cell / 2f, cell);
                using (var dark = new SolidBrush(Color.FromArgb(28, 28, 30))) g.FillRectangle(dark, x + cell / 2f, top + head, cell / 2f, cell);
                for (int i = 0; i < 6; i++) Stamp(g, painter, poses[new[] { 0, 2, 5 }[i / 2]], 22, x + (i % 2 + .5f) * cell / 2f, top + head + (i / 2 + .82f) * cell / 3f);
                g.DrawString($"{styles[row].Name}: {styles[row].About}", title, Brushes.White, left, top + 8);
            }
            bmp.Save(System.IO.Path.Combine(folder, file));
        }
        foreach (var (file, styles) in new[] { ("cat-coats.png", CatStyle.Cats[1..]), ("animal-coats.png", CatStyle.Animals) })
        {
            using var bmp = new Bitmap(left + 4 * 2 * cell, styles.Length * (cell + head));
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.FromArgb(120, 140, 150));
            for (int row = 0; row < styles.Length; row++)
                for (int c = 0; c < styles[row].Coats.Length; c++)
                {
                    using var painter = new CatPainter(styles[row] with { Coat = styles[row].Coats[c] });
                    float top = row * (cell + head);
                    Stamp(g, painter, poses[0] with { Meow = c == 0 ? 1 : 0 }, 56, left + (c * 2 + .5f) * cell, top + head + .80f * cell);
                    Stamp(g, painter, poses[2], 56, left + (c * 2 + 1.5f) * cell, top + head + .80f * cell);
                    g.DrawString($"{styles[row].Name}, {styles[row].Coats[c].Name}", title, Brushes.White, left + c * 2 * cell, top + 8);
                }
            bmp.Save(System.IO.Path.Combine(folder, file));
        }
    }

    /// Turns each design slowly on the spot while it walks, sits or runs. Between two pictures that are
    /// almost the same pose, only a few pixels may change: more means a part jumped in front of another.
    public static float Layers(string folder, bool pictures)
    {
        var looks = new[] { CatStyle.Chubby.InCoat("Calico"), CatStyle.Fluff.InCoat("Tuxedo"), CatStyle.Sleek.InCoat("Grey tabby"), CatStyle.Dog.InCoat("Patches"), CatStyle.Fox, CatStyle.Classic };
        string[] modes = { "walk", "sit", "run" };
        Pose At(int mode, float yaw, float phase) => new() { Yaw = yaw, Phase = phase, Stride = mode == 1 ? 0 : 1, Run = mode == 2 ? 1 : 0, Sit = mode == 1 ? 1 : 0 };
        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n); var last = new uint[n * n];
        const int steps = 1440; float worst = 0;
        foreach (var look in looks)
        {
            using var painter = new CatPainter(look);
            for (int mode = 0; mode < 3; mode++)
            {
                int most = 0, at = 0, jumps = 0; long sum = 0;
                for (int i = 0; i <= steps; i++)
                {
                    canvas.Clear(); painter.Paint(canvas, At(mode, i * MathF.Tau / steps, i * (mode == 2 ? 0.012f : 0.05f)), S, n / 2f, n * CatPainter.OriginY);
                    var now = canvas.Pixels; int changed = 0;
                    for (int k = 0; k < now.Length; k++)
                    {
                        uint a = now[k], b = last[k]; last[k] = a;
                        int d = Math.Max(Math.Abs((int)(a & 255) - (int)(b & 255)), Math.Max(Math.Abs((int)(a >> 8 & 255) - (int)(b >> 8 & 255)), Math.Abs((int)(a >> 16 & 255) - (int)(b >> 16 & 255))));
                        if (d > 70) changed++;
                    }
                    if (i == 0) continue;
                    sum += changed; if (changed > most) { most = changed; at = i; }
                    if (changed > 25) jumps++;
                }
                worst = MathF.Max(worst, most);
                if (pictures)
                {
                    // The two pictures between which the most changed.
                    using var pair = new Bitmap(520, 260); using var pg = Graphics.FromImage(pair); pg.Clear(Color.FromArgb(120, 140, 150));
                    for (int k = 0; k < 2; k++) { int i = at - 1 + k; Stamp(pg, painter, At(mode, i * MathF.Tau / steps, i * (mode == 2 ? 0.012f : 0.05f)), 66, 130 + 260 * k, 200); }
                    pair.Save(System.IO.Path.Combine(folder, $"jump-{look.Name}-{modes[mode]}.png"));
                }
                if (pictures) Console.WriteLine($"{look.Name,-8} {look.Coat.Name,-11} {modes[mode],-4}  most pixels changed at once {most,3} (step {at}), jumps {jumps,3}, average {sum / (float)steps:F1}");
            }
        }
        if (!pictures) return worst;
        foreach (var (cell, big, tag) in new[] { (250, 62f, ""), (88, 22f, "-real") })
        for (int mode = 0; mode < 2; mode++)
        {
            const int columns = 16;
            using var sheet = new Bitmap(cell * columns, cell * looks.Length); using var g = Graphics.FromImage(sheet); g.Clear(Color.FromArgb(120, 140, 150));
            for (int row = 0; row < looks.Length; row++)
            {
                using var painter = new CatPainter(looks[row]);
                for (int i = 0; i < columns; i++) Stamp(g, painter, At(mode, i * MathF.Tau / columns, i * 0.9f), big, (i + .5f) * cell, (row + .76f) * cell);
            }
            sheet.Save(System.IO.Path.Combine(folder, $"layers-{modes[mode]}{tag}.png"));
        }
        return worst;
    }

    /// Hop and treadmill with every design.
    static void Middle()
    {
        var o = new Vector2(960, 540); bool clipped = false, hopped = true, ran = true, rested = true; string cues = "";
        foreach (var style in CatStyle.All)
        {
            using var painter = new CatPainter(style); int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n);
            var heard = new System.Collections.Generic.List<Cue>(); var cat = new CatBrain { OnCue = heard.Add };
            float top = 0, fast = 0, slow = 9; bool belt = false, still = true; var rest = default(Vector2);
            Run(cat, o, 3);
            for (float t = 0; t < 7; t += Dt)
            {
                if (At(t, Dt, 0.1f)) cat.Button(CatButton.Middle, true);
                if (At(t, Dt, 0.16f)) cat.Button(CatButton.Middle, false);       // a click
                if (At(t, Dt, 1.5f)) { cat.Button(CatButton.Middle, true); rest = cat.ScreenPosition; }
                if (At(t, Dt, 5f)) cat.Button(CatButton.Middle, false);          // held, pointer still at first, then far away
                var at = o + new Vector2(0, 260 * Math.Clamp(t - 3, 0, 1));
                cat.Step(Dt, at, Screen, S);
                canvas.Clear(); painter.Paint(canvas, cat.Pose, S, n / 2f, n * CatPainter.OriginY); clipped |= canvas.TouchesEdge();
                top = MathF.Max(top, cat.Pose.Height);
                if (t is > 2.2f and < 2.9f) { slow = MathF.Min(slow, cat.Pose.Run); belt |= cat.Pose.Belt == 1; still &= Vector2.Distance(cat.ScreenPosition, rest) < 0.01f && cat.Pose.Stride == 1; }
                if (t is > 4.5f and < 5) fast = MathF.Max(fast, cat.Pose.Run);
            }
            hopped &= top > 0.9f; ran &= belt && still && slow < 0.05f && fast > 0.9f;
            rested &= cat.Sitting && cat.Pose is { Belt: 0, Height: 0, Stretch: 0, PawsUp: 0 };
            cues = string.Join(",", heard);
        }
        Check("a middle click is a hop, every design", hopped && cues == "Tap,Pop,Tap,Tap", cues);
        Check("holding the middle button is a run on the spot, faster with the pointer further away", ran);
        Check("hop and treadmill fit the window and end at rest", !clipped && rested);
    }

    /// Going away for a fullscreen app, for home and for a pause, in every order, with a real cat and no windows.
    static void ComingAndGoing()
    {
        var o = new Vector2(960, 540);
        (Whereabouts W, Func<string> Log, Action<float> Go, Func<CatBrain> Cat) New(bool stuck = false)
        {
            var log = new System.Text.StringBuilder(); var w = new Whereabouts(); var cat = new CatBrain(); Run(cat, o, 3); Action gone = null; float tenth = 0;
            w.Hide = () => { log.Append(cat.IsGone ? "hide " : "hide! "); gone = null; }; // "!": still to be seen
            w.Show = portal => { log.Append(portal ? "show-portal " : "show "); cat = new CatBrain(); if (portal) cat.ArriveByPortal(); };
            w.SendOff = then => { log.Append("jump "); gone = then; if (!stuck) cat.Leave(); };
            w.ComeBack = () => { log.Append("back "); cat.ArriveByPortal(); };
            w.OpenHome = portal => log.Append(portal ? "home-portal " : "home "); w.Changed = () => { };
            void Go(float seconds)
            {
                for (float t = 0; t < seconds; t += Dt)
                {
                    if (!w.Hidden) { cat.Step(Dt, o, Screen, S); if (gone != null && cat.IsGone && !cat.Portals[0].Visible) { var g = gone; gone = null; g(); } }
                    if ((tenth += Dt) >= 0.1f) { tenth = 0; if (!w.Hidden) w.Tick(); }
                }
            }
            return (w, () => { var s = log.ToString().Trim(); log.Clear(); return s; }, Go, () => cat);
        }
        bool ok = true; string wrong = "";
        void Expect(string what, string got, string want) { if (got != want) { ok = false; wrong += $"{what}: {got} (not {want}); "; } }

        var a = New(); a.W.SetFullscreen(true); bool waits = !a.W.Hidden; float shown = 0; while (!a.W.Hidden && shown < 5) { a.Go(0.05f); shown += 0.05f; }
        Check("a fullscreen app: the cat jumps into a portal, and only then the arrow returns", waits && a.Log() == "jump hide" && shown is > 0.5f and < 1.5f, $"after {shown:F2} s");
        a.Go(5); a.W.SetFullscreen(false); a.Go(2.5f);
        Check("the app is gone: the cat comes back up out of a portal", a.Log() == "show-portal" && !a.W.Hidden && a.Cat().Sitting && !a.Cat().IsGone);

        a = New(); a.W.SetFullscreen(true); a.Go(0.2f); a.W.SetFullscreen(false); a.Go(4); Expect("app closes during the jump", a.Log(), "jump back"); ok &= !a.W.Hidden && a.Cat().Sitting;
        a = New(); a.W.SetFullscreen(true); a.Go(0.2f); a.W.SetFullscreen(false); a.Go(0.1f); a.W.SetFullscreen(true); a.Go(3); Expect("app flickers", a.Log(), "jump hide");
        a = New(); a.W.SetFullscreen(true); a.Go(0.2f); a.W.SetPaused(true); a.Go(3); Expect("pause during the jump", a.Log(), "jump hide!"); a.W.SetPaused(false); a.Go(1); a.W.SetFullscreen(true); a.Go(3); Expect("then resume in the app", a.Log(), "show jump hide");
        a = New(); a.W.SetPaused(true); a.W.SetFullscreen(true); a.W.SetPaused(false); a.Go(2); Expect("pause", a.Log(), "hide! show");
        a = New(); a.W.SetHome(true); a.Go(3); Expect("go home", a.Log(), "jump hide home-portal"); a.W.SetHome(true); Expect("house to carrier", a.Log(), "home");
        a.W.SetFullscreen(true); a.Go(1); a.W.SetFullscreen(false); a.Go(1); Expect("app while at home", a.Log(), ""); a.W.SetHome(false); a.Go(3); Expect("come out", a.Log(), "show-portal");
        a = New(); a.W.SetHome(true); a.Go(0.2f); a.W.SetHome(false); a.Go(4); Expect("changed its mind", a.Log(), "jump back"); ok &= a.Cat().Sitting;
        a = New(); a.W.SetHome(true); a.Go(0.2f); a.W.SetPaused(true); a.Go(1); a.W.SetPaused(false); a.Go(3); Expect("pause on the way home", a.Log(), "jump hide! show jump hide home-portal");
        a = New(); a.W.SetHome(true); a.Go(3); a.Log(); a.W.SetFullscreen(true); a.W.SetHome(false); a.Go(1); Expect("sent out while an app is up", a.Log(), ""); a.W.SetFullscreen(false); a.Go(2); Expect("and the app closes", a.Log(), "show-portal");
        a = New(); a.W.SetFullscreen(true); a.Go(3); a.Log(); a.W.SetFullscreen(false); a.Go(0.2f); a.W.SetFullscreen(true); a.Go(3); Expect("app returns while it comes up", a.Log(), "show-portal jump hide");
        a = New(true); a.W.SetFullscreen(true); a.Go(4); Expect("the jump cannot be shown", a.Log(), "jump hide!");
        Check("coming and going in any order ends in the right place", ok, wrong);
    }

    /// Going home through a portal, life in the house at several window sizes, and the carrier.
    static void Home(string picture)
    {
        var o = new Vector2(960, 540); var far = new Vector2(300, 800);
        var cat = new CatBrain(); Run(cat, o, 3);
        cat.Leave(); bool hole = false, drawn = false;
        for (float t = 0; t < 1.5f; t += Dt) { cat.Step(Dt, o, Screen, S); hole |= cat.Portals[0].Visible; if (cat.IsGone) drawn |= !cat.Pose.Away; }
        bool left = hole && !drawn && cat.IsGone && !cat.Portals[0].Visible && !cat.Portals[1].Visible;
        cat.Button(CatButton.Left, true); Run(cat, far, 2); cat.Button(CatButton.Left, false); // whatever the user does meanwhile
        left &= cat.IsGone && cat.Pose.Away;
        Check("going home: it jumps into a portal and stays away", left);
        cat.ArriveByPortal(); bool unseen = true, up = false; float first = -1;
        for (float t = 0; t < 2.5f; t += Dt)
        {
            cat.Step(Dt, far, Screen, S);
            if (cat.Pose.Away) { if (first >= 0) unseen = false; } else if (first < 0) { first = t; unseen &= cat.Portals[1].Visible; }
            up |= cat.Pose.Height > 0.5f;
        }
        Check("coming back: up out of a portal beside the pointer", unseen && up && !cat.IsGone && cat.Sitting && Gap(cat, far) < 2 && !cat.Portals[1].Visible, $"seen after {first:F2} s, {Gap(cat, far):F2} from the pointer");
        var fresh = new CatBrain(); fresh.ArriveByPortal(); fresh.Step(Dt, o, Screen, S);
        bool hidden = fresh.Pose.Away; Run(fresh, o, 2);
        Check("a cat not seen before can arrive by portal too", hidden && fresh.Sitting && Gap(fresh, o) < 2);

        bool inside = true, napped = true, busy = true, calm = true, yarnIn = true, turned = true; string worst = "", did = ""; int least = 999;
        foreach (var size in new[] { new Size(380, 300), new Size(900, 560), new Size(1920, 1080), new Size(2560, 1440), new Size(700, 1200), new Size(3440, 500) })
        {
            var plan = new RoomPlan(size); var life = new HomeLife(11); var pet = new CatBrain(); var room = new RectangleF(0, 0, size.Width, size.Height);
            bool nap = false, bedNap = false, topSit = false, out1 = false; var last = default(Vector2); bool have = false; float slack = 0.7f * plan.Scale;
            var places = new[] { plan.Bed, plan.Sill, plan.TreeLow, plan.TreeTop };
            for (int i = 0; i < 60 * 3600; i++) // an hour
            {
                var pointer = life.Step(1 / 60f, plan, pet);
                if (!life.Jumping) pet.Step(1 / 60f, pointer, room, plan.Scale);
                var at = life.Feet(pet); nap |= pet.Napping;
                bool onFloor = RectangleF.Inflate(plan.Walk, slack, slack).Contains(at.X, at.Y), atPlace = false;
                foreach (var place in places) atPlace |= Vector2.Distance(at, place) < 2.2f * plan.Scale;
                if (pet.Sitting && !life.Jumping && pet.Pose.Roll == 0 && !onFloor && !atPlace) { inside = false; worst = $"{size.Width}x{size.Height}: sits at {at.X:F0},{at.Y:F0} while {life.Doing}"; }
                if (!life.Jumping && pet.Sitting)
                {
                    bedNap |= pet.Napping && Vector2.Distance(at, plan.Bed) < plan.Scale;
                    topSit |= Vector2.Distance(at, plan.TreeTop) < 0.3f * plan.Scale;
                    out1 |= Vector2.Distance(at, plan.Sill) < 0.3f * plan.Scale && MathF.Sin(pet.Pose.Yaw) < -0.8f; // its back to the room
                }
                if (have && !life.Jumping && pet.Pose.Roll == 0 && Vector2.Distance(at, last) * 60 / plan.Scale > 16) { calm = false; worst = $"{size.Width}x{size.Height}: bolts while {life.Doing}"; }
                var ball = life.Yarn.ScreenPosition;
                yarnIn &= RectangleF.Inflate(plan.Walk, 2, 2).Contains(ball.X, ball.Y);
                last = at; have = !life.Jumping;
            }
            napped &= nap && bedNap; turned &= topSit && out1;
            for (int n = 0; n < 6; n++) { busy &= life.Done[n] >= 2; least = Math.Min(least, life.Done[n]); } // eating needs food
            did = string.Join(" ", life.Done);
        }
        Check("at home it keeps to the floor and its furniture, in windows of every shape", inside && yarnIn, worst);
        Check("in an hour it strolls, rests, naps in its bed, plays with yarn, climbs the tree and looks out", busy && napped && turned, $"at least {least} times each, last window: {did}; bed nap {napped}, tree top and window {turned}");
        Check("at home it never bolts", calm, worst);

        // The real pictures: the house as it comes out of the portal and later, and the carrier.
        using var sheet = new Bitmap(1840, 1140); using var g = Graphics.FromImage(sheet); g.Clear(Color.FromArgb(222, 226, 230));
        bool painted = true;
        for (int shot = 0; shot < 2; shot++)
        {
            using var scene = new HouseScene { Style = CatStyle.Fluff.InCoat("Calico") }; scene.Enter(true); scene.Life = new HomeLife(5);
            var size = new Size(760, 500); bool portal = false;
            for (float t = 0; t < (shot == 0 ? 0.3f : 9f); t += 1 / 60f) { scene.Step(1 / 60f, size); portal |= scene.Cat.Portals[1].Visible; }
            using var view = new Bitmap(size.Width, size.Height); using (var vg = Graphics.FromImage(view)) scene.Draw(vg, new Rectangle(Point.Empty, size));
            g.DrawImage(view, 20 + shot * 780, 50);
            painted &= portal && view.GetPixel(5, 5).ToArgb() == Color.FromArgb(0xF6, 0xEB, 0xDD).ToArgb();
            if (shot == 1) painted &= !scene.Cat.Pose.Away && scene.Plan.Walk.Contains(scene.Cat.ScreenPosition.X, scene.Cat.ScreenPosition.Y);
        }
        using (var carrier = new CarrierScene { Style = CatStyle.Fluff.InCoat("Calico") })
        using (var canvas = new Canvas(280))
        {
            carrier.Enter(); bool first1 = carrier.Step(1 / 20f, 1); for (int i = 0; i < 40; i++) carrier.Step(1 / 20f, 1);
            bool resting = !carrier.Step(1 / 20f, 1) || carrier.Cat.Pose.Blink > 0;
            canvas.Clear(); carrier.Paint(canvas, 1);
            int solid = 0; foreach (uint px in canvas.Pixels) if (px >> 24 == 255) solid++;
            Check("the carrier paints a box with clear corners, and rests when nothing moves", first1 && resting && canvas.Pixels[0] == 0 && canvas.Pixels[279] == 0 && solid > 30000 && carrier.Cat.Sitting, $"{solid} solid pixels");
            for (int i = 0; i < 20 * 20; i++) carrier.Step(1 / 20f, 1);
            Check("in the carrier it falls asleep", carrier.Cat.Napping);
            g.DrawImage(canvas.Bitmap, 1556, 190);
        }
        using (var font = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            g.DrawString("Arriving at home", font, Brushes.Black, 20, 16); g.DrawString("A little later", font, Brushes.Black, 800, 16); g.DrawString("Carrier", font, Brushes.Black, 1580, 16);
            // One picture of each thing it does, taken while it is at it.
            var wanted = new[] { HomeLife.Act.Yarn, HomeLife.Act.Bed, HomeLife.Act.Tree, HomeLife.Act.Window }; var names = new[] { "Plays with the yarn", "Naps in its bed", "Climbs the cat tree", "Looks out of the window" };
            for (int w = 0; w < 4; w++)
            {
                using var scene = new HouseScene { Style = CatStyle.Fluff.InCoat("Calico") }; scene.Enter(false); scene.Life = new HomeLife(3 + w);
                var size = new Size(440, 460); float held = 0; bool shot = false;
                for (int i = 0; i < 60 * 3600 && !shot; i++)
                {
                    scene.Step(1 / 60f, size);
                    var at = scene.Life.Feet(scene.Cat); var plan = scene.Plan;
                    bool there = scene.Life.Doing == wanted[w] && (w == 0 ? scene.Cat.Playing && scene.Life.Yarn.Velocity.Length() > plan.Scale
                        : w == 1 ? scene.Cat.Napping && Vector2.Distance(at, plan.Bed) < plan.Scale
                        : w == 2 ? scene.Life.Jumping && scene.Life.JumpPose.Height > 0.5f && at.Y < plan.TreeLow.Y - plan.Scale
                        : scene.Cat.Sitting && Vector2.Distance(at, plan.Sill) < 0.3f * plan.Scale);
                    held = there ? held + 1 / 60f : 0;
                    shot = there && (w is 0 or 2 || held > 2);
                }
                using var view = new Bitmap(size.Width, size.Height); using (var vg = Graphics.FromImage(view)) scene.Draw(vg, new Rectangle(Point.Empty, size));
                g.DrawImage(view, 20 + w * 455, 640); g.DrawString(names[w], font, Brushes.Black, 20 + w * 455, 606);
                painted &= shot;
            }
        }
        Check("the house paints its room, the portal and the cat", painted);
        sheet.Save(picture);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, IntPtr l);

    /// Petting and feeding, with an imaginary mouse and an imaginary clock.
    static void Care(string picture)
    {
        // The rules
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc); var set = new Settings(); int saves = 0;
        Feeding Food(Settings s, int seed) => new(s, () => saves++, new Random(seed)) { Now = () => now };
        var food = Food(set, 1); bool rules = food.Left == 5; int dropped = 0;
        for (int i = 0; i < 9; i++) if (food.Drop()) dropped++;
        rules &= dropped == 5 && food.Left == 0 && food.Bowl == 5 && saves == 5;
        double shortest = 99, longest = 0;
        for (int seed = 0; seed < 300; seed++) { var f = Food(new Settings(), seed); for (int i = 0; i < 5; i++) f.Drop(); shortest = Math.Min(shortest, f.Shut.TotalHours); longest = Math.Max(longest, f.Shut.TotalHours); }
        rules &= shortest is >= 2 and < 2.1 && longest is <= 3 and > 2.9;
        Check("five scoops, then the jar is shut for two to three hours", rules, $"{shortest:F2} to {longest:F2} hours, {food.Label}");
        string file = System.IO.Path.ChangeExtension(picture, ".json"); set.Save(file); var again = Food(Settings.Load(file), 2); System.IO.File.Delete(file);
        bool kept = again.Left == 0 && Math.Abs((again.Shut - food.Shut).TotalSeconds) < 1 && again.Bowl == 5;
        now += food.Shut - TimeSpan.FromSeconds(1); kept &= food.Left == 0; now += TimeSpan.FromSeconds(2); kept &= food.Left == 5 && food.Drop() && food.Left == 4;
        for (int i = 0; i < 4; i++) food.Drop(); now -= TimeSpan.FromDays(400); kept &= food.Shut <= Feeding.Longest;
        Check("the wait survives a restart, ends on time, and a clock set back cannot stretch it", kept);

        using var sheet = new Bitmap(1840, 560); using var g = Graphics.FromImage(sheet); g.Clear(Color.FromArgb(222, 226, 230)); using var font = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
        int shots = 0;
        void Shoot(HouseScene scene, Size size, Vector2 around, string title, Vector2? hand = null)
        {
            using var view = new Bitmap(size.Width, size.Height); using (var vg = Graphics.FromImage(view)) { scene.Draw(vg, new Rectangle(Point.Empty, size)); if (hand is { } h) System.Windows.Forms.Cursors.Hand.Draw(vg, new Rectangle((int)h.X - 8, (int)h.Y - 2, 32, 32)); }
            int x = 10 + shots % 6 * 305; var part = new Rectangle(Math.Clamp((int)around.X - 147, 0, size.Width - 295), Math.Clamp((int)around.Y - 200, 0, size.Height - 400), 295, 400);
            g.DrawImage(view, new Rectangle(x, 60, 295, 400), part, GraphicsUnit.Pixel); g.DrawString(title, font, Brushes.Black, x, 26); shots++;
        }

        bool petted = true, held = true, fed = true, limited = true, resumed = true; string note = "", strokes = ""; float slowest = 0;
        foreach (var size in new[] { new Size(900, 560), new Size(480, 560), new Size(380, 300), new Size(1920, 1080) })
        {
            bool main = size.Width == 900; int purrs = 0, crunches = 0;
            set = new Settings(); food = Food(set, 3);
            using var scene = new HouseScene { Style = CatStyle.Fluff.InCoat("Calico"), Feeding = food, OnCue = c => { if (c == Cue.Purr) purrs++; if (c == Cue.Crunch) crunches++; } };
            scene.Enter(false); scene.Life = new HomeLife(6);
            void Go(float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) scene.Step(1 / 60f, size); }
            Go(1.5f); var plan = scene.Plan;

            // Passing by is not petting; stroking is. It stays where it is meanwhile.
            var body = scene.Life.Feet(scene.Cat) - new Vector2(0, 0.9f * plan.Scale);
            scene.Hover(body - new Vector2(3 * plan.Scale, 0)); petted &= !scene.Hand; scene.Hover(body); petted &= scene.Hand; Go(0.2f); petted &= !scene.Cat.IsHappy;
            var stay = scene.Life.Feet(scene.Cat);
            for (int i = 0; i < 60 * 12; i++)
            {
                body = scene.Life.Feet(scene.Cat) - new Vector2(0, 0.9f * plan.Scale);
                scene.Hover(body + new Vector2(0.5f * plan.Scale * MathF.Sin(i * 0.16f), 0)); scene.Step(1 / 60f, size);
                if (i == 90) stay = scene.Life.Feet(scene.Cat);
                if (i > 90) { petted &= scene.Cat.IsHappy; held &= Vector2.Distance(stay, scene.Life.Feet(scene.Cat)) < 0.3f * plan.Scale; }
                if (main && i == 200) Shoot(scene, size, body, "Petting", body + new Vector2(8, -20));
            }
            petted &= purrs is >= 6 and <= 9; strokes += $"{purrs} ";
            scene.Hover(null); Go(5); petted &= !scene.Cat.IsHappy;

            // Click the jar, click beside the bowl: nothing is lost. Then drag a scoop into the bowl.
            var jar = plan.Jar - new Vector2(0, 40 * plan.U);
            scene.Hover(jar); fed &= scene.Hand; Go(0.1f);
            if (main) Shoot(scene, size, jar, "The jar");
            scene.Press(jar); scene.Release(jar); fed &= scene.Carrying; Go(0.1f);
            scene.Hover(new(size.Width / 2f, size.Height * 0.4f)); Go(0.1f); scene.Press(new(size.Width / 2f, size.Height * 0.4f)); scene.Release(new(size.Width / 2f, size.Height * 0.4f));
            fed &= !scene.Carrying && food.Left == 5 && food.Bowl == 0;
            for (int n = 0; n < 5; n++)
            {
                scene.Press(jar); scene.Hover(plan.Bowl - new Vector2(0, 30 * plan.U)); Go(0.05f);
                if (main && n == 0) Shoot(scene, size, plan.Bowl, "Bringing a scoop", plan.Bowl - new Vector2(0, 30 * plan.U));
                scene.Release(plan.Bowl - new Vector2(0, 30 * plan.U)); fed &= !scene.Carrying && food.Left == 4 - n; Go(0.1f);
            }
            scene.Hover(jar); limited &= !scene.Hand; scene.Press(jar); limited &= !scene.Carrying && food.Left == 0; scene.Release(jar); Go(0.1f);
            if (main) Shoot(scene, size, jar, "Full for now");
            scene.Hover(null);
            bool ate = false; float took = 0;
            for (float t = 0; t < 90 && food.Bowl > 0; t += 1 / 60f)
            {
                float before = food.Bowl; scene.Step(1 / 60f, size); took = t;
                if (food.Bowl < before) { bool at = Vector2.Distance(scene.Life.Feet(scene.Cat), plan.Eat) < 0.2f * plan.Scale; fed &= at; if (!ate && scene.Cat.Pose.Eat > 0.98f) { ate = true; if (size.Width is 900 or 480) Shoot(scene, size, plan.Bowl, main ? "Eating" : "Narrow window"); } }
            }
            fed &= ate && food.Bowl == 0 && crunches > 30; note += $"{size.Width}: {took:F0} s  ";
            Go(1); fed &= scene.Cat.IsHappy; Go(120); resumed &= !scene.Cat.Eating && scene.Cat.Pose.Eat == 0 && scene.Life.Done[(int)HomeLife.Act.Eat] == 1;
        }
        Check("petting: a hand over the cat, purring while stroked, not when passing by", petted, $"purrs in 12 s: {strokes}");
        Check("petting: it stays put", held);
        Check("feeding: click or drag from the jar to the bowl, and it eats at the bowl", fed, note);
        Check("feeding: the sixth scoop is refused", limited);
        Check("feeding: afterwards it goes on with its day", resumed);

        // The real window, never shown: mouse messages reach the cat, and nothing does while it is paused.
        using (var window = new HouseWindow { ClientSize = new Size(900, 560) })
        {
            set = new Settings(); window.Scene.Feeding = food = Food(set, 7); window.Scene.Enter(false); window.Scene.Life = new HomeLife(6);
            var handle = window.Handle; for (int i = 0; i < 60; i++) window.Scene.Step(1 / 60f, window.ClientSize);
            void Send(int message, Vector2 at, int buttons = 0) => SendMessageW(handle, message, new IntPtr(buttons), new IntPtr((int)at.Y << 16 | (int)at.X));
            var plan = window.Scene.Plan; var jar = plan.Jar - new Vector2(0, 40 * plan.U); var hand = System.Windows.Forms.Cursors.Hand;
            Send(0x200, new(5, 5)); bool wired = window.Cursor != hand;
            Send(0x200, jar); wired &= window.Cursor == hand;
            window.Suspended = true; Send(0x201, jar, 1); Send(0x202, jar); wired &= !window.Scene.Carrying; window.Suspended = false;
            Send(0x201, jar, 1); Send(0x202, jar); wired &= window.Scene.Carrying;
            Send(0x200, plan.Bowl); wired &= window.Cursor == hand; Send(0x201, plan.Bowl, 1); Send(0x202, plan.Bowl);
            wired &= !window.Scene.Carrying && food.Left == 4 && food.Bowl == 1;
            Send(0x200, window.Scene.Life.Feet(window.Scene.Cat) - new Vector2(0, plan.Scale)); wired &= window.Cursor == hand;
            Send(0x201, window.Scene.Life.Feet(window.Scene.Cat) - new Vector2(0, plan.Scale), 1); wired &= window.Scene.Cat.IsHappy;
            Check("the house window passes the mouse on, except while paused", wired);
        }

        // Whatever it is doing, up the tree or asleep, food brings it to the bowl.
        bool always = true; string late = "";
        for (int act = 0; act < 6; act++)
            for (int k = 0; k < 12; k++)
            {
                var size = k % 2 == 0 ? new Size(900, 560) : new Size(480, 560); var plan = new RoomPlan(size); var s = new Settings(); var f = Food(s, 4);
                var life = new HomeLife(100 + k) { Feeding = f }; var pet = new CatBrain(); var room = new RectangleF(0, 0, size.Width, size.Height);
                void Tick() { var p = life.Step(1 / 60f, plan, pet); if (!life.Jumping) pet.Step(1 / 60f, p, room, plan.Scale); }
                for (int i = 0; i < 60 * 3600 && (int)life.Doing != act; i++) Tick();
                for (int i = 0; i < k * 47; i++) Tick();
                f.Drop(); float t = 0; for (; t < 60 && f.Bowl > 0; t += 1 / 60f) Tick();
                slowest = MathF.Max(slowest, t); if (f.Bowl > 0) { always = false; late = $"{(HomeLife.Act)act}, case {k}"; }
            }
        Check("food calls it away from anything it is doing", always && slowest < 30, late == "" ? $"bowl empty within {slowest:F0} s" : late);

        using (var scene = new HouseScene { Style = CatStyle.Fluff.InCoat("Calico"), Feeding = Food(new Settings(), 5) })
        {
            scene.Enter(false); var size = new Size(900, 560); scene.Step(1 / 60f, size); float most = 0; var last = scene.Life.Feet(scene.Cat); bool was = false;
            for (int i = 0; i < 60 * 40; i++) { if (i == 60) scene.Feeding.Drop(); scene.Step(1 / 60f, size); var at = scene.Life.Feet(scene.Cat); if (!scene.Life.Jumping && !was) most = MathF.Max(most, Vector2.Distance(at, last) / scene.Plan.Scale); was = scene.Life.Jumping; last = at; }
            Check("the walk to the bowl has no jerk", most < 0.35f, $"largest step {most:F2}");
        }
        sheet.Save(picture);
    }

    static void Rolls()
    {
        var o = new Vector2(960, 540); bool clipped = false, left = true, right = true, rested = true, chained = true; string cues = "";
        foreach (var style in CatStyle.All)
        {
            using var painter = new CatPainter(style); int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n);
            var heard = new System.Collections.Generic.List<Cue>(); var cat = new CatBrain { OnCue = heard.Add };
            Run(cat, o, 3);
            var rest = cat.ScreenPosition; float far = 0, near = 0, turnedLeft = 0, turnedRight = 0, curled = 1; bool home = true;
            for (float t = 0; t < 6; t += Dt)
            {
                if (At(t, Dt, 0.1f)) { cat.Button(CatButton.Back, true); cat.Button(CatButton.Back, false); }
                if (At(t, Dt, 1.5f)) { cat.Button(CatButton.Forward, true); cat.Button(CatButton.Forward, false); }
                foreach (float at in new[] { 3f, 3.3f, 3.6f }) if (At(t, Dt, at)) cat.Button(CatButton.Back, true); // three quick clicks
                cat.Step(Dt, o, Screen, S);
                canvas.Clear(); painter.Paint(canvas, cat.Pose, S, n / 2f, n * CatPainter.OriginY); clipped |= canvas.TouchesEdge();
                float dx = (cat.ScreenPosition.X - rest.X) / S;
                if (t < 1.4f) { far = MathF.Min(far, dx); turnedLeft = MathF.Min(turnedLeft, cat.Pose.Roll); }
                else if (t < 2.9f) { near = MathF.Max(near, dx); turnedRight = MathF.Max(turnedRight, cat.Pose.Roll); }
                if (t is > 3.15f and < 3.95f) curled = MathF.Min(curled, cat.Pose.Ball);
                if (t is > 1.3f and < 1.5f or > 2.8f and < 3f or > 5f) home &= cat.ScreenPosition == rest && cat.Sitting && cat.Pose is { Roll: 0, Ball: 0, Height: 0 };
            }
            left &= far < -0.95f && turnedLeft < -6; right &= near > 0.95f && turnedRight > 6;
            chained &= curled > 0.9f; rested &= home;
            cues = string.Join(",", heard);
        }
        Check("the back button is a roll to the left, the forward button one to the right, every design", left && right && cues == "Swish,Swish,Swish,Swish,Swish", cues);
        Check("quick clicks roll on without standing up in between", chained);
        Check("rolls fit the window and end at rest at the pointer", !clipped && rested);
    }

    /// The hop and the treadmill, as a picture of the steps and as single pictures of an animation in a "frames" folder.
    public static void MiddleSheet(string folder)
    {
        var steps = new (float At, string Text)[]
        {
            (0.36f, "1  Middle click"), (0.47f, "2  Crouches"), (0.56f, "3  Jumps"), (0.67f, "4  Top of the hop"), (0.86f, "5  Lands"), (1.05f, "6  Done"),
            (1.75f, "1  Hold the button"), (1.95f, "2  Treadmill comes out"), (2.35f, "3  Jogs on the spot"), (3.10f, "4  Scroll faster: runs"), (4.24f, "5  Let go: slows"), (4.9f, "6  Done"),
        };
        const int cell = 270, head = 44; const float big = 72;
        var o = new Vector2(960, 540); string frames = System.IO.Path.Combine(folder, "frames"); System.IO.Directory.CreateDirectory(frames);
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var film = new Bitmap(cell * 6, 2 * (cell + head)); using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(222, 226, 230));
        using var painter = new CatPainter(CatStyle.Fluff.InCoat("Calico")); var cat = new CatBrain(); Run(cat, o, 3);
        const float dt = 1 / 75f; int shot = 0, count = 0;
        for (int f = 0; f < 75 * 5.2f; f++)
        {
            float t = f * dt;
            if (At(t, dt, 0.40f)) cat.Button(CatButton.Middle, true);
            if (At(t, dt, 0.46f)) cat.Button(CatButton.Middle, false);
            if (At(t, dt, 1.70f)) cat.Button(CatButton.Middle, true);
            if (At(t, dt, 4.20f)) cat.Button(CatButton.Middle, false);
            cat.Step(dt, o + new Vector2(0, 240 * Math.Clamp((t - 2.6f) / 0.8f, 0, 1)), Screen, S);
            if (shot < steps.Length && t >= steps[shot].At)
            {
                int row = shot / 6, col = shot % 6;
                g.DrawString(steps[shot].Text, font, Brushes.Black, col * cell + 14, row * (cell + head) + 12);
                Stamp(g, painter, cat.Pose, big, (col + .5f) * cell, row * (cell + head) + head + .74f * cell); shot++;
            }
            if (f % 3 != 0) continue;
            using var bmp = new Bitmap(420, 360); using (var fg = Graphics.FromImage(bmp)) { fg.Clear(Color.FromArgb(222, 226, 230)); Stamp(fg, painter, cat.Pose, big, 210, 290); }
            bmp.Save(System.IO.Path.Combine(frames, $"{count++:D3}.png"));
        }
        film.Save(System.IO.Path.Combine(folder, "middle-mockup.png"));
    }

    /// The roll for the back and forward buttons, as a picture of the steps and as single pictures of an animation.
    public static void RollSheet(string folder)
    {
        var steps = new (float At, string Text)[]
        {
            (0.36f, "1  Back button"), (0.50f, "2  Curls up"), (0.60f, "3  Rolls left"), (0.70f, "4  Still rolling"), (0.84f, "5  Lands"), (1.20f, "6  Back at the pointer"),
            (1.96f, "1  Forward button"), (2.10f, "2  Curls up"), (2.20f, "3  Rolls right"), (2.30f, "4  Still rolling"), (2.44f, "5  Lands"), (2.80f, "6  Back at the pointer"),
        };
        const int cell = 270, head = 44; const float big = 62;
        var o = new Vector2(960, 540); string frames = System.IO.Path.Combine(folder, "frames"); System.IO.Directory.CreateDirectory(frames);
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var film = new Bitmap(cell * 6, 2 * (cell + head)); using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(222, 226, 230));
        using var painter = new CatPainter(CatStyle.Fluff.InCoat("Calico")); var cat = new CatBrain(); Run(cat, o, 3);
        var rest = cat.ScreenPosition;
        const float dt = 1 / 75f; int shot = 0, count = 0;
        for (int f = 0; f < 75 * 5.6f; f++)
        {
            float t = f * dt;
            if (At(t, dt, 0.40f)) cat.Button(CatButton.Back, true);
            if (At(t, dt, 2.00f)) cat.Button(CatButton.Forward, true);
            foreach (float at in new[] { 3.6f, 3.95f, 4.3f }) if (At(t, dt, at)) cat.Button(CatButton.Back, true); // three quick clicks
            cat.Step(dt, o, Screen, S);
            float k = big / S, dx = (cat.ScreenPosition.X - rest.X) * k;
            if (shot < steps.Length && t >= steps[shot].At)
            {
                int row = shot / 6, col = shot % 6; float x = (col + .5f) * cell, y = row * (cell + head) + head + .74f * cell;
                g.DrawString(steps[shot].Text, font, Brushes.Black, col * cell + 14, row * (cell + head) + 12);
                using (var pen = new Pen(Color.FromArgb(150, 90, 100, 110), 2) { DashPattern = [3, 3] }) g.DrawLine(pen, x, y - 150, x, y + 40); // where the pointer is
                Stamp(g, painter, cat.Pose, big, x + dx, y); shot++;
            }
            if (f % 3 != 0) continue;
            using var bmp = new Bitmap(460, 330);
            using (var fg = Graphics.FromImage(bmp))
            {
                fg.Clear(Color.FromArgb(222, 226, 230));
                string say = t < 0.4f ? "" : t < 1.6f ? "Back" : t < 2f ? "" : t < 3.2f ? "Forward" : t < 3.6f ? "" : "Back x3";
                fg.DrawString(say, font, Brushes.Black, 14, 12);
                Stamp(fg, painter, cat.Pose, big, 230 + dx, 270);
            }
            bmp.Save(System.IO.Path.Combine(frames, $"{count++:D3}.png"));
        }
        film.Save(System.IO.Path.Combine(folder, "roll-mockup.png"));
    }

    static void Meows()
    {
        var o = new Vector2(960, 540); int meows = 0;
        var cat = new CatBrain { OnCue = c => { if (c == Cue.Meow) meows++; } };
        Run(cat, o, 3);
        for (int i = 0; i < 12; i++) { cat.VolumeChanged(0.5f + i * 0.02f); Run(cat, o, 0.1f); } // a volume key, pressed quickly or held down
        Check("every volume press gets its own meow", meows == 12 && cat.Pose.Meow > 0.9f, $"{meows} of 12");
        Run(cat, o, 2); meows = 0; bool shown = true;
        cat.Button(CatButton.Left, true);
        for (int i = 0; i < 40; i++) { cat.VolumeChanged(0.2f + i * 0.02f); Run(cat, o + new Vector2(i * 3, 0), 0.1f); if (i > 3) shown &= cat.Pose.Meow > 0.9f; }
        Check("dragging a volume slider gets one meow, and the bubble follows the level", meows == 1 && shown && MathF.Abs(cat.Pose.Loud - 0.98f) < 0.001f, $"{meows} meow, level {cat.Pose.Loud:P0}");
        cat.Button(CatButton.Left, false); Run(cat, o + new Vector2(120, 0), 2);
        bool gone = cat.Pose.Meow == 0;
        cat.Button(CatButton.Left, true); cat.VolumeChanged(0.3f); cat.Button(CatButton.Left, false); Run(cat, o + new Vector2(120, 0), 0.3f); // a click on the slider
        cat.VolumeChanged(0.32f); Run(cat, o + new Vector2(120, 0), 0.1f); cat.VolumeChanged(0); Run(cat, o + new Vector2(120, 0), 0.05f);
        Check("after the drag, clicks and presses meow again", gone && meows == 4 && cat.Pose.Loud == 0, $"{meows - 1} more");
        string said = string.Join(" ", Array.ConvertAll(new[] { 0f, 0.24f, 0.25f, 0.49f, 0.5f, 0.74f, 0.75f, 0.99f, 1f }, v => CatPainter.Shout("Meow!", v)));
        Check("the meow spells the volume", said == "meow! meow! Meow! Meow! MEow! MEow! MEOw! MEOw! MEOW!", said);
        string others = string.Join(" ", Array.ConvertAll(CatStyle.Animals, a => $"{CatPainter.Shout(a.Says, 0)} {CatPainter.Shout(a.Says, 0.5f)} {CatPainter.Shout(a.Says, 1)}"));
        Check("the other animals do the same with their own call", others == "wauw! WAuw! WAUW! nyuk! NYuk! NYUK! guk! Guk! GUK! cit! Cit! CIT!", others);
    }

    /// The meow at five volume levels, as a picture.
    public static void MeowSheet(string file)
    {
        var levels = new[] { 0.10f, 0.25f, 0.50f, 0.75f, 1f }; const int cell = 300; const float big = 70;
        using var painter = new CatPainter(CatStyle.Fluff.InCoat("Calico"));
        using var font = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sheet = new Bitmap(cell * levels.Length, 400); using var g = Graphics.FromImage(sheet); g.Clear(Color.FromArgb(120, 140, 150));
        for (int i = 0; i < levels.Length; i++)
        {
            Stamp(g, painter, new Pose { Yaw = 1.15f, Sit = 1, Meow = 1, Loud = levels[i] }, big, (i + .5f) * cell, 345);
            g.DrawString($"Volume {levels[i]:P0}", font, Brushes.White, i * cell + 90, 14);
        }
        sheet.Save(file);
    }

    /// A picture of the typing cat and, in a "frames" folder, the same as single pictures of an animation.
    public static void TypingSheet(string folder)
    {
        var looks = new[] { CatStyle.All[3].InCoat("Tuxedo"), CatStyle.All[1].InCoat("Grey tabby") };
        var steps = new (float At, string Text)[] { (0.0f, "1  You start typing"), (0.25f, "2  Pulls out a keyboard"), (0.33f, "3  Puts it down"), (0.60f, "4  Types with one paw"), (0.73f, "5  ...then the other"), (4.02f, "6  You stop: puts it away") };
        const int cell = 270, head = 40; const float big = 72;
        var o = new Vector2(960, 540); string frames = System.IO.Path.Combine(folder, "frames"); System.IO.Directory.CreateDirectory(frames);
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        using var film = new Bitmap(cell * steps.Length, head + looks.Length * cell); using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(222, 226, 230));
        for (int i = 0; i < steps.Length; i++) g.DrawString(steps[i].Text, font, Brushes.Black, i * cell + 14, 12);
        var painters = Array.ConvertAll(looks, l => new CatPainter(l)); var cats = Array.ConvertAll(looks, _ => new CatBrain());
        foreach (var c in cats) Run(c, o, 3);
        const float dt = 1 / 75f; int shot = 0, count = 0; float next = 0;
        for (int f = 0; f < 75 * 5; f++)
        {
            float t = f * dt; bool key = t >= next && t < 1.9f; if (key) next += 0.13f;
            if (f % 3 == 0)
            {
                using var bmp = new Bitmap(560, 280); using (var fg = Graphics.FromImage(bmp))
                {
                    fg.Clear(Color.FromArgb(222, 226, 230));
                    for (int k = 0; k < 2; k++) Stamp(fg, painters[k], cats[k].Pose, big, 140 + 280 * k - 10, 205);
                }
                bmp.Save(System.IO.Path.Combine(frames, $"{count++:D3}.png"));
            }
            bool draw = shot < steps.Length && t >= steps[shot].At;
            for (int k = 0; k < 2; k++)
            {
                if (draw) Stamp(g, painters[k], cats[k].Pose, big, (shot + .47f) * cell, head + (k + .74f) * cell);
                if (key) cats[k].Key();
                cats[k].Step(dt, o, Screen, S);
            }
            if (draw) shot++;
        }
        film.Save(System.IO.Path.Combine(folder, "typing-mockup.png"));
        foreach (var p in painters) p.Dispose();
    }

    /// Types with every design, during everything else the cat can be doing.
    static void Typing(string sheet)
    {
        // Real key events, with a key that does nothing.
        var ear = Win32.CreateMouseListener(); int heard = 0;
        void Listen() { System.Threading.Thread.Sleep(60); Win32.ReadInput((_, _) => { }, () => heard++); }
        void Tap(int repeats) { for (int i = 0; i < repeats; i++) Win32.PressTestKey(true); Win32.PressTestKey(false); }
        Win32.ListenToKeys(ear, true); Tap(1); Tap(1); Listen(); int two = heard;
        Tap(12); Listen(); int held = heard - two;
        Win32.ListenToKeys(ear, false); heard = 0; Tap(3); Listen();
        Win32.DestroyWindow(ear);
        Check("key presses are noticed, a held key counts once", two == 2 && held == 1, $"{two} and {held}");
        Check("nothing is heard when the option is off", heard == 0);

        const float big = 46; const int w = 190, h = 190, shots = 12;
        float[] moments = { 0.02f, 0.10f, 0.16f, 0.22f, 0.30f, 0.45f, 0.60f, 0.72f, 0.84f, 3.05f, 3.15f, 3.6f };
        var o = new Vector2(960, 540);
        using var film = new Bitmap(w * shots, h * (CatStyle.All.Length + 1));
        using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(120, 140, 150));
        bool all = true, clipped = false, away = true; float jump = 0; string where = "";
        for (int row = 0; row <= CatStyle.All.Length; row++)
        {
            // Last row: at the top of the screen, where the cat shows its back.
            var style = CatStyle.All[row % CatStyle.All.Length]; var at = row == CatStyle.All.Length ? new Vector2(960, 10) : o;
            using var painter = new CatPainter(style); int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n);
            int taps = 0, keys = 0; var cat = new CatBrain { OnCue = c => { if (c == Cue.Key) taps++; } };
            Run(cat, at, 3); cat.Key(); Run(cat, at, 0.15f); all &= cat.Pose.Type == 0; // one press is not typing
            var last = new Vector2[CatPainter.JointCount]; bool have = false; float next = 0; int shot = 0; bool typed = false;
            for (float t = 0; t < 6; t += Dt)
            {
                if (t >= next && t < 1.2f) { cat.Key(); keys++; next += 0.13f; }
                cat.Step(Dt, at, Screen, S); typed |= cat.Pose.Type == 1;
                canvas.Clear(); painter.Paint(canvas, cat.Pose, S, n / 2f, n * CatPainter.OriginY); clipped |= canvas.TouchesEdge();
                for (int j = 0; j < last.Length; j++)
                {
                    var q = painter.Joint(j); float d = Vector2.Distance(q, last[j]) / S;
                    if (have && d > jump) { jump = d; where = $"{style.Name}, joint {j}, {t:F2} s"; }
                    last[j] = q;
                }
                have = true;
                if (shot < shots && t >= moments[shot]) Stamp(g, painter, cat.Pose, big, (shot++ + .5f) * w, (row + .72f) * h);
            }
            all &= typed && taps == keys; away &= cat.Pose is { Type: 0, KeyA: 0, KeyB: 0 } && cat.Sitting;
        }
        film.Save(sheet);
        Check("every design types, with one sound per key", all);
        Check("the keyboard is put away afterwards", away);
        Check("typing: no snapping", jump < 0.45f, $"largest step {jump:F2} ({where})");
        Check("typing: fits its window", !clipped);

        var gamer = Gamer(CatStyle.Default); bool trip = false, was = gamer.Playing; var rest = new Vector2(1300, 600);
        gamer = new CatBrain { PlayDelay = 2.5f, Yarn = new Yarn { Position = new(330, 540 / CatBrain.GroundY) } };
        for (float t = 0; t < 6; t += Dt) { gamer.Yarn.Step(Dt, new(0, 0, 420, 1080), S); gamer.Step(Dt, rest, Screen, S); }
        was &= gamer.Playing; bool stayed = true; int count = 0;
        for (float t = 0; t < 8; t += Dt) { if (count++ % 12 == 0) gamer.Key(); gamer.Yarn.Step(Dt, new(0, 0, 420, 1080), S); gamer.Step(Dt, rest, Screen, S); trip |= gamer.Travelling; if (t > 3) stayed &= gamer.Pose.Type == 1 && !gamer.Playing; }
        Check("typing calls it back from the yarn and keeps it", was && trip && stayed && Gap(gamer, rest) < 2);
        float back = 0; while (!gamer.Playing && back < 10) { gamer.Yarn.Step(Dt, new(0, 0, 420, 1080), S); gamer.Step(Dt, rest, Screen, S); back += Dt; }
        Check("after typing it goes back to the yarn", back is > 4 and < 5, $"{back:F1} s after the last key");

        ReturnsToYarn();
        var sleeper = new CatBrain { NapAfter = 1 }; Run(sleeper, o, 6); bool slept = sleeper.Napping;
        for (int i = 0; i < 8; i++) { sleeper.Key(); Run(sleeper, o, 0.12f); }
        Check("typing wakes a napping cat", slept && !sleeper.Napping && sleeper.Pose.Type > 0.9f);
        var runner = new CatBrain(); Run(runner, o, 3); for (int i = 0; i < 8; i++) { runner.Key(); Run(runner, o, 0.1f); }
        bool typing = runner.Pose.Type == 1; for (float t = 0; t < 0.5f; t += Dt) { if ((int)(t * 74) % 9 == 0) runner.Key(); runner.Step(Dt, o + new Vector2(900 * t, 0), Screen, S); }
        Check("moving the pointer puts the keyboard away at once", typing && runner.Pose.Type == 0);

        // Anything else in the middle of typing.
        var storm = new CatBrain(); var rng = new Random(4); bool finite = true; var spot = o;
        for (int i = 0; i < 30000; i++)
        {
            int k = rng.Next(120);
            if (k < 20) storm.Key(); else if (k < 26) storm.Button((CatButton)((k - 20) / 2), k % 2 == 0); else if (k == 26) storm.Scroll(rng.Next(-3, 4)); else if (k == 27) storm.VolumeChanged(); else if (k == 28 && rng.Next(5) == 0) spot = new(rng.Next(1920), rng.Next(1080));
            storm.Step(Dt, spot, Screen, S); finite &= float.IsFinite(storm.Pose.Type + storm.Pose.KeyA + storm.Pose.AtB + storm.ScreenPosition.X);
        }
        foreach (CatButton b in Enum.GetValues<CatButton>()) storm.Button(b, false);
        Run(storm, spot, 8);
        Check("typing mixed with everything never breaks it", finite && storm.Sitting && storm.Pose.Type == 0);
    }

    /// Whatever was typed, and whenever, the game must start again once the wait is over.
    static void ReturnsToYarn()
    {
        int cases = 0; string bad = ""; float worst = 0; var rng = new Random(6);
        var spots = new Vector2[] { new(960, 540), new(1300, 600), new(5, 5), new(1915, 1075), new(960, 4), new(360, 540) };
        foreach (var (label, delay) in Settings.PlayDelays)
            foreach (var at in spots)
                foreach (int keys in new[] { 1, 2, 9, 60 })
                    foreach (bool midGame in new[] { false, true })
                    {
                        var cat = new CatBrain { PlayDelay = delay, Yarn = new Yarn { Position = new(330, 540 / CatBrain.GroundY) } };
                        void Go(float seconds) { for (float t = 0; t < seconds; t += Dt) { cat.Yarn.Step(Dt, Screen, S); cat.Step(Dt, at, Screen, S); } }
                        Go(midGame ? delay + 3 : 0.8f);
                        if (rng.Next(2) == 0) { cat.Button(CatButton.Left, true); Go(0.08f); cat.Button(CatButton.Left, false); Go(0.2f); } // clicks into the text first
                        for (int i = 0; i < keys; i++) { cat.Key(); Go(0.05f + 0.3f * rng.NextSingle()); }
                        float wait = 0; while (!cat.Playing && wait < delay + 10) { Go(Dt); wait += Dt; }
                        cases++; worst = MathF.Max(worst, wait - delay);
                        Go(3); if (!cat.Playing || wait > delay + 3.5f) bad = $"{label}, {keys} keys, {(midGame ? "during" : "before")} a game, pointer {at}: {wait:F1} s";
                    }
        Check("goes back to the yarn after any typing", bad == "", bad == "" ? $"{cases} cases, at most {worst:F1} s more than the setting" : bad);
    }

    /// Lets the cat play with the yarn and draws what happens.
    static void Play(CatPainter painter, string sheet)
    {
        var o = new Vector2(960, 540);
        var cat = new CatBrain(); Run(cat, o, 3);
        Yarn yarn = new() { Position = new(1150, 540 / CatBrain.GroundY) };
        cat.Yarn = yarn;
        int bats = 0, shots = 0; bool played = false, inside = true, calm = true; float before = 0, turned = 0;
        const float big = 30; const int w = 380, h = 230;
        using var film = new Bitmap(w * 5, h * 2);
        using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(120, 140, 150));
        var yp = new YarnPainter();
        for (float t = 0; t < 40; t += Dt)
        {
            var old = yarn.Turn;
            yarn.Step(Dt, Screen, S);
            turned += 1 - MathF.Abs(Quaternion.Dot(old, yarn.Turn));
            cat.Step(Dt, o, Screen, S);
            played |= cat.Playing;
            if (yarn.Velocity.Length() > before + 3 * S) bats++;
            before = yarn.Velocity.Length();
            var p = yarn.ScreenPosition;
            inside &= Screen.Contains(p.X, p.Y);
            calm &= float.IsFinite(p.X + yarn.Turn.X);
            if (shots < 10 && cat.Playing && t > 2.6f + shots * 0.55f)
            {
                var centre = new Vector2((shots % 5 + .5f) * w, (shots / 5 + .62f) * h);
                var d = (p - cat.ScreenPosition) / S * big; d.X = Math.Clamp(d.X, -140, 140); d.Y = Math.Clamp(d.Y, -90, 60);
                void Ball() { int n = YarnPainter.CanvasSize(big); using var c = new Canvas(n); yp.Paint(c, yarn, big, n / 2f, n * YarnPainter.OriginY); g.DrawImage(c.Bitmap, new Rectangle((int)(centre.X + d.X - n / 2f), (int)(centre.Y + d.Y - n * YarnPainter.OriginY), n, n)); }
                if (d.Y <= 0) Ball();
                Stamp(g, painter, cat.Pose with { Dot = d }, big, centre.X, centre.Y);
                if (d.Y > 0) Ball();
                shots++;
            }
        }
        film.Save(sheet);
        Check("cat plays with the yarn", played && bats >= 4, $"{bats} bats");
        Check("yarn rolls and stays on the screen", inside && calm && turned > 0.1f);
        // Ten minutes alone: it never stops, naps or gets stuck, wherever the ball ends up.
        float idle = 0, longest = 0, lastSpeed = 0; int total = 0; bool always = true;
        for (float t = 0; t < 600; t += Dt)
        {
            yarn.Step(Dt, Screen, S); cat.Step(Dt, o, Screen, S);
            always &= cat.Playing && !cat.Napping;
            float speed = yarn.Velocity.Length();
            if (speed > lastSpeed + 3 * S) { total++; idle = 0; }
            lastSpeed = speed; idle += Dt; longest = MathF.Max(longest, idle);
        }
        Check("keeps playing for as long as the pointer rests", always && longest < 8, $"{total} bats in 10 minutes, longest pause {longest:F1} s");
        foreach (var (label, seconds) in Settings.PlayTimes)
        {
            if (float.IsInfinity(seconds)) continue;
            var ball = new Yarn { Position = new(1100, 1100) }; var c = new CatBrain { Yarn = ball, PlaySeconds = seconds };
            float Alone(Vector2 at, float length) { float played = 0; for (float t = 0; t < length; t += Dt) { ball.Step(Dt, Screen, S); c.Step(Dt, at, Screen, S); if (c.Playing) played += Dt; } return played; }
            float first = Alone(o, seconds + 40); bool rests = c.Napping && Gap(c, o) < 2;
            float second = Alone(o + new Vector2(200, 0), 20); // the pointer moved: a new game
            Check($"play time {label}", MathF.Abs(first - seconds) < 0.1f && rests && second > 15, $"played {first:F0} s, then napped at the pointer, then played again");
        }
        foreach (var (label, seconds) in Settings.PlayDelays)
        {
            var c = new CatBrain { PlayDelay = seconds, Yarn = new Yarn { Position = new(1500, 1100) } }; bool stayed = true;
            float Wait(Vector2 at) { float t = 0; while (t < 100) { c.Yarn.Step(Dt, Screen, S); c.Step(Dt, at, Screen, S); if (c.Playing) return t; stayed &= !c.Napping; t += Dt; } return t; }
            float first = Wait(o);
            Run(c, o, 3); // plays; then the pointer moves far away and rests again
            float second = Wait(new(200, 300));
            Check($"yarn starts after {label}", MathF.Abs(first - seconds) < 0.1f && second > seconds && second < seconds + 1.2f && stayed, $"{first:F1} s, and {second:F1} s including the trip back");
        }
        var sleeper = new CatBrain { NapAfter = 1 }; Run(sleeper, o, 6); bool slept = sleeper.Napping;
        sleeper.Yarn = new Yarn { Position = new(1100, 1100) }; Run(sleeper, o, 1);
        Check("putting out yarn wakes a napping cat to play", slept && sleeper.Playing);
        cat = new CatBrain { Yarn = yarn }; Run(cat, o, 4); bool wasPlaying = cat.Playing;
        for (float t = 0; t < 0.5f; t += Dt) cat.Step(Dt, o + new Vector2(300 * t, 0), Screen, S);
        Check("moving the pointer ends the game at once", wasPlaying && !cat.Playing && Gap(cat, o + new Vector2(150, 0)) < 6);
        yarn.Velocity = new(9000, -7000); for (int i = 0; i < 2000; i++) yarn.Step(Dt, Screen, S);
        Check("a hard throw bounces and stops", yarn.Velocity == default && Screen.Contains(yarn.ScreenPosition.X, yarn.ScreenPosition.Y));
        using var edge = new Canvas(YarnPainter.CanvasSize(S)); bool clipped = false;
        for (int i = 0; i < 24; i++) { yarn.Tail = new(MathF.Cos(i), MathF.Sin(i)); edge.Clear(); yp.Paint(edge, yarn, S, edge.Width / 2f, edge.Width * YarnPainter.OriginY); clipped |= edge.TouchesEdge(); }
        foreach (float size in new[] { 0.75f, 1f, 1.4f, 1.9f, 2.85f })
        {
            using var c = new Canvas(YarnPainter.CanvasSize(S * size)); yp.Paint(c, yarn, S * size, c.Width / 2f, c.Width * YarnPainter.OriginY); clipped |= c.TouchesEdge();
        }
        Check("yarn fits its window", !clipped);

        // Moving in from any side to pick it up must not send it away.
        float worst = 0;
        for (int i = 0; i < 16; i++)
        {
            var spot = new Vector2(960, 540 / CatBrain.GroundY);
            var ball = new Yarn { Position = spot }; var c = new CatBrain { Yarn = ball };
            var side = new Vector2(MathF.Cos(i * MathF.Tau / 16), MathF.Sin(i * MathF.Tau / 16)) * 400;
            var aim = new Vector2(960, 540);
            Run(c, aim + side, 1);
            for (float t = 0; t < 1.5f; t += Dt) { var at = aim + side * MathF.Max(0, 1 - t / 0.6f); ball.Step(Dt, Screen, S, new(at.X, at.Y / CatBrain.GroundY)); c.Step(Dt, at, Screen, S); }
            worst = MathF.Max(worst, Vector2.Distance(ball.Position, spot));
        }
        Check("the cat does not kick away yarn you reach for", worst < 1, $"moved {worst:F0} px");
        Carrying(sheet);
        Trips(sheet);
        var holder = new CatBrain { Yarn = new Yarn { Position = new(960, 540 / CatBrain.GroundY) } }; Run(holder, o, 2);
        holder.Yarn.Held = true; holder.Button(CatButton.Left, true); Run(holder, o, 0.4f);
        Check("holding yarn puts the paws on it at once", holder.Pose.Crouch > 0.9f);
    }

    /// A cat in the middle of a game at the left of the screen.
    static CatBrain Gamer(CatStyle style, float playSeconds = float.PositiveInfinity)
    {
        var cat = new CatBrain { PawReach = style.PawReach, PlaySeconds = playSeconds, PlayDelay = 2.5f, Yarn = new Yarn { Position = new(330, 540 / CatBrain.GroundY) } };
        for (float t = 0; t < 4; t += Dt) { cat.Yarn.Step(Dt, new(0, 0, 420, 1080), S); cat.Step(Dt, new(260, 520), Screen, S); }
        return cat;
    }

    /// The trip through the portals, for every design, and interrupted at every moment.
    static void Trips(string sheet)
    {
        const float big = 30; const int w = 190, h = 190;
        float[] moments = { 0.05f, 0.12f, 0.18f, 0.28f, 0.38f, 0.44f, 0.51f, 0.57f, 0.65f, 0.76f, 0.84f, 0.95f };
        using var film = new Bitmap(w * moments.Length, h * CatStyle.All.Length);
        using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(222, 226, 230));
        var goal = new Vector2(1300, 600);
        bool all = true, hidden = true, below = false, onScreen = true; float jump = 0, slowest = 0; string where = "", peek = "";
        for (int row = 0; row < CatStyle.All.Length; row++)
        {
            var style = CatStyle.All[row]; using var painter = new CatPainter(style);
            int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n);
            var cat = Gamer(style); bool started = false; int shot = 0; float clock = 0;
            var last = new Vector2[CatPainter.JointCount]; bool have = false;
            for (float t = 0; t < 2.5f; t += Dt)
            {
                cat.Yarn.Step(Dt, Screen, S); cat.Step(Dt, goal, Screen, S);
                bool was = started; started |= cat.Travelling; if (started && cat.Travelling) clock = t;
                var p = cat.Pose; canvas.Clear(); painter.Paint(canvas, p, S, n / 2f, n * CatPainter.OriginY);
                // Just before and after the switch nothing may be left to see.
                if (p.Away) have = false;
                else
                {
                    if (p.Height < 0) below |= canvas.CountBelow((int)(n * CatPainter.OriginY + Portal.Radius * Portal.Flat * 1.1f * S) + 2) > 0;
                    for (int j = 0; j < last.Length; j++)
                    {
                        var at = painter.Joint(j) + cat.ScreenPosition;
                        // Falling and rising is fast by design; everything else must flow.
                        float d = Vector2.Distance(at, last[j]) / S;
                        if (have && cat.Travelling && p.Height == 0 && d > jump) { jump = d; where = $"{style.Name}, joint {j}, {t:F2} s"; }
                        last[j] = at;
                    }
                    have = true;
                }
                while (started && shot < moments.Length && t >= moments[shot])
                {
                    float x = (shot + .5f) * w, y = (row + .72f) * h;
                    foreach (var portal in cat.Portals)
                        if (portal.Visible && Vector2.Distance(portal.ScreenPosition, cat.ScreenPosition) < 5 * S)
                        {
                            int m = (int)MathF.Ceiling(PortalPainter.CanvasUnits * big); using var c = new Canvas(m);
                            PortalPainter.Paint(c, portal, big, m / 2f, m * PortalPainter.OriginY);
                            var d = (portal.ScreenPosition - cat.ScreenPosition) / S * big;
                            g.DrawImage(c.Bitmap, new Rectangle((int)(x + d.X - m / 2f), (int)(y + d.Y - m * PortalPainter.OriginY), m, m));
                        }
                    Stamp(g, painter, p, big, x, y); shot++;
                }
            }
            slowest = MathF.Max(slowest, clock);
            all &= started && !cat.Travelling && Gap(cat, goal) < 2.2f && cat.Pose is { Height: 0, Stretch: 0, Rim: 0, Alert: 0, Away: false } && !cat.Portals[0].Visible && !cat.Portals[1].Visible;
        }
        film.Save(System.IO.Path.ChangeExtension(sheet, null) + "-portal.png");
        Check("every design travels through the portals to the pointer", all, $"{slowest:F2} s");
        int switches = 0;
        foreach (var style in CatStyle.All)
            foreach (float dt in new[] { 1 / 240f, 1 / 144f, 1 / 74f, 1 / 60f, 1 / 30f })
            {
                using var painter = new CatPainter(style); int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S); using var canvas = new Canvas(n);
                var cat = Gamer(style); int seen = 0; var from = cat.ScreenPosition;
                for (float t = 0; t < 1.5f; t += dt)
                {
                    cat.Step(dt, goal, Screen, S);
                    canvas.Clear(); painter.Paint(canvas, cat.Pose, S, n / 2f, n * CatPainter.OriginY); int now = canvas.CountBelow(0);
                    if (cat.Travelling && Vector2.Distance(cat.ScreenPosition, from) > 300) // the switch
                    {
                        switches++;
                        if (seen + now > 0) { hidden = false; peek += $"{style.Name} at {1 / dt:F0} fps: {seen} px before, {now} px after; "; }
                    }
                    seen = now; from = cat.ScreenPosition;
                }
            }
        hidden &= switches == CatStyle.All.Length * 5;
        Check("the cat is fully gone when it switches portals", hidden, $"{switches} switches; {peek}");
        Check("nothing shows below the rim", !below);
        Check("no snapping during the trip", jump < 0.45f, $"largest step {jump:F2} ({where})");

        foreach (var corner in new Vector2[] { new(1919, 0), new(1919, 1079), new(1500, 1079), new(1500, 0) })
        {
            var cat = Gamer(CatStyle.Default); Run(cat, corner, 0.6f); var at = cat.Portals[1].ScreenPosition;
            onScreen &= at.X - Portal.Radius * S > 0 && at.X + Portal.Radius * S < 1920 && at.Y - Portal.Radius * Portal.Flat * S > 0 && at.Y + Portal.Radius * Portal.Flat * S < 1080 && Vector2.Distance(at, corner) < 6 * S;
        }
        Check("the second portal is always whole and near the pointer", onScreen);

        var close = Gamer(CatStyle.Default); var beside = close.ScreenPosition + new Vector2(30, 20); bool walked = true;
        for (float t = 0; t < 2; t += Dt) { close.Step(Dt, beside, Screen, S); walked &= !close.Travelling; }
        Check("no portal when the pointer is close", walked);
        var off = Gamer(CatStyle.Default); off.PortalTravel = false; bool never = true;
        for (float t = 0; t < 2; t += Dt) { off.Step(Dt, goal, Screen, S); never &= !off.Travelling; }
        Check("no portal when switched off", never && Gap(off, goal) < 2);

        // Time is up: relaxed trip back, then sit and nap.
        var tired = new CatBrain { PlaySeconds = 3, NapAfter = 5, Yarn = new Yarn { Position = new(300, 800) } }; bool took = false, stretched = false;
        Run(tired, new(900, 500), 2); float length = 0;
        for (float t = 0; t < 25; t += Dt)
        {
            tired.Yarn.Step(Dt, new(0, 0, 420, 1080), S); tired.Step(Dt, new(900, 500), Screen, S);
            took |= tired.Travelling; if (tired.Travelling) { length += Dt; stretched |= tired.Pose.Crouch > 0.8f; }
        }
        Check("when time is up it stretches, travels, then naps", took && stretched && tired.Napping && Gap(tired, new(900, 500)) < 2, $"{length:F2} s");

        // Something else happens at every single frame of the trip.
        bool safe = true, quick = true; string bad = "";
        string[] events = { "click", "drag", "grab yarn", "yarn away", "scroll", "volume", "switch off", "pointer flees", "pointer returns" };
        for (int e = 0; e < events.Length; e++)
            for (int frame = 0; frame < 70; frame++)
            {
                var cat = Gamer(CatStyle.Default); var ball = cat.Yarn; var at = goal;
                for (int i = 0; i < frame; i++) { ball.Step(Dt, Screen, S); cat.Step(Dt, at, Screen, S); }
                switch (e)
                {
                    case 0: cat.Button(CatButton.Left, true); cat.Button(CatButton.Left, false); break;
                    case 1: cat.Button(CatButton.Left, true); break;
                    case 2: at = ball.ScreenPosition; ball.Grab(ball.Position); cat.Button(CatButton.Left, true); break;
                    case 3: cat.Yarn = null; break;
                    case 4: cat.Scroll(1); break;
                    case 5: cat.VolumeChanged(); break;
                    case 6: cat.PortalTravel = false; break;
                    case 7: at = new(100, 1000); break;
                    case 8: at = new(260, 520); break;
                }
                for (int i = 0; i < 12; i++) { if (e == 1) at += new Vector2(6, 0); cat.Step(Dt, at, Screen, S); if (ball.Held) ball.Carry(cat.YarnSpot, new(at.X, at.Y / CatBrain.GroundY), Dt); }
                if (e is 1 or 2) quick &= !cat.Travelling && !cat.Pose.Away && cat.Pose.Height == 0;
                cat.Button(CatButton.Left, false); if (ball.Held) ball.Release();
                cat.Yarn = null; Run(cat, at, 4);
                bool fine = !cat.Travelling && cat.Sitting && Gap(cat, at) < 2 && cat.Pose is { Height: 0, Away: false, Rim: 0, Stretch: 0 } && !cat.Portals[0].Visible && !cat.Portals[1].Visible;
                if (!fine) { safe = false; bad = $"{events[e]} at frame {frame}"; }
            }
        Check("interruptions never leave it stuck or invisible", safe, safe ? $"{events.Length} kinds at 70 moments" : bad);
        Check("dragging or grabbing the yarn cuts the trip short", quick);
    }

    /// Drags the yarn around in quick curves with every design. It must stay at the paws, however fast.
    static void Carrying(string sheet)
    {
        const float big = 34; const int w = 230, h = 170, shots = 8;
        using var film = new Bitmap(w * shots, h * CatStyle.All.Length);
        using var g = Graphics.FromImage(film); g.Clear(Color.FromArgb(120, 140, 150));
        var yp = new YarnPainter(); float worst = 0; string where = ""; bool thrown = true, near = true;
        for (int row = 0; row < CatStyle.All.Length; row++)
        {
            var style = CatStyle.All[row];
            using var painter = new CatPainter(style);
            using var canvas = new Canvas((int)MathF.Ceiling(CatPainter.CanvasUnits * S));
            var ball = new Yarn { Position = new(960, 540 / CatBrain.GroundY) };
            var cat = new CatBrain { Yarn = ball, PawReach = style.PawReach };
            Run(cat, new(960, 540), 1);
            var ground = new Vector2(960, 540 / CatBrain.GroundY);
            ball.Grab(ground); cat.Button(CatButton.Left, true);
            int shot = 0; Vector2 at = default;
            for (float t = 0; t < 6; t += Dt)
            {
                float m = MathF.Min(t, 4);
                at = new Vector2(960 + 420 * MathF.Sin(m * 2.4f), 540 + 260 * MathF.Sin(m * 3.1f)); // up to 1300 px/s, then still
                ground = new(at.X, at.Y / CatBrain.GroundY);
                cat.Step(Dt, at, Screen, S);
                ball.Carry(cat.YarnSpot, ground, Dt); ball.Step(Dt, Screen, S, ground);
                painter.Paint(canvas, cat.Pose, S, 0, 0);
                var paws = (painter.Joint(7) + painter.Joint(8)) / 2;
                var middle = ball.ScreenPosition - cat.ScreenPosition - new Vector2(0, Yarn.Radius * S * MathF.Cos(CatBrain.Tilt));
                float gap = Vector2.Distance(paws, middle) / S - Yarn.Radius - style.Paw;
                if (t > 0.6f && gap > worst) { worst = gap; where = $"{style.Name} at {t:F1} s"; }
                if (shot < shots && t > 0.5f + shot * 0.62f)
                {
                    float x = (shot + .5f) * w, y = (row + .62f) * h; var d = (ball.ScreenPosition - cat.ScreenPosition) / S * big;
                    int n = YarnPainter.CanvasSize(big);
                    using (var c = new Canvas(n)) { yp.Paint(c, ball, big, n / 2f, n * YarnPainter.OriginY); g.DrawImage(c.Bitmap, new Rectangle((int)(x + d.X - n / 2f), (int)(y + d.Y - n * YarnPainter.OriginY), n, n)); }
                    Stamp(g, painter, cat.Pose, big, x, y);
                    shot++;
                }
            }
            var centre = ball.ScreenPosition - new Vector2(0, Yarn.Radius * S * MathF.Cos(CatBrain.Tilt));
            near &= Vector2.Distance(centre, at) < 0.6f * S;
            for (int i = 0; i < 10; i++) ball.Carry(cat.YarnSpot, ground += new Vector2(8, 3), Dt);
            ball.Release(); thrown &= ball.Velocity.X > 300 && ball.Velocity.Y > 100;
        }
        film.Save(System.IO.Path.ChangeExtension(sheet, null) + "-carry.png");
        Check("carried yarn always touches the paws, every design", worst < 0.08f, $"largest gap {MathF.Max(0, worst):F2} units, {where}");
        Check("at rest the carried yarn is at the pointer", near);
        Check("letting go while moving throws it", thrown);
    }

    /// Paints a cat onto a larger picture.
    static void Stamp(Graphics g, CatPainter painter, in Pose pose, float scale, float x, float y)
    {
        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * scale);
        using var canvas = new Canvas(n);
        painter.Paint(canvas, pose, scale, n / 2f, n * CatPainter.OriginY);
        g.DrawImage(canvas.Bitmap, new Rectangle((int)(x - n / 2f), (int)(y - n * CatPainter.OriginY), n, n));
    }

    /// How long one frame takes to draw.
    static void Speed(CatPainter painter)
    {
        using var canvas = new Canvas((int)MathF.Ceiling(CatPainter.CanvasUnits * S));
        double best = double.MaxValue;
        for (int round = 0; round < 12; round++)
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < 300; i++) { canvas.Clear(); painter.Paint(canvas, new Pose { Yaw = i * 0.1f, Phase = i * 0.2f, Stride = 1 }, S, 70, 98); }
            best = Math.Min(best, System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds / 300);
        }
        Check("drawing one frame takes under 0.3 ms", best < 0.3, $"{best:F3} ms");
    }

    /// Saves every sound as a file to listen to.
    public static void Sounds(string folder)
    {
        System.IO.Directory.CreateDirectory(folder);
        foreach (var c in Enum.GetValues<Cue>()) System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"{c.ToString().ToLowerInvariant()}.wav"), Sound.Wav(Sound.Make(c), 0.8f));
        foreach (var v in Enum.GetValues<Voice>()) System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"voice-{v.ToString().ToLowerInvariant()}.wav"), Sound.Wav(Sound.Make(Cue.Meow, v), 0.8f));
        // Each keyboard typing a short line: the same rhythm, so they can be compared.
        var rhythm = new[] { 0.13f, 0.11f, 0.16f, 0.10f, 0.12f, 0.30f, 0.11f, 0.14f, 0.10f, 0.12f, 0.13f, 0.35f, 0.12f, 0.10f, 0.15f, 0.11f };
        foreach (var k in Enum.GetValues<Keyboard>())
        {
            int rate = Sound.KeyRate(k), many = Sound.KeyVariants(k); var line = new float[(int)(3.2f * rate)]; float at = 0.1f; var pick = new Random(3); int last = 0;
            foreach (float gap in rhythm)
            {
                last = (last + 1 + pick.Next(many - 1)) % many;
                var key = k == Keyboard.Paw ? Sound.Make(Cue.Tap) : Sound.MakeKey(k, last); int from = (int)(at * rate);
                Array.Clear(line, from, line.Length - from); // a new key cuts off the one before, as in the program
                Array.Copy(key, 0, line, from, key.Length); at += gap;
            }
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"typing-{k.ToString().ToLowerInvariant()}.wav"), Sound.Wav(line, 0.8f, rate));
        }
    }

    /// Where the weight of a sound lies, in hertz: low for a thump, high for a click.
    static float Brightness(float[] s)
    {
        double weighted = 0, total = 0;
        for (int f = 100; f < Sound.Rate / 2; f += 100)
        {
            double re = 0, im = 0, w = Math.Tau * f / Sound.Rate;
            for (int i = 0; i < s.Length; i++) { re += s[i] * Math.Cos(w * i); im += s[i] * Math.Sin(w * i); }
            double power = re * re + im * im; weighted += power * f; total += power;
        }
        return (float)(weighted / total);
    }

    /// Writes the program icon in all the usual sizes.
    public static void IconFile(string path)
    {
        int[] sizes = { 16, 20, 24, 32, 48, 64, 256 };
        using var file = new System.IO.BinaryWriter(System.IO.File.Create(path));
        file.Write((short)0); file.Write((short)1); file.Write((short)sizes.Length);
        var images = new System.Collections.Generic.List<byte[]>();
        foreach (int n in sizes)
        {
            using var face = TrayMenu.Face(CatStyle.Default, n);
            using var m = new System.IO.MemoryStream();
            if (n == 256) face.Save(m, ImageFormat.Png);
            else
            {
                var w = new System.IO.BinaryWriter(m);
                w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32); w.Write(new byte[24]);
                for (int y = n - 1; y >= 0; y--) for (int x = 0; x < n; x++) w.Write(face.GetPixel(x, y).ToArgb());
                w.Write(new byte[(n + 31) / 32 * 4 * n]); // unused mask
            }
            images.Add(m.ToArray());
        }
        int at = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            file.Write((byte)sizes[i]); file.Write((byte)sizes[i]); file.Write((short)0); file.Write((short)1); file.Write((short)32);
            file.Write(images[i].Length); file.Write(at); at += images[i].Length;
        }
        foreach (var i in images) file.Write(i);
    }

    static void Phase3(string folder)
    {
        string file = System.IO.Path.Combine(folder, "settings-test.json");
        System.IO.File.Delete(file);
        Check("no settings file gives the defaults", Settings.Load(file) is { Design: "Bakpao", Coat: "Grey tabby", Size: "Medium", Sounds: "Off", HideInFullscreen: true });
        bool saved = new Settings { Design = "Anggora", Coat = "Calico", Size = "Large", Sounds = "Soft", HideInFullscreen = false }.Save(file);
        Check("settings survive a restart", saved && Settings.Load(file) is { Design: "Anggora", Coat: "Calico", Size: "Large", Sounds: "Soft", HideInFullscreen: false });
        bool sane = true;
        foreach (var text in new[] { "", "{ half a fi", "null", "[1]", "{\"Design\":\"Dog\",\"Size\":null,\"Coat\":\"Grey tabby\"}", "{\"HideInFullscreen\":\"maybe\"}" })
        {
            System.IO.File.WriteAllText(file, text);
            var s = Settings.Load(file);
            sane &= s is { Design: "Bakpao", Size: "Medium" } && s.Style() != null;
        }
        Check("damaged settings fall back to defaults", sane);
        System.IO.File.Delete(file);

        // Click every menu entry.
        var set = new Settings(); int changes = 0, pauses = 0, quits = 0; bool auto = false, ok = true;
        using var menu = new TrayMenu(set, () => changes++, () => pauses++, () => quits++, () => auto, v => auto = v);
        int clicks = 0;
        foreach (System.Windows.Forms.ToolStripItem top in menu.Items)
            if (top is System.Windows.Forms.ToolStripMenuItem { HasDropDownItems: true } parent)
                foreach (var item in System.Linq.Enumerable.OfType<System.Windows.Forms.ToolStripMenuItem>(parent.DropDownItems))
                {
                    if (!item.Available) continue;
                    item.PerformClick(); menu.Sync(); clicks++;
                    string value = (string)typeof(Settings).GetProperty(parent.Name).GetValue(set);
                    int ticked = 0; foreach (var i in System.Linq.Enumerable.OfType<System.Windows.Forms.ToolStripMenuItem>(parent.DropDownItems)) if (i.Checked && i.Available) ticked++;
                    ok &= value == item.Name && item.Checked && ticked == 1 && set.Style() != null && set.SizeFactor() > 0;
                }
        Check("every design, coat, size and sound choice works", ok && changes == clicks && clicks >= 27, $"{clicks} choices");
        menu.Items["Hide in fullscreen apps"].PerformClick(); menu.Items["Start with Windows"].PerformClick(); menu.Items["Type along with me"].PerformClick();
        menu.Items[0].PerformClick(); menu.Items[^1].PerformClick();
        Check("switches, pause and quit work", !set.HideInFullscreen && auto && set.TypeAlong && pauses == 1 && quits == 1);

        foreach (var st in CatStyle.All)
        {
            set.Design = st.Name; set.Coat = "Red"; menu.Sync();
            foreach (var c in st.Coats) { set.Coat = c.Name; ok &= set.Style().Coat == c && set.Style().Name == st.Name; }
        }
        Check("every design wears every coat it offers", ok, $"{CatStyle.All.Length} designs");

        // Picture of the menu, drawn without opening it.
        set.CopyFrom(new Settings()); menu.Sync();
        using (var bmp = new Bitmap(760, 620))
        {
            void Draw(System.Windows.Forms.ToolStripDropDown d, int x, int y)
            {
                d.CreateControl(); d.PerformLayout(); d.Size = d.GetPreferredSize(Size.Empty);
                d.DrawToBitmap(bmp, new Rectangle(x, y, d.Width, d.Height));
            }
            using (var g = Graphics.FromImage(bmp)) g.Clear(Color.Gray);
            Draw(menu, 10, 10);
            int x = 230, k = 0;
            foreach (System.Windows.Forms.ToolStripItem i in menu.Items)
                if (i is System.Windows.Forms.ToolStripMenuItem { HasDropDownItems: true } p) { Draw(p.DropDown, x + k % 2 * 270, 10 + k / 2 * 330); k++; }
            bmp.Save(System.IO.Path.Combine(folder, "menu.png"));
        }

        const string trial = "OyenSelfTest"; // never touches the real entry
        AutoStart.Set(true, trial); bool on = AutoStart.Get(trial); AutoStart.Set(false, trial);
        Check("startup entry can be added and removed", on && !AutoStart.Get(trial));

        foreach (var v in Enum.GetValues<Voice>())
        foreach (var c in Enum.GetValues<Cue>())
        {
            if (v != Voice.Cat && c != Cue.Meow) continue;
            var s = Sound.Make(c, v); float peak = 0, sum = 0, step = 0; bool finite = true;
            for (int i = 0; i < s.Length; i++) { finite &= float.IsFinite(s[i]); peak = MathF.Max(peak, MathF.Abs(s[i])); sum += s[i]; if (i > 0) step = MathF.Max(step, MathF.Abs(s[i] - s[i - 1])); }
            Check($"sound {c} ({v}): clean", finite && peak is > 0.3f and <= 0.81f && MathF.Abs(sum / s.Length) < 0.05f && MathF.Abs(s[^1]) < 0.01f && MathF.Abs(s[0]) < 0.1f, $"{s.Length / (float)Sound.Rate:F2} s, peak {peak:F2}");
        }

        var bright = new float[4]; var loud = new float[4]; bool clean = true, varied = true;
        foreach (var k in new[] { Keyboard.Membrane, Keyboard.Mechanical, Keyboard.Clicky })
        {
            float[] before = null;
            for (int i = 0; i < Sound.KeyVariants(k); i++)
            {
                var s = Sound.MakeKey(k, i); float peak = 0, sum = 0; bool finite = true;
                foreach (float v in s) { finite &= float.IsFinite(v); peak = MathF.Max(peak, MathF.Abs(v)); sum += v; }
                clean &= finite && peak is > 0.3f and <= 0.81f && MathF.Abs(sum / s.Length) < 0.01f && MathF.Abs(s[^1]) < 0.01f && MathF.Abs(s[0]) < 0.05f && s.Length < 0.2f * Sound.Rate;
                if (before != null) { float d = 0; for (int j = 0; j < s.Length; j++) d = MathF.Max(d, MathF.Abs(s[j] - before[j])); varied &= d > 0.05f; }
                before = s; bright[(int)k] += Brightness(s) / Sound.KeyVariants(k); loud[(int)k] += peak / Sound.KeyVariants(k);
            }
        }
        Check("keyboard sounds are clean, short, and no two presses are the same", clean && varied);
        Check("membrane is a dull thump, mechanical a clack, super clicky the brightest and loudest",
            bright[1] < 900 && bright[2] is > 1500 and < 3200 && bright[3] > 4000 && loud[1] < loud[2] && loud[2] < loud[3],
            $"weight at {bright[1]:F0} Hz, {bright[2]:F0} Hz, {bright[3]:F0} Hz");
        bool real = true; string lengths = "";
        foreach (var k in new[] { Keyboard.RealA, Keyboard.RealB })
        {
            float[] before = null; int rate = Sound.KeyRate(k);
            for (int i = 0; i < Sound.KeyVariants(k); i++)
            {
                var s = Sound.MakeKey(k, i); float peak = 0, early = 0; int first = -1;
                for (int j = 0; j < s.Length; j++) { float v = MathF.Abs(s[j]); peak = MathF.Max(peak, v); if (first < 0 && v > 0.08f) first = j; if (j < rate * 0.045f) early = MathF.Max(early, v); }
                real &= peak is > 0.3f and < 0.92f && MathF.Abs(s[0]) < 0.01f && MathF.Abs(s[^1]) < 0.01f && s.Length < 0.2f * rate && first < 0.006f * rate && early > 0.3f;
                if (before != null) real &= before.Length != s.Length || !before.AsSpan().SequenceEqual(s);
                var wav = Sound.Wav(s, 0.8f, rate); real &= BitConverter.ToInt32(wav, 24) == rate && wav.Length == 44 + 2 * s.Length;
                before = s; lengths += $"{1000 * s.Length / rate} ";
            }
        }
        Check("the recorded keys are single presses: they start at once, end in silence, and differ", real, $"{lengths}ms");
        bright[0] = Brightness(Sound.Make(Cue.Key));
        Check("the paw tap is still the plain typing sound", Sound.Make(Cue.Key).AsSpan().SequenceEqual(Sound.Make(Cue.Tap)) && new Settings().KeyboardKind() == Keyboard.Paw, $"weight at {bright[0]:F0} Hz");

        var heard = new System.Collections.Generic.List<Cue>();
        var cat = new CatBrain { OnCue = heard.Add };
        Run(cat, new(960, 540), 3);
        cat.Button(CatButton.Left, true); cat.Button(CatButton.Left, false); Run(cat, new(960, 540), 1);
        for (int i = 0; i < 5; i++) { cat.VolumeChanged(); Run(cat, new(960, 540), 0.1f); }
        for (float t = 0; t < 1.6f; t += Dt) cat.Step(Dt, new(960 + 260 * MathF.Sin(t * 4 * MathF.Tau), 540), Screen, S);
        Check("sounds play once per event, and a meow for every volume press", string.Join(",", heard) == "Tap,Meow,Meow,Meow,Meow,Meow,Purr,Dizzy", string.Join(",", heard));
        Meows();
        Middle();
        Rolls();
    }

    delegate Vector2 Script(CatBrain b, float t, float dt);

    static bool At(float t, float dt, float when) => t >= when && t - dt < when;

    /// Plays every reaction through the real behaviour code and draws each as a filmstrip.
    static void Reactions(CatPainter painter, string sheet)
    {
        Vector2 o = new(960, 540);
        Vector2 Swing(float t, float size, float rate) => t < 1.6f ? o + new Vector2(size * MathF.Sin(t * rate * MathF.Tau), 0) : o;
        var scripts = new (string Name, float Length, Func<CatBrain, bool> Expect, Script Play)[]
        {
            ("left click", 0.5f, b => b.Pose.ReachA > 0.9f, (b, t, dt) => { if (At(t, dt, .05f)) b.Button(CatButton.Left, true); if (At(t, dt, .12f)) b.Button(CatButton.Left, false); return o; }),
            ("right click", 0.5f, b => b.Pose.ReachB > 0.9f, (b, t, dt) => { if (At(t, dt, .05f)) b.Button(CatButton.Right, true); if (At(t, dt, .12f)) b.Button(CatButton.Right, false); return o; }),
            ("middle click", 0.9f, b => b.Pose.Height > 0.9f && b.Pose.Belt == 0, (b, t, dt) => { if (At(t, dt, .05f)) b.Button(CatButton.Middle, true); if (At(t, dt, .12f)) b.Button(CatButton.Middle, false); return o; }),
            ("middle hold", 2.6f, b => b.Pose is { Belt: > 0.9f, Run: > 0.5f, Height: 0 }, (b, t, dt) => { if (At(t, dt, .05f)) b.Button(CatButton.Middle, true); if (At(t, dt, 2f)) b.Button(CatButton.Middle, false); return o + new Vector2(220 * Math.Clamp(t - .5f, 0, 1), 0); }),
            ("drag", 2.2f, b => b.Pose.Crouch > 0.9f, (b, t, dt) => { if (At(t, dt, .05f)) b.Button(CatButton.Left, true); if (At(t, dt, 1.5f)) b.Button(CatButton.Left, false); return o + new Vector2(260 * Math.Clamp(t - .15f, 0, 1.2f), 0); }),
            ("scroll", 1.8f, b => b.Pose.Ball > 0.9f, (b, t, dt) => { if (t < 1 && (int)(t / .1f) != (int)((t - dt) / .1f)) b.Scroll(-1); return o; }),
            ("volume", 1.3f, b => b.Pose.Meow > 0.9f, (b, t, dt) => { if (At(t, dt, .05f)) b.VolumeChanged(); return o; }),
            ("shake gently", 3.4f, b => b.Pose.Happy > 0.9f, (b, t, dt) => Swing(t, 60, 2.6f)),
            ("shake hard", 6f, b => b.Pose.Dizzy > 0.9f, (b, t, dt) => Swing(t, 260, 4f)),
            ("busy", 2f, b => b.Pose.Busy > 0.9f, (b, t, dt) => { b.SetBusy(t < 1.3f); return o; }),
            ("nap, then wake", 25f, b => b.Pose.Nap > 0.9f, (b, t, dt) => t < 24 ? o : o + new Vector2(90, 40)),
        };

        const int columns = 12, cell = 190;
        const float big = 46;
        using var film = new Bitmap(columns * cell, scripts.Length * cell);
        using var fg = Graphics.FromImage(film);
        fg.Clear(Color.FromArgb(120, 140, 150));
        int n = (int)MathF.Ceiling(CatPainter.CanvasUnits * S);
        using var canvas = new Canvas(n);

        for (int row = 0; row < scripts.Length; row++)
        {
            var (name, length, expect, play) = scripts[row];
            var cat = new CatBrain();
            Run(cat, o, 3);
            var last = new Vector2[CatPainter.JointCount];
            bool seen = false, clipped = false; float jump = 0, jumpAt = 0; int shot = 0, joint = 0;
            float from = name.StartsWith("nap") ? 19.5f : 0;
            for (float t = 0; t < length; t += Dt)
            {
                var c = play(cat, t, Dt);
                cat.Step(Dt, c, Screen, S);
                seen |= expect(cat);
                canvas.Clear();
                painter.Paint(canvas, cat.Pose, S, n / 2f, n * CatPainter.OriginY);
                clipped |= canvas.TouchesEdge();
                for (int j = 0; j < last.Length; j++)
                {
                    var at = painter.Joint(j);
                    float d = Vector2.Distance(at, last[j]) / S;
                    if (t > 0 && d > jump) { jump = d; jumpAt = t; joint = j; }
                    last[j] = at;
                }
                if (shot < columns && t >= from + (length - from) * (shot + 0.5f) / columns)
                    Stamp(fg, painter, cat.Pose with { Dot = cat.Pose.Dot * big / S }, big, (shot++ + .5f) * cell, (row + .80f) * cell);
            }
            Check($"{name}: reacts", seen);
            Check($"{name}: no snapping", jump < 0.45f, $"largest step {jump:F2} (joint {joint}, {jumpAt:F2} s)");
            Check($"{name}: fits its window", !clipped);
            Run(cat, o, 8);
            Check($"{name}: settles again", cat.Sitting && !cat.Napping && cat.Pose is { Ball: 0, Dizzy: 0, Happy: 0, Crouch: 0, Busy: 0, Meow: 0, ReachA: 0, ReachB: 0, PawsUp: 0, Height: 0, Stretch: 0, Belt: 0 });
        }
        film.Save(sheet);

        // Things that must not set anything off.
        var calm = new CatBrain(); bool oops = false;
        for (float t = 0; t < 20; t += Dt)
        {
            calm.Step(Dt, o + new Vector2(500 * MathF.Sin(t * 1.3f) + 200 * MathF.Sin(t * 3.1f), 300 * MathF.Sin(t * 1.9f)), Screen, S);
            oops |= calm.IsHappy || calm.IsDizzy;
        }
        Check("ordinary movement is not a shake", !oops);
        var drawing = new CatBrain(); drawing.Step(Dt, o, Screen, S); drawing.Button(CatButton.Left, true); oops = false;
        for (float t = 0; t < 2; t += Dt) { drawing.Step(Dt, Swing(t, 260, 4), Screen, S); oops |= drawing.IsHappy || drawing.IsDizzy; }
        Check("scribbling with the button down is not a shake", !oops && drawing.Dragging);
        var flash = new CatBrain(); flash.SetBusy(true); Run(flash, o, 0.15f); flash.SetBusy(false); Run(flash, o, 0.1f);
        Check("short busy flashes are ignored", flash.Pose.Busy == 0);
        var storm = new CatBrain(); var rng = new Random(3); bool finite = true;
        for (int i = 0; i < 30000; i++)
        {
            int k = rng.Next(40);
            if (k < 6) storm.Button((CatButton)(k / 2), k % 2 == 0); else if (k == 6) storm.Scroll(rng.Next(-9, 10)); else if (k == 7) storm.VolumeChanged(); else if (k == 8) storm.SetBusy(rng.Next(2) == 0);
            storm.Step(Dt, new(rng.Next(1920), rng.Next(1080)), Screen, S);
            var p = storm.Pose;
            finite &= float.IsFinite(p.Yaw + p.Phase + p.Spin + p.Ball + p.Dizzy + p.Crouch + storm.ScreenPosition.X);
        }
        foreach (CatButton b in Enum.GetValues<CatButton>()) storm.Button(b, false);
        storm.SetBusy(false); Run(storm, o, 8);
        Check("random events never break it", finite && storm.Sitting);
    }
}
