using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using StarterAssets;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    internal bool EnoughBoxes(IEnumerable<CompanionStep> steps)
    {
        if(Manager.storageOBJ==null)return false;
        var need=steps.GroupBy(s=>s.Product.Value).ToDictionary(g=>g.Key,g=>g.Count());
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out _,out var busy);
        var route=new EmployeeNavigation(_employee.gameObject);
        foreach(Transform rack in Manager.storageOBJ.transform)
        {
            var shelf=rack.GetComponent<Data_Container>();
            if(shelf==null || !shelf.isServer || shelf.productInfoArray==null || shelf.standSpot==null)continue;
            var a=shelf.productInfoArray;
            for(int p=0;p+1<a.Length;p+=2)
                if(a[p+1]>0 && need.ContainsKey(a[p]) && !busy.Contains(SmarterRestockerTaskPatch.SlotKey(rack.GetSiblingIndex(),p))
                    && route.CanReach(shelf.standSpot.position))need[a[p]]--;
        }
        return need.Values.All(n=>n<=0);
    }

    internal ModText.Message ShelfReport(string id)
    {
        var rows=Rows(id);
        var names=rows.GroupBy(r=>(int)r["product_id"]).Take(6).Select(g=>Name(g.Key)+" "+
            g.Sum(r=>(int)r["count"])+"/"+g.Sum(r=>(int)r["capacity"])+" (+"+(int)g.First()["warehouse_units"]+")");
        return new ModText.Message("貨架 {0} · 現有／容量（+倉庫） {1}",id,string.Join(", ",names));
    }

    internal List<CompanionStep> Route(Vector3 center,bool tidy,string query,bool assist)
    {
        var result=new List<CompanionStep>();
        var root=tidy?Manager.storageOBJ?.transform:Shelves;
        if(root==null)return result;
        var nav=new EmployeeNavigation(_employee.gameObject);
        var stock=Stock();
        CompanionStep delivery=null;
        foreach(var rack in root.Cast<Transform>().Select(t=>t.GetComponent<Data_Container>())
            .Where(s=>s!=null && s.standSpot!=null && s.productInfoArray!=null)
            .OrderBy(s=>(s.standSpot.position-center).sqrMagnitude))
        {
            var point=rack.standSpot.position;
            if(!tidy && query==null && (point-center).sqrMagnitude>144)continue;
            var slots=rack.productInfoArray;
            bool Match(int product)=>product>=0 && (string.IsNullOrEmpty(query) || query==product.ToString() ||
                !int.TryParse(query,out _) &&
                Name(product).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
            if(!tidy && (!slots.Where((_,i)=>i%2==0).Any(Match) || Busy(rack)))continue;
            if(!nav.CanReach(point))continue;
            result.Add(new CompanionOrder{To=tidy?"sort":"patrol",Source=rack,Point=point}.Step());
            if(tidy)break;
            if(assist && delivery==null)
                for(int p=0;p+1<slots.Length;p+=2)
                    if(Match(slots[p]) && slots[p+1]>=0 && stock.ContainsKey(slots[p]) &&
                        slots[p+1]<Manager.GetMaxProductsPerRow(rack.transform.GetSiblingIndex(),slots[p]))
                    {
                        delivery=new CompanionStep{Kind="restock",Product=slots[p],Shelf=Id(rack),RowPair=p,OneDelivery=true};
                        break;
                    }
            if(result.Count==4)break;
        }
        if(assist && !tidy)result.AddRange(ServiceStops(center,nav));
        if(delivery!=null)result.Add(delivery);
        return result;
    }

    internal ModText.Message StaffAdvice()
    {
        var board=Snapshot();
        int free=(int)board["unassigned_open_checkouts"],queue=(int)board["checkout_customers"];
        int broken=(int)board["broken_furniture"],orders=(int)board["pending_orders"];
        int boxes=(int)board["ground_boxes"];
        int idle=0;
        if(Manager.employeeParentOBJ!=null)foreach(Transform t in Manager.employeeParentOBJ.transform)
        {
            var worker=t.GetComponent<NPC_Info>();
            if(worker!=null && worker!=_employee && worker.taskPriority==0 && CompanionLife.NativeIdle(worker) &&
                For(worker)==null)idle++;
        }
        var suggestion=queue>=4 && free>0?"收銀":broken>0?"維修":orders>0?"網購包裝":boxes>=3?"入倉":
            ((Newtonsoft.Json.Linq.JArray)board["restock_candidates"]).Any(x=>(int)x["warehouse_units"]>0)?"補貨":null;
        if(suggestion==null)return "暫時沒有急需調度的工作。";
        return new ModText.Message("建議優先安排{0}，目前有 {1} 名空閒同事。尚未更改職務。",new ModText.Message(suggestion),idle);
    }

    internal ModText.Message DailyReport(bool buying,out string low,out int queue,out int free)
    {
        low=null;queue=free=0;
        var stats=StatisticsManager.Instance?.productsSold;
        var stock=RestockStockSnapshot.Capture(Manager,GameData.Instance.GetComponent<ManagerBlackboard>(),ProductListing.Instance,true);
        if(stock==null || Shelves==null)return "目前無法讀取商店庫存。";
        if(Manager.checkoutOBJ!=null)
            foreach(Transform t in Manager.checkoutOBJ.transform)
            {
                var c=t.GetComponent<Data_Container>();if(c==null || c.isCheckoutClosed)continue;
                if(!c.isOccupiedByNPCCashier)free++;
                if(c.checkoutQueue!=null)queue+=c.checkoutQueue.Count(x=>x);
            }
        var advice=new List<(string name,int boxes)>();
        var shortNames=new List<string>();
        foreach(var g in Rows(null).GroupBy(x=>(int)x["product_id"]))
        {
            int id=g.Key,cap=g.Sum(x=>(int)x["capacity"]);
            var have=stock.Get(id);
            int sold=stats!=null && id<stats.Count?stats[id]:0;
            if(Average.TryGetValue(id,out int average))sold=Math.Max(sold,average);
            int n=CompanionRunPolicy.Recommend(sold,cap,have.OnHand,have.Pending,BoxSize(id));
            if(n>0)advice.Add((Name(id),n));
            if(cap>0 && have.Shelf==0 && have.Reserve==0)shortNames.Add(Name(id));
        }
        if(shortNames.Count>0)low=string.Join(", ",shortNames.Take(4));
        if(buying)return advice.Count==0?new ModText.Message("目前沒有建議加購的商品。"):
            new ModText.Message("建議採購（箱，未下單） {0}",string.Join(", ",advice.OrderByDescending(x=>x.boxes).Take(8).Select(x=>x.name+" × "+x.boxes)));
        string best=stats==null?"—":string.Join(", ",stats.Select((n,id)=>new {n,id}).Where(x=>x.n>0)
            .OrderByDescending(x=>x.n).Take(3).Select(x=>Name(x.id)+" × "+x.n));
        return new ModText.Message("今日售出 {0} 件 · 熱賣 {1} · 缺貨 {2} 種 · 排隊 {3} 人 · 待修 {4} 件",
            stats?.Sum()??0,best.Length==0?"—":best,shortNames.Count,queue,Manager.brokenFurnitureList?.Count??0);
    }
}

internal sealed partial class DeepSeekCompanion
{
    private bool _areaRunning;
    private Vector3? _area;
    private float _nextRound;
    private int _areaDay;
    internal bool AreaActive=>_area.HasValue;
    private void StopArea(){_area=null;_nextRound=0;}
    private void CheckArea(float now)
    {
        if(!_area.HasValue)return;
        if(AfterClosing || GameData.Instance.gameDay!=_areaDay)
        {
            if(_areaRunning && _plan.Automatic && _plan.Owns)_plan.Cancel();
            StopArea();return;
        }
        if(now<_nextRound)return;
        if(!CompanionMoments.RoundDue(true,GameData.Instance.isSupermarketOpen,
            _plan.Owns || _riceBreak.Active || _assistantMode || SettingsPanelUI.PanelOpen || _avatar.ReactingToVisit,
            WorkWorld.Safe && CompanionLife.Idle(_bound),now,_nextRound))return;
        _nextRound=now+150;
        var steps=WorkWorld.Route(_area.Value,false,null,true);
        if(steps.Count>0){QueuePlan(steps,true);_areaRunning=_plan.Owns;}
    }
    private float _nextCheck,_nextAlert,_routineAt,_nextRoutine;
    private int _shiftRequest,_shiftResponse;
    private int _closeReported=-1,_routineDay=-1;
    private string _routineId,_routineQuery,_lastLow;
    private bool _wasQueued;
    private void ResetOrders()
    {
        _moments=new CompanionMoments();_nextReaction=0;_careCount=0;_returnNodUntil=0;
        StopArea();
        SettingsPanelUI.CloseQuick();
        _chatAim=null;_marked=null;ForgetProfile();
        _nextCheck=_nextAlert=_routineAt=_nextRoutine=0;_closeReported=_routineDay=-1;
        _routineId=_routineQuery=_lastLow=null;_wasQueued=false;
    }
    private JObject ShopState()=>new JObject {
        ["manager"]=PartnerState(),
        ["auto_dispatch"]=DispatchEnabled,["dispatch_paused"]=DispatchPaused,["help_enabled"]=Behavior.Help,
        ["training_tier"]=CompanionTraining.Tier(_memory?.Growth.Days??0),
        ["days_worked"]=_memory?.Growth.Days??0,["shop_skill_level"]=_memory?.Growth.Level??1,
        ["care_hints"]=_memory?.CareHints==true,["growth_summary"]=GrowthSummary,
        ["auto_debris"]=_sweepDebris,["construction"]=BuildSummary,
        ["supporting"]=SupportTotal,["last_dispatch"]=_dispatchLast?.WireText,
        ["planner_change"]=_plannerChange,["area_patrol"]=AreaActive,["alerts"]=Monitoring,["marked_source"]=WorkWorld.ShelfId(_marked),["waiting"]=WorkWorld.Waiting,
        ["habit_receipts"]=Receipts(),
        ["sales"]=AfterClosing && StatisticsManager.Instance?.productsSold!=null?new JArray(StatisticsManager.Instance.productsSold.Take(4096)):null,
        ["completed_steps"]=_plan.Finished,["total_steps"]=_plan.Total,
        ["routine_id"]=_routineId,["last_patrol_day"]=_routineDay
    };
    private void Routine(JObject data)
    {
        string id=(string)data?["id"];
        if(_routineId!=id){_routineDay=-1;_nextRoutine=0;}
        _routineId=id;_routineQuery=(string)data?["query"];
        _routineDay=Math.Max(_routineDay,(int?)data?["last_day"]??-1);
        _routineAt=Time.unscaledTime;
    }
    private CompanionToolResult Report(bool buying)=>WorkWorld.DailyReport(buying,out _,out _,out _);
    private CompanionToolResult Patrol(bool tidy,Vector3? point,bool assist=true)
    {
        var center=point??(FirstPersonController.Instance!=null?FirstPersonController.Instance.transform.position:_bound.transform.position);
        var steps=WorkWorld.Route(center,tidy,null,assist);
        if(steps.Count==0)return "附近沒有可到達的貨架。";
        return QueuePlan(steps);
    }
    private void TickShop()
    {
        float now=Time.unscaledTime;
        if(now<_nextCheck)return;
        _nextCheck=now+5;
        var game=GameData.Instance;
        try
        {
            WatchLayout();
            CheckArea(now);
            CheckHabits(game,now);
            if(now>=_nextRoutine && CompanionRunPolicy.CanVisit(game.gameDay,_routineDay,!string.IsNullOrEmpty(_routineId) &&
                now-_routineAt<15 && _harness.Polling,_plan.Owns || _assistantMode || _riceBreak.Active || !WorkWorld.Safe ||
                SettingsPanelUI.PanelOpen || _avatar.ReactingToVisit,game.isSupermarketOpen,game.timeOfDay))
            {
                _nextRoutine=now+30;
                var steps=WorkWorld.Route(_bound.transform.position,false,string.IsNullOrWhiteSpace(_routineQuery)?"":_routineQuery,false);
                if(steps.Count>0)
                {
                    QueuePlan(steps,true);
                    if(_plan.Phase!=CompanionPlanPhase.Failed){_routineDay=game.gameDay;_nextHarnessState=0;}
                }
            }
            if(!Monitoring || (!AfterClosing && now<_nextAlert) || (AfterClosing && _closeReported==game.gameDay))return;
            _nextAlert=now+25;
            var summary=WorkWorld.DailyReport(false,out var low,out int queue,out int free);
            if(AfterClosing)
            {
                ClosingSummary(game.gameDay,summary);
                return;
            }
            if(!game.isSupermarketOpen)return;
            bool crowded=queue>=4 && free>0;
            if(crowded && !_wasQueued && (!DispatchEnabled || DispatchPaused || !Behavior.Help))CompanionGameChat.Notice(SpeakerName,ModText.Format("有 {0} 人排隊，還有空收銀台，需要我去收銀嗎？",queue));
            if(low!=null && low!=_lastLow)CompanionGameChat.Notice(SpeakerName,ModText.Format("店長，這些商品缺貨了：{0}",low));
            _wasQueued=crowded;_lastLow=low;
        }
        catch(Exception ex){BetterSupermarketPlugin.Log.LogWarning("Shop check: "+ex.Message);_nextCheck=now+60;}
    }
}
