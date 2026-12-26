using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// Store-local observations only. No prompts, chat, player IDs or references to Unity objects.
internal sealed class CompanionPartnerPolicy
{
    // A recovered route is only a problem if the same worker repeatedly needs recovery
    // on the same job with no native work credit in between.
    internal sealed class Retry
    {
        private double _since,_last;
        private int _role,_xp,_tries;
        internal bool Failed(int role,int xp,double now)
        {
            if(_tries==0 || now<_last || now-_since>120 || role!=_role || xp!=_xp)
            { _role=role;_xp=xp;_tries=1;_since=_last=now;return false; }
            if(now-_last<3)return false;
            _last=now;return ++_tries==3;
        }
    }
    internal sealed class Shift
    {
        public int Visits,Handled,Relief;
        public int Day,Commands,Progress,Blocked,FirstDisplays,Reports,Notes;
        public bool Morning,Brief,Closing,Quiet,Desk;
        public int[] Roles=new int[8],Hours=new int[8];
        public List<int> Personal=new(),Introduced=new();
        internal bool Valid()=>Day>=0 && Roles?.Length==8 && Roles.All(ValidCount) && Hours?.Length==8 && Hours.All(h=>h>=0 && h<1<<24) &&
            new[]{Visits,Handled,Relief,Commands,Progress,Blocked,FirstDisplays,Reports,Notes}.All(ValidCount) &&
            Personal!=null && Personal.Count<=64 && Personal.All(Product) && Introduced!=null && Introduced.Count<=512 && Introduced.All(Product);
        private static bool ValidCount(int n)=>n>=0 && n<=9999;
    }
    public List<Shift> History=new();
    public HashSet<int> Known=new(),Pending=new();
    public bool Initialized,Century;
    // Game retail and crafted IDs overlap. The upper range is only for internal catalogue keys.
    internal const int Crafted=1000000;
    private static bool Product(int id)=>id>=0 && id<=99999 || id>=Crafted && id<=Crafted+99999;
    internal Shift Current=>History.Count==0?null:History[History.Count-1];
    internal bool Valid()=>History!=null && History.Count<=14 && History.All(x=>x!=null && x.Valid()) &&
        History.Zip(History.Skip(1),(a,b)=>a.Day<b.Day && b.Day-a.Day<14).All(x=>x) &&
        Known!=null && Known.Count<=4096 && Known.All(Product) && Pending!=null && Pending.IsSubsetOf(Known);
    internal Shift Start(int day)
    {
        if(day<0)return null;
        if(Current?.Day==day)return Current;
        if(Current!=null && day<Current.Day)
        {
            History.RemoveAll(x=>x.Day>day);
            Known.Clear();Pending.Clear();Initialized=false;
        }
        History.RemoveAll(x=>x.Day<=day-14);
        if(Current?.Day!=day)History.Add(new Shift{Day=day});
        return Current;
    }
    internal static void Plus(ref int n){if(n<9999)n++;}
    internal void Requested(int role,int hour=-1)
    {
        var d=Current;if(d==null)return;
        Plus(ref d.Commands);
        if(role<1 || role>7)return;
        Plus(ref d.Roles[role]);
        if(hour>=0 && hour<24)d.Hours[role]|=1<<hour;
    }
    // Give one vote per day. A 64-person batch or repeatedly clicking one task cannot form a habit.
    internal bool OftenAt(int role,int hour)=>role>0 && role<8 && hour>=0 && hour<24 &&
        History.Count(x=>(x.Hours[role] & (1<<hour))!=0)>=2;
    internal int Days(int role)=>role>0 && role<8?History.Count(x=>x.Roles[role]>0):0;
    internal int Favorite=>Enumerable.Range(1,7).Where(i=>Days(i)>=2).OrderByDescending(Days).FirstOrDefault();
    internal bool Quiet=>History.Count(x=>x.Quiet)>=2;
    internal bool MorningHabit=>History.Count(x=>x.Morning)>=2;
    internal bool WantsReport=>History.Count(x=>x.Reports>0)>=2;
    internal bool HandsOn(int id)=>History.Count(x=>x.Personal.Contains(id))>=2;
    internal IEnumerable<int> Rank(int[] priorities)
    {
        // Urgent till and repair pressure always win. No demand is manufactured by this ranking.
        return priorities.Take(2).Concat(priorities.Skip(2).OrderByDescending(i=>Days(i)>=2?Days(i):0));
    }
    internal bool Survey(IEnumerable<int> unlocked,ISet<int> displayed,ISet<int> stock)
    {
        bool changed=false,any=false;
        foreach(int id in unlocked)
        {
            if(!Product(id) || Known.Count>=4096 && !Known.Contains(id))continue;
            any=true;
            bool added=Known.Add(id);
            changed|=added;
            if(displayed.Contains(id))changed|=Pending.Remove(id);
            else if(added && Initialized || stock.Contains(id))changed|=Pending.Add(id);
        }
        Initialized|=any;
        return changed;
    }
    internal void Display(int id,bool first)
    {
        if(!Product(id) || Current==null)return;
        if(first || Pending.Contains(id) || Current.Introduced.Contains(id))
        {
            Pending.Remove(id);
            if(Current.Introduced.Count<512 && !Current.Introduced.Contains(id))
            { Current.Introduced.Add(id);Plus(ref Current.FirstDisplays); }
        }
        else if(Current.Personal.Count<64 && !Current.Personal.Contains(id))Current.Personal.Add(id);
    }
    internal static bool Ready(int[] a,int pair,int id)=>a!=null && pair>=0 && pair%2==0 &&
        pair<a.Length-1 && a[pair]==id && Product(id) && a[pair+1]>=0;
    internal static bool Placed(int[] a,int pair,int id,int before,int units,int remaining)=>
        Ready(a,pair,id) && before>=0 && a[pair+1]>before && units>0 && remaining>=0 && remaining<units;
    internal static bool Empty(int expected,int actual,int held,int units,bool sameBox,bool nearby)=>
        Product(expected) && expected<Crafted && actual==expected && held==1 && units==0 && sameBox && nearby;
    internal static bool Prepare(int placements,int capacity,int count,int units,bool close,bool same)=>
        placements>=2 && capacity>count && count>0 && units>0 && capacity-count>units && close && same;
}
