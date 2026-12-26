using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using StarterAssets;
using UnityEngine;
using UnityEngine.AI;

namespace BetterSupermarketTogether;

// Runtime target IDs are tied to object identity for this shop session, never sibling indices.
internal sealed partial class CompanionWorkWorld : ICompanionWorkWorld
{
    private sealed class Goal
    {
        internal Data_Container Shelf;
        internal int Pair, Product;
        internal CompanionRestockQuota Quota;
    }
    private readonly ShelfRegistry<Data_Container> _shelves = new ShelfRegistry<Data_Container>();
    private readonly List<Goal> _goals = new List<Goal>();
    private NPC_Info _employee;
    private int? _originalRole;
    internal int? SavedOriginal=>_step?.Order is DemolitionJob && !_externalOverride && _employee!=null &&
        _employee.taskPriority==_expectedRole?_originalRole:SupportOriginal;
    internal int? SupportOriginal=>_step?.Support==true && !_externalOverride && _employee!=null &&
        _employee.taskPriority==_expectedRole?_originalRole:null;
    private CompanionStep _step;
    private CompanionResearch _research;
    private CompanionCarry _carry;
    internal bool Carrying => !_handoff && _carry?.Picked==true;
    internal JObject BoxState => _carry==null ? null : new JObject {
        ["stage"]=_handoff?"returning":!_carry.Picked?"fetching":_carry.ShelfId!=null?"delivering":
            _order==null || _order.To=="hold"?"following":_order.To,
        ["product_id"]=_carry.Product,["name"]=Name(_carry.Product),["units"]=_carry.Picked?_employee.boxNumberOfProducts:0,
        ["shelf_id"]=_carry.ShelfId,["selected_shelf"]=SelectedShelf
    };
    internal ModText.Message ResolveBox(string query,out int id) => CompanionCarry.Resolve(query,Stock().Keys,Name,out id);
    internal ModText.Message PlaceBox(string query)
    {
        if(_carry==null || _handoff || !_following || _employee==null)return "請先讓我去倉庫拿一箱商品。";
        string id=string.Equals(query?.Trim(),"selected",StringComparison.OrdinalIgnoreCase)?SelectedShelf:query?.Trim().ToUpperInvariant();
        var shelf=Find(id);
        if(shelf==null)return "請指向一般商品貨架。";
        _carry.RequiredPair=null;
        var result=_carry.Place(_employee,shelf,id);
        if(_carry.ShelfId!=null && _order!=null)_order.Set("hold",default);
        return result;
    }
    internal void ReserveBox(GameObject requester,HashSet<int> shelves,HashSet<long> sources)
    {
        if(_following && !_handoff && _employee!=null && _employee.gameObject!=requester)
        {
            _carry?.Reserve(shelves,sources);
            if(_carry==null && _order!=null && _order.Source!=null && ValidShelf(_order.Source))
                shelves.Add(_order.Source.transform.GetSiblingIndex());
            if(_order!=null && _order.To=="stock" && ValidShelf(_order.Target))
                shelves.Add(_order.Target.transform.GetSiblingIndex());
        }
    }
    private int _expectedRole, _followPreviousRole;
    private bool _handoff, _following, _oldStopped, _externalOverride;
    private bool _externalEvent;
    internal bool ChangingNativeRole { get; private set; }
    private long _baseline;
    private float _lastProgress, _followBlocked, _nextFollow, _followProgress;
    private Vector3 _followPosition,_hostPosition;
    private float _hostMoved,_yieldUntil;
    private int _remaining;
    internal string SelectedShelf { get; private set; }
    internal NPC_Info Employee => _employee;
    private NPC_Manager Manager => NPC_Manager.Instance;
    private Transform Shelves => Manager?.shelvesOBJ != null ? Manager.shelvesOBJ.transform : null;
    internal void Bind(NPC_Info employee) { if(_employee!=employee)_originalRole=null;_employee=employee; }
    internal bool HoldOriginalRole;
    // Closer friends stand closer when following or keeping company.
    internal float FollowDistance=3.5f;
    internal static CompanionWorkWorld For(NPC_Info employee)
    {
        var c=BetterSupermarketPlugin.Instance?.Companion;
        return c?.WorkWorld.Matches(employee)==true?c.WorkWorld:c?.AssistantStaff.World(employee);
    }
    internal bool Targeted => _step?.Kind=="restock";
    internal static bool HasTarget(NPC_Info employee)
    {
        var world=For(employee);
        return world?.Matches(employee)==true && world.Targeted;
    }
    internal static bool Accepts(NPC_Info employee,Data_Container shelf,int pair,int product)
    {
        var world=For(employee);
        if(world?.Matches(employee)==true && world.Targeted)return world.Allows(shelf,pair,product);
        return BetterSupermarketPlugin.Instance?.Companion?.LeaveSpace(shelf,pair)!=true;
    }
    internal bool Matches(NPC_Info employee) => employee!=null && employee==_employee;
    public bool Safe
    {
        get
        {
            if (_employee==null) return false;
            bool known=RestockAssignments.TryGetWaitTarget(_employee,out int wait);
            return CompanionToolPolicy.CanHandoff(_employee.taskPriority,_employee.state,_employee.equippedItem,
                _employee.playingCoroutine && known,wait);
        }
    }
    private string Id(Data_Container shelf)=>_shelves.Id(shelf);
    private Data_Container Find(string id)
    {
        var shelf=_shelves.Find(id);
        return shelf!=null && shelf.transform.parent==Shelves ? shelf : null;
    }
    internal int ShelfCount=>_shelves.Count;
    internal void PruneShelves()
    {
        // Unity's overloaded == null includes destroyed native objects.
        if(_shelves.Prune(s=>s==null)>0 && _shelves.Find(SelectedShelf)==null)SelectedShelf=null;
    }
    private static string Name(int product)
    {
        string name=LocalizationManager.instance?.GetLocalizationString("product"+product);
        return string.IsNullOrWhiteSpace(name) || name=="LocError" ? "#"+product : CompanionProtocol.Limit(name,80);
    }
    private Dictionary<int,int> Stock()
    {
        var result=new Dictionary<int,int>();
        if (Manager?.storageOBJ==null) return result;
        foreach(Transform child in Manager.storageOBJ.transform)
        {
            var a=child.GetComponent<Data_Container>()?.productInfoArray;
            if(a==null)continue;
            for(int p=0;p+1<a.Length;p+=2)if(a[p]>=0 && a[p+1]>0)
                result[a[p]]=(result.TryGetValue(a[p],out int count)?count:0)+a[p+1];
        }
        return result;
    }
    private List<JObject> Rows(string query)
    {
        var rows=new List<JObject>();var root=Shelves;var stock=Stock();
        if(root==null)return rows;
        foreach(Transform child in root)
        {
            var shelf=child.GetComponent<Data_Container>();var a=shelf?.productInfoArray;
            if(a==null)continue;
            string id=Id(shelf);
            for(int p=0;p+1<a.Length;p+=2)
            {
                int product=a[p];if(product<0 || a[p+1]<0)continue;
                string name=Name(product);
                if(!string.IsNullOrWhiteSpace(query) && !id.Equals(query,StringComparison.OrdinalIgnoreCase) &&
                    product.ToString()!=query && name.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                int capacity=Manager.GetMaxProductsPerRow(child.GetSiblingIndex(),product);
                var pos=child.position;
                rows.Add(new JObject { ["shelf_id"]=id,["row"]=p/2+1,["product_id"]=product,["name"]=name,
                    ["count"]=a[p+1],["capacity"]=capacity,["warehouse_units"]=stock.TryGetValue(product,out int count)?count:0,
                    ["position"]=new JArray(Math.Round(pos.x,1),Math.Round(pos.y,1),Math.Round(pos.z,1)) });
            }
        }
        return rows;
    }
    internal JObject Inspect(string query,int offset)
    {
        var rows=Rows(query);
        return new JObject { ["query"]=query ?? "",["offset"]=offset,["total"]=rows.Count,
            ["rows"]=new JArray(rows.Skip(offset).Take(20)),["has_more"]=offset+20<rows.Count,
            ["selected_shelf"]=SelectedShelf };
    }
    internal JObject Snapshot()
    {
        var rows=Rows(null);int customers=0,free=0;
        if(Manager?.checkoutOBJ!=null)foreach(Transform child in Manager.checkoutOBJ.transform)
        {
            var c=child.GetComponent<Data_Container>();if(c==null || c.isCheckoutClosed)continue;
            if(!c.isOccupiedByNPCCashier)free++;
            if(c.checkoutQueue!=null)customers+=c.checkoutQueue.Count(x=>x);
        }
        return new JObject { ["ordinary_shelf_rows"]=rows.Count,
            ["deficient_rows"]=rows.Count(x=>(int)x["capacity"]>(int)x["count"]),
            ["checkout_customers"]=customers,["unassigned_open_checkouts"]=free,
            ["ground_boxes"]=Manager?.boxesOBJ!=null?Manager.boxesOBJ.transform.childCount:0,
            ["broken_furniture"]=Manager?.brokenFurnitureList?.Count ?? 0,
            ["pending_orders"]=OrderPackaging.Instance?.ordersData?.Count(x=>!string.IsNullOrEmpty(x)) ?? 0,
            ["selected_shelf"]=SelectedShelf,
            ["selected_rows"]=new JArray(rows.Where(x=>(string)x["shelf_id"]==SelectedShelf).Take(20)),
            ["restock_candidates"]=new JArray(rows.Where(x=>(int)x["capacity"]>(int)x["count"])
                .OrderBy(x=>(double)(int)x["count"]/Math.Max(1,(int)x["capacity"])).Take(20)),
            ["catalog_hint"]="inspect_shop(query, offset) searches names, exact product IDs or shelf IDs; 20 rows/page. IDs expire when the shop reloads. Ordinary retail shelves only." };
    }
    internal CompanionStep FindHelpingTask(CompanionGrowth growth=null)
    {
        if(_employee==null || Shelves==null)return null;
        var route=new EmployeeNavigation(_employee.gameObject);
        if(!route.Ready)return null;
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out var occupied,out var sources);
        var available=new HashSet<int>();
        if(Manager.storageOBJ==null)return null;
        foreach(Transform child in Manager.storageOBJ.transform)
        {
            var shelf=child.GetComponent<Data_Container>();var a=shelf?.productInfoArray;
            if(a==null || shelf.standSpot==null || !route.CanReach(shelf.standSpot.transform.position))continue;
            for(int p=0;p+1<a.Length;p+=2)
                if(a[p]>=0 && a[p+1]>0 && !sources.Contains(SmarterRestockerTaskPatch.SlotKey(child.GetSiblingIndex(),p)))available.Add(a[p]);
        }
        // Leave matching space for the box the host is already carrying.
        var player=growth?.Level>=3?Player:null;
        if(player!=null && player.isLocalPlayer && player.equippedItem==1 && player.extraParameter2>0)
            available.Remove(player.extraParameter1);
        CompanionStep best=null;float distance=12*12;int bestPriority=-1;
        foreach(Transform child in Shelves)
        {
            if(occupied.Contains(child.GetSiblingIndex()))continue;
            var shelf=child.GetComponent<Data_Container>();var a=shelf?.productInfoArray;
            if(a==null || shelf.standSpot==null)continue;
            float d=(child.position-_employee.transform.position).sqrMagnitude;
            if(d>12*12 || shelf.isBroken || !shelf.isServer || !route.CanReach(shelf.standSpot.transform.position))continue;
            for(int p=0;p+1<a.Length;p+=2)
            {
                if(!available.Contains(a[p]) || a[p+1]<0 || !Accepts(_employee,shelf,p,a[p]))continue;
                int capacity=Manager.GetMaxProductsPerRow(child.GetSiblingIndex(),a[p]);
                if(a[p+1]>=capacity)continue;
                int priority=growth?.RestockPriority(a[p],a[p+1],capacity)??0;
                if(priority<bestPriority || priority==bestPriority && d>=distance && best!=null)continue;
                best=new CompanionStep{Kind="restock",Shelf=Id(shelf),Product=a[p],RowPair=p,OneDelivery=true};
                bestPriority=priority;distance=d;
                if(growth==null || growth.Level<3)break;
            }
        }
        return best;
    }
    internal CompanionStep Locate(string query,out JObject report,out string error)
    {
        error=null;
        if(string.IsNullOrWhiteSpace(query) || query=="selected")query=SelectedShelf;
        if(string.IsNullOrWhiteSpace(query)){report=new JObject();error="請先指向貨架並開啟 F7，或提供商品名稱。";return null;}
        var rows=Rows(query);report=new JObject{["matches"]=new JArray(rows.Take(40))};
        var shelves=rows.Select(x=>(string)x["shelf_id"]).Distinct().ToArray();
        if(shelves.Length!=1){error=shelves.Length==0?"找不到相符貨架。":"找到多個貨架，請指定 shelf_id。";return null;}
        var shelf=Find(shelves[0]);
        var route=_employee==null?null:new EmployeeNavigation(_employee.gameObject);
        bool reachable=shelf?.standSpot!=null && route?.CanReach(shelf.standSpot.transform.position)==true;
        RestockAssignments.Collect(Manager,_employee?.gameObject,false,out var occupied,out _);
        report["reachable"]=reachable;report["claimed_by_other_employee"]=shelf!=null && occupied.Contains(shelf.transform.GetSiblingIndex());
        report["note"]="Counts are observed stock; reachable is for the bound companion. Do not infer unavailable causes. Other staff claims are observed assignments, not guarantees.";
        int[] products=rows.Select(x=>(int)x["product_id"]).Distinct().ToArray();
        return new CompanionStep{Kind="restock",Shelf=shelves[0],Product=products.Length==1?(int?)products[0]:null};
    }
    internal Data_Container ResolveShelf(string id)=>Find(id);
    internal CompanionStep ImportTarget(CompanionWorkWorld source,CompanionStep step)
    {
        var shelf=source.Find(step.Shelf);
        return shelf==null?null:new CompanionStep{Kind="restock",Shelf=Id(shelf),Product=step.Product,RowPair=step.RowPair,OneDelivery=step.OneDelivery};
    }
    internal void SelectAim(string id)=>SelectedShelf=id;
    internal ModText.Message PointAtShelf()
    {
        SelectedShelf=null;
        var player=FirstPersonController.Instance;
        var camera=player!=null?player.GetComponentInChildren<Camera>():null;
        if(camera==null)camera=Camera.main;
        if(camera==null || !Physics.Raycast(camera.transform.position,camera.transform.forward,out var hit,15f,~0,QueryTriggerInteraction.Ignore))
            return "準星沒有指向商品貨架。";
        var shelf=hit.collider.GetComponentInParent<Data_Container>();
        if(shelf==null || shelf.transform.parent!=Shelves)return "請指向一般商品貨架。";
        SelectedShelf=Id(shelf);
        return new ModText.Message("已選取貨架 {0} · {1}",SelectedShelf,string.Join(", ",Rows(SelectedShelf).Select(x=>(string)x["name"]).Distinct().Take(5)));
    }
    internal ModText.Message Validate(List<CompanionStep> steps)
    {
        if (!steps.Any(x => x.Kind == "restock")) return null;
        // A single internal row already has a live ID. Avoid building the full JSON catalogue twice.
        if(steps.Count==1 && steps[0].OneDelivery && steps[0].Shelf!=null &&
            steps[0].RowPair is int pair && steps[0].Product is int id)
        {
            var rack=Find(steps[0].Shelf);
            if(rack==null || rack.isBroken || !rack.isServer || rack.transform.parent!=Shelves ||
                !CompanionPartnerPolicy.Ready(rack.productInfoArray,pair,id) ||
                Manager.GetMaxProductsPerRow(rack.transform.GetSiblingIndex(),id)<=rack.productInfoArray[pair+1])
                return "目標商品列已失效。";
            return null;
        }
        Rows(null); // Register all current shelf identities before accepting any plan.
        foreach(var step in steps.Where(x=>x.Kind=="restock"))
        {
            if(step.Shelf!=null && Find(step.Shelf)==null)return new ModText.Message("貨架不存在或已移除：{0}",step.Shelf);
            if(!Rows(null).Any(x=>(int)x["capacity"]>0 && (step.Shelf==null || (string)x["shelf_id"]==step.Shelf) && (!step.Product.HasValue || (int)x["product_id"]==step.Product.Value)))
                return "找不到已標示指定商品的貨架。";
        }
        return null;
    }
    public ModText.Message Start(CompanionStep step)
    {
        if(_employee==null || Manager==null || !Manager.isServer)return "員工目前不可用。";
        _order=step.Order is DemolitionJob?new CompanionOrder{To="demolition"}:step.Order as CompanionOrder;
        if(_order!=null)_order.Set(_order.To,_order.Point);
        if(step.Kind=="carry" || _order?.From=="warehouse")
        {
            var error=CompanionCarry.Select(_employee,step.Product.Value,out _carry);
            if(error!=null)return error;
        }
        if (step.Kind == "research")
        {
            var error = CompanionResearch.Select(_employee, step.Product, out _research);
            if (error != null) return error;
            if (_research.Product != step.Product) return "素材或機台已變更，未投入商品。";
        }
        if(!_originalRole.HasValue)_originalRole=_employee.taskPriority;
        _step=step;_handoff=false;_externalOverride=false;_goals.Clear();
        bool direct=step.Kind=="follow" || step.Kind=="guide" || step.Kind=="research" || step.Kind=="carry" || _order!=null;
        int role=step.Kind=="restock" || step.Kind=="carry" || _order?.From!=null ? 2 : direct ? 0 : Array.IndexOf(CompanionProtocol.Roles,step.Role);
        _followPreviousRole=_employee.taskPriority;
        if(step.Kind=="restock")
        {
            var error=Validate(new List<CompanionStep>{step});if(error!=null)return error;
            foreach(Transform child in Shelves)
            {
                var shelf=child.GetComponent<Data_Container>();if(shelf==null || step.Shelf!=null && Id(shelf)!=step.Shelf)continue;
                var a=shelf.productInfoArray;if(a==null)continue;
                for(int p=0;p+1<a.Length;p+=2)
                {
                    if(step.RowPair.HasValue && p!=step.RowPair.Value)continue;
                    if(a[p]<0 || a[p+1]<0 || step.Product.HasValue && a[p]!=step.Product.Value)continue;
                    int capacity=Manager.GetMaxProductsPerRow(child.GetSiblingIndex(),a[p]);
                    if(capacity>a[p+1])_goals.Add(new Goal {Shelf=shelf,Pair=p,Product=a[p],Quota=new CompanionRestockQuota(a[p+1],capacity)});
                }
            }
            _remaining=_goals.Sum(x=>x.Quota.Needed);_lastProgress=Time.time;
            var stock=Stock();
            if(_goals.Count>0 && !_goals.Any(x=>stock.TryGetValue(x.Product,out int count) && count>0))
                return "指定目標沒有可用倉庫庫存。";
        }
        if(!SetRole(role))return "遊戲未接受職務變更。";
        _expectedRole=role;_baseline=Experience();
        if(step.Kind=="restock" || direct)
        {
            _employee.StopCoroutinesFromManager();_employee.state=0;RestockAssignments.ForgetTask(_employee);
            var agent=_employee.GetComponent<NavMeshAgent>();
            if(agent!=null && agent.enabled && agent.isOnNavMesh)agent.ResetPath();
        }
        if(direct)
        {
            var agent=_employee.GetComponent<NavMeshAgent>();
            if(agent==null || !agent.enabled || !agent.isOnNavMesh)return "員工不在可行走區域。";
            _oldStopped=agent.isStopped;_following=true;_followBlocked=0;_nextFollow=0;
            _followProgress=Time.time;_followPosition=_employee.transform.position;
            _hostMoved=Time.time;_yieldUntil=0;
            if(FirstPersonController.Instance!=null)_hostPosition=FirstPersonController.Instance.transform.position;
        }
        return null;
    }
    internal bool SetRole(int role)
    {
        if(_employee==null || Manager==null || !Manager.isServer)return false;
        if(_employee.taskPriority==role)return true;
        var handler=AccessTools.Method(typeof(NPC_Manager),"UserCode_CmdChangeEmployeePriority__Int32__Int32");
        int index=Manager.employeesArray==null?-1:Array.FindIndex(Manager.employeesArray,x=>x!=null && x.GetComponent<NPC_Info>()==_employee);
        if(handler==null || index<0 || _employee.employeeDismissed || Manager.employeesArray==null || index>=Manager.employeesArray.Length ||
            Manager.employeesArray[index]==null || Manager.employeesArray[index].GetComponent<NPC_Info>()!=_employee)return false;
        ChangingNativeRole=true;
        try { handler.Invoke(Manager,new object[]{index,role}); }
        finally { ChangingNativeRole=false; }
        if(_employee.taskPriority==role)RestockAssignments.ForgetTask(_employee);
        return _employee.taskPriority==role;
    }
    internal long InitialXp=>_baseline;
    private long Experience()
    {
        if(_employee==null)return 0;
        switch(_employee.taskPriority)
        {
            case 1:return _employee.cashierExperience;
            case 2:return _employee.restockerExperience;
            case 3:return _employee.storageExperience;
            case 4:return _employee.securityExperience;
            case 5:return _employee.technicianExperience;
            case 6:return _employee.orderingExperience;
            case 7:return _employee.manufacturingExperience;
            default:return 0;
        }
    }
    public CompanionProgress Poll(CompanionStep step,double elapsed,out ModText.Message detail)
    {
        detail=null;
        if(_employee==null || _employee.employeeDismissed){detail="員工目前不可用。";return CompanionProgress.Failed;}
        if(_employee.taskPriority!=_expectedRole){if(!_externalOverride)_externalEvent=true;_externalOverride=true;detail="職務已由其他介面更改。";return CompanionProgress.Failed;}
        if(step.Order is DemolitionJob construction)return BuildTick(construction,out detail);
        if(_order!=null || step.Kind=="carry")
        {
            // The walk to either rack does not count against the follow timeout.
            if(_carry==null || !_carry.Picked || _carry.ShelfId!=null || _order!=null && _order.To!="hold"){_followProgress=Time.time;_nextFollow=0;_followBlocked=0;}
            bool collecting=_carry!=null && !_carry.Picked;
            if(_order?.From=="carton")return TakeCarton(out detail);
            var progress=_order!=null?OrderTick(out detail):_carry.Poll(_employee,Follow,out detail);
            if(collecting && _carry.Picked)PickupObserved?.Invoke(_carry.Product);
            return progress;
        }
        if(step.Kind=="research") return _research.Poll(_employee,elapsed,out detail);
        if(step.Kind=="work")
        {
            if(step.Completion=="duration" && elapsed>=step.Seconds || (step.Completion=="one_cycle" || step.Support) && Experience()>_baseline)return CompanionProgress.Complete;
            if(step.Completion=="one_cycle" && elapsed>900){detail="十五分鐘內沒有確認完成一輪工作。";return CompanionProgress.Failed;}
            return CompanionProgress.Running;
        }
        if(step.Kind=="guide")
        {
            if(elapsed>180){detail="無法到達房主所在位置。";return CompanionProgress.Failed;}
            var shelf=Find(step.Shelf);var player=FirstPersonController.Instance;
            var agent=_employee.GetComponent<NavMeshAgent>();var route=new EmployeeNavigation(_employee.gameObject);
            if(shelf==null || shelf.standSpot==null || player==null || !route.Ready)return CompanionProgress.Failed;
            Vector3 destination=shelf.standSpot.transform.position;
            if(!route.CanReach(destination))return CompanionProgress.Failed;
            if(route.IsAt(destination))
            {agent.isStopped=true;return route.IsNear(player.transform.position,4)?CompanionProgress.Complete:CompanionProgress.Running;}
            if(!route.IsNear(player.transform.position,6)){agent.isStopped=true;return CompanionProgress.Running;}
            if(Time.time>=_nextFollow){_nextFollow=Time.time+.5f;if(!route.MoveTo(destination))return CompanionProgress.Failed;}
            return CompanionProgress.Running;
        }
        if(step.Kind=="follow")
        {
            if(step.Seconds>0 && elapsed>=step.Seconds)return CompanionProgress.Complete;
            if(!Follow()){detail="無法到達房主所在位置。";return CompanionProgress.Failed;}
            return CompanionProgress.Running;
        }
        foreach(var goal in _goals)
        {
            var a=goal.Shelf!=null?goal.Shelf.productInfoArray:null;
            if(goal.Shelf==null || goal.Shelf.transform.parent!=Shelves || a==null || goal.Pair+1>=a.Length || a[goal.Pair]!=goal.Product)
            {detail="目標貨架已移除或商品標籤改變。";return CompanionProgress.Failed;}
            int capacity=Manager.GetMaxProductsPerRow(goal.Shelf.transform.GetSiblingIndex(),goal.Product);
            if(capacity<=0 || a[goal.Pair+1]<0){detail="目標商品列已失效。";return CompanionProgress.Failed;}
            goal.Quota.Observe(a[goal.Pair+1],capacity);
        }
        int remaining=_goals.Sum(x=>x.Quota.Remaining);
        if(remaining<_remaining){_remaining=remaining;_lastProgress=Time.time;}
        if(remaining==0 || step.OneDelivery && _goals.Any(x=>x.Quota.Delivered>0))return CompanionProgress.Complete;
        if(step.OneDelivery && elapsed>90){detail="補貨停滯：請檢查庫存、路徑及占用。";return CompanionProgress.Failed;}
        if(step.OneDelivery && _employee.equippedItem==0 && elapsed>2)
        {
            var stock=Stock();
            RestockAssignments.Collect(Manager,_employee.gameObject,false,out var occupied,out _);
            if(!_goals.Any(x=>stock.TryGetValue(x.Product,out int n) && n>0) ||
                _goals.Any(x=>occupied.Contains(x.Shelf.transform.GetSiblingIndex())))
            {detail="補貨停滯：請檢查庫存、路徑及占用。";return CompanionProgress.Failed;}
        }
        detail=new ModText.Message("尚需補貨：{0}",remaining);
        if(Time.time-_lastProgress>180 || elapsed>900)
        {detail="補貨停滯：請檢查庫存、路徑及占用。";return CompanionProgress.Failed;}
        return CompanionProgress.Running;
    }
    internal bool CompanionEscort;
    internal void FaceHostAtRest(Vector3 host)
    {
        if(!CompanionEscort || !_following || _employee==null || _employee.employeeDismissed ||
            _externalOverride || _handoff || Remodel || _employee.taskPriority!=_expectedRole ||
            !(_step?.Kind=="follow" || Waiting && _order.Arrived ||
              HasBox && (_order==null || _order.To=="hold")))return;
        var agent=_employee.GetComponent<NavMeshAgent>();
        if(agent==null || !agent.enabled || !agent.isOnNavMesh || !agent.isStopped ||
            agent.pathPending || agent.hasPath || agent.velocity.sqrMagnitude>.01f)return;
        var body=_employee.transform;
        Vector3 toHost=host-body.position;toHost.y=0;
        if(toHost.sqrMagnitude<.36f || toHost.sqrMagnitude>12.25f)return;
        var target=Quaternion.LookRotation(toHost,Vector3.up);
        if(Quaternion.Angle(body.rotation,target)>3f)
            body.rotation=Quaternion.RotateTowards(body.rotation,target,135f*Time.deltaTime);
    }
    private bool Follow()
    {
        float now=Time.time;if(now<_nextFollow)return true;_nextFollow=now+.5f;
        var player=FirstPersonController.Instance;var agent=_employee.GetComponent<NavMeshAgent>();
        bool ready=player!=null && agent!=null && agent.enabled && agent.isOnNavMesh;
        if(ready)
        {
            var route=new EmployeeNavigation(_employee.gameObject);
            var host=player.transform;
            Vector3 travel=host.position-_hostPosition;travel.y=0;
            if(travel.sqrMagnitude>.015f){_hostMoved=now;_hostPosition=host.position;}
            if(route.IsNear(host.position,Remodel?5f:FollowDistance))
            {
                _followBlocked=0;_followProgress=now;
                var offset=_employee.transform.position-host.position;
                if(now<_yieldUntil && (agent.pathPending || agent.hasPath))return true;
                bool blocked=CompanionEscort
                    ? CompanionMoments.StepAside(travel.x,travel.z,offset.x,offset.z)
                    : CompanionMoments.StaffStepAside(Vector3.Dot(offset,host.forward),Vector3.Dot(offset,host.right),offset.magnitude,now-_hostMoved);
                if(Remodel ? offset.sqrMagnitude<6.25f : blocked)
                {
                    var heading=CompanionEscort && !Remodel ? travel.normalized : host.forward;
                    var right=Vector3.Cross(Vector3.up,heading);
                    var beside=host.position-heading*(Remodel?2.25f:.45f);
                    var shift=right*(Vector3.Dot(offset,right)<0?-1.45f:1.45f);
                    bool Clear(Vector3 p)=>route.TrySample(p,out var q) && (q-host.position).sqrMagnitude>1.15f &&
                        (q-p).sqrMagnitude<.36f && route.IsNear(q,Remodel?7f:3.2f) && route.MoveTo(q);
                    if(Clear(beside+shift) || Clear(beside-shift)){_yieldUntil=now+1.65f;return true;}
                }
                if(!agent.isStopped || agent.hasPath){agent.isStopped=true;agent.ResetPath();}
                return true;
            }
            if(Vector3.SqrMagnitude(_employee.transform.position-_followPosition)>.04f){_followPosition=_employee.transform.position;_followProgress=now;}
            if(now-_followProgress>45)return false;
            bool running=now-_hostMoved<.6f && (_employee.transform.position-host.position).sqrMagnitude>25;
            if(running)_nextFollow=now+.2f;
            float scale=Remodel?1.6f:running?.65f:FollowDistance/3.5f;
            // Approach along the current path instead of orbiting an idle host's camera.
            Vector3 target;
            if(CompanionEscort && !Remodel)
            {
                _nextFollow=now+.2f;
                // The near-path check above stops her before the host. Aim for the
                // host's own tile at rest so walls cannot trap her on the wrong side.
                target=host.position;
                if(travel.sqrMagnitude>.015f)target-=travel.normalized*1.2f*scale;
            }
            else target=host.position-host.forward*2f*scale+host.right*1.2f*scale;
            if(route.MoveTo(target) || !Remodel && target!=host.position && route.MoveTo(host.position))
            {_followBlocked=0;return true;}
        }
        if(_followBlocked==0)_followBlocked=now;
        return now-_followBlocked<30;
    }
    private void ReturnBox()
    {
        if(_carry==null || !_following || _employee==null || _externalOverride ||
            _employee.taskPriority!=2 || _employee.equippedItem!=1)return;
        var agent=_employee.GetComponent<NavMeshAgent>();
        if(agent!=null && agent.enabled && agent.isOnNavMesh){agent.ResetPath();agent.isStopped=false;}
        _employee.state=5;
        _following=false; // Only once. Vanilla now owns the trip back to storage or recycling.
    }
    public void PrepareHandoff() { _handoff=true; ReturnBox(); }
    public void Release()
    {
        ReturnBox();
        _carry=null;_order=null;
        if(_following && _employee!=null)
        {
            var agent=_employee.GetComponent<NavMeshAgent>();
            if(agent!=null && agent.enabled && agent.isOnNavMesh)
            {
                if(_employee.taskPriority==_expectedRole && !_externalOverride)agent.ResetPath();
                agent.isStopped=_oldStopped;
            }
            if(!HoldOriginalRole && !_externalOverride && _employee.taskPriority==0 && BetterSupermarketPlugin.IsHost)SetRole(_followPreviousRole);
        }
        _research=null;_following=false;_step=null;_handoff=false;_goals.Clear();
    }
    public void Rest() { if(!_externalOverride && Safe && _originalRole.HasValue)SetRole(HoldOriginalRole?0:_originalRole.Value);if(!HoldOriginalRole)_originalRole=null; }
    internal bool TakeExternalEvent() { bool value=_externalEvent;_externalEvent=false;return value; }
    internal void ExternalChange()
    {
        _originalRole=null;_externalOverride=true;_externalEvent=false;
        if(_following && _employee!=null)
        {
            var agent=_employee.GetComponent<NavMeshAgent>();
            if(agent!=null && agent.enabled && agent.isOnNavMesh){agent.ResetPath();agent.isStopped=_oldStopped;}
            _following=false;
        }
    }
    internal bool BeforeNative(NPC_Info employee)
    {
        if(!Matches(employee) || _step==null || employee.employeeDismissed || Manager.employeesOnRiot)return true;
        if(employee.taskPriority!=_expectedRole)
        {
            if(!_externalOverride)_externalEvent=true;_externalOverride=true;
            if(_following)
            {
                var agent=employee.GetComponent<NavMeshAgent>();
                if(agent!=null && agent.enabled && agent.isOnNavMesh)agent.isStopped=_oldStopped;
                _following=false;
            }
            return true;
        }
        return !(_following || _handoff && Safe);
    }
    internal bool Allows(Data_Container shelf,int pair,int product) => !Targeted || !_handoff && !(_step.OneDelivery && _goals.Any(x=>x.Quota.Delivered>0)) && _goals.Any(x=>x.Shelf==shelf && x.Pair==pair && x.Product==product && !x.Quota.Done);
    internal void Delivered(Data_Container shelf,int pair,int quantity)
    {
        if(!Targeted || quantity<=0)return;
        var goal=_goals.FirstOrDefault(x=>x.Shelf==shelf && x.Pair==pair);
        if(goal!=null) {goal.Quota.Add(quantity);_lastProgress=Time.time;}
    }
    internal void ClearTargets() { _shelves.Reset();SelectedShelf=null; }
}

[HarmonyPatch(typeof(NPC_Manager),"UserCode_CmdChangeEmployeePriority__Int32__Int32")]
internal static class CompanionExternalPriority
{
    private static void Prefix(int __0) { BetterSupermarketPlugin.Instance?.Companion?.ExternalRoleChange(__0); }
}

// A preset may deliberately select the same role that a helper temporarily holds.
// Only the slots actually supplied by this preset belong to the player.
[HarmonyPatch(typeof(NPC_Manager),"UserCode_CmdLoadPrioritiesLayout__Int32[]")]
internal static class CompanionExternalLayout
{
    private static void Prefix(NPC_Manager __instance,int[] __0)
    {
        var companion=BetterSupermarketPlugin.Instance?.Companion;
        if(companion==null || !__instance.isServer || __instance.numberOfHiredEmployees==0 ||
            __instance.priorityArray==null || __0==null)return;
        int end=Math.Min(__instance.priorityArray.Length,__0.Length);
        for(int i=0;i<end;i++)companion.ExternalRoleChange(i);
    }
}

[HarmonyPatch(typeof(NPC_Manager),"UserCode_CmdChangeAllEmployeePriorities__Int32")]
internal static class CompanionExternalAllPriorities
{
    private static void Prefix()
    {
        var companion=BetterSupermarketPlugin.Instance?.Companion;
        if(companion!=null) { companion.PauseDispatch();companion.AssistantStaff.External(-1);companion.StaffWorld.ExternalChange(-1);companion.ExternalRoleChange(companion.BoundIndex); }
    }
}

[HarmonyPatch(typeof(NPC_Manager),"EmployeeNPCControl")]
internal static class CompanionEmployeeScope
{
    internal static NPC_Info Current;
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(NPC_Manager __instance,int __0,out NPC_Info __state)
    {
        __state=Current;Current=null;
        if((!BetterSupermarketPlugin.EnablePlugin && (BetterSupermarketPlugin.Instance?.Companion?.StaffWorld.Queue.Count??0)==0 && !(BetterSupermarketPlugin.Instance?.Companion?.NeedsSafeHandoff??false)) || !__instance.isServer || __instance.employeeParentOBJ==null || __0<0 || __0>=__instance.employeeParentOBJ.transform.childCount)return true;
        Current=__instance.employeeParentOBJ.transform.GetChild(__0).GetComponent<NPC_Info>();
        var companion=BetterSupermarketPlugin.Instance?.Companion;
        return !(companion?.RiceOwns(Current) ?? false) && (CompanionWorkWorld.For(Current)?.BeforeNative(Current) ?? true) && (companion?.StaffWorld.BeforeNative(Current) ?? true);
    }
    private static void Postfix(NPC_Info __state) { Current=__state; }
    private static Exception Finalizer(Exception __exception,NPC_Info __state) { Current=__state;return __exception; }
}

[HarmonyPatch(typeof(Data_Container),"EmployeeAddsItemToRow")]
internal static class CompanionPlacementResult
{
    private static void Postfix(Data_Container __instance,int rowIndex,int quantity)
    {
        var world=CompanionWorkWorld.For(CompanionEmployeeScope.Current);
        if(world?.Matches(CompanionEmployeeScope.Current)==true)world.Delivered(__instance,rowIndex,quantity);
    }
}
