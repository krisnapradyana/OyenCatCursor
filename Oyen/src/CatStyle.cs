using System;
using System.Drawing;
using System.Numerics;

namespace Oyen;

public enum Eyes { Dots, Stare }
public enum Markings { Tabby, Calico, Tuxedo, Plain, Spots }
public enum Voice { Cat, Dog, Fox, Small }

/// Fur colours and markings.
public sealed record Coat(string Name, Color Fur, Color Head, Color Shade, Color Mark, Color Light, Markings Markings = Markings.Tabby, Color? Paw = null, Color? Tip = null)
{
    static Color C(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
    public static readonly Coat Orange = new("Orange tabby", C(0xE8863A), C(0xF09245), C(0xCF6F2A), C(0xB2561E), C(0xFFE8CD));
    public static readonly Coat Grey = new("Grey tabby", C(0x8E97A3), C(0x9DA6B1), C(0x747D89), C(0x555D69), C(0xF1F2F2));
    public static readonly Coat Calico = new("Calico", C(0xFBF1E4), C(0xFFF8EE), C(0xE6D6C4), C(0x4A3F3D), C(0xFFFFFF), Markings.Calico);
    public static readonly Coat Tuxedo = new("Tuxedo", C(0x3E4350), C(0x484E5C), C(0x2F333E), C(0x2A2D37), C(0xFBF7F0), Markings.Tuxedo);
    public static readonly Coat[] Cats = { Orange, Grey, Calico, Tuxedo };
    public static readonly Coat[] Foxes =
    {
        new("Red", C(0xD9652B), C(0xE37335), C(0xB94F1F), C(0x4A3430), C(0xFFF3E4), Markings.Plain, C(0x4A3430)),
        new("Arctic", C(0xCFDAE6), C(0xDCE5EE), C(0xB4C2D1), C(0x9AA8B8), C(0xFFFFFF), Markings.Plain),
    };
    public static readonly Coat[] Rabbits =
    {
        new("Snow", C(0xE3D8CE), C(0xEEE5DC), C(0xCDBFB2), C(0xE9B9B4), C(0xFFFFFF), Markings.Plain),
        new("Cocoa", C(0xA67B5B), C(0xB4896A), C(0x8A6347), C(0x7A553C), C(0xF6E8D8), Markings.Plain),
        new("Dutch", C(0x5B5F6B), C(0x676C79), C(0x484C57), C(0x484C57), C(0xFBF7F0), Markings.Tuxedo),
    };
    public static readonly Coat[] Dogs =
    {
        new("Golden", C(0xDFA655), C(0xE9B466), C(0xC38A3C), C(0xB97C33), C(0xFFF0D6), Markings.Plain),
        new("Choco", C(0x7B5240), C(0x895E4A), C(0x633F30), C(0x573628), C(0xF0D9C0), Markings.Plain),
        new("Patches", C(0xF4ECE1), C(0xFBF5EC), C(0xDDD0C0), C(0x9A6540), C(0xFFFFFF), Markings.Spots),
    };
    public static readonly Coat[] Deer = { new("Forest", C(0xA9653A), C(0xB67245), C(0x8A4F2B), C(0x6E3E22), C(0xFBE9D2), Markings.Tuxedo, C(0x4F3323)) };
}

/// Body shape. The defaults are the phase 1 cat; poses are adapted to whatever shape is chosen.
public sealed record CatStyle(string Name, string About)
{
    public Coat Coat { get; init; } = Coat.Orange;
    public float HeadR { get; init; } = 0.43f;
    public float Cheek { get; init; }              // radius of the cheek bulges, 0 = none
    public float Body { get; init; } = 1;          // thickness
    public float Length { get; init; } = 1;
    public float Height { get; init; } = 1;        // leg length
    public float Neck { get; init; } = 0.24f;
    public float Leg { get; init; } = 0.115f;
    public float Paw { get; init; } = 0.115f;
    public float EarTip { get; init; } = 0.62f;
    public float EarOut { get; init; } = 0.33f;
    public float EarBase { get; init; } = 0.17f;
    public float EarAt { get; init; } = 0.24f;     // how far apart the ears start
    public float EyeSize { get; init; } = 1;
    public Vector3 TailR { get; init; } = new(0.11f, 0.10f, 0.085f); // root, middle, tip
    public float TailLength { get; init; } = 1;
    public Eyes Eyes { get; init; }
    public bool Detailed { get; init; } = true;    // tail rings; quiet face with only eyes
    public Coat[] Coats { get; init; } = Coat.Cats;
    public float EarRoot { get; init; } = 0.26f;   // height the ears start at
    public float EarRound { get; init; } = 0.04f;  // radius of the ear tip
    public bool DarkEars { get; init; }
    public float Snout { get; init; }              // how far the nose sticks out, 0 = none
    public float SnoutR { get; init; } = 0.17f;
    public bool Puff { get; init; }                // a round puff instead of a tail
    public float Headroom { get; init; }           // extra space for tall ears below hearts and bubbles
    public string Says { get; init; } = "Meow!"; // spelled louder as the volume goes up, see CatPainter.Shout
    public Voice Voice { get; init; } = Voice.Cat;
    public bool Fluffy { get; init; }              // cheek tufts and chest ruff

    public static readonly CatStyle Classic = new("Original", "first version") { Detailed = false };
    public static readonly CatStyle Chubby = new("Bakpao", "chubby")
    {
        HeadR = 0.56f, Cheek = 0.30f, Body = 1.18f, Length = 0.80f, Height = 0.62f, Neck = 0.34f, Leg = 0.15f, Paw = 0.155f,
        EarTip = 0.86f, EarOut = 0.44f, EarBase = 0.25f, EarAt = 0.26f, EyeSize = 1.08f, TailR = new(0.13f, 0.13f, 0.13f), TailLength = 0.72f, Eyes = Eyes.Stare,
    };
    public static readonly CatStyle Sleek = new("Kampung", "slim, long tail")
    {
        HeadR = 0.37f, Cheek = 0.17f, Body = 0.80f, Length = 1.10f, Height = 1.16f, Neck = 0.19f, Leg = 0.085f, Paw = 0.10f,
        EarTip = 0.74f, EarOut = 0.33f, EarBase = 0.20f, EarAt = 0.22f, EyeSize = 1.12f, TailR = new(0.085f, 0.075f, 0.065f), TailLength = 1.18f, Eyes = Eyes.Stare,
    };
    public static readonly CatStyle Fluff = new("Anggora", "fluffy")
    {
        HeadR = 0.49f, Cheek = 0.27f, Body = 1.16f, Length = 0.94f, Height = 0.84f, Neck = 0.33f, Leg = 0.135f, Paw = 0.14f,
        EarTip = 0.76f, EarOut = 0.42f, EarBase = 0.23f, EarAt = 0.25f, EyeSize = 1.08f, TailR = new(0.13f, 0.24f, 0.12f), TailLength = 1f, Eyes = Eyes.Stare, Fluffy = true,
    };
    /// The cat the app uses. Change the design or coat here.
    public static readonly CatStyle Default = Chubby with { Coat = Coat.Grey };
    public static readonly CatStyle Fox = new("Rubah", "fox")
    {
        Coats = Coat.Foxes, Coat = Coat.Foxes[0], Says = "Wauw!", Voice = Voice.Fox, HeadR = 0.45f, Cheek = 0.22f, Body = 0.95f, Length = 1.0f, Height = 0.90f, Neck = 0.27f, Leg = 0.105f, Paw = 0.12f,
        EarTip = 0.84f, EarOut = 0.44f, EarBase = 0.22f, EarAt = 0.27f, TailR = new(0.12f, 0.25f, 0.10f), TailLength = 1.05f, Eyes = Eyes.Stare, EyeSize = 0.92f, Snout = 0.24f, SnoutR = 0.15f,
    };
    public static readonly CatStyle Rabbit = new("Kelinci", "rabbit")
    {
        Coats = Coat.Rabbits, Coat = Coat.Rabbits[0], Says = "Nyuk!", Voice = Voice.Small, HeadR = 0.48f, Cheek = 0.26f, Body = 1.12f, Length = 0.74f, Height = 0.60f, Neck = 0.30f, Leg = 0.13f, Paw = 0.15f,
        EarTip = 1.28f, EarOut = 0.30f, EarBase = 0.15f, EarAt = 0.18f, EarRound = 0.12f, Eyes = Eyes.Stare, EyeSize = 0.98f, Puff = true, Headroom = 0.55f,
    };
    public static readonly CatStyle Dog = new("Guguk", "puppy")
    {
        Coats = Coat.Dogs, Coat = Coat.Dogs[0], Says = "Guk!", Voice = Voice.Dog, HeadR = 0.50f, Cheek = 0.24f, Body = 1.08f, Length = 0.92f, Height = 0.78f, Neck = 0.31f, Leg = 0.14f, Paw = 0.15f,
        EarTip = -0.16f, EarOut = 0.60f, EarBase = 0.17f, EarAt = 0.40f, EarRoot = 0.28f, EarRound = 0.15f, DarkEars = true, TailR = new(0.11f, 0.11f, 0.09f), TailLength = 0.8f, Eyes = Eyes.Stare, EyeSize = 0.95f, Snout = 0.20f, SnoutR = 0.21f,
    };
    public static readonly CatStyle MouseDeer = new("Kancil", "mouse-deer")
    {
        Coats = Coat.Deer, Coat = Coat.Deer[0], Says = "Cit!", Voice = Voice.Small, HeadR = 0.38f, Cheek = 0.16f, Body = 0.98f, Length = 0.92f, Height = 1.02f, Neck = 0.20f, Leg = 0.065f, Paw = 0.08f,
        EarTip = 0.56f, EarOut = 0.46f, EarBase = 0.12f, EarAt = 0.27f, EarRound = 0.09f, TailR = new(0.09f, 0.08f, 0.06f), TailLength = 0.35f, Eyes = Eyes.Stare, EyeSize = 1.2f, Snout = 0.26f, SnoutR = 0.13f, Puff = true,
    };
    public static readonly CatStyle[] Cats = { Classic, Chubby, Sleek, Fluff }, Animals = { Fox, Rabbit, Dog, MouseDeer };
    public static readonly CatStyle[] All = [.. Cats, .. Animals];

    /// How far in front of the body the paws end when they hold the yarn (see CatPainter.Fit).
    public float PawReach => (Name == Classic.Name ? 1.52f : 0.6f * Length + 0.92f) + Paw;

    /// This design in the named coat, or in its own usual coat if it does not come in that one.
    public CatStyle InCoat(string name) => this with { Coat = Array.Find(Coats, c => c.Name == name) ?? (Name == Default.Name ? Default.Coat : Coat) };
}
