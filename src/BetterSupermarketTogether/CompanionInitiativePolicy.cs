using System;
using System.Collections.Generic;
using System.Linq;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

// No executable model text. Each response is a single use vote for a limited time.
internal sealed class CompanionInitiativePolicy
{
    private readonly Queue<double> _requests=new();
    private double _next,_expires,_focusUntil,_last;
    private int _day=-1,_phase=-1;
    private string _signal,_focus;
    private HashSet<string> _offered;
    internal string Pending {get;private set;}
    internal bool Speech {get;private set;}
    internal string Focus(double now)=>now<_focusUntil?_focus:null;
    internal void ClearFocus(){_focus=null;_focusUntil=0;}
    internal void Invalidate(){Pending=null;_offered=null;Speech=false;}
    internal void Cancel(){Invalidate();ClearFocus();}
    internal void Reset()
    {
        Cancel();_day=_phase=-1;_signal=null;_next=0;
        // The hourly quota survives re-binding or changing shops in this process.
    }
    internal void Player(double now)
    {
        Cancel();_next=Math.Max(_next,now+45);
    }
    internal string Offer(double now,int day,int phase,string signal,bool eligible,bool speech,IEnumerable<string> choices)
    {
        if(day!=_day || phase!=_phase)
        {
            Cancel();_day=day;_phase=phase;_next=Math.Max(_next,now+45);_signal=null;
        }
        if(!eligible || day<0){Cancel();return null;}
        if(Pending!=null && now>=_expires)Cancel();
        if(Pending!=null){Speech&=speech;return Pending;}
        while(_requests.Count>0 && now-_requests.Peek()>=3600)_requests.Dequeue();
        if(now<_next || _requests.Count>=6 || signal==_signal && now-_last<600)return null;
        _offered=new HashSet<string>(choices,StringComparer.Ordinal);
        Pending=Guid.NewGuid().ToString("N").Substring(0,16);
        _last=now;_next=now+180;_expires=now+75;_signal=signal;Speech=speech;
        _requests.Enqueue(now);
        return Pending;
    }
    internal bool Apply(string id,int day,int phase,string choice,double now,IEnumerable<string> live,out bool speak)
    {
        speak=false;
        if(Pending==null || id!=Pending)return false;
        bool valid=_day==day && _phase==phase && now<_expires && _offered.Contains(choice) && live.Contains(choice);
        speak=valid && Speech;
        Cancel();
        if(!valid)return false;
        _focus=choice;_focusUntil=now+90;
        return true;
    }
    internal static int Target(string choice)=>choice!=null && choice.StartsWith("sku",StringComparison.Ordinal) &&
        int.TryParse(choice.Substring(3),out int id) && id>=0 && id<=99999 && choice=="sku"+id?id:-1;
    internal static IEnumerable<int> Products(Demand d)=>d.EmptyProducts.Where(id=>id>=0 && id<=99999).OrderBy(id=>id).Take(3);
    internal static string[] Choices(Demand d,bool visit,bool closed)
    {
        var list=new List<string>{"auto"};
        if(!closed)list.AddRange(new[]{"patrol","restock","clean"});
        if(!closed && d!=null)
        {
            if(d.FreeTills>0 && d.Customers>=2)list.Add("checkout");
            if(d.Parcels>0)list.Add("orders");
            if(d.ProductionJobs>0)list.Add("production");
            if(d.Boxes>0)list.Add("storage");
            foreach(int id in Products(d))list.Add("sku"+id);
        }
        if(visit)list.Add("visit");
        return list.ToArray();
    }
    internal static void Adapt(Demand d,string choice)
    {
        if(choice=="checkout")d.CoverTill=true;
        if(choice=="orders")d.EarlyOrders=true;
        if(choice=="storage" && d.Boxes>0)d.UnattendedBoxes=true;
        if(choice=="restock" || Target(choice)>=0)d.EarlyStock=true;
    }
    internal static IEnumerable<int> Prefer(IEnumerable<int> order,string choice)
    {
        int target=Target(choice)>=0?Stock:choice switch{"orders"=>Orders,"production"=>Production,"storage"=>Storage,"restock"=>Stock,_=>0};
        return target==0?order:order.OrderBy(i=>i==Checkout || i==Repair?0:i==target?1:2);
    }
}
