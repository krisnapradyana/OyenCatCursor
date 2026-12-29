using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Oyen;

public enum Cue { Tap, Meow, Purr, Dizzy, Whoop, Pop, Swish, Key, Crunch }

/// What the cat's keyboard sounds like. Paw is the soft pat that clicks make too.
public enum Keyboard { Paw, Membrane, Mechanical, Clicky, RealA, RealB }

/// Small sounds, calculated by the program itself. Only the two real keyboards are recordings (see sounds/cut.py).
static class Sound
{
    public const int Rate = 22050;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(IntPtr sound, IntPtr module, int flags);

    static readonly object Gate = new();
    static byte[][] _clips; // pinned WAV files, because Windows reads them while they play
    static float _level;
    static Voice _voice;
    static Keyboard _keyboard;
    static byte[][] _keys;  // a few slightly different presses of the chosen keyboard; null for the paw
    static int _key;
    static long _longUntil; // a meow or another long sound plays until then
    static readonly Random Pick = new();

    /// How many different presses a keyboard has, and how fast their samples follow each other.
    public static int KeyVariants(Keyboard keyboard) => keyboard is Keyboard.RealA or Keyboard.RealB ? 7 : 5;
    public static int KeyRate(Keyboard keyboard) => keyboard is Keyboard.RealA or Keyboard.RealB ? 44100 : Rate;

    /// 0 switches sound off.
    public static void SetLevel(float level, Voice voice = Voice.Cat, Keyboard keyboard = Keyboard.Paw)
    {
        lock (Gate)
        {
            if (level == _level && voice == _voice && keyboard == _keyboard) return;
            PlaySoundW(IntPtr.Zero, IntPtr.Zero, 0); // stop before replacing what may be playing
            _level = level; _voice = voice; _keyboard = keyboard;
            _clips = null; _keys = null;
            if (level <= 0) return;
            var cues = Enum.GetValues<Cue>();
            _clips = new byte[cues.Length][];
            foreach (var c in cues) _clips[(int)c] = Wav(Make(c, voice), level);
            if (keyboard == Keyboard.Paw) return;
            var keys = new byte[KeyVariants(keyboard)][];
            for (int i = 0; i < keys.Length; i++) keys[i] = Wav(MakeKey(keyboard, i), level, KeyRate(keyboard));
            _keys = keys;
        }
    }

    public static void Play(Cue cue)
    {
        lock (Gate)
        {
            if (_clips == null) return;
            long now = Environment.TickCount64;
            if (cue == Cue.Key && _keys != null)
            {
                // A key cuts off the key before it, as on a real keyboard, but never a longer sound.
                if (now < _longUntil) return;
                _key = (_key + 1 + Pick.Next(_keys.Length - 1)) % _keys.Length; // never the same press twice in a row
                PlaySoundW(Marshal.UnsafeAddrOfPinnedArrayElement(_keys[_key], 0), IntPtr.Zero, 0x1 | 0x2 | 0x4);
                return;
            }
            if (cue == Cue.Key) cue = Cue.Tap;
            else if (cue is not (Cue.Tap or Cue.Crunch)) _longUntil = now + (_clips[(int)cue].Length - 44) * 500L / Rate;
            // Taps never cut off a longer sound.
            int flags = 0x1 | 0x2 | 0x4 | (cue is Cue.Tap or Cue.Crunch ? 0x10 : 0); // async, no default beep, from memory, no interrupt
            PlaySoundW(Marshal.UnsafeAddrOfPinnedArrayElement(_clips[(int)cue], 0), IntPtr.Zero, flags);
        }
    }

    /// A few key presses in a row, to hear a keyboard when it is chosen.
    public static void Preview()
    {
        System.Threading.Tasks.Task.Run(() => { for (int i = 0; i < 5; i++) { Play(Cue.Key); System.Threading.Thread.Sleep(i == 2 ? 230 : 125); } });
    }

    /// One press and release of a key. Each variant is a slightly different key of the same keyboard.
    public static float[] MakeKey(Keyboard keyboard, int variant)
    {
        if (keyboard is Keyboard.RealA or Keyboard.RealB) return Recorded($"{(keyboard == Keyboard.RealA ? "real-a" : "real-b")}-{variant + 1}.wav");
        var r = new Random(40 + variant);
        float tune = 1 + (r.NextSingle() - 0.5f) * 0.16f, force = 0.85f + 0.15f * r.NextSingle(), held = 0.082f + 0.02f * r.NextSingle();
        switch (keyboard)
        {
            case Keyboard.Membrane:
            {
                // A rubber dome on a plastic sheet: a dull thump, and hardly anything on the way up.
                var s = new float[(int)(0.15f * Rate)];
                Noise(s, 0, force, 520 * tune, 700, 95, r);
                Ring(s, 0, 0.9f * force, 165 * tune, 55);
                Ring(s, 0.001f, 0.35f * force, 410 * tune, 90);
                Noise(s, held, 0.22f, 900 * tune, 900, 130, r);
                Ring(s, held, 0.12f, 230 * tune, 80);
                return Level(s, 0.55f * force);
            }
            case Keyboard.Mechanical:
            {
                // The stem hits the bottom of the switch (a clack on a deep "thock" of the case), then the top on release.
                var s = new float[(int)(0.17f * Rate)];
                Noise(s, 0, force, 2100 * tune, 1500, 170, r);
                Ring(s, 0, 0.26f * force, 300 * tune, 70);
                Ring(s, 0.0005f, 0.50f * force, 1250 * tune, 140);
                Ring(s, 0.0005f, 0.40f * force, 2900 * tune, 230);
                Noise(s, held, 0.50f, 3100 * tune, 1800, 230, r);
                Ring(s, held, 0.10f, 420 * tune, 95);
                Ring(s, held, 0.20f, 1900 * tune, 200);
                return Level(s, 0.62f * force);
            }
            default:
            {
                // A click switch: a thin metal leaf snaps just before the bottom, and snaps again on the way up.
                var s = new float[(int)(0.18f * Rate)];
                void Click(float at, float size)
                {
                    Ring(s, at, size, 4300 * tune, 420); Ring(s, at, 0.7f * size, 6350 * tune, 520); Ring(s, at, 0.4f * size, 8100 * tune, 650);
                    Noise(s, at, 0.6f * size, 5200 * tune, 3000, 900, r);
                }
                Click(0, force);
                float bottom = 0.011f;
                Noise(s, bottom, 0.60f * force, 2700 * tune, 1600, 210, r);
                Ring(s, bottom, 0.16f * force, 340 * tune, 80);
                Ring(s, bottom, 0.30f * force, 1500 * tune, 150);
                Click(held, 0.70f);
                Noise(s, held + 0.008f, 0.40f, 3300 * tune, 1900, 240, r);
                Ring(s, held + 0.008f, 0.08f, 460 * tune, 100);
                return Level(s, 0.72f * force);
            }
        }
    }

    /// A recorded key press, kept inside the program. The files are always 44100 Hz, mono, 16 bit with a 44 byte header.
    static float[] Recorded(string name)
    {
        using var file = typeof(Sound).Assembly.GetManifestResourceStream(name) ?? throw new System.IO.FileNotFoundException(name);
        var bytes = new byte[file.Length]; file.ReadExactly(bytes);
        var s = new float[(bytes.Length - 44) / 2];
        for (int i = 0; i < s.Length; i++) s[i] = BitConverter.ToInt16(bytes, 44 + i * 2) / 32768f;
        return s;
    }

    /// Adds a burst of noise around one pitch, starting at a given second and dying away.
    static void Noise(float[] to, float at, float size, float frequency, float width, float decay, Random noise)
    {
        int from = (int)(at * Rate), n = Math.Min(to.Length - from, (int)(7f / decay * Rate));
        if (n <= 0) return;
        var part = new float[n]; var band = new Resonance(); float max = 1e-6f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            part[i] = band.Next(noise.NextSingle() * 2 - 1, frequency, width) * MathF.Min(1, t / 0.0004f) * MathF.Exp(-t * decay);
            max = MathF.Max(max, MathF.Abs(part[i]));
        }
        for (int i = 0; i < n; i++) to[from + i] += part[i] * size / max;
    }

    /// Adds a ringing tone that dies away, as a hard part does when it is struck.
    static void Ring(float[] to, float at, float size, float frequency, float decay)
    {
        if (frequency > Rate * 0.45f) return;
        int from = (int)(at * Rate);
        for (int i = 0; from + i < to.Length; i++)
        {
            float t = i / (float)Rate, level = MathF.Exp(-t * decay);
            if (level < 0.001f) break;
            to[from + i] += MathF.Sin(t * frequency * MathF.Tau) * level * size;
        }
    }

    static float[] Level(float[] s, float peak)
    {
        float max = 1e-6f, mean = 0;
        foreach (float v in s) mean += v / s.Length;
        for (int i = 0; i < s.Length; i++) { s[i] -= mean; max = MathF.Max(max, MathF.Abs(s[i])); }
        int fade = Rate / 200, rise = Rate / 2000;
        for (int i = 0; i < s.Length; i++) s[i] *= peak / max * MathF.Min(1, (s.Length - 1 - i) / (float)fade) * MathF.Min(1, i / (float)rise);
        return s;
    }

    public static float[] Make(Cue cue, Voice voice = Voice.Cat) => cue switch
    {
        Cue.Tap or Cue.Key => Tap(),
        Cue.Meow => voice switch
        {
            Voice.Dog => Call(0.24f, 0.10f, new(330, 430, 300, 190), new(600, 950, 750, 420), new(1300, 1600, 1250, 900), 0.35f),
            Voice.Fox => Call(0.34f, 0.12f, new(720, 1050, 900, 560), new(900, 1500, 1300, 800), new(2300, 2900, 2400, 1700), 0.25f),
            Voice.Small => Call(0.16f, 0.07f, new(1250, 1700, 1500, 1150), new(1300, 1800, 1600, 1200), new(3000, 3600, 3200, 2600), 0.05f),
            _ => Call(0.62f, 0.22f, new(480, 690, 640, 400), new(420, 850, 980, 480), new(1500, 2350, 1500, 950), 0),
        }, 
        Cue.Purr => Purr(),
        Cue.Whoop => Slide(0.26f, 620, 150, 0.45f),
        Cue.Pop => Slide(0.15f, 240, 780, 0.55f),
        Cue.Swish => Swish(),
        Cue.Crunch => Crunch(),
        _ => Dizzy(),
    };

    public static byte[] Wav(float[] samples, float level, int rate = Rate)
    {
        var b = GC.AllocateArray<byte>(44 + samples.Length * 2, true);
        void Text(int at, string s) { for (int i = 0; i < s.Length; i++) b[at + i] = (byte)s[i]; }
        void Int(int at, int v) => BitConverter.TryWriteBytes(b.AsSpan(at), v);
        void Short(int at, int v) => BitConverter.TryWriteBytes(b.AsSpan(at), (short)v);
        Text(0, "RIFF"); Int(4, b.Length - 8); Text(8, "WAVEfmt "); Int(16, 16); Short(20, 1); Short(22, 1);
        Int(24, rate); Int(28, rate * 2); Short(32, 2); Short(34, 16); Text(36, "data"); Int(40, samples.Length * 2);
        for (int i = 0; i < samples.Length; i++) Short(44 + i * 2, (int)(Math.Clamp(samples[i] * level, -1, 1) * 32000));
        return b;
    }

    /// Soft paw pat.
    static float[] Tap()
    {
        var noise = new Random(2); float phase = 0, low = 0;
        return Render(0.09f, 0.5f, t =>
        {
            phase += (150 + 130 * MathF.Exp(-t * 70)) / Rate;
            low += (noise.NextSingle() * 2 - 1 - low) * 0.25f;
            return MathF.Sin(phase * MathF.Tau) * MathF.Exp(-t * 55) + low * 0.5f * MathF.Exp(-t * 160);
        });
    }

    /// A buzzing voice through two moving mouth resonances. Each path has four values over time.
    static float[] Call(float length, float release, Vector4 pitch, Vector4 throatPath, Vector4 mouthPath, float rough)
    {
        var throat = new Resonance(); var mouth = new Resonance(); var noise = new Random(9); float phase = 0;
        return Render(length, 0.8f, t =>
        {
            float k = t / length;
            phase += Curve(k, pitch) * (1 + 0.012f * MathF.Sin(t * 38)) / Rate; phase -= MathF.Floor(phase);
            float voice = MathF.Pow(1 - phase, 3) * 2 - 0.5f + rough * (noise.NextSingle() - 0.5f);
            float envelope = MathF.Min(1, t / MathF.Min(0.05f, length * 0.12f)) * MathF.Min(1, (length - t) / release);
            return (throat.Next(voice, Curve(k, throatPath), 110) + 0.55f * mouth.Next(voice, Curve(k, mouthPath), 170) + 0.10f * voice) * envelope;
        });
    }

    /// Low rumble, pulsing about 25 times a second, breathing in and out.
    static float[] Purr()
    {
        const float length = 1.5f;
        var noise = new Random(5); float a = 0, b = 0;
        return Render(length, 0.55f, t =>
        {
            a += (noise.NextSingle() * 2 - 1 - a) * 0.11f; b += (a - b) * 0.11f;
            float pulse = MathF.Pow(0.5f + 0.5f * MathF.Sin(t * MathF.Tau * 25), 2);
            float tone = 0.05f * MathF.Sin(t * MathF.Tau * 100);
            float breath = 0.65f + 0.35f * MathF.Sin(t * MathF.Tau * 0.9f);
            return (b + tone) * (0.15f + pulse) * breath * MathF.Min(1, t / 0.12f) * MathF.Min(1, (length - t) / 0.3f);
        });
    }

    /// Soft tone gliding from one pitch to another: falling in, popping out.
    static float[] Slide(float length, float from, float to, float peak)
    {
        float phase = 0;
        return Render(length, peak, t =>
        {
            float k = t / length;
            phase += from * MathF.Pow(to / from, k * k * (3 - 2 * k)) / Rate;
            return (MathF.Sin(phase * MathF.Tau) + 0.25f * MathF.Sin(phase * 2 * MathF.Tau)) * MathF.Min(1, t / 0.012f) * MathF.Min(1, (length - t) / (length * 0.45f));
        });
    }

    /// Dry kibble between teeth, or falling into a bowl: a few small cracks close together.
    static float[] Crunch()
    {
        var s = new float[(int)(0.16f * Rate)]; var r = new Random(21);
        for (int i = 0; i < 6; i++) Noise(s, 0.002f + i * 0.019f + 0.008f * r.NextSingle(), 0.4f + 0.6f * r.NextSingle(), 1500 + 1500 * r.NextSingle(), 1200, 230, r);
        return Level(s, 0.36f);
    }

    /// A short rush of air that swells and dies away, getting brighter in the middle.
    static float[] Swish()
    {
        const float length = 0.30f;
        var noise = new Random(7); var air = new Resonance();
        return Render(length, 0.42f, t =>
        {
            float k = t / length, swell = MathF.Sin(MathF.PI * MathF.Pow(k, 0.7f));
            return air.Next(noise.NextSingle() * 2 - 1, 700 + 1500 * swell, 500) * swell * swell;
        });
    }

    /// Wobbly falling whistle.
    static float[] Dizzy()
    {
        const float length = 1.1f; float phase = 0;
        return Render(length, 0.45f, t =>
        {
            float k = t / length;
            phase += (950 - 620 * k) * (1 + 0.10f * MathF.Sin(t * MathF.Tau * 7)) / Rate;
            return (MathF.Sin(phase * MathF.Tau) + 0.2f * MathF.Sin(phase * 2 * MathF.Tau)) * MathF.Min(1, t / 0.03f) * MathF.Min(1, (length - t) / 0.35f);
        });
    }

    static float[] Render(float seconds, float peak, Func<float, float> at)
    {
        var s = new float[(int)(seconds * Rate)];
        float max = 1e-6f;
        for (int i = 0; i < s.Length; i++) { s[i] = at(i / (float)Rate); max = MathF.Max(max, MathF.Abs(s[i])); }
        int fade = Rate / 200; // 5 ms, so it never ends in a click
        for (int i = 0; i < s.Length; i++) s[i] *= peak / max * MathF.Min(1, (s.Length - 1 - i) / (float)fade);
        return s;
    }

    /// Smooth path through four evenly spaced values.
    static float Curve(float k, Vector4 v)
    {
        var (a, b, c, d) = (v.X, v.Y, v.Z, v.W);
        float t = Math.Clamp(k, 0, 1) * 3; int i = Math.Min(2, (int)t); t -= i; t = t * t * (3 - 2 * t);
        return i == 0 ? a + (b - a) * t : i == 1 ? b + (c - b) * t : c + (d - c) * t;
    }

    sealed class Resonance
    {
        float _1, _2;
        public float Next(float x, float frequency, float width)
        {
            float r = MathF.Exp(-MathF.PI * width / Rate);
            float y = (1 - r) * x + 2 * r * MathF.Cos(MathF.Tau * frequency / Rate) * _1 - r * r * _2;
            _2 = _1; _1 = y;
            return y;
        }
    }
}
