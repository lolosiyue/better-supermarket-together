using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed class PlannerSurvey
{
    internal sealed class Proposal
    {
        internal string Kind,Title,Detail,Key,From,To;
        internal int Product=-1,Pair=-1,Units,Priority;
        internal Data_Container Source,Target;
        internal bool Work => Kind=="restock" || Kind=="move" || Kind=="orders" || Kind=="production";
        internal bool Matches(Proposal p) => p!=null && Kind==p.Kind && Key==p.Key && Product==p.Product &&
            Pair==p.Pair && From==p.From && To==p.To && Units==p.Units &&
            ReferenceEquals(Source,p.Source) && ReferenceEquals(Target,p.Target);
    }
    internal sealed class StoreRack
    {
        internal string Code;
        internal int Slots,Used,Reserved;
        internal bool Fixed,Made;
        internal float X,Z;
        internal readonly List<string> Contents=new List<string>();
    }
    internal readonly List<Proposal> Ideas=new List<Proposal>();
    internal readonly List<StoreRack> Storage=new List<StoreRack>();
    internal readonly Dictionary<int,int> Stock=new Dictionary<int,int>();
    internal readonly Dictionary<string,List<string>> Locations=new Dictionary<string,List<string>>();
    internal readonly PlannerDemand Demand=new PlannerDemand();
    internal readonly GameData Game=GameData.Instance;
    internal readonly bool Plaza=PlazaReader.Available;
    internal readonly bool[] Addons,Spaces;
    internal readonly MarketPlan Plan;
    private readonly CompanionWorkWorld _world;
    private readonly NPC_Manager _npc=NPC_Manager.Instance;
    private readonly bool _en=ModText.English;
    private string T(string zh,string en)=>_en?en:zh;
    internal bool Has(int n)=>Addons!=null && Addons.Length>n && Addons[n];

    internal PlannerSurvey(CompanionWorkWorld world)
    {
        _world=world;
        var upgrades=Game?.GetComponent<UpgradesManager>();
        Addons=upgrades?.addonsBought?.ToArray();
        Spaces=upgrades?.storageSpaceUpgrades?.ToArray();
        Plan=world.ReadMarket(!Plaza);
        if(Game==null || _npc==null || !_npc.isServer)return;
        Inventory(_npc.storageOBJ,false);
        Inventory(_npc.manufacturingStorageShelvesOBJ,true);
        ReadNeeds();
        Recommend();
        Ideas.Sort((a,b)=>{
            int rank=a.Priority.CompareTo(b.Priority);
            if(rank!=0)return rank;
            rank=a.Product.CompareTo(b.Product);
            return rank!=0?rank:string.CompareOrdinal(a.To,b.To);
        });
    }

    private void Inventory(GameObject root,bool made)
    {
        if(root==null)return;
        foreach(Transform t in root.transform)
        {
            if(!t.gameObject.activeInHierarchy)continue;
            var m=made?t.GetComponent<ManufacturingContainer>():null;
            var a=made?m?.productInfoArray:t.GetComponent<Data_Container>()?.productInfoArray;
            if(a==null)continue;
            var rack=new StoreRack{Code=(made?"MC":"WH")+(t.GetSiblingIndex()+1),Made=made,Fixed=t.Find("CanvasSigns")!=null,
                X=t.position.x,Z=t.position.z,Slots=a.Length/2};
            Storage.Add(rack);
            for(int p=0;p+1<a.Length;p+=2)
            {
                int id=a[p],count=a[p+1];
                if(count>0 || !StorageSlots.PhysicallyEmpty(t,p/2))rack.Used++;
                else if(id>=0)rack.Reserved++;
                if(id<0)continue;
                string key=MarketCatalog.Key(id,made);
                string recipe=made && m.combinableInfoArray!=null && p/2<m.combinableInfoArray.Length ?
                    "/"+m.combinableInfoArray[p/2]:"";
                string spot=rack.Code+"."+(p/2+1)+recipe+" ×"+Math.Max(0,count);
                if(!Locations.TryGetValue(key,out var list)) Locations.Add(key,list=new List<string>());
                list.Add(spot);
                rack.Contents.Add((p/2+1)+"  "+(made?ProductionAutomation.ManufacturingName(id):CompanionWorkWorld.ProductName(id))+recipe+" ×"+Math.Max(0,count));
                if(!made && count>0) Stock[id]=PlannerDemand.Get(Stock,id)+count;
            }
        }
    }

    private void ReadNeeds()
    {
        var o=OrderPackaging.Instance;
        if(Has(0) && (o==null || o.ordersData==null))Demand.Unknown++;
        if(Has(0) && o!=null)
        {
            if(_npc.employeeParentOBJ!=null)
                foreach(Transform t in _npc.employeeParentOBJ.transform)
                {
                    var w=t.GetComponent<NPC_Info>();
                    if(w==null || !w.isEmployee || w.employeeDismissed || w.taskPriority!=6)continue;
                    int state=w.state;
                    if(state==-1 && RestockAssignments.TryGetWaitTarget(w,out int waiting))state=waiting;
                    if(state>=2 && state<=3 && w.packagingAssignedOrderProducts!=null)
                        Demand.Order(w.packagingAssignedOrderData,remaining:w.packagingAssignedOrderProducts);
                }
            var trays=new[]{o.itemsInTray0,o.itemsInTray1,o.itemsInTray2,o.itemsInTray3};
            if(o.currentOrderIn!=null)
                for(int i=0;i<o.currentOrderIn.Length;i++)Demand.Order(o.currentOrderIn[i],i<trays.Length?trays[i]:null);
            if(o.ordersData!=null)
                foreach(string order in o.ordersData)Demand.Order(order,pending:true);
        }
        var m=ManufacturingBase.Instance;
        if(!Has(1))return;
        if(m==null){Demand.Unknown++;return;}
        var recipes=ProductionAutomation.BaseRecipes(m);
        foreach(var table in UnityEngine.Object.FindObjectsByType<ManufacturingProduction>(FindObjectsSortMode.None))
        {
            if(!table.isServer || table.productQueue==null)continue;
            for(int i=0;i<table.productQueue.Count;i++)
            {
                int id=table.productQueue[i];
                if(i==0 && ProductionLifecycle.ReadyOrProducing(table))continue;
                if(recipes==null || id<0 || id>=recipes.Length || table.combinableQueue==null ||
                   i>=table.combinableQueue.Count){ Demand.Unknown++;continue; }
                Demand.Recipe(recipes[id],RepairPolicies.NormalizeRecipe(table.combinableQueue[i]),
                    i==0?table.itemsInTray:null,Stock);
            }
        }
    }

    private void Note(int priority,string title,string text,string key=null) =>
        Ideas.Add(new Proposal{Priority=priority,Title=title,Detail=text,Key=key,Kind="info"});
    internal static string Home(string key)
    {
        if(PlannerMap.Home.TryGetValue(key,out var v))return v;
        if(int.TryParse(key,out int id) && id>=333 && id<=338)return "I05."+(id-332);
        return "—";
    }
    internal StoreRack Nearby(PlannerMap.Spot a)=>Storage.FirstOrDefault(r=>
        (r.X-a.X)*(r.X-a.X)+(r.Z-a.Z)*(r.Z-a.Z)<=.55f*.55f);
    internal string SpotStatus(PlannerMap.Spot a)
    {
        var r=Nearby(a);
        if(r!=null)return r.Code+(r.Made==a.Crafted && r.Fixed==a.Fixed?T(" 已有"," placed"):T(" 架型不同"," type differs"));
        return PlannerMap.Open(a,Spaces,Addons)?T("可規劃","Available"):T("待解鎖","Locked");
    }
    internal static string Zone(MarketPlan.Item item)=>item.Zone.Code+(item.Crafted?"*":"");
    private void Recommend()
    {
        if(Demand.Unknown>0) Note(0,T("部分需求尚未讀全","Demand incomplete"),T("暫停規劃師搬貨，待資料完整再掃描。","Planner deliveries paused until data is ready."));
        foreach(int id in Demand.Orders.Keys.Union(Demand.Production.Keys))
        {
            int stock=PlannerDemand.Get(Stock,id),gap=Demand.Short(id,stock);
            int orders=PlannerDemand.Get(Demand.Orders,id),prod=PlannerDemand.Get(Demand.Production,id);
            Note(gap>0?1:6,CompanionWorkWorld.ProductName(id)+"  #"+id,
                T("訂單 "+orders+" · 生產 "+prod+" · 在倉 "+stock+" · 倉庫缺口 "+gap,
                  "Orders "+orders+" · recipes "+prod+" · stored "+stock+" · gap "+gap),id.ToString());
        }
        if(Demand.Valid && Demand.PendingOrders>0 && OrderPackaging.Instance?.isOrderDepartmentActivated==true)
            Ideas.Add(new Proposal{Priority=2,Kind="orders",Title=T("處理網購包裝","Pack orders"),
                Detail=T("待指派 ","Pending ")+Demand.PendingOrders+T(" 單 · 原版包裝工作一輪"," · one native order cycle"),Units=Demand.PendingOrders});
        if(Demand.Jobs>0 && Demand.Valid && Demand.Production.Count>0 &&
           Demand.Production.Keys.All(id=>Demand.Short(id,PlannerDemand.Get(Stock,id))==0))
            Ideas.Add(new Proposal{Priority=2,Kind="production",Title=T("送生產原料","Deliver ingredients"),
                Detail=T("佇列 ","Queue ")+Demand.Jobs+T(" 批 · 原版生產工作一輪"," · one native production cycle"),Units=Demand.Jobs});

        if(Storage.Any(s=>!s.Made) && Storage.All(s=>s.Made || !s.Fixed))
            Note(5,T("目前一般倉庫全是無標籤架","Only flexible storage"),
                T("保留收貨空位，常缺的品項再添有標籤架。","Keep receiving space. Add labelled slots for repeated shortages."));
        if(Has(0))Note(7,T("訂單部備貨","Order staging"),T("包裝門前留走道，Z01–04 暫放急單，Z05 固定高頻品。","Leave the packing door clear. Z01–04 for rush orders, Z05 for repeat items."));
        if(Has(1))Note(7,T("生產部分流","Production staging"),T("I01–04 放原料，I05 耗材，I06 機動。成品按配方分格。","I01–04 ingredients, I05 supplies, I06 flexible. Separate variants."));
        if(!Plan.RetailReady)return;
        var targets=new List<(Data_Container shelf,string id)>();
        foreach(Transform t in _npc.shelvesOBJ.transform)
        {
            var shelf=t.GetComponent<Data_Container>();
            string id=_world.ShelfId(shelf);
            if(id!=null && t.gameObject.activeInHierarchy && !shelf.isBroken && shelf.currentNPC==null)targets.Add((shelf,id));
        }

        foreach(var item in Plan.Items.Where(i=>i.Zone.Sales && i.Unlocked==true))
        {
            string key=item.Key;
            string title=Zone(item)+" · "+item.Name+" #"+key;
            if(item.Crafted)
            {
                if(item.Missing && Has(1))Note(4,title,T("自製專架，依配方分格 · ","Craft fixture by recipe · ")+(Plaza?Home(key):item.Fixture(_en)),key);
                continue;
            }
            int id=int.Parse(key);
            var area=Plaza && PlannerMap.Areas.TryGetValue(Zone(item),out var zone)?zone:null;
            bool In(Data_Container rack)=>area!=null && area.Inside(rack.transform.position.x,rack.transform.position.z);
            string Claim()=>Plan.ClaimZoneRow(item,code=>targets.Any(t=>t.id==code && In(t.shelf) && ShelfEdit.Fits(t.shelf,id)));
            if(item.Missing)
            {
                string hint=area==null?item.Suggestion:Claim();
                if(hint==null && area!=null)hint=T("區內預留 ","Reserve in zone ")+item.Fixture(_en);
                Note(4,title,T("尚未貼標 · ","No label · ")+(hint??item.Fixture(_en))+
                    (area==null?"":T(" · 中心 "," · centre ")+Center(area)),key);
                continue;
            }
            var slots=new List<(Data_Container rack,string shelf,int pair,int n,int free)>();
            foreach(var t in targets)
            {
                var a=t.shelf.productInfoArray;
                for(int p=0;p+1<a.Length;p+=2)
                    if(a[p]==id && a[p+1]>=0 && t.shelf.containerClass==item.Type)
                    {
                        int cap=_npc.GetMaxProductsPerRow(t.shelf.transform.GetSiblingIndex(),id);
                        if(cap>0)slots.Add((t.shelf,t.id,p,a[p+1],Math.Max(0,cap-a[p+1])));
                    }
            }
            if(item.Review) Note(8,title,T("混架可按「整理混架」預覽，錯架請另查 · ","Preview Group rows or check fixture type · ")+string.Join(", ",item.Labels.Take(3)),key);
            if(area!=null && slots.Count>0 && !slots.Any(s=>In(s.rack)))
            {
                string spot=Claim();
                Note(5,title,spot!=null?T("建議先在區內貼標 ","Label in zone first ")+spot+T("，再掃描搬貨。"," then rescan to move."):
                    T("區內預留 ","Reserve in zone ")+item.Fixture(_en)+" · "+Center(area),key);
            }
            if(!Demand.CanSupply(id))continue;
            var target=slots.Where(s=>s.free>0).OrderByDescending(s=>In(s.rack)).ThenBy(s=>s.n).FirstOrDefault();
            if(target.rack==null)continue;
            var source=slots.FirstOrDefault(s=>s.n>0 && !In(s.rack) && s.rack!=target.rack);
            if(In(target.rack) && source.rack!=null)
            {
                int units=Math.Min(source.n,Math.Min(target.free,ProductListing.Instance.productsData[id].maxItemsPerBox));
                if(units>0) Ideas.Add(new Proposal{Priority=3,Kind="move",Key=key,Product=id,Source=source.rack,
                    From=source.shelf,To=target.shelf,Target=target.rack,Pair=target.pair,Units=units,Title=title,
                    Detail=T("搬到分區 ","Regroup ")+source.shelf+" → "+target.shelf+" · "+units+T(" 件上限，保留原標籤"," max, retain labels")});
            }
            else if(PlannerDemand.Get(Stock,id)>0)
            {
                Ideas.Add(new Proposal{Priority=target.n==0?3:9,Kind="restock",Key=key,Product=id,
                    To=target.shelf,Target=target.rack,Pair=target.pair,Units=target.free,Title=title,
                    Detail=T("倉庫 → ","Storage → ")+target.shelf+"."+(target.pair/2+1)+T(" · 缺 "," · gap ")+target.free+T("，補一趟"," · one trip")});
            }
        }
    }
    internal static string Center(PlannerMap.Area a)=>"("+((a.X0+a.X1)/2).ToString("0.0")+", "+((a.Z0+a.Z1)/2).ToString("0.0")+")";
}
