using System;

namespace BetterSupermarketTogether;

// Pure timing rules for companionship reactions. Unity sampling lives in the callers.

// A greeting belongs to the first encounter, even when the employee is busy.
internal sealed class CompanionWelcome
{
    private double _until;
    internal void Begin(double now) => _until=now+12;
    internal void Clear() => _until=0;
    internal bool Take(double now,bool enabled,bool seen)
    {
        if(!enabled || now>=_until)Clear();
        if(_until<=0 || !seen)return false;
        Clear();
        return true;
    }
}

internal sealed class CompanionWavePolicy
{
    private double _quiet;
    internal bool Settled => _quiet>=1;
    internal void Reset() => _quiet=0;
    internal void Observe(double dt,bool idle,double distance)
    {
        // The agent can report zero velocity during a path change or externally driven travel.
        if(!idle || dt<0 || dt>.25 || distance>.002+.06*dt)Reset();
        else _quiet=Math.Min(1,_quiet+dt);
    }
    internal static bool TaskFree(bool assistant,bool eating,bool owns,bool resting) =>
        !assistant && !eating && (!owns || resting);
}

// Natural eye contact: look for a while, glance away briefly, look back. While working
// she only glances over occasionally and never fully turns.
internal sealed class CompanionGazePolicy
{
    private double _nextSwitch = double.NegativeInfinity;
    private bool _looking;
    private double _lastVisible=double.NegativeInfinity;
    // Visibility samples arrive at 5 Hz. One obstructed ray must not restart eye contact.
    internal bool Visible(double now,bool sample,bool enabled)
    {
        if(!enabled)_lastVisible=double.NegativeInfinity;
        else if(sample)_lastVisible=now;
        return now-_lastVisible<.30;
    }
    internal double Weight { get; private set; }
    internal bool Looking => _looking;

    internal double Update(double now, double dt, bool available, bool working, double random)
    {
        random = Math.Max(0, Math.Min(1, random));
        if (!available) { _looking = false; _nextSwitch = double.NegativeInfinity; }
        else if (now >= _nextSwitch)
        {
            _looking = !_looking;
            _nextSwitch = now + (_looking ? (working ? 1.2 + .8 * random : 4 + 5 * random) : (working ? 4 + 6 * random : 1 + 1.5 * random));
        }
        double target = available && _looking ? (working ? .6 : 1) : 0;
        double step = (target > Weight ? 2.5 : 3) * Math.Max(0, dt);
        Weight = target > Weight ? Math.Min(target, Weight + step) : Math.Max(target, Weight - step);
        return Weight;
    }
}

// Reacts once when the player keeps her in the crosshair; re-arms only after looking away.
internal sealed class CompanionStarePolicy
{
    private double _since = -1, _awaySince = -1, _cooldown = double.NegativeInfinity;
    private bool _armed = true;
    internal const double Hold = 2, Rearm = .5, Cooldown = 60;

    internal bool Observe(double now, bool staring)
    {
        if (!staring)
        {
            _since = -1;
            if (_awaySince < 0) _awaySince = now;
            if (now - _awaySince >= Rearm) _armed = true;
            return false;
        }
        _awaySince = -1;
        if (_since < 0) _since = now;
        if (!_armed || now < _cooldown || now - _since < Hold) return false;
        _armed = false; _cooldown = now + Cooldown;
        return true;
    }
    internal void Reset() { _since = _awaySince = -1; _cooldown = double.NegativeInfinity; _armed = true; }
}

// Detects the player returning after being idle (AFK) for a while.
internal sealed class CompanionPresencePolicy
{
    private double _lastActive = -1;
    internal const double AwaySeconds = 180;

    // Returns how long the player was away when activity resumes after a long pause, otherwise 0.
    internal double Observe(double now, bool active)
    {
        if (_lastActive < 0) { _lastActive = now; return 0; }
        if (!active) return 0;
        double away = now - _lastActive; _lastActive = now;
        return away >= AwaySeconds ? away : 0;
    }
    internal double IdleFor(double now) => _lastActive < 0 ? 0 : Math.Max(0, now - _lastActive);
    internal void Reset() => _lastActive = -1;
}
