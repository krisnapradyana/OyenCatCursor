using System;

namespace Oyen;

/// Decides whether the cat is on the desktop, and how it goes and comes back. Pausing hides it at once.
/// For a fullscreen app, and to go home, it first jumps into a portal; only when it is gone does the
/// normal arrow return. Knows nothing about windows, so every order of events can be tested.
public sealed class Whereabouts
{
    public Action Hide, ComeBack, Changed;        // away with the windows; up out of a portal again; anything changed
    public Action<bool> Show, OpenHome;           // true: by portal
    public Action<Action> SendOff;                // jump into a portal, then call back once gone

    public bool Paused { get; private set; }
    public bool Fullscreen { get; private set; }
    public bool Hidden { get; private set; }
    public bool AtHome { get; private set; }
    public bool Departing { get; private set; }
    bool _wantsHome; int _trip, _ticks;
    public const int Patience = 20; // ticks of a tenth of a second

    public void SetPaused(bool on)
    {
        Paused = on;
        if (!on) Fullscreen = false; // looked at again within a second
        Update(false);
        if (!on && _wantsHome && !AtHome) Depart(); // it was paused on its way home
    }

    public void SetFullscreen(bool on)
    {
        if (on == Fullscreen) return;
        Fullscreen = on;
        if (on && !Hidden) Depart();
        Update(true);
    }

    /// Whether it should live in its house or carrier. Also call it when it moves from one to the other.
    public void SetHome(bool wants)
    {
        bool did = _wantsHome; _wantsHome = wants;
        if (!wants) { if (AtHome) { AtHome = false; Update(true); } return; } // still on its way: it turns round when it gets there
        if (did) { if (AtHome) OpenHome(false); return; }
        if (!Hidden) { Depart(); return; }
        AtHome = true; Update(false); OpenHome(true);
    }

    /// Ten times a second while the cat is about. If the jump cannot be shown, for instance because a
    /// game has the screen to itself, it goes without it.
    public void Tick() { if (Departing && ++_ticks > Patience) { _trip++; Left(); } }

    void Depart()
    {
        if (Departing) return;
        Departing = true; _ticks = 0; int trip = ++_trip;
        SendOff(() => { if (trip == _trip && Departing) Left(); });
    }

    void Left()
    {
        Departing = false;
        if (_wantsHome) { AtHome = true; Update(false); OpenHome(true); }
        else if (Fullscreen) Update(false);
        else ComeBack(); // not needed after all
    }

    void Update(bool byPortal)
    {
        bool hide = Paused || AtHome || (Fullscreen && !Departing);
        if (hide != Hidden)
        {
            Hidden = hide;
            if (hide) { Departing = false; _trip++; Hide(); } else Show(byPortal);
        }
        Changed();
    }
}
