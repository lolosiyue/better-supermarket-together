using System;
using System.Collections.Generic;
using System.Linq;
using StarterAssets;
using UnityEngine;
using UnityEngine.AI;

namespace BetterSupermarketTogether;

// Objects are captured when the player points. Never resolve a replacement by display name or index.
internal sealed class CompanionOrder : ICompanionOrder
{
    internal string From, To;
    internal Vector3 Point;
    internal Data_Container Source, Target;
    internal BoxData Box;
    internal GameObject InHand,Fixture;
    internal bool Sent,Quiet;
    internal float Due;
    internal int Product, Units;
    internal float Deadline, NextMove;
    internal bool Arrived;
    public ModText.Message Label => From=="shelf" ? new ModText.Message("搬離貨架：商品 #{0}",Product) :
        From=="ground" ? new ModText.Message("拾取貨箱：商品 #{0}",Product) :
        From=="carton" ? new ModText.Message("接過空箱") :
        From=="player" ? new ModText.Message("接過你的貨箱") :
        To=="wait" ? new ModText.Message("在指定位置等候") :
        To=="fix" ? new ModText.Message("巡店維修") :
        To=="clean" ? new ModText.Message("清理地面垃圾") :
        To=="sort" ? new ModText.Message("整理倉庫") :
        To=="patrol" ? new ModText.Message("巡視貨架") :
        new ModText.Message("搬運商品 #{0}",Product);
    internal CompanionStep Step() => new CompanionStep {Kind="order",Order=this,Product=Product};
    internal void Set(string mode,Vector3 point)
    {
        To=mode;Point=point;Deadline=Time.time+150;NextMove=0;Arrived=false;
    }
}

internal sealed partial class CompanionWorkWorld
{
    private CompanionOrder _order;
    internal static PlayerNetwork Player => FirstPersonController.Instance!=null ?
        FirstPersonController.Instance.GetComponent<PlayerNetwork>():null;
    internal bool HasBox => Carrying && _carry.ShelfId==null && _following && _employee!=null &&
        _employee.taskPriority==2 && _employee.equippedItem==1 && _employee.boxProductID==_carry.Product && _employee.boxNumberOfProducts>0;
    internal bool Waiting => _order?.To=="wait";
    internal bool Reserved(GameObject box) => !_handoff && _order?.Box!=null && _carry==null && _order.Box.gameObject==box;
    internal static int BoxSize(int id)
    {
        var list=ProductListing.Instance?.productsData;
        return list!=null && id>=0 && id<list.Length && list[id]!=null?list[id].maxItemsPerBox:0;
    }
    private bool ValidShelf(Data_Container shelf) => shelf!=null && shelf.isServer && Shelves!=null &&
        shelf.transform.parent==Shelves && shelf.standSpot!=null && shelf.productInfoArray!=null;
    private int UnitsOn(Data_Container shelf,int id,bool room=false)
    {
        if(!ValidShelf(shelf) || shelf.isBroken || shelf.productInfoArray.Length%2!=0)return 0;
        return CountRows(shelf.productInfoArray,id,room?Manager.GetMaxProductsPerRow(shelf.transform.GetSiblingIndex(),id):(int?)null);
    }
    private static int CountRows(int[] rows,int id,int? capacity=null)
    {
        long total=0;
        for(int i=0;i+1<rows.Length;i+=2)
        {
            if(rows[i]!=id || rows[i+1]<0)continue;
            total+=capacity.HasValue?Math.Max(0L,(long)capacity.Value-rows[i+1]):rows[i+1];
        }
        return (int)Math.Min(int.MaxValue,total);
    }
    internal ModText.Message ShelfTrips(Data_Container source,Data_Container target,bool moving,out List<CompanionStep> steps)
    {
        steps=new List<CompanionStep>();
        if(!ValidShelf(source) || source.isBroken || moving && (!ValidShelf(target) || target.isBroken || target==source))return "請指定兩座不同的有效貨架。";
        var route=new EmployeeNavigation(_employee.gameObject);
        if(!route.CanReach(source.standSpot.position) || moving && !route.CanTravel(source.standSpot.position,target.standSpot.position))
            return "貨架被占用或無法到達，請重新指定。";
        // Validate the whole rack before expanding quantities into one order per box.
        var rows=source.productInfoArray;
        if(rows.Length%2!=0 || moving && target.productInfoArray.Length%2!=0)return "貨架資料異常，已取消搬運。";
        for(int i=0;i<rows.Length;i+=2)
        {
            if(rows[i+1]<=0)continue;
            if(BoxSize(rows[i])<=0 || rows[i+1]>Manager.GetMaxProductsPerRow(source.transform.GetSiblingIndex(),rows[i]))
                return "貨架資料異常，已取消搬運。";
        }
        foreach(int product in rows.Where((x,i)=>i%2==0 && x>=0).Distinct())
        {
            int size=BoxSize(product);
            if(size<=0)continue;
            int n=UnitsOn(source,product);
            if(moving)n=Math.Min(n,UnitsOn(target,product,true));
            while(n>0)
            {
                int units=Math.Min(n,size);n-=units;
                steps.Add(new CompanionOrder{From="shelf",Source=source,Target=target,To=moving?"stock":"store",Product=product,Units=units}.Step());
            }
        }
        return steps.Count==0 ? new ModText.Message("沒有可搬運的商品，請檢查來源、標籤和空位。") : null;
    }
    internal Data_Container NearestShelf(int product,Vector3 origin)
    {
        if(Shelves==null)return null;
        var route=new EmployeeNavigation(_employee.gameObject);
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out var busy,out _);
        return Shelves.Cast<Transform>().Select(t=>t.GetComponent<Data_Container>())
            .Where(s=>UnitsOn(s,product,true)>0 && !busy.Contains(s.transform.GetSiblingIndex()))
            .OrderBy(s=>(s.standSpot.position-origin).sqrMagnitude).FirstOrDefault(s=>route.CanReach(s.standSpot.position));
    }
    internal string ShelfId(Data_Container shelf)=>ValidShelf(shelf)?Id(shelf):null;
    internal static string ProductName(int product)=>Name(product);
    internal ModText.Message Redirect(string to,Vector3 point)
    {
        if(!HasBox)return "請先讓我去倉庫拿一箱商品。";
        if(to=="give" && (Player==null || Player.equippedItem!=0))return "請先空出雙手。";
        if((to=="drop" || to=="wait") && !new EmployeeNavigation(_employee.gameObject).CanReach(point))return "指定位置無法到達。";
        if(_order==null)_order=new CompanionOrder{Product=_carry.Product};
        _order.Set(to,point);
        _nextFollow=0;_followProgress=Time.time;_followBlocked=0;
        if(to=="give")return "正在把貨箱交給你。";
        if(to=="drop")return "正在前往指定放箱位置。";
        if(to=="wait")return "在指定位置等候";
        return "持續跟隨房主";
    }
    private bool Reach(Vector3 point,out bool blocked,bool close=false,float range=1.85f)
    {
        var route=new EmployeeNavigation(_employee.gameObject);
        blocked=!route.Ready || Time.time>_order.Deadline;
        if(blocked)return false;
        if(close && range<1.85f)
            range=Math.Max(range,_employee.GetComponent<NavMeshAgent>().stoppingDistance+.12f);
        if(close?route.IsNear(point,range):route.IsAt(point))
        {
            var agent=_employee.GetComponent<NavMeshAgent>();
            if(!_order.Arrived){agent.ResetPath();agent.isStopped=true;_order.Arrived=true;}
            return true;
        }
        _order.Arrived=false;
        if(Time.time>=_order.NextMove){_order.NextMove=Time.time+.5f;blocked=!route.MoveTo(point);}
        return false;
    }
    private bool Busy(Data_Container shelf)
    {
        if(!ValidShelf(shelf))return true;
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out var taken,out _);
        return taken.Contains(shelf.transform.GetSiblingIndex());
    }
    private bool GroundValid(CompanionOrder job)
    {
        if(job.Box==null || !job.Box.isServer || Manager.boxesOBJ==null || job.Box.transform.parent!=Manager.boxesOBJ.transform ||
            job.Box.productID!=job.Product || job.Box.numberOfProducts!=job.Units || job.Units<=0)return false;
        foreach(Transform child in Manager.employeeParentOBJ.transform)
        {
            var worker=child.GetComponent<NPC_Info>();
            if(worker!=_employee && GroundBoxHelper.IsPickingUp(worker,false) && worker.randomBox==job.Box.gameObject)return false;
        }
        return true;
    }
    private CompanionProgress CollectOrder(out ModText.Message detail)
    {
        var job=_order;var player=Player;
        detail="貨箱已變動或無法到達，請重新取箱。";
        if(_employee.equippedItem!=0 || job.Units<=0 || job.Units>BoxSize(job.Product))return CompanionProgress.Failed;
        Vector3 location;
        if(job.From=="player")
        {
            if(player==null || !player.isServer || !player.isLocalPlayer ||
                !CompanionRunPolicy.CanTake(player.equippedItem,player.extraParameter1,player.extraParameter2,job.Product,job.Units,
                    job.InHand!=null && player.instantiatedOBJ==job.InHand))return CompanionProgress.Failed;
            location=player.transform.position;
        }
        else if(job.From=="ground")
        {
            if(!GroundValid(job))return CompanionProgress.Failed;
            location=job.Box.transform.position;
        }
        else
        {
            if(!ValidShelf(job.Source) || UnitsOn(job.Source,job.Product)==0)return CompanionProgress.Failed;
            location=job.Source.standSpot.position;
        }
        if(!Reach(location,out bool blocked,job.From!="shelf"))
        {
            if(blocked)return CompanionProgress.Failed;
            detail=job.Label;return CompanionProgress.Running;
        }
        int room=int.MaxValue;
        if(job.To=="stock")
        {
            if(Busy(job.Target) || (room=UnitsOn(job.Target,job.Product,true))<=0 ||
                !new EmployeeNavigation(_employee.gameObject).CanReach(job.Target.standSpot.position))
            {detail="貨架被占用或無法到達，請重新指定。";return CompanionProgress.Failed;}
        }
        int count=job.Units;
        if(job.From=="shelf")
        {
            if(Busy(job.Source))return CompanionProgress.Failed;
            int before=UnitsOn(job.Source,job.Product);
            count=CompanionRunPolicy.Pick(before,BoxSize(job.Product),job.Units,room);
            if(count==0)return CompanionProgress.Failed;
            // Native removal retains the price label and replicates each unit to clients.
            try { for(int i=0;i<count;i++)job.Source.NPCGetsItemFromRow(job.Product); }
            finally
            {
                // A broken fixture becomes unavailable, but may still contain stock.
                var rows=job.Source.productInfoArray;
                count=rows==null || rows.Length%2!=0?0:Math.Min(count,before-CountRows(rows,job.Product));
                if(count>0)EquipOrder(job.Product,count);
            }
            if(count<=0)return CompanionProgress.Failed;
        }
        else
        {
            var spawner=GameData.Instance.GetComponent<NetworkSpawner>();
            if(job.From=="ground" && spawner==null)return CompanionProgress.Failed;
            // Commit both halves synchronously on the host. No queued player Cmd or delayed second debit.
            if(job.From=="player")
            {
                try { player.NetworkequippedItem=0; }
                finally
                {
                    if(player.equippedItem==0)
                    {
                        player.extraParameter1=-1;player.extraParameter2=-1;
                        EquipOrder(job.Product,count);
                    }
                }
                if(player.equippedItem!=0)return CompanionProgress.Failed;
            }
            else
            {
                spawner.EmployeeDestroyBox(job.Box.gameObject);
                EquipOrder(job.Product,count);
            }
        }
        job.Set(job.To,job.Point);
        _followProgress=Time.time;_nextFollow=0;
        detail=job.Label;
        return CompanionProgress.Running;
    }
    private void EquipOrder(int id,int units)
    {
        _employee.NetworkboxProductID=id;_employee.NetworkboxNumberOfProducts=units;
        _employee.state=5;_carry=CompanionCarry.Held(id);
        _employee.EquipNPCItem(1);
    }
    private void EmptyHands()
    {
        _employee.NetworkboxNumberOfProducts=0;_employee.NetworkboxProductID=0;
        _employee.EquipNPCItem(0);_employee.state=0;
    }
    private CompanionProgress RetryFollow(ModText.Message reason,out ModText.Message detail)
    {
        _order.Set("hold",default);_followProgress=Time.time;_nextFollow=0;_followBlocked=0;
        detail=reason;CompanionGameChat.Notice(_employee.NPCName,detail.ToString());
        return CompanionProgress.Running;
    }
    private CompanionProgress OrderTick(out ModText.Message detail)
    {
        var job=_order;
        detail="員工目前不可用。";
        if(Manager==null || !Manager.isServer || _employee.employeeDismissed)return CompanionProgress.Failed;
        if(job.To=="fix" || job.To=="clean")return Service(out detail);
        if(_carry==null && job.From!=null)return CollectOrder(out detail);
        if(_carry!=null && !_carry.Picked)return _carry.Poll(_employee,Follow,out detail);
        if(_carry!=null && _carry.ShelfId==null && !HasBox)return CompanionProgress.Failed;
        if(job.To=="wait" || job.To=="patrol" || job.To=="sort")
        {
            if(job.To=="patrol" || job.To=="sort")
            {
                if(job.Source==null || job.Source.standSpot==null ||
                    job.Source.transform.parent!=(job.To=="sort"?Manager.storageOBJ?.transform:Shelves))
                {detail="貨架已移除。";return CompanionProgress.Failed;}
                job.Point=job.Source.standSpot.position;
            }
            if(job.Arrived && job.To=="wait" && (_employee.transform.position-job.Point).sqrMagnitude<2.25f){detail="正在原地等候。";return CompanionProgress.Running;}
            if(job.To=="wait" && job.Arrived)job.Set("wait",job.Point);
            detail=job.To=="wait"?new ModText.Message("在指定位置等候"):job.Label;
            if(!Reach(job.Point,out bool failed))
            {
                if(!failed)return CompanionProgress.Running;
                detail="指定位置無法到達。";return CompanionProgress.Failed;
            }
            if(job.To=="wait")return CompanionProgress.Running;
            if(job.To=="sort")WarehouseConsolidator.Run(Manager,24,true);
            else if(!job.Quiet)
            {
                detail=ShelfReport(Id(job.Source));
                CompanionGameChat.Notice(_employee.NPCName,detail.ToString());
            }
            return CompanionProgress.Complete;
        }
        if(job.To=="store"){detail="交由原版入倉。";return CompanionProgress.Complete;}
        if(job.To=="stock" && _carry.ShelfId==null)
        {
            detail=_carry.Place(_employee,job.Target,ShelfId(job.Target));
            if(_carry.ShelfId==null)return RetryFollow(detail,out detail);
            job.To="hold";
        }
        if(job.To=="give" || job.To=="drop")
        {
            bool give=job.To=="give";var player=Player;
            if(give && (player==null || !player.isServer || !player.isLocalPlayer || player.equippedItem!=0))
                return RetryFollow("請先空出雙手。",out detail);
            var point=give?player.transform.position:job.Point;
            detail=give?new ModText.Message("正在把貨箱交給你。"):new ModText.Message("正在前往指定放箱位置。");
            if(!Reach(point,out bool failed,true))
            {
                if(failed)return RetryFollow("指定位置無法到達。",out detail);
                return CompanionProgress.Running;
            }
            int count=_employee.boxNumberOfProducts,id=_employee.boxProductID;
            if(give)
            {
                if(!CompanionRunPolicy.CanGive(player.equippedItem,_employee.equippedItem,id,_carry.Product,count,BoxSize(id)))
                    return RetryFollow("請先空出雙手。",out detail);
                player.extraParameter1=id;player.extraParameter2=count;
                try { player.NetworkequippedItem=1; }
                finally
                {
                    if(player.equippedItem==1)EmptyHands();
                    else {player.extraParameter1=-1;player.extraParameter2=-1;}
                }
                if(player.equippedItem!=1)return RetryFollow("請先空出雙手。",out detail);
            }
            else
            {
                var board=GameData.Instance.GetComponent<ManagerBlackboard>();
                if(board==null || !FreeDrop(point,out var landing))return RetryFollow("放箱位置被占用，請重新指定。",out detail);
                board.SpawnBoxFromEmployee(landing,id,count);
                EmptyHands();
            }
            detail=give?new ModText.Message("已把貨箱交給你。"):new ModText.Message("已放下貨箱。");
            return CompanionProgress.Complete;
        }
        return _carry.Poll(_employee,Follow,out detail);
    }
    private bool FreeDrop(Vector3 point,out Vector3 landing)
    {
        // Search a small ring on the same floor. Never spawn inside the player, a wall or a shelf.
        for(int k=0;k<=12;k++)
        {
            float a=k*Mathf.PI/6;
            var p=point+(k==0?Vector3.zero:new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.92f);
            if(!Physics.Raycast(p+Vector3.up*.45f,Vector3.down,out var floor,.6f,~0,QueryTriggerInteraction.Ignore) ||
                floor.normal.y<.95f || Mathf.Abs(floor.point.y-point.y)>.12f)continue;
            landing=floor.point+Vector3.up*.45f;
            if(Physics.CheckBox(landing,new Vector3(.37f,.39f,.37f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))continue;
            var route=new EmployeeNavigation(_employee.gameObject);
            if(route.IsNear(floor.point,2.2f))return true;
        }
        landing=default;return false;
    }
}
