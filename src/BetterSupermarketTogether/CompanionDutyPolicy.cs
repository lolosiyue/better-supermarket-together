using System;
using System.Collections.Generic;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

// Evaluates evidence from the shop, with no dependency on player activity or chat.
internal sealed class CompanionDutyPolicy
{
    internal enum Period { Preparing,Trading,Closing }
    internal enum Job { None,Repair,Empty,Clean,Low,Patrol }
    internal enum Outcome { Interrupted,Failed,Changed,Verified }
    private int _day=-1;
    private Period _period;
    private double _next,_patrol,_settleUntil;
    private int _closingJobs;
    private readonly Dictionary<int,double> _retry=new();
    internal int Cursor;
    internal int BlockedCount=>_retry.Count;
    internal void Reset()
    {
        _day=-1;_next=_patrol=_settleUntil=0;Cursor=_closingJobs=0;_retry.Clear();
    }
    internal void Begin(int day,Period period,double now)
    {
        if(day!=_day){Reset();_day=day;_next=now+3;}
        if(period!=_period){_period=period;_next=now+3;_patrol=0;}
    }
    internal bool Due(double now,bool ready)
    {
        if(!ready || _day<0 || now<_next || now<_settleUntil ||
            _period==Period.Closing && _closingJobs>=2)return false;
        _next=now+8;
        return true;
    }
    internal void Review(double now,bool patrol)
    {
        _next=Math.Min(_next,now);
        if(patrol)_patrol=now;
    }
    internal bool CanPatrol(double now)=>now>=_patrol && _period!=Period.Closing;
    internal bool Available(int key,double now)=>!_retry.TryGetValue(key,out double until) || now>=until;
    internal void Skip(int key,double now,int seconds=60)
    {
        if(_retry.Count>=128 && !_retry.ContainsKey(key))
        {
            int oldest=0;double first=double.MaxValue;
            foreach(var item in _retry)if(item.Value<first){oldest=item.Key;first=item.Value;}
            _retry.Remove(oldest);
        }
        _retry[key]=now+seconds;
    }
    internal void Started(Job job,double now)
    {
        if(job==Job.Patrol)_patrol=now+90;
        if(_period==Period.Closing)_closingJobs++;
    }
    internal void End(Job job,int key,Outcome outcome,double now)
    {
        if(outcome==Outcome.Failed)Skip(key,now,90);
        else if(outcome==Outcome.Verified && job!=Job.Patrol)Skip(key,now,15);
        else if(outcome==Outcome.Changed)Skip(key,now,20);
        _next=now+(outcome==Outcome.Interrupted?12:3);
        _settleUntil=_next;
    }
    internal static Job Decide(bool repair,bool empty,bool clean,bool low,bool patrol)=>
        repair?Job.Repair:empty?Job.Empty:clean?Job.Clean:low?Job.Low:patrol?Job.Patrol:Job.None;
    internal static int Priority(int count,int capacity,bool familiar,bool preparing)
    {
        if(capacity<=0 || count<0 || count>=capacity)return -1;
        if(count==0)return familiar?4:3;
        if((long)count*2<=capacity && (preparing || familiar))return 2;
        return (long)count*4<=capacity?1:-1;
    }
    internal static void Cover(Demand d)
    {
        // These flags never feed back into the observed peak-hours history.
        d.UnattendedTill=d.Staff[Checkout]==0 && d.FreeTills>0 && d.Customers>=2;
        d.UnattendedBoxes=d.Staff[Storage]==0 && d.Boxes>0;
        d.EarlyOrders|=d.Parcels>0 && d.Staff[Orders]==0;
    }
    internal static bool ProtectRole(Demand d,int role)=>role switch
    {
        Checkout=>d.Customers>0,Stock=>d.EmptyRows>0,Storage=>d.Boxes>0,Repair=>d.Broken>0,
        Orders=>d.Parcels>0,Production=>d.ProductionJobs>0,Security=>d.Staff[Security]<=1,_=>false
    };
    internal static bool CanBorrowSelf(Demand d,int role,int target)=>
        role!=Checkout && role!=Security && !ProtectRole(d,role) && (target==Checkout || target==Repair || target==Orders || target==Production || target==Storage);
    internal static bool CanYield(Job job,bool handsFree,bool handoff,bool critical)=>
        critical && handsFree && !handoff && (job==Job.Patrol || job==Job.Low);
}
