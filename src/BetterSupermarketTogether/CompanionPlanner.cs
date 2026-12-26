using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private PlannerWatch _plannerWatch=new PlannerWatch();
    private string _plannerChange;
    private static string Local(string zh,string en)=>ModText.English?en:zh;
    private void WatchLayout()
    {
        try { ReadPlannerChanges(); }
        catch(Exception ex) { BetterSupermarketPlugin.Log.LogWarning("Planner watch: "+ex.Message); }
    }
    private void ReadPlannerChanges()
    {
        if(!GameChatEnabled || _bound==null || SettingsPanelUI.PanelOpen || _plan.Owns || _assistantMode ||
           _riceBreak.Active || !WorkWorld.Safe || !_bound.isEmployee || _bound.employeeDismissed)return;
        var game=GameData.Instance;
        var pl=ProductListing.Instance;
        var up=game?.GetComponent<UpgradesManager>();
        if(up?.addonsBought==null || up.storeSpaceUpgrades==null || up.storageSpaceUpgrades==null ||
            pl?.availableProducts==null || pl.availableProducts.Count==0)return;
        int cells=up.storeSpaceUpgrades.Count(v=>v)+up.storageSpaceUpgrades.Count(v=>v);
        int mask=0;
        for(int i=0;i<Math.Min(4,up.addonsBought.Length);i++)if(up.addonsBought[i])mask|=1<<i;
        var keys=pl.availableProducts.Select(i=>i.ToString()).ToList();
        var recipes=ManufacturingBase.Instance?.unlockedBaseProducts;
        if(recipes!=null && (mask&2)!=0)
            for(int i=0;i<recipes.Length;i++) if(recipes[i])keys.Add("M"+i);
        int orders=(mask&1)!=0 ? OrderPackaging.Instance?.ordersData?.Count(x=>!string.IsNullOrEmpty(x))??0 : 0;
        int jobs=(mask&2)!=0 ? UnityEngine.Object.FindObjectsByType<ManufacturingProduction>(FindObjectsSortMode.None)
            .Sum(t=>t.productQueue?.Count??0):0;
        string change=_plannerWatch.Sample(keys,cells,mask,orders,jobs,Time.unscaledTime);
        if(change==null)return;
        var scan=new PlannerSurvey(WorkWorld);
        var suggestion=scan.Ideas.FirstOrDefault(p=>p.Priority==4 && _plannerWatch.LastUnlocks.Contains(p.Key));
        if(suggestion==null && change=="space")
            suggestion=scan.Ideas.FirstOrDefault(p=>p.Kind=="move" || p.Priority==5);
        if(suggestion==null && (change=="orders" || change=="production"))
        {
            var needs=change=="orders"?scan.Demand.Orders:scan.Demand.Production;
            suggestion=scan.Ideas.FirstOrDefault(p=>p.Kind==change ||
                p.Priority==1 && int.TryParse(p.Key,out int id) && needs.ContainsKey(id));
        }
        _plannerChange=change;
        _nextHarnessState=0;
        if(PartnerActive && (PartnerBusy || !_memory.CareHints || _memory.Partner.Quiet || _mutedDay==game.gameDay))return;
        string intro=change switch {
            "space"=>Local("店長，店面擴建了，我重新排了分區建議。","The layout changed. I checked the departments."),
            "unlock"=>Local("店長，新品可以安排上架了。","New products are available."),
            "orders"=>Local("店長，新訂單到了，我先核對了備貨。","New orders arrived. I checked stock."),
            _=>Local("店長，生產佇列新增了工作。","There is new work in production.")
        };
        CompanionGameChat.Notice(SpeakerName,intro+(suggestion==null?"":" "+suggestion.Title+" · "+suggestion.Detail)+
            Local("　F7 → 賣場規劃師","  F7 → Planner"));
    }

    internal string ConfirmPlanner(PlannerSurvey displayed,PlannerSurvey.Proposal chosen,bool delegateWork)
    {
        string changed=Local("現況已改變，請重新掃描並確認。","The situation changed. Refresh and confirm again.");
        if(!BetterSupermarketPlugin.IsHost || !BetterSupermarketPlugin.EnablePlugin ||
           displayed==null || displayed.Game==null || displayed.Game!=GameData.Instance ||
           chosen==null || !chosen.Work || !displayed.Ideas.Contains(chosen) ||
           NPC_Manager.Instance==null || NPC_Manager.Instance.employeesOnRiot || _bound==null ||
           _bound!=ResolveEmployee(out _) || _bound.employeeDismissed)return changed;
        if(_plan.Owns || _assistantMode || BoxPending || _riceBreak.Active || !WorkWorld.Safe ||
           StaffWorld.Queue.Count>0 || AssistantStaff.Count>0)
            return Local("目前有工作或交接中，未替換任務。","Busy or handing off. No work replaced.");
        var current=new PlannerSurvey(WorkWorld);
        var p=current.Ideas.FirstOrDefault(chosen.Matches);
        if(p==null || !p.Work)return changed;
        CompanionStep step;
        if(p.Kind=="restock" || p.Kind=="move")
        {
            if(!current.Demand.CanSupply(p.Product) || p.Target==null ||
                WorkWorld.ResolveShelf(p.To)!=p.Target || p.Target.standSpot==null ||
                p.Pair<0 || p.Pair+1>=p.Target.productInfoArray.Length || p.Target.productInfoArray[p.Pair]!=p.Product)
                return changed;
            RestockAssignments.Collect(NPC_Manager.Instance,_bound.gameObject,false,out var busy,out _);
            if(busy.Contains(p.Target.transform.GetSiblingIndex()))return changed;
            if(p.Kind=="restock")
            {
                step=new CompanionStep{Kind="restock",Product=p.Product,Shelf=p.To,RowPair=p.Pair,OneDelivery=true};
                if(delegateWork)return AssistantStaff.Dispatch(WorkWorld,step,this);
                if(!new EmployeeNavigation(_bound.gameObject).CanReach(p.Target.standSpot.position))return changed;
            }
            else
            {
                if(delegateWork || p.Source==null || WorkWorld.ResolveShelf(p.From)!=p.Source ||
                   p.Source.standSpot==null || busy.Contains(p.Source.transform.GetSiblingIndex()))return changed;
                var nav=new EmployeeNavigation(_bound.gameObject);
                if(!nav.CanReach(p.Source.standSpot.position) ||
                   !nav.CanTravel(p.Source.standSpot.position,p.Target.standSpot.position))return changed;
                step=new CompanionOrder{From="shelf",To="stock",Source=p.Source,Target=p.Target,
                    Product=p.Product,Units=p.Units}.Step();
            }
        }
        else
        {
            if(delegateWork || p.Kind!="orders" && p.Kind!="production")return changed;
            step=new CompanionStep{Kind="work",Role=p.Kind,Completion="one_cycle"};
        }
        return QueuePlan(new List<CompanionStep>{step}).Notice.ToString();
    }

    private CompanionToolResult InspectPlanner(string query,int offset)
    {
        var scan=new PlannerSurvey(WorkWorld);
        string q=(query??"").Trim().TrimStart('#');
        bool Match(string text)=>text!=null && text.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
        var ideas=scan.Ideas.Where(p=>q.Length==0 || p.Key==q || Match(p.Title) || Match(p.Detail) || Match(p.Kind))
            .Select(p=>new JObject{["kind"]=p.Kind,["sku"]=p.Key,["title"]=p.Title,["advice"]=p.Detail,
                ["needs_confirmation"]=p.Work});
        bool Code(string code)=>code.Equals(q,StringComparison.OrdinalIgnoreCase);
        var products=scan.Plan.Items.Where(i=>i.Matches(q) || Code(PlannerSurvey.Zone(i)) ||
            scan.Plaza && (Code(PlannerSurvey.Home(i.Key)) || Code(PlannerSurvey.Home(i.Key).Split('.')[0]))).Select(i=>{
            var area=scan.Plaza && PlannerMap.Areas.TryGetValue(PlannerSurvey.Zone(i),out var a)?PlannerSurvey.Center(a):null;
            return new JObject{["kind"]="product",["sku"]=i.Key,["name"]=i.Name,["zone"]=i.Zone.Title(ModText.English),
                ["unlocked"]=i.Unlocked,["planned_center"]=area,["planned_storage"]=scan.Plaza?PlannerSurvey.Home(i.Key):null,
                ["actual_storage"]=new JArray(scan.Locations.TryGetValue(i.Key,out var slots)?slots.Take(8):Enumerable.Empty<string>()),
                ["sales_labels"]=new JArray(i.Labels.Take(8))};
        });
        var stores=scan.Storage.Where(r=>q.Length==0 || Match(r.Code) || Match(r.Fixed?"有標籤 labelled":"無標籤 flexible"))
            .Select(r=>new JObject{["kind"]="storage",["id"]=r.Code,["labelled"]=r.Fixed,["crafted"]=r.Made,
                ["x"]=Math.Round(r.X,2),["z"]=Math.Round(r.Z,2),["used"]=r.Used,["reserved"]=r.Reserved,["slots"]=r.Slots,
                ["contents"]=new JArray(r.Contents.Take(12))});
        var blueprint=PlannerMap.Racks.Where(a=>scan.Plaza && (q.Length==0 || Code(a.Code) ||
            Code(a.Area) || a.Products.Any(Code))).Select(a=>new JObject{
            ["kind"]="planned_rack",["id"]=a.Code,["plot"]=a.Area,["x"]=a.X,["z"]=a.Z,["face"]=a.Face,
            ["labelled"]=a.Fixed,["crafted"]=a.Crafted,["status"]=scan.SpotStatus(a),["slots"]=new JArray(a.Products)});
        var matches=ideas.Concat(stores).Concat(blueprint).Concat(products).ToList();
        var result=new JObject{["read_only"]=true,["host_confirmation"]="F7 > Planner",["latest_change"]=_plannerChange,
            ["retail_ready"]=scan.Plan.RetailReady,["plaza"]=scan.Plaza,["orders_unlocked"]=scan.Has(0),
            ["production_unlocked"]=scan.Has(1),["orders"]=scan.Demand.OpenOrders,["queued_recipes"]=scan.Demand.Jobs,
            ["unparsed"]=scan.Demand.Unknown,["total"]=matches.Count,["offset"]=offset,
            ["rows"]=new JArray(matches.Skip(offset).Take(16)),["has_more"]=offset+16<matches.Count};
        return new CompanionToolResult(new ModText.Message("已查閱規劃建議，符合 {0} 筆。",matches.Count),
            result.ToString(Newtonsoft.Json.Formatting.None));
    }
}
