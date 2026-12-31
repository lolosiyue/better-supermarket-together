using System;
namespace BetterSupermarketTogether;
internal sealed class CompanionLifePolicy
{
    private double _idleSince=-1,_helpAt,_companyAt;
    private double _stillSince=-1,_gestureAt,_lightAt;
    private int _nextFull,_nextLight;
    private bool _initialized, _rubEyes, _rollShoulders;
    internal int CoolDownPose()
    {
        _rollShoulders=!_rollShoulders;
        return _rollShoulders ? CompanionMotionMath.Unwind : 4;
    }
    internal void Reset()
    {
        _initialized=false;_idleSince=_stillSince=-1;
        _helpAt=_gestureAt=_companyAt=_lightAt=0;
        _nextFull=_nextLight=0;_rubEyes=_rollShoulders=false;
    }
    internal void Observe(double now,bool idle)
    {
        if(!_initialized){_initialized=true;_helpAt=now+30;_companyAt=now+20;}
        if(!idle)_idleSince=-1;
        else if(_idleSince<0)_idleSince=now;
    }
    internal bool HelpDue(double now)=>_idleSince>=0 && now-_idleSince>=15 && now>=_helpAt;
    internal void HelpAttempt(double now){_helpAt=now+180;}
    internal bool CompanyDue(double now)=>_idleSince>=0 && now-_idleSince>=5 && now>=_companyAt;
    internal void CompanyAttempt(double now){_companyAt=now+20;}
    internal void Defer(double now)
    {
        _idleSince=_stillSince=-1;
        _helpAt=Math.Max(_helpAt,now+180);_companyAt=Math.Max(_companyAt,now+60);
        _gestureAt=Math.Max(_gestureAt,now+2);_lightAt=Math.Max(_lightAt,now+2);
    }

    internal static bool Light(int kind)=>kind==CompanionMotionMath.EarFlick || kind==1 || kind==3;
    internal static bool CanPose(int role,int state,int held,bool moving,bool requested)
    {
        if(moving || held!=0)return false;
        // Manual demonstrations are visual only. Automatic ones avoid active work states.
        return requested || state==0 || state==10 || state==-1 || role==0 && state==1;
    }

    internal void ObservePose(double now,bool stationary)
    {
        if(_lightAt==0)_lightAt=now+3;
        if(!stationary)_stillSince=-1;
        else if(_stillSince<0)_stillSince=now;
    }

    // Visual availability is independent of whether a job may be borrowed.
    // Choose without advancing the clock. Only a successful start consumes a slot.
    internal int NextPose(double now,CompanionBehaviorPreferences p,bool tired)
    {
        if(p.Frequency=="關")return -1;
        if(_stillSince>=0 && now-_stillSince>=2 && now>=_gestureAt)
        {
            for(int i=0;i<3;i++)
            {
                int id=(_nextFull+i)%3;
                if(id==0 && p.Stretch)return 0;
                if(id==1 && p.Skirt)return 2;
                if(id==2 && tired && p.YawnOn)return _rubEyes ? CompanionMotionMath.Fatigue : 8;
            }
        }
        if(now<_lightAt)return -1;
        if(_nextLight==1 && p.Look)return 1;
        if(_nextLight==2 && p.Nod)return 3;
        return CompanionMotionMath.EarFlick;
    }
    internal void Started(double now,int kind,double random,double scale)
    {
        double r=Math.Max(0,Math.Min(1,random));
        bool sparse=scale>1;
        if(Light(kind))
        {
            _nextLight=(_nextLight+1)%3;
            _lightAt=now+(sparse?60+60*r:9+6*r);
            _gestureAt=Math.Max(_gestureAt,now+5);
        }
        else
        {
            if(kind==8 || kind==CompanionMotionMath.Fatigue)_rubEyes=kind==8;
            _nextFull=kind==0?1:kind==2?2:0;
            _gestureAt=now+(sparse?180+180*r:14+8*r);
            _lightAt=Math.Max(_lightAt,now+(sparse?60:8));
        }
    }

    internal static bool Idle(int role,int state,int held,bool playing,bool known,int wait,bool moving)
    {
        if(held!=0 || moving || role<0 || role>6 || role==4)return false;
        if(state==-1)return playing && known && wait==0;
        if(playing)return false;
        return role==0 ? state==0 || state==1 : role==2 ? state==0 : state==10;
    }
}
