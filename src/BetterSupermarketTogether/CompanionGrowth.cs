using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// Operational counters only. The Harness still owns conversations and relationship memory.
internal sealed class CompanionGrowth
{
    internal sealed class Shift
    {
        public int Day,CheckoutHours,StockHours,OrderHours;
        public List<int> Empty=new(),Carried=new();
        public bool Welcomed;
        public int Hints;
    }
    public int Days;
    public List<Shift> Recent=new();
    private int _day=-1,_previousPressure;
    private double _seconds,_last=-1;
    private readonly HashSet<int> _previousEmpty=new();
    internal bool Dirty { get; private set; }
    internal void Saved()=>Dirty=false;
    internal Shift Today=>Recent.Count>0 && Recent[Recent.Count-1].Day==_day ? Recent[Recent.Count-1]:null;
    internal int Level=>Days>=7?3:Days>=3?2:1;
    internal bool Valid()
    {
        if(Recent==null || Recent.Count>8 || Days<0 || Days>1000000 || Recent.Count!=Math.Min(8,Days))return false;
        int prior=-1;
        foreach(var d in Recent)
        {
            if(d==null || d.Day<=prior || d.Day>1000000 || d.Empty==null || d.Carried==null ||
                d.Empty.Count>32 || d.Carried.Count>12 || d.Hints<0 || d.Hints>2 ||
                d.Empty.Concat(d.Carried).Any(x=>x<0 || x>99999) ||
                ((d.CheckoutHours|d.StockHours|d.OrderHours)&~0xffffff)!=0)return false;
            prior=d.Day;
        }
        return true;
    }
    // Skipping days, opening menus and reloading the same day award no extra shifts.
    internal bool Attend(int day,double now,bool working)
    {
        if(day!=_day)
        {
            _day=day;_seconds=0;_last=-1;ForgetSample();
        }
        if(!working || day<0 || day>1000000)
        {
            _last=-1;ForgetSample();return false;
        }
        if(Recent.Count!=0 && Recent[Recent.Count-1].Day>=day)return false;
        if(_last>=0 && now>=_last)_seconds+=Math.Min(5,now-_last);
        _last=now;
        if(_seconds<30 || Days>=1000000)return false;
        if(Recent.Count==8)Recent.RemoveAt(0);
        Recent.Add(new Shift{Day=day});Days++;Dirty=true;
        return true;
    }
    internal void ForgetSample(){_previousPressure=0;_previousEmpty.Clear();}
    internal void Learn(CompanionDispatchPolicy.Demand d,int hour)
    {
        var today=Today;
        if(today==null || hour<0 || hour>23)return;
        int current=(d.Normal(1)?1:0)|(d.Normal(2)?2:0)|(d.Normal(6)?4:0);
        int confirmed=current&_previousPressure;
        _previousPressure=current;
        int bit=1<<hour;
        void Record(ref int mask,int flag)
        {
            if((confirmed&flag)!=0 && (mask&bit)==0){mask|=bit;Dirty=true;}
        }
        Record(ref today.CheckoutHours,1);Record(ref today.StockHours,2);Record(ref today.OrderHours,4);
        foreach(int id in d.EmptyProducts)
        {
            if(today.Empty.Count>=32)break;
            if(id>=0 && id<=99999 && _previousEmpty.Contains(id) && !today.Empty.Contains(id))
            {today.Empty.Add(id);Dirty=true;}
        }
        _previousEmpty.Clear();_previousEmpty.UnionWith(d.EmptyProducts);
    }
    internal bool Peak(int role,int hour)
    {
        if(Level<2 || Today==null || hour<0 || hour>23 || (role!=1 && role!=2 && role!=6))return false;
        int n=0;
        foreach(var s in Recent)
        {
            if(s.Day>=_day || _day-s.Day>7)continue;
            int mask=role switch{1=>s.CheckoutHours,2=>s.StockHours,6=>s.OrderHours,_=>0};
            if((mask&(1<<hour))!=0 && ++n>=2)return true;
        }
        return false;
    }
    internal void Anticipate(CompanionDispatchPolicy.Demand d,int hour)
    {
        // Never feed a lowered threshold back into training. A live need is still required.
        d.EarlyCheckout=Peak(1,hour);
        d.EarlyStock=Peak(2,hour);
        d.EarlyOrders=Peak(6,hour);
    }
    internal void Carried(int product)
    {
        var day=Today;
        if(day!=null && product>=0 && product<=99999 && day.Carried.Count<12 && !day.Carried.Contains(product))
        {day.Carried.Add(product);Dirty=true;}
    }
    internal bool Familiar(int id,bool carried)
    {
        if(Level<3 || Today==null || id<0)return false;
        int n=0;
        foreach(var day in Recent)
            if(day.Day<_day && _day-day.Day<=7 && (carried?day.Carried:day.Empty).Contains(id) && ++n>=2)return true;
        return false;
    }
    internal void Welcomed(){if(Today!=null){Today.Welcomed=true;Dirty=true;}}
    internal void Hinted(){if(Today!=null && Today.Hints<2){Today.Hints++;Dirty=true;}}
    internal int RestockPriority(int product,int units,int capacity)
    {
        if(units<0 || units>=capacity)return -1;
        if(Level<3 || Today==null)return 0;
        if(units==0)return Familiar(product,false)?3:2;
        return (long)units*4<=capacity && Familiar(product,false)?1:0;
    }
}

// Measure a single uninterrupted hold. Never carry a stale hint over to a different box.
internal sealed class CompanionBoxHint
{
    private int _id=-1,_box,_units;
    private double _since,_retry;
    private bool _shown;
    internal void Clear(){_id=-1;_shown=false;}
    internal void Shown()=>_shown=true;
    internal bool Due(CompanionGrowth growth,int id,int box,int units,double now)
    {
        if(id<0 || id>99999 || units<=0 || box==0 || growth?.Today==null){Clear();return false;}
        if(_id!=id || _box!=box || _units!=units || now<_since)
        {
            _id=id;_box=box;_units=units;_since=_retry=now;_shown=false;return false;
        }
        double delay=growth.Familiar(id,true)?6:12;
        if(now-_since<delay)return false;
        growth.Carried(id);
        if(_shown || growth.Level<2 || now<_retry || growth.Today.Hints>=2)return false;
        _retry=now+10;return true;
    }
    internal static string Direction(float x,float z)
    {
        int sector=((int)Math.Round(Math.Atan2(x,z)*4/Math.PI)+8)%8;
        return sector switch{0=>"正前方",1=>"右前方",2=>"右方",3=>"右後方",4=>"正後方",5=>"左後方",6=>"左方",_=>"左前方"};
    }
    internal static bool Better(int space,float distance,int bestSpace,float bestDistance,int units)
    {
        if(space<=0 || distance<0 || !(distance<=60*60))return false;
        if(bestSpace<=0)return true;
        if((space>=units)!=(bestSpace>=units))return space>=units;
        return distance<bestDistance;
    }
}
