using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;

namespace Oyen;

public enum CatButton { Left, Right, Middle, Back, Forward }

/// Everything the painter needs to draw one frame. Values run from 0 (off) to 1 (fully on)
/// unless noted, and always ease between the two so poses blend.
public record struct Pose
{
    public float Yaw;    // 0 = facing right, +90 deg = facing the viewer
    public float Phase;  // leg cycle, radians
    public float Stride, Run, Sit;
    public float LiftA, ReachA, LiftB, ReachB; // front paws: raised, and stretched to the pointer
    public float PawsUp, Crouch, Hold, Nap, Dizzy, Meow, Happy, Busy, Blink;
    public float FallSide;   // 1 or -1: which way it lies when dizzy
    public float Ball, Spin; // Spin in radians
    public float Tail;       // sideways tail flick, -1 to 1
    public float Impact;     // swat lines at Dot
    public Vector2 Dot;      // pointer relative to the cat's feet, pixels
    public float Height;     // above the ground, in cat units; negative = down in a portal
    public float Stretch;    // 0 = normal, negative = squashed
    public float Rim;        // openness of the portal that cuts the cat off, 0 = no cut
    public float Alert;      // "!" above the head
    public bool Away;        // between two portals: nothing to draw
    public bool NoShadow;    // in the air between two pieces of furniture, where there is no floor below
    public float Type;       // the keyboard: 0 = put away, 1 = out in front
    public float KeyA, KeyB; // paw pressing a key
    public float AtA, AtB;   // which part of the keyboard each paw is over, -1 to 1
    public float Belt, BeltAt; // treadmill under the feet: how far out it is, and where its marks are (0 to 1)
    public float Roll;       // sideways tumble, radians; positive = clockwise, to the right
    public float Eat;        // head down over the bowl, chewing
    public float Loud;       // volume level the meow tells, 0 to 1
    public float Pop;        // the bubble jumps up a little at each new meow
    public float Time;       // seconds, only while an effect needs a clock
}

/// Decides where the cat is and what it does. No Windows calls, so it can be tested alone.
/// Works in "ground" coordinates: screen Y divided by the camera tilt, so distances are
/// the same in every direction on the floor.
public sealed class CatBrain
{
    public const float Tilt = 0.5f;                            // camera looks down by this angle
    public static readonly float GroundY = MathF.Sin(Tilt);
    public const float StopDistance = 1.35f;                   // cat centre to pointer, in cat units
    public const float DizzyTime = 2.6f;
    public float NapAfter = 20f; // seconds of sitting undisturbed

    const float FollowRate = 12f, TurnRate = 14f, MaxTurn = 15f, OrbitSpeed = 4f, SitSlack = 0.45f;
    const float Never = 1000f;

    Vector2 _pos, _lastCursor, _pressedAt, _napCursor;
    float _yaw = 1.15f, _speed, _phase, _sit, _still, _settled, _scale = 22f;
    bool _started, _orbiting, _wantSit;

    // Reactions. Each "since" timer counts up from its trigger.
    readonly bool[] _held = new bool[5];
    float _sinceA = Never, _sinceB = Never, _sinceScroll = Never, _sinceVolume = Never,
        _sinceHappy = Never, _sinceDizzy = Never, _spinSpeed, _calm, _clock, _busyFor, _sinceBusy = Never;
    float _blinkIn = 3, _sinceBlink = Never, _flickIn = 5, _sinceFlick = Never;
    bool _dragging, _napping, _busy, _sliding; // _sliding: this drag of a volume slider has had its meow
    float _loud = 1, _sincePop = Never;
    bool _playing, _willHit; int _bats; float _nextBat, _played, _waited; // yarn
    readonly Random _random = new(7);
    readonly Shake _shakeX = new(), _shakeY = new();
    Pose _pose;

    public Vector2 ScreenPosition => new(_pos.X + _shift * _scale, _pos.Y * GroundY);
    public bool Sitting => _wantSit && _sit >= 1f;
    public bool Dragging => _dragging;
    public Yarn Yarn;         // null when there is no ball
    public float PawReach = CatStyle.Default.PawReach; // of the current design
    public bool Holding => Yarn is { Held: true } && _dragging;

    /// Where the yarn stands when it is in the paws: right at their tips. Ground coordinates.
    public Vector2 YarnSpot => _pos + Dir(_yaw) * HoldDistance * _scale;
    float HoldDistance => PawReach + Oyen.Yarn.Radius * 0.80f;
    public float PlayDelay = 2.5f;                       // rest before going to the yarn
    public float PlaySeconds = float.PositiveInfinity; // how long one game lasts
    public bool Playing => _playing;

    // Portal trip: down through Portals[0], up out of Portals[1]. _trip is its clock in seconds.
    public bool PortalTravel = true;
    public readonly Portal[] Portals = { new(), new() };
    public bool Travelling => _travelling;
    public const float TripTime = 0.88f;
    const float Hop = 0.22f, Gone = 0.47f, Back = 0.475f, Landing = 0.73f;
    bool _travelling, _relaxed, _tapLater; float _trip; Vector2 _exit;

    // Half trips, to and from the cat house: down a portal and gone, or up out of one from nowhere.
    bool _leaving, _gone, _arriving, _unseen;
    public bool IsGone => _gone;

    /// Which way it faces when it rests, instead of the usual side of the pointer. Used in the cat house.
    public float? HomeSide;

    /// Puts the cat down somewhere, facing a given way; it sits down almost at once. Used in the cat house.
    public void Place(Vector2 feetPx, float yaw)
    {
        _started = true;
        _pos = new(feetPx.X, feetPx.Y / GroundY); _yaw = yaw; _speed = 0; _shift = 0;
        _sit = 0; _wantSit = _orbiting = false; _settled = 0.6f;
        _sinceHop = _sinceRoll = Never;
    }

    public bool Eating; // head in the bowl; the cat house decides when
    float _sincePurr = Never, _sinceNotice = Never;
    /// A hand is stroking it. It purrs for as long as that goes on, and does not wake up from it.
    public void Stroke()
    {
        if (IsDizzy || _travelling) return;
        if (_sincePurr > 1.5f) { _sincePurr = 0; OnCue?.Invoke(Cue.Purr); }
        _sinceHappy = 0;
    }

    /// Something interesting: a "!" above its head.
    public void Notice() { Wake(); _sinceNotice = 0; }

    /// Wakes it up, as a movement of the pointer does.
    public void Nudge() => Wake();

    /// Jumps into a portal on the spot and stays away until ArriveByPortal is called.
    public void Leave()
    {
        if (_gone || _leaving) return;
        Wake();
        _sinceDizzy = Never; _dragging = _midDown = _treading = _typing = false;
        foreach (var p in Portals) p.Close();
        _travelling = _leaving = true; _arriving = _relaxed = _tapLater = false; _trip = 0;
    }

    /// Comes up out of a portal beside the pointer. Also works for a cat that has not been seen yet.
    public void ArriveByPortal()
    {
        _gone = _leaving = _relaxed = false;
        _travelling = _arriving = _unseen = true;
    }

    // Typing along: starts at the second key press in a row, so a single shortcut does not set it off.
    const float TypeRest = 2f;
    float _sinceKey = Never, _sinceKeyA = Never, _sinceKeyB = Never, _atA, _atB; bool _typing, _rightPaw;
    public bool Typing => _typing;
    bool AtKeyboard => _typing && !_midDown && !Rolling && _sinceHop >= HopTime && _wantSit && !IsDizzy && !_dragging && !_travelling && _sinceScroll > 0.5f;

    // Middle button: a quick click is a hop; holding it is a run on a treadmill, faster the further
    // the pointer is from where the button went down (that is how far a page scrolls by itself).
    const float HoldTime = 0.25f, HopTime = 0.62f, Takeoff = 0.08f, Touchdown = 0.46f;
    float _sinceMid = Never, _sinceHop = Never, _tread, _beltAt;
    bool _midDown, _treading, _treadLeft; Vector2 _midAt;
    public bool Treading => _treading;
    // Back and forward buttons: a tumble to the left or to the right, as the arrows of a browser point.
    const float RollTime = 0.72f, RollStart = 0.06f, RollEnd = 0.46f, RollFar = 1.05f;
    float _sinceRoll = Never, _rollSide, _shift;
    bool Rolling => _sinceRoll < RollTime;

    public Action<Cue> OnCue; // something worth a sound just happened
    public bool Napping => _napping;
    public bool IsDizzy => _sinceDizzy < DizzyTime;
    public bool IsHappy => _sinceHappy < 1.6f && !IsDizzy;
    public Pose Pose => _pose;

    public void Button(CatButton button, bool down)
    {
        _held[(int)button] = down;
        if (down && _travelling) { _pressedAt = _lastCursor; if (button == CatButton.Left) _tapLater = true; return; } // swats after landing
        if (!down)
        {
            if (button == CatButton.Left) _dragging = _sliding = false;
            if (button == CatButton.Middle && _midDown)
            {
                if (!_treading) _sinceHop = MathF.Min(_sinceMid, Takeoff); // it is already crouching
                _midDown = _treading = false;
            }
            return;
        }
        Wake();
        if (IsDizzy) return;
        OnCue?.Invoke(button is CatButton.Back or CatButton.Forward ? Cue.Swish : Cue.Tap);
        if (button == CatButton.Left) { _sinceA = 0; _pressedAt = _lastCursor; }
        if (button == CatButton.Right) _sinceB = 0;
        if (button == CatButton.Middle) { _midDown = true; _sinceMid = 0; _midAt = _lastCursor; }
        if (button is CatButton.Back or CatButton.Forward)
        {
            float side = button == CatButton.Back ? -1 : 1;
            _sinceRoll = Rolling && side == _rollSide ? MathF.Min(_sinceRoll, RollStart) : 0; // quick clicks: one roll after another
            _rollSide = side;
        }
    }

    /// The user pressed a key. Which one is not known here, and does not matter.
    public void Key()
    {
        Wake();
        if (_sinceKey < 1f) _typing = true;
        _sinceKey = 0;
        if (!AtKeyboard) return;
        _rightPaw = !_rightPaw;
        float at = _random.NextSingle() * 2 - 1;
        if (_rightPaw) { _sinceKeyA = 0; _atA = at; } else { _sinceKeyB = 0; _atB = at; }
        OnCue?.Invoke(Cue.Key);
    }

    /// notches: positive = wheel turned away from the user.
    public void Scroll(float notches)
    {
        Wake();
        if (IsDizzy || _travelling) return;
        _sinceScroll = 0;
        _spinSpeed = Math.Clamp(_spinSpeed - notches * 6f, -13f, 13f);
    }

    /// level: 0 to 1, or 0 when muted. Every change gets a meow, so volume keys can be pressed again and
    /// again. Dragging a slider is one long change: it gets one meow, and the bubble follows the level.
    public void VolumeChanged(float level = 1)
    {
        Wake();
        _loud = level;
        if (IsDizzy || _travelling) return;
        _sinceVolume = 0;
        if (_held[0] && _sliding) return;
        _sliding = _held[0];
        _sincePop = 0;
        OnCue?.Invoke(Cue.Meow);
    }
    public void SetBusy(bool busy) => _busy = busy;

    void Wake() { _calm = 0; _napping = false; }

    /// Advances the cat. Returns true when the picture changed and must be redrawn.
    public bool Step(float dt, Vector2 cursorPx, RectangleF screen, float scale)
    {
        dt = Math.Clamp(dt, 0.0005f, 0.05f);
        _scale = scale;
        var cursor = new Vector2(cursorPx.X, cursorPx.Y / GroundY);
        float home = HomeSide ?? HomeAngle(cursorPx, screen, scale);
        if (!_started)
        {
            _started = true;
            _pos = cursor - Dir(home) * StopDistance * scale;
            _yaw = home;
            _lastCursor = _napCursor = cursor;
        }

        var before = _pos;
        var oldPose = _pose;
        Tick(dt, cursor, cursorPx);
        var target = Play(dt, cursor, scale);
        foreach (var portal in Portals) portal.Step(dt);
        if (_travelling) Travel(dt, cursor, home, screen, scale); else Move(dt, target, home, scale);
        BuildPose(dt, target);
        return _pos != before || _pose != oldPose;
    }

    /// Timers and triggers.
    void Tick(float dt, Vector2 cursor, Vector2 cursorPx)
    {
        _clock += dt;
        _sinceA += dt; _sinceB += dt; _sinceScroll += dt; _sinceVolume += dt; _sinceHappy += dt; _sinceDizzy += dt;
        _sinceBlink += dt; _sinceFlick += dt; _sincePop += dt;
        _sinceKey += dt; _sinceKeyA += dt; _sinceKeyB += dt;
        _sinceMid += dt; _sincePurr += dt; _sinceNotice += dt;
        if (IsDizzy || _travelling) { _midDown = _treading = false; _sinceHop = _sinceRoll = Never; }
        if (Rolling) _sinceRoll += dt;
        if (_midDown && _sinceMid > HoldTime) _treading = true;
        if (_sinceHop < HopTime)
        {
            float before = _sinceHop; _sinceHop += dt;
            if (before <= Takeoff && _sinceHop > Takeoff) OnCue?.Invoke(Cue.Pop);
            if (before <= Touchdown && _sinceHop > Touchdown) OnCue?.Invoke(Cue.Tap);
        }
        if (_sinceKey > TypeRest) _typing = false;

        _still = Vector2.Distance(cursor, _lastCursor) > 0.5f ? 0 : _still + dt;
        _lastCursor = cursor;

        bool anyHeld = _held[0] || _held[1] || _held[2];
        if (_held[0] && !_dragging && !IsDizzy && Vector2.Distance(cursor, _pressedAt) > 0.5f * _scale) _dragging = true;
        if (Yarn is { Held: true } && _held[0] && !IsDizzy) _dragging = true; // paws on the yarn straight away

        // Shaking. Ignored while a button is down, so selecting text or drawing never sets it off.
        var a = _shakeX.Update(_clock, cursorPx.X / _scale, anyHeld);
        var b = _shakeY.Update(_clock, cursorPx.Y / _scale, anyHeld);
        var (turns, travel) = a.Turns >= b.Turns ? a : b;
        if (_sinceDizzy > DizzyTime + 1.5f && !_travelling)
        {
            if (turns >= 5 && travel > 90) { _sinceDizzy = 0; _pose.FallSide = MathF.Cos(_yaw) >= 0 ? 1 : -1; _sinceHappy = Never; _dragging = false; _shakeX.Clear(); _shakeY.Clear(); OnCue?.Invoke(Cue.Dizzy); }
            else if (turns >= 4)
            {
                if (!IsHappy) OnCue?.Invoke(Cue.Purr);
                _sinceHappy = 0;
            }
        }

        // Ignore busy-cursor flashes shorter than a quarter second.
        _busyFor = _busy ? _busyFor + dt : 0;
        _sinceBusy = _busyFor > 0.25f ? 0 : _sinceBusy + dt;

        // Nap after a long calm. Tiny nudges do not wake it.
        if (Vector2.Distance(cursor, _napCursor) > 0.4f * _scale) { _napCursor = cursor; Wake(); }
        _calm = Sitting && !anyHeld && _sinceBusy > 1 ? _calm + dt : 0;
        if (_calm > NapAfter) _napping = true;
        if (Yarn != null && _played < PlaySeconds) Wake(); // no naps before playtime is over

        if ((_blinkIn -= dt) < 0) { _sinceBlink = 0; _blinkIn = 2.5f + 4f * _random.NextSingle(); }
        if ((_flickIn -= dt) < 0) { _sinceFlick = 0; _flickIn = 10f + 8f * _random.NextSingle(); }
    }

    /// While the pointer rests, the cat chases the yarn until its play time is up. Returns where to go.
    Vector2 Play(float dt, Vector2 cursor, float scale)
    {
        _nextBat -= dt;
        // The wait counts from when the pointer stopped and the cat is back beside it.
        _waited = _still == 0 || _travelling || _typing ? 0 : _waited + dt;
        bool was = _playing, anyHeld = _held[0] || _held[1] || _held[2];
        _playing = Yarn != null && !Yarn.Held && _waited > PlayDelay && _played < PlaySeconds && !_travelling && !_napping && !IsDizzy && !_dragging && !_typing && !_midDown && !Rolling && _sinceBusy > 1;
        if (_still == 0 || _typing) _played = 0; // moving the pointer or typing starts a new game
        if (_playing) _played += dt;
        if (Yarn == null) return cursor;
        if (was && !_playing && PortalTravel && !Yarn.Held && !anyHeld && !_dragging && !IsDizzy && Vector2.Distance(cursor, _pos) > 4f * scale)
        {
            _travelling = true;
            _relaxed = _played >= PlaySeconds; // time is up: a stretch first, and no hurry
            _trip = _relaxed ? -0.55f : 0;
            _willHit = false; _sinceA = Never;
        }

        var toYarn = Yarn.Position - _pos;
        float dist = toYarn.Length() / scale;
        if (_playing)
        {
            if (!was) { _bats = 0; _nextBat = 0.3f; _willHit = false; }
            if (_willHit && _sinceA > 0.10f)
            {
                _willHit = false;
                float angle = MathF.Atan2(toYarn.Y, toYarn.X) + (_random.NextSingle() - 0.5f) * 1.6f;
                Yarn.Push(Dir(angle) * (6f + 9f * _random.NextSingle()) * scale);
            }
            else if (!_willHit && _nextBat <= 0 && dist < StopDistance + 0.25f && Yarn.Velocity.Length() < 3f * scale)
            {
                _sinceA = 0; _willHit = true; _nextBat = 0.8f + 0.7f * _random.NextSingle();
                if (_bats++ < 8) OnCue?.Invoke(Cue.Tap); // then quietly, in case nobody is there
            }
            return Yarn.Position;
        }
        // Running into it knocks it away.
        // Not while the pointer is near it: then it is about to be picked up.
        bool wanted = Vector2.Distance(cursor, Yarn.Position) < 3.5f * scale;
        if (!Yarn.Held && !wanted && !anyHeld && dist < 0.9f && _speed > 2f && dist > 0.01f)
            Yarn.Push(toYarn / (dist * scale) * MathF.Min(_speed * 0.9f + 2f, 16f) * scale);
        return cursor;
    }

    void Travel(float dt, Vector2 cursor, float home, RectangleF screen, float scale)
    {
        if (_gone) return;
        if (_arriving)
        {
            _arriving = false;
            _exit = ExitSpot(cursor, home, screen, scale); Portals[1].Start(_exit);
            _pos = _exit; _yaw = home; _trip = 0.38f; _speed = 0;
        }
        bool oneWay = _leaving || _unseen;
        // Paws are needed at the pointer right now: appear there and let the portals close by themselves.
        if (!oneWay && (_dragging || Yarn is { Held: true } || !PortalTravel))
        {
            foreach (var p in Portals) p.Close();
            if (_trip > Hop) { _pos = cursor - Dir(home) * StopDistance * scale; _yaw = home; }
            _travelling = _tapLater = false;
            return;
        }
        if (_relaxed && (_still == 0 || _typing)) { _relaxed = false; _trip = MathF.Max(_trip, 0); } // needed after all
        float was = _trip;
        _trip += _relaxed && _trip >= 0 ? dt / 1.5f : dt;
        bool Passed(float at) => was < at && _trip >= at;

        if (Passed(0.08f)) Portals[0].Start(_pos);
        if (Passed(Hop)) OnCue?.Invoke(Cue.Whoop);
        if (Passed(0.38f) && !_leaving) { _exit = ExitSpot(cursor, home, screen, scale); Portals[1].Start(_exit); }
        if (Passed(0.45f)) Portals[0].Close();
        if (Passed(Gone) && _leaving) { _leaving = false; _gone = true; _trip = Gone; return; }
        if (Passed(Gone)) { _pos = _exit; _yaw = home; }
        if (_trip >= Back) _unseen = false;
        if (Passed(0.55f)) OnCue?.Invoke(Cue.Pop);
        if (Passed(0.70f)) Portals[1].Close();

        // Turn towards the viewer, leaning to the pointer's side.
        float face = _trip >= Gone ? home : cursor.X >= _pos.X ? 1.2f : MathF.PI - 1.2f;
        _yaw = Wrap(_yaw + Wrap(face - _yaw) * (1 - MathF.Exp(-12 * dt)));
        _speed *= MathF.Exp(-20 * dt); if (_speed < 0.05f) _speed = 0;
        _sit = MathF.Max(0, _sit - 9 * dt);
        _wantSit = _orbiting = false; _settled = 0;

        if (_trip < TripTime) return;
        _travelling = false;
        if (_relaxed) _settled = 0.6f; // sits down almost at once
        if (_tapLater) { _tapLater = false; _sinceA = 0; OnCue?.Invoke(Cue.Tap); }
    }

    /// Beside the pointer on the usual resting side, with the whole portal on the screen.
    static Vector2 ExitSpot(Vector2 cursor, float home, RectangleF screen, float scale)
    {
        var at = cursor - Dir(home) * StopDistance * 1.15f * scale;
        float side = (Portal.Radius + 0.3f) * scale, up = MathF.Max(2.4f, side / scale * Portal.Flat) * scale, down = 0.85f * scale;
        at.X = Math.Clamp(at.X, screen.Left + side, screen.Right - side);
        at.Y = Math.Clamp(at.Y, (screen.Top + up) / GroundY, (screen.Bottom - down) / GroundY);
        return at;
    }

    /// Height above the ground during the trip: a hop that ends far below, and the reverse.
    static float TripHeight(float t)
    {
        if (t < Hop || t > Landing) return 0;
        float k = t < Gone ? (t - Hop - 0.062f) / 0.062f : (t - 0.665f) / 0.065f;
        return (t < Gone ? 0.62f : 0.70f) * (1 - k * k);
    }

    /// Smooth path through (time, value) pairs.
    static float Keys(float t, ReadOnlySpan<(float At, float Value)> keys)
    {
        if (t <= keys[0].At) return keys[0].Value;
        for (int i = 1; i < keys.Length; i++)
            if (t < keys[i].At) return keys[i - 1].Value + (keys[i].Value - keys[i - 1].Value) * Smooth((t - keys[i - 1].At) / (keys[i].At - keys[i - 1].At));
        return keys[^1].Value;
    }

    void TripPose(ref Pose p)
    {
        p.Height = p.Stretch = p.Rim = p.Alert = 0; p.Away = false;
        if (!_travelling) return;
        float t = _trip;
        p.Height = TripHeight(t);
        p.Away = (t >= Gone && t < Back) || _unseen;
        p.Rim = p.Height < 0 ? MathF.Max(0.02f, Portals[t < Gone ? 0 : 1].Open) : 0;
        p.Stretch = Keys(t, [(0.10f, 0), (0.18f, -0.20f), (0.26f, 0.10f), (0.60f, 0.12f), (0.70f, 0.05f), (0.765f, -0.22f), (0.83f, 0.06f), (TripTime, 0)]);
        p.PawsUp = MathF.Max(p.PawsUp, Keys(t, [(0.17f, 0), (0.27f, 1), (0.62f, 1), (0.74f, 0.15f), (0.80f, 0)]));
        p.Sit = MathF.Max(p.Sit, Keys(t, [(0.08f, 0), (0.17f, 0.5f), (0.25f, 0)]));
        p.Alert = _relaxed ? 0 : Keys(t, [(0, 0), (0.04f, 1), (0.16f, 1), (0.22f, 0)]);
    }

    void Move(float dt, Vector2 cursor, float home, float scale)
    {
        float stop = StopDistance * scale;
        if (Holding)
        {
            // Stand so that the yarn in the paws, not the paws themselves, comes to the pointer.
            stop = HoldDistance * scale;
            cursor.Y += Oyen.Yarn.Radius * scale * MathF.Cos(Tilt) * 0.8f / GroundY;
        }
        var toCursor = cursor - _pos;
        float dist = toCursor.Length();
        float angle = dist > 0.05f * scale ? MathF.Atan2(toCursor.Y, toCursor.X) : _yaw;
        float homeDiff = Wrap(home - angle);

        // A sitting cat ignores small pointer movements.
        if (_wantSit && (IsDizzy || _playing || _dragging || _treading || MathF.Abs(dist - stop) > SitSlack * scale || (_still > 0.35f && MathF.Abs(homeDiff) > 1f)))
        {
            _wantSit = false;
            _settled = 0;
        }

        var before = _pos;
        if (IsDizzy) { _orbiting = false; angle = _pose.FallSide > 0 ? 0.35f : MathF.PI - 0.35f; } // lies where it fell, side on
        else if (!_wantSit)
        {
            // When the pointer rests, stroll round to the home side so the face is visible.
            if (_still <= 0.35f || _dragging || _playing || _treading) _orbiting = false;
            else if (MathF.Abs(homeDiff) > 0.35f) _orbiting = true;
            if (_orbiting)
            {
                float turn = Math.Clamp(homeDiff, -OrbitSpeed * dt, OrbitSpeed * dt);
                angle += turn;
                if (MathF.Abs(homeDiff - turn) < 0.03f) _orbiting = false;
            }
            float radius = stop + (dist - stop) * MathF.Exp(-FollowRate * dt);
            if (_playing) radius = MathF.Max(radius, dist - 9f * scale * dt); // trots after the yarn instead of dashing
            if (_playing && dist < stop) radius = dist;                        // and never backs off from it
            if (MathF.Abs(radius - stop) < 0.2f) radius = stop;
            _pos = cursor - Dir(angle) * radius;
        }

        var moved = _pos - before;
        float instant = moved.Length() / dt / scale;
        _speed += (instant - _speed) * (1 - MathF.Exp(-18f * dt));
        if (_speed < 0.05f && instant == 0) _speed = 0;

        // On the treadmill it is seen from the side, so the running shows; it looks left if the pointer went left.
        var scrolled = cursor - _midAt;
        if (!_treading) _treadLeft = false; else if (MathF.Abs(scrolled.X) > 0.6f * scale) _treadLeft = scrolled.X < 0;
        if (_treading) angle = _treadLeft ? MathF.PI - 0.45f : 0.45f;
        float want = _treading ? 4.5f + MathF.Min(scrolled.Length() / scale, 10) * 1.6f : 0;
        _tread += (want - _tread) * (1 - MathF.Exp(-8 * dt));
        if (_tread < 0.05f && want == 0) _tread = 0;

        float yawDiff = Wrap(angle - _yaw);
        _yaw = MathF.Abs(yawDiff) < 0.004f ? angle : Wrap(_yaw + Math.Clamp(yawDiff * (1 - MathF.Exp(-(IsDizzy ? 7f : TurnRate) * dt)), -MaxTurn * dt, MaxTurn * dt));

        // Longer steps at higher speed, with a cap so the legs never blur.
        float pace = MathF.Max(_speed, _tread);
        float cycles = MathF.Min(pace / (1.5f + pace * 0.12f), 4.5f);
        if (_tread > 0) _beltAt = (_beltAt + pace * 0.22f * dt) % 1;
        float direction = Vector2.Dot(moved, Dir(_yaw)) < 0 ? -1 : 1;
        _phase = Wrap(_phase + direction * cycles * MathF.Tau * dt);

        _settled = _speed < 0.1f && !_orbiting && !IsDizzy && !_dragging && !_playing && !_treading ? _settled + dt : 0;
        if (_settled > (_typing ? 0.1f : 0.7f)) _wantSit = true;
        _sit = Math.Clamp(_sit + (_wantSit ? 4f : -9f) * dt, 0, 1);
    }

    void BuildPose(float dt, Vector2 cursor)
    {
        bool dizzy = IsDizzy;
        ref var p = ref _pose;
        p.Yaw = _yaw; p.Phase = _phase; p.Sit = Smooth(_sit);
        float pace = MathF.Max(_speed, _tread);
        p.Stride = Math.Clamp(pace / 3f, 0, 1);
        p.Run = Smooth((pace - 9f) / 14f);
        float up = (_sinceHop - Takeoff) / (Touchdown - Takeoff), air = _sinceHop < HopTime && up is > 0 and < 1 && !_travelling ? 4 * up * (1 - up) : 0; // 1 at the top of a hop
        p.Sit *= 1 - 0.6f * Smooth(air); // legs stretch out in the air

        // Swat: paw up, then down on the pointer. It stays down while the button is held.
        void Swat(ref float lift, ref float reach, float since, bool held)
        {
            bool on = !dizzy && !_dragging && !_travelling && (since < 0.22f || (held && since < Never));
            Ease(ref lift, on && since < 0.09f ? 1 : 0, 38, dt);
            Ease(ref reach, on ? 1 : 0, on ? 38 : 20, dt);
        }
        Swat(ref p.LiftA, ref p.ReachA, _sinceA, _held[0]);
        Swat(ref p.LiftB, ref p.ReachB, _sinceB, _held[1]);
        float hit = MathF.Min(_sinceA, _sinceB) - 0.11f;
        p.Impact = !dizzy && !_dragging && !_travelling && hit is > 0 and < 0.24f ? hit / 0.24f : 0;
        p.Dot = p.Impact > 0 ? new Vector2(cursor.X - _pos.X, (cursor.Y - _pos.Y) * GroundY) : default;

        Ease(ref p.PawsUp, dizzy ? 0 : 0.6f * air, 30, dt); // paws in the air at the top of a hop
        Ease(ref p.Belt, _treading ? 1 : 0, 12, dt);
        p.BeltAt = p.Belt > 0 ? _beltAt : 0;
        Ease(ref p.Crouch, _dragging || (_travelling && _trip < -0.12f) ? 1 : 0, 9, dt); // also the stretch before a relaxed trip
        Ease(ref p.Hold, Holding ? 1 : 0, 12, dt);
        Ease(ref p.Dizzy, dizzy ? 1 : 0, 8, dt);
        Ease(ref p.Nap, _napping ? 1 : 0, _napping ? 2.5f : 10, dt);
        Ease(ref p.Meow, !dizzy && _sinceVolume < 0.9f ? 1 : 0, 18, dt);
        if (p.Meow > 0) p.Loud = _loud;
        p.Pop = p.Meow > 0 && _sincePop < 0.16f ? 1 - _sincePop / 0.16f : 0;
        Ease(ref p.Happy, IsHappy ? 1 : 0, 14, dt);
        Ease(ref p.Eat, Eating ? 1 : 0, 9, dt);
        Ease(ref p.Busy, _sinceBusy < 0.3f && !dizzy ? 1 : 0, 12, dt);

        // Ball: spins while scrolling, then rolls on to the nearest upright angle before opening up.
        bool scrolling = _sinceScroll < 0.35f && !dizzy;
        if (scrolling)
        {
            _spinSpeed *= MathF.Exp(-2.5f * dt);
            p.Spin = Wrap(p.Spin + _spinSpeed * p.Ball * dt);
        }
        else { _spinSpeed = 0; Ease(ref p.Spin, 0, 13, dt); }
        float roll = Rolling ? _sinceRoll : -1, turned = Smooth((roll - RollStart) / (RollEnd - RollStart));
        Ease(ref p.Ball, scrolling || MathF.Abs(p.Spin) > 0.3f || (roll >= 0 && roll < RollEnd - 0.03f) ? 1 : 0, 20, dt);
        p.Roll = roll >= 0 && turned < 1 ? _rollSide * MathF.Tau * turned : 0;
        Ease(ref _shift, roll >= 0 ? _rollSide * Keys(roll, [(0, 0), (RollStart, 0), (RollEnd, RollFar), (RollEnd + 0.06f, RollFar), (RollTime, 0)]) : 0, 45, dt);

        // Keyboard: comes out in a third of a second; then the paws take turns.
        p.Type = Math.Clamp(p.Type + (AtKeyboard ? dt : -dt) / 0.32f, 0, 1);
        Ease(ref p.KeyA, p.Type > 0 && _sinceKeyA < 0.075f ? 1 : 0, _sinceKeyA < 0.075f ? 60 : 22, dt);
        Ease(ref p.KeyB, p.Type > 0 && _sinceKeyB < 0.075f ? 1 : 0, _sinceKeyB < 0.075f ? 60 : 22, dt);
        if (p.Type > 0) { Ease(ref p.AtA, _atA, 40, dt); Ease(ref p.AtB, _atB, 40, dt); }

        float squash = p.Stretch;
        TripPose(ref p);
        if (!_travelling)
        {
            if (_sinceNotice < 0.8f) p.Alert = Keys(_sinceNotice, [(0, 0), (0.08f, 1), (0.6f, 1), (0.8f, 0)]);
            // Hop: down, up and stretched, down again on landing. While the button is down it stays crouched, ready.
            p.Height = 0.95f * air + (roll >= 0 ? 0.16f * MathF.Sin(MathF.PI * turned) : 0);
            if (_sinceHop < HopTime) p.Stretch = Keys(_sinceHop, [(0, 0), (Takeoff, -0.20f), (0.14f, 0.14f), (0.27f, 0.02f), (0.43f, 0.10f), (0.51f, -0.20f), (HopTime, 0)]);
            else { p.Stretch = squash; Ease(ref p.Stretch, _midDown && !_treading && !dizzy ? Keys(_sinceMid, [(0, 0), (Takeoff, -0.20f)]) : 0, 30, dt); }
        }
        p.Blink = _sinceBlink < 0.16f ? MathF.Sin(_sinceBlink / 0.16f * MathF.PI) : 0;
        p.Tail = _sinceFlick < 1.1f && _sit >= 1 && p.Nap == 0 ? MathF.Sin(MathF.Floor(_sinceFlick * 24) / 26.4f * MathF.Tau) : 0; // 24 steps a second is plenty here
        if (p.Nap > 0.5f) p.Blink = 0;

        // The clock runs only for moving effects. Asleep it ticks slowly to save power.
        bool effects = p.Dizzy > 0 || p.Happy > 0 || p.Busy > 0 || p.Meow > 0 || p.Eat > 0;
        p.Time = effects ? _clock : p.Nap > 0 ? MathF.Floor(_clock * 5) / 5 : 0;
    }

    static void Ease(ref float value, float target, float rate, float dt)
    {
        value += (target - value) * (1 - MathF.Exp(-rate * dt));
        if (MathF.Abs(target - value) < 0.004f) value = target;
    }

    /// Resting direction from cat to pointer. Normally the cat rests above the pointer.
    static float HomeAngle(Vector2 c, RectangleF screen, float scale)
    {
        float a = c.X - screen.Left < 1.6f * scale ? MathF.PI - 1.15f : 1.15f;
        return c.Y - screen.Top < 2.5f * scale ? -a : a;
    }

    static Vector2 Dir(float a) => new(MathF.Cos(a), MathF.Sin(a));
    static float Wrap(float a) => MathF.IEEERemainder(a, MathF.Tau);
    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    /// Counts quick back-and-forth swings along one axis during the last second.
    sealed class Shake
    {
        readonly Queue<(float At, float Size)> _swings = new();
        float _extreme, _from;
        int _direction;

        public (int Turns, float Travel) Update(float now, float x, bool ignore)
        {
            if (ignore || _direction == 0) { Clear(); _extreme = _from = x; _direction = 1; return default; }
            if ((x - _extreme) * _direction > 0) _extreme = x;
            else if (MathF.Abs(x - _extreme) > 1.2f)
            {
                _swings.Enqueue((now, MathF.Abs(_extreme - _from)));
                _from = _extreme; _extreme = x; _direction = -_direction;
            }
            while (_swings.Count > 0 && now - _swings.Peek().At > 1f) _swings.Dequeue();
            float travel = 0;
            foreach (var s in _swings) travel += s.Size;
            return (_swings.Count, travel);
        }

        public void Clear() => _swings.Clear();
    }
}
