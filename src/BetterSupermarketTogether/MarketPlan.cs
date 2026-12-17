using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

// Snapshot only. A labelled row with zero stock still belongs to its product.
internal sealed class MarketPlan
{
    internal sealed class Item
    {
        internal string Key, Name, Suggestion;
        internal int Type;
        internal bool Crafted, Mixed, Mismatch;
        internal bool? Unlocked;
        internal MarketCatalog.Section Section;
        internal MarketCatalog.Department Zone => Section.Zone;
        internal readonly List<string> Labels = new List<string>();
        internal bool ShelfDataReady;
        internal bool Missing => ShelfDataReady && Zone.Sales && Unlocked == true && Labels.Count == 0;
        internal bool Review => Mixed || Mismatch;
        internal string Fixture(bool en) => MarketCatalog.Fixture(Type, Crafted, en);
        internal bool Matches(string q)
        {
            if (q.Length == 0 || string.Equals(q, Key, StringComparison.OrdinalIgnoreCase)) return true;
            if (Labels.Any(l => l.Split('.')[0].Equals(q, StringComparison.OrdinalIgnoreCase))) return true;
            return new[] { Name, Zone.Chinese, Zone.English, Section.Chinese, Section.English, Fixture(true), Fixture(false) }
                .Any(s => s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
    private sealed class Rack
    {
        internal string Id;
        internal bool Crafted, Blocked;
        internal int Type;
        internal float X, Z;
        internal MarketCatalog.Department Zone;
        internal readonly Queue<int> Free = new Queue<int>();
        internal float Distance(Rack other) => (X-other.X)*(X-other.X) + (Z-other.Z)*(Z-other.Z);
    }

    internal readonly List<Item> Items = new List<Item>();
    private readonly Dictionary<string, Item> _byKey = new Dictionary<string, Item>();
    private readonly List<Rack> _racks = new List<Rack>();
    internal bool RetailReady, CraftedReady;
    internal void Add(int id, bool crafted, string name, int type, bool? unlocked)
    {
        string key = MarketCatalog.Key(id, crafted);
        var item = new Item { Key=key, Name=name, Type=type, Crafted=crafted,
            Section=MarketCatalog.Find(key), Unlocked=unlocked, ShelfDataReady=crafted ? CraftedReady : RetailReady };
        Items.Add(item);
        _byKey.Add(key, item);
    }

    internal void ReadShelf(string id, bool crafted, int type, int[] pairs, float x, float z)
    {
        if (pairs == null || string.IsNullOrEmpty(id)) return;
        var rack = new Rack { Id=id, Crafted=crafted, Type=type, X=x, Z=z, Blocked=pairs.Length%2!=0 };
        var contents = new List<Item>();
        for (int i=0; i+1<pairs.Length; i+=2)
        {
            int sku=pairs[i], count=pairs[i+1], row=i/2+1;
            if (sku == -1 && count == 0) { rack.Free.Enqueue(row); continue; }
            if (count < 0 || !_byKey.TryGetValue(MarketCatalog.Key(sku, crafted), out var item))
            {
                rack.Blocked=true;
                continue;
            }
            item.Labels.Add(id+"."+row);
            contents.Add(item);
            if (item.Type != type) { item.Mismatch=true; rack.Blocked=true; }
            if (!item.Zone.Sales) rack.Blocked=true;
        }
        rack.Zone=contents.FirstOrDefault()?.Zone;
        if (contents.Any(c => c.Zone != rack.Zone))
        {
            rack.Blocked=true;
            foreach (var item in contents) item.Mixed=true;
        }
        _racks.Add(rack);
    }

    // Work on virtual slots. Prefer extending an existing department, then the nearest
    // blank fixture. Never reserve a row on a mixed, ambiguous or incompatible rack.
    internal string ClaimZoneRow(Item item,Func<string,bool> accepts)
    {
        var target=_racks.Where(r=>!r.Blocked && r.Free.Count>0 && r.Type==item.Type &&
                r.Crafted==item.Crafted && (r.Zone==null || r.Zone==item.Zone) && accepts(r.Id))
            .OrderByDescending(r=>r.Zone!=null).FirstOrDefault();
        if(target==null)return null;
        target.Zone=item.Zone;
        return target.Id+"."+target.Free.Dequeue();
    }

    internal void Arrange()
    {
        Items.Sort((a,b) => a.Section.Order.CompareTo(b.Section.Order));
        foreach (var zone in Items.Where(i => i.Missing).GroupBy(i => i.Zone)
                     .OrderByDescending(g => _racks.Any(r => !r.Blocked && r.Zone == g.Key)))
        {
            var anchors=_racks.Where(r => !r.Blocked && r.Zone == zone.Key).ToList();
            foreach (var item in zone)
            {
                if (item.Type < 0 || item.Type > 4) continue;
                var target=_racks.Where(r => !r.Blocked && r.Free.Count>0 && r.Type==item.Type &&
                        r.Crafted==item.Crafted && (r.Zone==null || r.Zone==zone.Key))
                    .OrderByDescending(r => r.Zone!=null)
                    .ThenBy(r => anchors.Count==0 ? 0 : anchors.Min(a => a.Distance(r)))
                    .FirstOrDefault();
                if (target == null) continue;
                if (target.Zone == null) { target.Zone=zone.Key; anchors.Add(target); }
                item.Suggestion=target.Id+"."+target.Free.Dequeue();
            }
        }
    }

    internal enum Filter { All, Unlocked, Missing, Review }
    internal IEnumerable<Item> Select(Filter filter) => Items.Where(i => filter switch {
        Filter.Unlocked => i.Unlocked == true,
        Filter.Missing => i.Missing,
        Filter.Review => i.Review,
        _ => true
    });

    internal JObject Inspect(string query, int offset, bool en)
    {
        string q=(query ?? "").Trim().TrimStart('#');
        if (q=="飲料" || q=="饮料" || q=="饮品" || q=="飲品區" || q=="飲料區" || q.Equals("beverages",StringComparison.OrdinalIgnoreCase)) q="水與飲品";
        if (q=="瓶裝水" || q=="瓶装水") q="飲用水";
        var matches=Items.Where(i => i.Matches(q)).ToList();
        return new JObject {
            ["retail_ready"]=RetailReady, ["crafted_ready"]=CraftedReady,
            ["total"]=matches.Count, ["offset"]=offset, ["has_more"]=offset+20<matches.Count,
            ["rows"]=new JArray(matches.Skip(offset).Take(20).Select(i => new JObject {
                ["sku"]=i.Key, ["name"]=i.Name, ["zone"]=i.Zone.Title(en), ["section"]=i.Section.Title(en),
                ["fixture"]=i.Fixture(en), ["unlocked"]=i.Unlocked, ["retail_space"]=i.Zone.Sales,
                ["label_count"]=i.Labels.Count, ["labels"]=new JArray(i.Labels.Take(6)),
                ["mixed"]=i.Mixed, ["wrong_type"]=i.Mismatch, ["suggested_empty_row"]=i.Suggestion
            }))
        };
    }
}
