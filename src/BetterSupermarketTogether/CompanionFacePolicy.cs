using System;
using System.Collections.Generic;

namespace BetterSupermarketTogether;

// Pure facial animation: emotion blending, natural blinking and talking mouth shapes.
// Output names are VRM 1.0 expression presets; CompanionFaceRig maps them to blend shapes.
internal sealed class CompanionFacePolicy
{
    internal static readonly string[] Emotions = { "happy", "angry", "sad", "relaxed", "surprised" };
    internal static readonly string[] Visemes = { "aa", "ih", "ou", "ee", "oh" };
    private static readonly double[] VisemeOdds = { .35, .15, .15, .15, .20 };
    private readonly Random _random;
    private readonly double[] _emotion = new double[Emotions.Length], _mouth = new double[Visemes.Length];
    private readonly Dictionary<string, double> _output = new Dictionary<string, double>();
    private int _base = -1, _event = -1, _viseme = -1;
    private double _baseIntensity, _eventIntensity, _eventUntil = double.NegativeInfinity, _talkUntil = double.NegativeInfinity;
    private double _nextSyllable, _visemeTarget, _nextBlink = -1, _blinkStart = -1, _blinkScale = 1;
    private bool _double;
    private double _targetLeft, _targetUp, _lookLeft, _lookUp;
    internal bool Tired;
    internal const double EmotionRate = 3, MouthRate = 18, TalkingEmotionCap = .5, Close = .06, Hold = .03, Open = .10;

    internal CompanionFacePolicy(Random random) { _random = random ?? new Random(); }

    internal static int Index(string emotion) => Array.IndexOf(Emotions, (emotion ?? "").Trim().ToLowerInvariant());

    // Resting face derived from mood; null or unknown means neutral.
    internal void SetBase(string emotion, double intensity) { _base = Index(emotion); _baseIntensity = Clamp01(intensity); }

    // A short-lived reaction that replaces the resting face.
    internal void Express(double now, string emotion, double intensity, double seconds)
    {
        int index = Index(emotion);
        if (index < 0 || seconds <= 0) return;
        _event = index; _eventIntensity = Clamp01(intensity); _eventUntil = now + seconds;
    }

    internal void Speak(double now, double seconds) { if (seconds > 0) _talkUntil = Math.Max(_talkUntil, now + seconds); }
    internal bool Talking(double now) => now < _talkUntil;
    internal void Reset()
    {
        ClearGaze();
        Array.Clear(_emotion, 0, _emotion.Length); Array.Clear(_mouth, 0, _mouth.Length);
        _base = _event = _viseme = -1; _eventUntil = _talkUntil = double.NegativeInfinity; _nextBlink = _blinkStart = -1;
    }

    internal void ClearGaze() => _targetLeft = _targetUp = _lookLeft = _lookUp = 0;

    // The input is the normalised head-local direction to the visible player.
    // Suppress the far periphery and limit diagonals to a single cornea radius.
    internal void LookAt(double left=0, double up=0, double forward=0, double attention=0)
    {
        _targetLeft = _targetUp = 0;
        if (!(forward > .32 && forward <= 1.001 && Math.Abs(left) <= 1.001 &&
              Math.Abs(up) <= 1.001 && attention > 0 && attention <= 1.001)) return;
        double x = 2.05 * left, y = 1.9 * up;
        double gain = Clamp01((forward - .32) * 4) * Clamp01(attention * 2.5) / Math.Max(1, Math.Sqrt(x*x + y*y));
        _targetLeft = x * gain;
        _targetUp = y * gain;
    }

    internal static double SmilingEyes(double smile)
    {
        // A friendly expression keeps eye contact. Only a broad grin closes the eyes.
        double x = Clamp01(smile), t = Clamp01((x - .81) / .13);
        double soft = .35 * x * x;
        return soft + (1 - soft) * t * t * (3 - 2 * t);
    }

    internal IReadOnlyDictionary<string, double> Update(double now, double dt, CompanionMotionMath.Pose pose=default)
    {
        dt = Math.Max(0, Math.Min(.25, dt));
        bool talking = Talking(now);
        bool reacting = now < _eventUntil && _event >= 0;
        double sum = 0;
        for (int i = 0; i < Emotions.Length; i++)
        {
            double target = reacting ? (i == _event ? _eventIntensity : 0) : (i == _base ? _baseIntensity : 0);
            if (talking) target = Math.Min(target, TalkingEmotionCap);
            _emotion[i] = Toward(_emotion[i], target, EmotionRate * dt);
            sum += _emotion[i];
            _output[Emotions[i]] = _emotion[i];
        }
        // VRM "blend" override: strong emotions (closed happy eyes, open surprised mouth) damp blink and speech.
        double expressive = Clamp01(sum);
        double blink = Blink(now);
        _output["blink"] = blink * (1 - expressive);
        _output["blinkLeft"] = 0; _output["blinkRight"] = 0;
        if (talking && now >= _nextSyllable)
        {
            double roll = _random.NextDouble();
            if (roll < .15) { _viseme = -1; _visemeTarget = 0; }
            else
            {
                double pick = _random.NextDouble(), edge = 0; _viseme = Visemes.Length - 1;
                for (int i = 0; i < Visemes.Length; i++) { edge += VisemeOdds[i]; if (pick < edge) { _viseme = i; break; } }
                _visemeTarget = .5 + .4 * _random.NextDouble();
            }
            _nextSyllable = now + .08 + .08 * _random.NextDouble();
        }
        if (!talking) _viseme = -1;
        for (int i = 0; i < Visemes.Length; i++)
        {
            _mouth[i] = Toward(_mouth[i], i == _viseme ? _visemeTarget : 0, MouthRate * dt);
            _output[Visemes[i]] = _mouth[i] * (1 - .5 * expressive);
        }
        _output["earL"]=pose.EarL; _output["earR"]=pose.EarR;
        // Assign zero as well, so interrupting the animation releases the hem.
        _output["apronLeft"]=pose.ApronLeft; _output["apronRight"]=pose.ApronRight;
        _output["apronHem"]=pose.ApronHem; _output["apronFold"]=pose.ApronFold;
        if (pose.Weight>0)
        {
            // Keep eyelids and mouth independent of the full-face VRM presets.
            double closure=Math.Max(_output["blink"],pose.CloseEyes);
            double mouth=pose.Eating ? pose.Weight : pose.Mouth;
            double mix=pose.Eating ? 1-pose.Weight : 1-Math.Max(pose.Smile,Math.Max(pose.Relax,pose.Surprise));
            foreach(var e in Emotions)_output[e]*=mix;
            double gain=talking && !pose.Eating ? TalkingEmotionCap : 1;
            _output["happy"]+=pose.Smile*gain;
            _output["relaxed"]+=pose.Relax*gain;
            _output["surprised"]+=pose.Surprise*gain;
            double total=0;
            foreach(var e in Emotions)total+=_output[e];
            foreach(var e in Emotions)_output[e]*=(1-.8*closure)*(1-.7*pose.Mouth)/Math.Max(1,total);
            _output["blink"]=closure;
            foreach(var v in Visemes)_output[v]*=1-mouth;
            _output["aa"]+=pose.Mouth;
            _output["ou"]+=pose.Chew;
        }
        // Do not stack two closed lids. Preserve the independent blink while smiling.
        double room = Clamp01(1 - _output["sad"] - _output["angry"] - _output["surprised"] - _output["relaxed"]);
        double smile = Math.Min(room, SmilingEyes(_output["happy"]));
        double close = pose.Weight > 0 ? Clamp01(pose.CloseEyes) : 0;
        _output["happyEyes"] = smile;
        // Opening the jaw late keeps quiet smiles on the lips. Cheeks and brows
        // still receive the original expression, independent of mouth movement.
        double joy = Clamp01(_output["happy"]);
        _output["smileWide"] = joy * joy * joy;
        _output["smileSoft"] = joy - _output["smileWide"];
        double wink = pose.Weight > 0 ? Clamp01(pose.Wink) : 0;
        double both = Math.Min(1 - smile, Math.Max(close, blink * (room - smile) * (1 - wink)));
        _output["blink"] = both;
        _output["blinkRight"] = Math.Max(0, Math.Min(room - smile, wink) - both);
        double follow = 1 - Math.Exp(-16 * dt);
        _lookLeft += (_targetLeft - _lookLeft) * follow;
        _lookUp += (_targetUp - _lookUp) * follow;
        double open = Clamp01(1 - smile - both);
        _output["lookLeft"] = Math.Max(0, _lookLeft) * open;
        _output["lookRight"] = Math.Max(0, -_lookLeft) * open;
        _output["lookUp"] = Math.Max(0, _lookUp) * open;
        _output["lookDown"] = Math.Max(0, -_lookUp) * open;
        return _output;
    }

    private double Blink(double now)
    {
        if (_nextBlink < 0) _nextBlink = now + Interval();
        if (_blinkStart < 0 && now >= _nextBlink)
        {
            _blinkStart = now; _blinkScale = Tired ? 1.6 : 1; _double = _random.NextDouble() < .15;
        }
        if (_blinkStart < 0) return 0;
        double t = now - _blinkStart, close = Close * _blinkScale, hold = Hold * _blinkScale, open = Open * _blinkScale;
        if (t < close) return t / close;
        if (t < close + hold) return 1;
        if (t < close + hold + open) return 1 - (t - close - hold) / open;
        if (_double) { _double = false; _blinkStart = now; return 0; }
        _blinkStart = -1; _nextBlink = now + Interval();
        return 0;
    }

    private double Interval() => (2 + 4 * _random.NextDouble()) * (Tired ? .7 : 1);
    private static double Toward(double value, double target, double step) => value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
    private static double Clamp01(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
}
