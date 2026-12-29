using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;

namespace Oyen;

/// The user's choices, kept in oyen-settings.json next to the program.
public sealed class Settings
{
    public static readonly (string Name, float Factor)[] Sizes = { ("Small", 0.75f), ("Medium", 1f), ("Large", 1.4f), ("Extra large", 1.9f) };
    public static readonly (string Name, float Level)[] Volumes = { ("Off", 0f), ("Soft", 0.35f), ("Normal", 0.8f) };

    public static readonly (string Name, Keyboard Kind)[] Keyboards = { ("Paw tap", Oyen.Keyboard.Paw), ("Membrane", Oyen.Keyboard.Membrane), ("Mechanical", Oyen.Keyboard.Mechanical), ("Super clicky", Oyen.Keyboard.Clicky), ("Real mechanical 1", Oyen.Keyboard.RealA), ("Real mechanical 2", Oyen.Keyboard.RealB) };

    public const string Out = "Follows the pointer", InHouse = "In its house", InCarrier = "In the carrier";
    public static readonly string[] Homes = { Out, InHouse, InCarrier };

    public static readonly (string Name, float Seconds)[] PlayTimes = { ("30 seconds", 30), ("1 minute", 60), ("5 minutes", 300), ("15 minutes", 900), ("Always", float.PositiveInfinity) };

    public static readonly (string Name, float Seconds)[] PlayDelays = { ("1 second", 1), ("3 seconds", 3), ("5 seconds", 5), ("10 seconds", 10), ("30 seconds", 30), ("1 minute", 60) };

    public string Design { get; set; } = CatStyle.Default.Name;
    public string Coat { get; set; } = CatStyle.Default.Coat.Name;
    public string Size { get; set; } = "Medium";
    public string Sounds { get; set; } = "Off";
    public bool HideInFullscreen { get; set; } = true;
    public bool Yarn { get; set; }
    public bool PortalTravel { get; set; } = true;
    public bool TypeAlong { get; set; } // off at first, because it needs to notice key presses
    public string Keyboard { get; set; } = "Paw tap"; // what its typing sounds like
    public string Home { get; set; } = Out;       // where the cat is
    public int CarrierX { get; set; } = int.MinValue; // where the carrier was left
    public int CarrierY { get; set; } = int.MinValue;
    public int Scoops { get; set; }        // of the present meal, see Feeding
    public float Bowl { get; set; }        // scoops lying in the bowl
    public DateTime FullUntil { get; set; } // UTC
    public string PlayTime { get; set; } = "Always";
    public string PlayDelay { get; set; } = "3 seconds";

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "oyen-settings.json");

    public CatStyle Style() => CatStyle.All.First(s => s.Name == Design).InCoat(Coat);
    public float SizeFactor() => Sizes.First(s => s.Name == Size).Factor;
    public float DelaySeconds() => PlayDelays.First(s => s.Name == PlayDelay).Seconds;
    public float PlaySeconds() => PlayTimes.First(s => s.Name == PlayTime).Seconds;
    public Keyboard KeyboardKind() => Keyboards.First(s => s.Name == Keyboard).Kind;
    public float SoundLevel() => Volumes.First(s => s.Name == Sounds).Level;

    /// Missing or damaged files, and names this version does not know, fall back to the defaults.
    public static Settings Load(string path)
    {
        Settings s = null;
        try { if (File.Exists(path)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        s ??= new Settings();
        var d = new Settings();
        if (!CatStyle.All.Any(x => x.Name == s.Design)) s.Design = d.Design;
        s.Coat = s.Style().Coat.Name;
        if (!Sizes.Any(x => x.Name == s.Size)) s.Size = d.Size;
        if (!PlayDelays.Any(x => x.Name == s.PlayDelay)) s.PlayDelay = d.PlayDelay;
        if (!PlayTimes.Any(x => x.Name == s.PlayTime)) s.PlayTime = d.PlayTime;
        if (!Volumes.Any(x => x.Name == s.Sounds)) s.Sounds = d.Sounds;
        if (!Keyboards.Any(x => x.Name == s.Keyboard)) s.Keyboard = d.Keyboard;
        if (!Homes.Contains(s.Home)) s.Home = d.Home;
        s.Scoops = Math.Clamp(s.Scoops, 0, Feeding.Meal);
        s.Bowl = float.IsFinite(s.Bowl) ? Math.Clamp(s.Bowl, 0, Feeding.Meal) : 0;
        return s;
    }

    public void CopyFrom(Settings o) { Design = o.Design; Coat = o.Coat; Size = o.Size; Sounds = o.Sounds; HideInFullscreen = o.HideInFullscreen; Yarn = o.Yarn; PlayTime = o.PlayTime; PlayDelay = o.PlayDelay; PortalTravel = o.PortalTravel; TypeAlong = o.TypeAlong; Keyboard = o.Keyboard; Home = o.Home; CarrierX = o.CarrierX; CarrierY = o.CarrierY; Scoops = o.Scoops; Bowl = o.Bowl; FullUntil = o.FullUntil; }

    /// Writes a new file first, so a crash can never leave half a file. False if the folder is read-only.
    public bool Save(string path)
    {
        try
        {
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(path + ".new", path, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}

/// "Start with Windows", for this user only. Windows' own list is the single source of truth.
public static class AutoStart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool Get(string name = "Oyen")
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return string.Equals(k?.GetValue(name) as string, Command, StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool on, string name = "Oyen")
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        if (on) k.SetValue(name, Command); else k.DeleteValue(name, false);
    }
}
