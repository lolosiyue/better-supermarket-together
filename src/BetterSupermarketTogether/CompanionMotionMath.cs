using System;
using System.Numerics;

namespace BetterSupermarketTogether;

// Engine-independent two-bone solve: preserve segment lengths and the animated bend plane.
internal static class CompanionMotionMath
{
    // Coordinates are shoulder relative, in units of arm length, facing the visitor.
    internal readonly struct Gesture
    {
        internal readonly Vector3 Wrist;
        internal readonly float Weight, Roll, Tap;
        internal Gesture(Vector3 wrist, float weight, float roll, float tap)
        { Wrist=wrist; Weight=weight; Roll=roll; Tap=tap; }
    }

    internal const float WaveSeconds=2.6f, HighFiveSeconds=2.1f;
    private static float Ease(float time, float begin, float end)
    {
        float t=Math.Max(0,Math.Min(1,(time-begin)/(end-begin)));
        return t*t*(3-2*t);
    }

    internal static Gesture Greeting(bool highFive, float time)
    {
        if (highFive)
        {
            // Lift, hold an invitation, extend, absorb the tap and lower the arm.
            float lift=Ease(time,0,.52f)*(1-Ease(time,1.42f,HighFiveSeconds));
            float tap=Ease(time,.72f,.94f)*(1-Ease(time,.99f,1.22f));
            float recoil=Ease(time,1.01f,1.22f)*(1-Ease(time,1.22f,1.45f));
            return new Gesture(new Vector3(.17f-.09f*tap,.39f+.045f*tap-.045f*recoil,
                .49f+.335f*tap-.08f*recoil),lift,7-6*tap,tap);
        }
        float raised=Ease(time,0,.54f)*(1-Ease(time,1.98f,WaveSeconds));
        float envelope=Ease(time,.36f,.66f)*(1-Ease(time,1.74f,2.04f));
        float phase=(time-.45f)*(float)(Math.PI*2/.60);
        float sway=(float)Math.Sin(phase)*envelope;
        float roll=(float)Math.Sin(phase-.38f)*envelope;
        return new Gesture(new Vector3(.32f+.135f*sway,.37f-.04f*sway*sway,.34f),
            raised,5+26*roll,0);
    }

    internal const int Rice = 10, EarFlick = 11, Listen = 12, Praise = 13, Wipe = 14, RubShoulder = 15, Clean = 16, Fix = 17;
    // One sample drives the skeleton, expression mixer, fabric and props in LateUpdate.
    internal struct Pose
    {
        internal float Pitch, Roll, Yaw, Shoulders, Skirt, Flare, EarL, EarR;
        internal float Smile, Relax, Surprise, CloseEyes, Mouth, Chew, Weight, Lift, Wink;
        internal bool HasBite, Eating;
    }

    // Small counter-lean while carrying; shifts and ear flicks only build up at rest.
    internal static Pose CarryPose(float seconds,float load,float carrying,float still)
    {
        float w=Math.Max(0,Math.Min(1,carrying)), calm=Math.Max(0,Math.Min(1,still));
        float weight=w*Math.Max(0,Math.Min(1,load));
        float breath=(float)Math.Sin(seconds*1.85), sway=(float)Math.Sin(seconds*.83);
        float pause=seconds%13f;
        return new Pose { Weight=Math.Max(w,calm),Pitch=-1.3f*w-2.1f*weight+.45f*calm*breath,
            Roll=1.35f*calm*sway,Yaw=1.8f*calm*(float)Math.Sin(seconds*.64),
            Shoulders=1.6f*weight+calm*(.7f*breath+1.5f*Twitch(pause-6.1f)),
            Smile=.18f*calm,Relax=.15f*calm,Skirt=.75f*sway*calm,
            EarL=.68f*calm*Twitch(pause-3.8f),EarR=.54f*calm*Twitch(pause-4.05f) };
    }

    private static float Twitch(float t) =>
        Ease(t,0,.105f)*(1-Ease(t,.105f,.35f)) + .56f*Ease(t,.34f,.46f)*(1-Ease(t,.46f,.75f));

    internal static Pose Sample(int kind, float seconds, float duration, float weight)
    {
        float phase=seconds/duration*(float)Math.PI;
        float pulse=(float)Math.Sin(phase), sway=(float)Math.Sin(phase*2);
        float peak=pulse*pulse*weight, w=weight;
        var p=new Pose { Weight=w, Skirt=3*sway*w, Flare=2*peak };
        switch(kind)
        {
            case 0:
                p.Pitch=-6*peak; p.Roll=4*sway*w; p.Shoulders=14*w; p.Flare=5*peak;
                p.Relax=.65f*w; p.CloseEyes=.93f*peak; break;
            case 1:
                p.Yaw=7*sway*w; p.Roll=-2*sway*w; p.Surprise=.37f*peak;
                p.EarL=Twitch(seconds-.4f)*w; p.EarR=Twitch(seconds-1.75f)*w; break;
            case 2:
                float stroke=.5f-.5f*(float)Math.Cos(phase*4);
                p.Pitch=(4+9*stroke)*w; p.Roll=3*sway*w; p.Skirt=8*sway*w;
                p.Flare=(2+10*stroke)*w; p.Relax=.52f*w; p.Smile=.26f*peak; break;
            case 3:
                p.Pitch=7*peak; p.Shoulders=-3*peak; p.Smile=.85f*peak; p.CloseEyes=.74f*peak; break;
            case 4:
                p.Pitch=5*peak; p.Shoulders=12*sway*w; p.Roll=3*sway*w; p.CloseEyes=.85f*peak; p.Relax=.6f*w; break;
            case 5:
                float wave=(float)Math.Sin((seconds-.45f)*Math.PI*2/.6);
                p.Yaw=-5*w; p.Roll=(4+2*wave)*w; p.Pitch=3*peak; p.Shoulders=4*w;
                p.Skirt=(5*sway+2*wave)*w; p.Smile=.95f*w; p.CloseEyes=.74f*Twitch(seconds-.76f)*w;
                p.EarR=Twitch(seconds-.4f)*w; p.EarL=Twitch(seconds-.55f)*w; break;
            case 6:
                p.Roll=5*peak; p.Pitch=6*peak; p.Yaw=-7*peak; p.Shoulders=7*peak;
                p.Smile=.68f*w; p.CloseEyes=.85f*Twitch(seconds-1.15f)*w; break;
            case 7:
                p.Roll=-6*peak; p.Pitch=5*peak; p.Surprise=.74f*peak; p.EarL=Twitch(seconds-.55f)*w; break;
            case 8:
                p.Pitch=-5*peak; p.Roll=-4*peak; p.Shoulders=5*peak; p.CloseEyes=Math.Min(1,1.45f*peak);
                p.Mouth=.92f*peak*peak; break;
            case 9:
                p.Yaw=-8*w; p.Roll=4*w; p.Shoulders=6*w; p.Smile=.96f*w; p.EarL=Twitch(seconds-.92f)*w;
                p.CloseEyes=.8f*Twitch(seconds-.88f)*w; break;
            case EarFlick:
                p.EarL=Twitch(seconds-.25f)*w; p.EarR=Twitch(seconds-.65f)*w;
                p.Roll=3*(p.EarL-p.EarR); p.Yaw=4*sway*w; p.Surprise=.53f*peak; p.Smile=.35f*w*(1-peak); break;
            case Clean:
                p.Pitch=32*w;p.Yaw=9*sway*w;p.Roll=5*w;p.Shoulders=-8*w;p.Flare=9*peak;
                p.Skirt=4*sway*w;p.Relax=.34f*w;break;
            case Fix:
                p.Pitch=7*w;p.Yaw=-6*w;p.Shoulders=(3+2*(float)Math.Sin(seconds*9))*w;
                p.Roll=2*sway*w;p.EarL=.55f*Twitch(seconds-.86f)*w;break;
            case Listen:
                p.Yaw=4*sway*w;p.Pitch=3*peak;p.Roll=4*peak;
                p.EarL=Twitch(seconds-.24f)*w;p.EarR=Twitch(seconds-.38f)*w;p.Surprise=.43f*peak;p.Smile=.4f*w;break;
            case Praise:
                // A quick one-sided wink as she comes up from the thank-you bow.
                float thanks = seconds / duration;
                p.Wink = Ease(thanks, .70f, .755f) * (1 - Ease(thanks, .797f, .88f)) * w;
                p.Pitch=8*peak;p.Roll=4*peak;p.Shoulders=3*w;p.CloseEyes=.82f*peak;p.Smile=.98f*w;
                p.EarL=Twitch(seconds-.45f)*w;p.EarR=Twitch(seconds-.62f)*w;break;
            case Wipe:
                p.Pitch=6*peak;p.Roll=-5*sway*w;p.Shoulders=5*w;p.Yaw=4*peak;
                p.CloseEyes=.85f*peak;p.Relax=.75f*w;p.Mouth=.23f*peak;break;
            case RubShoulder:
                p.Pitch=6*peak;p.Roll=6*peak;p.Shoulders=5*w*(float)Math.Sin(phase*5);
                p.Yaw=-9*peak;p.CloseEyes=.72f*peak;p.Relax=.7f*w;break;
            case Rice:
                float cycles=Math.Max(0,Math.Min(3,(seconds-.8f)/2.1f));
                float f=cycles-(float)Math.Floor(cycles);
                p.Eating=true; p.HasBite=seconds>=.8f && cycles<3 && f<.515f;
                p.Lift=Ease(f,.06f,.46f)*(1-Ease(f,.54f,.94f));
                p.Mouth=.58f*Ease(f,.33f,.46f)*(1-Ease(f,.49f,.56f))*w;
                p.Chew=.34f*Ease(f,.54f,.63f)*(1-Ease(f,.85f,.97f))*(.55f+.45f*(float)Math.Cos(32*f))*w;
                p.CloseEyes=.75f*Ease(f,.46f,.55f)*(1-Ease(f,.57f,.7f))*w;
                p.Smile=.54f*Ease(f,.57f,.74f)*(1-Ease(f,.82f,1))*w;
                p.Pitch=(7-4*p.Lift)*w; p.Roll=(2-4*p.Lift)*w; p.Yaw=3*w; p.Skirt=2*(p.Lift-.5f)*w;
                break;
        }
        return p;
    }

    internal static bool Solve(Vector3 root, Vector3 joint, Vector3 end, Vector3 goal,
        out Vector3 bend, out Vector3 tip, Vector3? elbowDirection = null)
    {
        bend=joint; tip=end;
        float a=Vector3.Distance(root,joint), b=Vector3.Distance(joint,end);
        Vector3 delta=goal-root;
        if(a<1e-5f || b<1e-5f || delta.LengthSquared()<1e-10f) return false;
        Vector3 axis=Vector3.Normalize(delta);
        float distance=Math.Max(Math.Abs(a-b)+1e-5f,Math.Min(a+b-1e-5f,delta.Length()));
        Vector3 hint=elbowDirection ?? (joint-root);
        Vector3 pole=hint-axis*Vector3.Dot(hint,axis);
        if(pole.LengthSquared()<1e-10f)
        {
            Vector3 fallback=Math.Abs(axis.Y)<.9f?Vector3.UnitY:Vector3.UnitZ;
            pole=fallback-axis*Vector3.Dot(fallback,axis);
        }
        float along=(a*a-b*b+distance*distance)/(2*distance);
        bend=root+axis*along+Vector3.Normalize(pole)*(float)Math.Sqrt(Math.Max(0,a*a-along*along));
        tip=root+axis*distance;
        return true;
    }
}
