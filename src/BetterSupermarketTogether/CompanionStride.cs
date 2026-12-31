using System;

namespace BetterSupermarketTogether;

// One stride is a complete left/right cycle. Distances are metres in the
// companion's unscaled bind space, independent of the native worker's height.
internal struct CompanionStride
{
    internal float Phase, Weight, Run, Length;
    private float _speed, _blend, _run, _paceRatio;
    internal const float MaxCadence=2.12f;
    internal const float RunStance=.312f;
    private const float MaxLength=2.10f;
    private static float Sat(float x) => Math.Max(0,Math.Min(1,x));
    private static float Smooth(float x) { x=Sat(x); return x*x*(3-2*x); }
    private static float Mix(float a,float b,float t) => a+(b-a)*t;
    private static float Ease(float from,float to,float value) => Smooth((value-from)/(to-from));
    internal void Update(float travel,float dt,bool moving)
    {
        // Drop invalid samples, teleports and pauses without replaying distance.
        if(!(dt>=.000001f && dt<=.16f && travel>=0 && travel<=.23f+dt*15))return;
        // Smooth distance before advancing the cycle. Small batches of
        // network position updates must not freeze each foot between ticks.
        float sample=moving?travel/dt:0;
        _speed=Math.Min(13,_speed+(sample-_speed)*(1-(float)Math.Exp(-dt*19)));
        float goal=Ease(.038f,.36f,_speed);
        _blend=Math.Max(_blend-dt*4.5f,Math.Min(_blend+dt*5.4f,goal));
        Weight=Smooth(_blend);
        float desired=Ease(1.57f,2.72f,_speed);
        _run=Math.Max(_run-dt*4.4f,Math.Min(_run+dt*4.4f,desired));
        Run=Smooth(_run);
        if(_blend<=0)
        {
            Phase=0;
            return;
        }
        float walk=.64f+.544f*Sat((_speed-.17f)/1.43f);
        float jog=1.385f+(MaxLength-1.385f)*Sat((_speed-1.52f)/2.52f);
        Length=Mix(walk,jog,Run);
        // Bound the cadence on very fast trained employees. Only the visual
        // stride changes. Navigation, tasks and the authoritative root are untouched.
        float cadence=Math.Min(MaxCadence,_speed/Length);
        _paceRatio=1+Run*Run*Math.Max(0,_speed/(MaxCadence*MaxLength)-1);
        Phase+=cadence*dt;
        Phase-=(float)Math.Floor(Phase);
    }

    internal readonly struct Step
    {
        internal readonly float Out, Height, Forward, Pitch, Toes, Yaw;
        internal Step(float side,float height,float forward,float pitch,float toes,float yaw)
        {
            Out=side; Height=height; Forward=forward; Pitch=pitch; Toes=toes; Yaw=yaw;
        }
    }

    // A faster trained worker spends less time on the floor per step.
    // Retime the air phase symmetrically with continuous speed at each end.
    private float AtSpeed(float t,float plant)
    {
        if(_paceRatio<=1)return t;
        float contact=plant/_paceRatio;
        t-=(plant-contact)*.5f;
        if(t<0)t+=1;
        if(t<=contact)return t*_paceRatio;
        float u=(t-contact)/(1-contact);
        float x=1-2*u, x2=x*x;
        float ease=u*(1-u)*x*x2*x2*x2;
        return plant+(1-plant)*u+(_paceRatio-1)*ease;
    }

    // The planted shoe travels backwards at the root's speed. During swing
    // a smooth return meets the same position and velocity at the next heel strike.
    internal Step Foot(bool right)
    {
        float t=Phase+(right?.5f:0);
        if(t>=1)t-=1;
        float r=Run;
        float plant=Mix(.566f,RunStance,r);
        t=AtSpeed(t,plant);
        float u=Sat((t-plant)/(1-plant));
        float mid=(float)Math.Sin(Math.PI*u);
        float flight=mid*mid;
        float stride=Mix(.255f,.122f,r)-t+Smooth(u);
        float land=Mix(-11,-5,r);
        float off=Mix(30,45,r);
        float angle=land*(1-Ease(0,plant*.22f,t))+
            off*Ease(.57f*plant,plant,t)+(land-off)*Ease(.15f,.89f,u)+flight*Mix(7,24,r);
        float toe=angle-Math.Max(0,angle)*.57f*(1-Ease(.02f,.48f,u));
        float a=angle*((float)Math.PI/180),b=toe*((float)Math.PI/180);
        float sn=(float)Math.Sin(a),cs=(float)Math.Cos(a);
        float st=(float)Math.Sin(b),ct=(float)Math.Cos(b);
        // Heel, toe joint, and distal sole offsets measured on the Mary Janes.
        float heel=.0732f*cs-.042f*sn;
        float ball=.0557f*cs+.0891f*sn+.0168f*ct+.057f*st;
        // As the heel peels away the shoe flexes at the metatarsals.
        // The seam of the skinned sole rises slightly more than a rigid shoe.
        float flex=Ease(0,6,angle)*(1-.88f*Ease(11,46,angle));
        float roll=Ease(0,-9,angle)*.0018f;
        float settle=(.0115f*flex+.001f+roll+.0014f*r)*(1-flight);
        float pivot=angle<0 ? -.039f*(1-cs)+.0713f*sn :
            .0891f*(1-cs)+.0557f*sn+.079f*(1-ct)+.0156f*st;
        float lift=flight*(1+.40f*(float)Math.Sin(2*Math.PI*u))*Mix(.044f,.168f,r);
        float outwards=Mix(.064f,.066f,r)+flight*Mix(.012f,.021f,r);
        return new Step(outwards,Math.Max(heel,ball)-.069264f+lift-settle,
            Length*stride+pivot-.003f,angle,toe,Mix(4,2,r)-flight*2);
    }
}
