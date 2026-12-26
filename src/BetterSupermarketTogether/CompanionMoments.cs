using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// Social reactions are cosmetic only. An incidental mention cannot become a work order.
internal sealed class CompanionMoments
{
    private double _attention,_fatigue,_returnDue,_returnUntil,_closeAt;
    private bool _worked;
    internal int CloseDay=-1;
    internal static int Cue(string raw,IEnumerable<string> aliases)
    {
        string text=(raw??"").Trim().TrimStart('@','＠').TrimEnd('！','。','!','?','？','.','~','～',' ');
        if(text.Length==0 || text.Length>80)return -1;
        string name=aliases?.Where(x=>!string.IsNullOrWhiteSpace(x)).OrderByDescending(x=>x.Length)
            .FirstOrDefault(x=>text.StartsWith(x,StringComparison.OrdinalIgnoreCase) &&
                (text.Length==x.Length || char.IsWhiteSpace(text[x.Length]) || char.IsPunctuation(text[x.Length])));
        if(name!=null)text=text.Substring(name.Length).TrimStart(' ','，',',','、',':','：');
        string[] praise={"謝謝","謝謝你","做得好","做得很好","做得真好","好棒","你真棒","妳真棒","辛苦了","辛苦你了","辛苦妳了","good job","well done","thank you","thanks"};
        if(praise.Contains(text,StringComparer.OrdinalIgnoreCase))return CompanionMotionMath.Praise;
        return name!=null?CompanionMotionMath.Listen:-1;
    }
    internal bool Attention(double now,bool ready)
    {
        if(!ready || now<_attention)return false;
        _attention=now+3;return true;
    }
    internal bool Fatigue(double now,bool busy,bool ready,double energy)
    {
        if(busy && energy<42)_worked=true;
        if(energy>=55)_worked=false;
        if(!_worked || !ready || busy || now<_fatigue)return false;
        _worked=false;_fatigue=now+240;return true;
    }
    internal void Completed(double now){_returnDue=now+1;_returnUntil=now+60;}
    internal void ClearReturn()=>_returnUntil=0;
    internal bool TakeReturn(double now,bool safe)
    {
        if(!safe || _returnUntil<=0 || now<_returnDue || now>_returnUntil)return false;
        ClearReturn();return true;
    }
    internal bool Close(double now,int day,bool closed,bool ready)
    {
        if(!closed || !ready || day<=CloseDay || now<_closeAt)return false;
        CloseDay=day;_closeAt=now+30;ClearReturn();return true;
    }
    // Use movement on the floor. Looking around, head bob and stationary aiming
    // have no direction of travel, so they cannot be treated as a blocked path.
    internal static bool StepAside(float dx,float dz,float x,float z)
    {
        float travel2=dx*dx+dz*dz;
        if(!(travel2>.015f && travel2<64f))return false;
        float ahead=dx*x+dz*z, lateral=dx*z-dz*x;
        return ahead>0 && ahead*ahead<1.8f*1.8f*travel2 &&
            lateral*lateral<.65f*.65f*travel2;
    }
    internal static bool StaffStepAside(float forward,float side,float distance,float sinceMove)=>
        distance<.85f || forward>0 && forward<1.8f && Math.Abs(side)<.65f && sinceMove>=.55f;
    internal static bool RoundDue(bool enabled,bool open,bool busy,bool idle,float now,float next)=>
        enabled && open && !busy && idle && now>=next;
}
