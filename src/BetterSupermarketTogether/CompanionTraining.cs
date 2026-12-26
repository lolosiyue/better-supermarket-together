using System;

namespace BetterSupermarketTogether;

// All arrays are in the seven native work roles' order (no rest slot).
// Only the shop's companion profile holds bonuses. Never add them to raw work counters.
internal sealed class CompanionTraining
{
    internal const int Count=7,StarCost=7;
    public int Settled=-1,PendingDay=-1,Attendance;
    public int[] Bonus=new int[Count],Stars=new int[Count],Practice=new int[Count],Observed=new int[Count];
    internal bool Dirty { get; private set; }
    internal void Saved()=>Dirty=false;
    internal static int Unit(int i)=>i==0?5000:1000;
    internal static int Tier(int days)=>days>=100?5:days>=60?4:days>=30?3:days>=14?2:days>=7?1:0;
    internal static float RefreshNativeSpeed(float current,int role,int oldLevel,int newLevel,float speedFactor,bool unhappy)
    {
        if(role<2 || role>7 || oldLevel==newLevel || oldLevel<1 || newLevel<1 ||
            oldLevel>100 || newLevel>100 || float.IsInfinity(speedFactor) || float.IsNaN(speedFactor))return current;
        float Speed(int level)
        {
            float basis=2.5f+2.5f*speedFactor;
            float speed=basis+(role==4?basis*.8f:0)+.05f*level;
            return Math.Min(12f,Math.Max(1f,speed))*(unhappy ? .9f : 1f);
        }
        return Math.Abs(current-Speed(oldLevel))<.0001f?Speed(newLevel):current;
    }
    internal bool Valid()
    {
        if(Settled< -1 || Settled>1000000 || PendingDay< -1 || PendingDay>1000000 ||
            (PendingDay!=-1 && PendingDay<=Settled) || Attendance<0 || Attendance>1000000 ||
            Bonus?.Length!=Count || Stars?.Length!=Count || Practice?.Length!=Count || Observed?.Length!=Count)return false;
        for(int i=0;i<Count;i++)
            if(Bonus[i]<0 || Bonus[i]>100*Unit(i) || Stars[i]<0 || Stars[i]>10*StarCost ||
               Practice[i]<0 || Practice[i]>2*Unit(i) || Observed[i]<0 || Observed[i]>4)return false;
        return true;
    }
    internal int EffectiveStars(int i,int value)=>Math.Min(10,Math.Max(0,Math.Min(10,value))+Stars[i]/StarCost);
    internal int EffectiveXp(int i,int raw)=>(int)Math.Min(100L*Unit(i),Math.Max(Unit(i),(long)raw+Bonus[i]));
    internal int Level(int i,int raw)=>EffectiveXp(i,raw)/Unit(i);
    internal bool Begin(int day)
    {
        if(day<0 || day>1000000 || day<=Settled || day<PendingDay)return false;
        if(day==PendingDay)return true;
        // A qualified prior day is settled before starting another one.
        if(Attendance>0)return false;
        PendingDay=day;Dirty=true;
        Array.Clear(Practice,0,Count);Array.Clear(Observed,0,Count);
        return true;
    }
    internal void Qualify(int day,int shifts)
    {
        if(day==PendingDay && day>=0 && shifts>0 && Attendance==0)
        {Attendance=Math.Min(shifts,1000000);Dirty=true;}
    }
    internal void Worked(int day,int i,long delta)
    {
        if(day<0 || day!=PendingDay || (uint)i>=Count || delta<=0 || delta>int.MaxValue)return;
        int next=(int)Math.Min(2L*Unit(i),Practice[i]+delta);
        if(next!=Practice[i]){Practice[i]=next;Dirty=true;}
    }
    internal void Observe(int day,int role)
    {
        if(day<0 || day!=PendingDay || role<1 || role>Count || Observed[role-1]>=4)return;
        Observed[role-1]++;Dirty=true;
    }
    internal bool Settle(int day)
    {
        if(day!=PendingDay || day<=Settled || Attendance<=0)return false;
        int tier=Tier(Attendance);
        for(int i=0;i<Count;i++)
        {
            int daily=Unit(i)*(20+5*tier)/100;
            int active=Practice[i]*(50+10*tier)/100;
            int watching=Observed[i]*Unit(i)/20;
            Bonus[i]=Math.Min(100*Unit(i),Bonus[i]+daily+active+watching);
            Stars[i]=Math.Min(10*StarCost,Stars[i]+1+(Practice[i]>0?1:0)+(Observed[i]>0?1:0));
        }
        Settled=day;PendingDay=-1;Attendance=0;Dirty=true;
        Array.Clear(Practice,0,Count);Array.Clear(Observed,0,Count);
        return true;
    }
}
