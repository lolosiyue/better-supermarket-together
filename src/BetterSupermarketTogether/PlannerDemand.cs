using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// A planning snapshot only. Reservations constrain the planner, never the game's own
// purchases, native orders, recipe data or inventory.
internal sealed class PlannerDemand
{
    internal readonly Dictionary<int,int> Orders=new Dictionary<int,int>();
    internal readonly Dictionary<int,int> Production=new Dictionary<int,int>();
    internal readonly HashSet<int> Ingredients=new HashSet<int>();
    private readonly HashSet<int> _orders=new HashSet<int>();
    internal int OpenOrders, PendingOrders, Jobs, Unknown;
    internal bool Valid => Unknown==0;
    internal static int Get(Dictionary<int,int> source,int id)=>source.TryGetValue(id,out int value)?value:0;
    private static void Add(Dictionary<int,int> source,int id)=>source[id]=Get(source,id)+1;
    internal int Required(int id)=>Get(Orders,id)+Get(Production,id);
    internal bool CanSupply(int id)=>Valid && Required(id)==0;
    internal int Short(int id,int stock)=>Math.Max(0,Required(id)-stock);

    internal void Order(string encoded,IEnumerable<int> covered=null,IEnumerable<int> remaining=null,bool pending=false)
    {
        if(string.IsNullOrWhiteSpace(encoded)) return;
        string[] fields=encoded.Split('|');
        if(fields.Length!=4 || !int.TryParse(fields[0],out int ticket) || ticket<0) {Unknown++;return;}
        if(!_orders.Add(ticket)) return;
        OpenOrders++;
        if(pending) PendingOrders++;
        // Worker assignments already contain just the outstanding items (including any bonus).
        var needs=new List<int>();
        if(remaining!=null) needs.AddRange(remaining);
        else if(!string.IsNullOrWhiteSpace(fields[3]))
            foreach(string token in fields[3].Split('_'))
            {
                if(!int.TryParse(token,out int id) || id<0) { Unknown++;continue; }
                needs.Add(id);
            }
        if(covered!=null) foreach(int id in covered) needs.Remove(id);
        foreach(int id in needs) if(id>=0)Add(Orders,id);else Unknown++;
    }

    internal void Recipe(string recipe,string extras,IEnumerable<int> tray,Dictionary<int,int> stock)
    {
        Jobs++;
        if(string.IsNullOrWhiteSpace(recipe) || string.IsNullOrWhiteSpace(extras)) {Unknown++;return;}
        var present=new HashSet<int>(tray??Array.Empty<int>());
        var groups=recipe.Split('|').ToList();
        if(extras!="999") groups.AddRange(extras.Split('-'));
        // Each | is required, while alternatives in one group are separated by -.
        // The game checks membership, so one ingredient can satisfy overlapping groups.
        var choices=new List<int[]>();
        foreach(string part in groups)
        {
            var ids=new List<int>();
            foreach(string raw in part.Split('-'))
            {
                if(!int.TryParse(raw,out int id) || id<0 || id==999) {Unknown++;continue;}
                Ingredients.Add(id);
                if(!ids.Contains(id)) ids.Add(id);
            }
            if(ids.Count>0) choices.Add(ids.ToArray());
        }
        foreach(var ids in choices.OrderBy(c=>c.Length))
        {
            if(ids.Any(present.Contains))continue;
            int selected=ids.OrderByDescending(id=>Get(stock,id)-Required(id)).First();
            Add(Production,selected);
            present.Add(selected);
        }
    }
}

internal sealed class PlannerWatch
{
    private HashSet<string> _items;
    private readonly HashSet<string> _newKeys=new HashSet<string>();
    internal string[] LastUnlocks=Array.Empty<string>();
    private int _space,_store,_orders,_production;
    private float _next;
    internal int NewItems,NewCells,NewOrders,NewJobs;
    internal string Sample(IEnumerable<string> ids,int space,int store,int orders,int production,float now)
    {
        var seen=new HashSet<string>(ids);
        if(seen.Count==0) return null;
        if(_items!=null)
        {
            foreach(string k in seen)if(!_items.Contains(k))_newKeys.Add(k);
            _newKeys.IntersectWith(seen);
            NewItems=_newKeys.Count;
            NewCells+=Math.Max(0,space-_space);
            if((store&~_store)!=0) NewCells++;
            if(orders>_orders)NewOrders+=orders-_orders;
            if(production>_production)NewJobs+=production-_production;
        }
        _items=seen;_space=space;_store=store;_orders=orders;_production=production;
        if(orders==0)NewOrders=0;
        if(production==0)NewJobs=0;
        if(now<_next || NewItems+NewCells+NewOrders+NewJobs==0) return null;
        _next=now+60;
        string change=NewCells>0?"space":NewItems>0?"unlock":NewOrders>0?"orders":"production";
        LastUnlocks=_newKeys.ToArray();
        _newKeys.Clear();
        NewItems=NewCells=NewOrders=NewJobs=0;
        return change;
    }
}
