using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

// Host-only, one real warehouse slot. Never run the general restock search with this box.
internal sealed class CompanionCarry
{
    private readonly Data_Container _source;
    private readonly int _pair;
    internal readonly int Product;
    internal int? RequiredPair;
    private Data_Container _target;
    internal string ShelfId { get; private set; }
    internal bool Picked { get; private set; }
    private float _deadline, _nextMove, _nextItem;
    private int _placed;
    private ModText.Message _retry;
    private static NPC_Manager Manager => NPC_Manager.Instance;

    internal static CompanionCarry Held(int product)=>new CompanionCarry(null,0,product){Picked=true};
    private CompanionCarry(Data_Container source, int pair, int product)
    {
        _source=source; _pair=pair; Product=product;
        _deadline=Time.time+180;
    }

    internal static ModText.Message Resolve(string query, IEnumerable<int> stocked, Func<int,string> name, out int product)
    {
        product=-1;
        query=(query??"").Trim();
        if(query.Length==0)return "請輸入商品名稱或編號。";
        if(int.TryParse(query.TrimStart('#'),out int id))
        {
            if(id<0 || !stocked.Contains(id))return "指定目標沒有可用倉庫庫存。";
            product=id;
            return null;
        }
        var matches=stocked.Select(x=>new {Id=x,Name=name(x)})
            .Where(x=>x.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        var exact=matches.Where(x=>x.Name.Equals(query,StringComparison.OrdinalIgnoreCase)).ToList();
        if(exact.Count>0)matches=exact;
        if(matches.Count==0)return "指定目標沒有可用倉庫庫存。";
        if(matches.Count>1)return new ModText.Message("請用編號指定商品：{0}",
            string.Join(", ",matches.Take(6).Select(x=>"#"+x.Id+" "+x.Name)));
        product=matches[0].Id;
        return null;
    }

    internal static ModText.Message Select(NPC_Info employee,int product,out CompanionCarry job)
    {
        job=null;
        if(employee==null || employee.employeeDismissed || product<0 || Manager==null || !Manager.isServer || Manager.storageOBJ==null)return "指定目標沒有可用倉庫庫存。";
        var route=new EmployeeNavigation(employee.gameObject);
        RestockAssignments.Collect(Manager,employee.gameObject,false,out _,out var reserved);
        int best=0;
        float nearest=float.MaxValue;
        foreach(Transform rack in Manager.storageOBJ.transform)
        {
            var container=rack.GetComponent<Data_Container>();
            var slots=container?.productInfoArray;
            if(slots==null || slots.Length%2!=0 || !container.isServer || container.isBroken || container.standSpot==null)continue;
            var at=container.standSpot.position;
            float distance=Vector3.SqrMagnitude(at-employee.transform.position);
            for(int p=0;p+1<slots.Length;p+=2)
            {
                int count=slots[p+1];
                if(slots[p]!=product || count<=0 || count<best || count==best && distance>=nearest ||
                   reserved.Contains(SmarterRestockerTaskPatch.SlotKey(rack.GetSiblingIndex(),p)) || !route.CanReach(at))continue;
                job=new CompanionCarry(container,p,product);
                best=count; nearest=distance;
            }
        }
        return job==null ? new ModText.Message("沒有可到達且未被占用的貨箱。") : null;
    }

    internal void Reserve(HashSet<int> shelves,HashSet<long> sources)
    {
        if(!Picked && _source!=null && _source.transform.parent==Manager.storageOBJ?.transform)
            sources.Add(SmarterRestockerTaskPatch.SlotKey(_source.transform.GetSiblingIndex(),_pair));
        if(_target!=null && _target.transform.parent==Manager.shelvesOBJ?.transform)
            shelves.Add(_target.transform.GetSiblingIndex());
    }

    private int Row(Data_Container target,out int room)
    {
        room=0;
        if(target==null || target.isBroken || !target.isServer || Manager==null || Manager.shelvesOBJ==null || target.transform.parent!=Manager.shelvesOBJ.transform ||
            target.standSpot==null || target.productInfoArray==null || target.productInfoArray.Length%2!=0)return -1;
        var rows=target.productInfoArray;
        for(int i=0;i+1<rows.Length;i+=2)
        {
            if(RequiredPair.HasValue && RequiredPair.Value!=i || rows[i]!=Product || rows[i+1]<0)continue;
            room=Manager.GetMaxProductsPerRow(target.transform.GetSiblingIndex(),Product)-rows[i+1];
            if(room>0)return i;
        }
        return -1;
    }

    private static bool Occupied(NPC_Info employee,Data_Container target)
    {
        RestockAssignments.Collect(Manager,employee.gameObject,false,out var occupied,out _);
        return occupied.Contains(target.transform.GetSiblingIndex());
    }

    internal ModText.Message Place(NPC_Info employee,Data_Container target,string id)
    {
        if(!Picked)return "還在取箱，請等我拿到後再指定貨架。";
        if(ShelfId!=null)return new ModText.Message("正在送往貨架 {0}。",ShelfId);
        if(Row(target,out _)<0)return "請選擇有相同商品標籤且還有空位的貨架。";
        if(Occupied(employee,target) || !new EmployeeNavigation(employee.gameObject).CanReach(target.standSpot.position))
            return "貨架被占用或無法到達，請重新指定。";
        _target=target; ShelfId=id; _retry=null;
        _deadline=Time.time+180; _nextMove=0;
        return new ModText.Message("正在送往貨架 {0}。",id);
    }

    private bool Approach(EmployeeNavigation route,Vector3 at,out bool failed)
    {
        failed=Time.time>_deadline || !route.Ready;
        if(failed)return false;
        if(route.IsAt(at))return true;
        if(Time.time>=_nextMove)
        {
            _nextMove=Time.time+.6f;
            failed=!route.MoveTo(at);
        }
        return false;
    }

    private CompanionProgress Pickup(NPC_Info employee,out ModText.Message detail)
    {
        detail="貨箱已變動或無法到達，請重新取箱。";
        if(employee.equippedItem!=0 || _source==null || _source.isBroken || !_source.isServer || Manager.storageOBJ==null ||
           _source.transform.parent!=Manager.storageOBJ.transform || _source.standSpot==null)return CompanionProgress.Failed;
        var slots=_source.productInfoArray;
        if(slots==null || slots.Length%2!=0 || _pair+1>=slots.Length || slots[_pair]!=Product || slots[_pair+1]<=0)return CompanionProgress.Failed;
        if(!Approach(new EmployeeNavigation(employee.gameObject),_source.standSpot.position,out bool failed))
        {
            if(failed)return CompanionProgress.Failed;
            detail=new ModText.Message("正前往倉庫取商品 #{0}。",Product);
            return CompanionProgress.Running;
        }
        RestockAssignments.Collect(Manager,employee.gameObject,false,out _,out var reserved);
        if(reserved.Contains(SmarterRestockerTaskPatch.SlotKey(_source.transform.GetSiblingIndex(),_pair)))return CompanionProgress.Failed;
        int units=slots[_pair+1];
        try
        {
            _source.EmployeeUpdateArrayValuesStorage(_pair,_source.transform.Find("CanvasSigns")!=null?Product:-1,-1);
            employee.NetworkboxProductID=Product;
            employee.NetworkboxNumberOfProducts=units;
            employee.EquipNPCItem(1);
        }
        finally
        {
            // Native setters mutate server state before notifying clients.
            if(employee.equippedItem==1)
            {
                Picked=true;
                employee.state=5; // native return/recycle path, suspended until handoff
            }
            else if(slots[_pair+1]==-1)
            {
                employee.NetworkboxNumberOfProducts=0;
                _source.EmployeeUpdateArrayValuesStorage(_pair,Product,units);
            }
        }
        if(!Picked)return CompanionProgress.Failed;
        detail=Holding(employee);
        return CompanionProgress.Running;
    }

    private ModText.Message Holding(NPC_Info employee) =>
        new ModText.Message("拿著商品 #{0}（{1} 件）跟隨中，請指定貨架。",Product,employee.boxNumberOfProducts);

    private CompanionProgress Finish(NPC_Info employee,out ModText.Message detail)
    {
        detail=new ModText.Message("貨架 {0} 已放入 {1} 件，剩餘 {2} 件交回原版處理。",ShelfId,_placed,employee.boxNumberOfProducts);
        return CompanionProgress.Complete;
    }

    internal CompanionProgress Poll(NPC_Info employee,Func<bool> follow,out ModText.Message detail)
    {
        if(employee==null || employee.employeeDismissed || Manager==null || !Manager.isServer){detail="員工目前不可用。";return CompanionProgress.Failed;}
        if(!Picked)return Pickup(employee,out detail);
        if(employee.equippedItem!=1 || employee.boxProductID!=Product || employee.boxNumberOfProducts<=0)
        {detail="手上的貨箱已變動，已停止送貨。";return CompanionProgress.Failed;}
        if(ShelfId!=null)
        {
            int row=Row(_target,out int room);
            bool failed=row<0 || Occupied(employee,_target);
            if(!failed && Approach(new EmployeeNavigation(employee.gameObject),_target.standSpot.position,out failed))
            {
                if(Time.time>=_nextItem)
                {
                    int count=Math.Min(Math.Min(room,employee.boxNumberOfProducts),Math.Max(1,employee.restockerLevel));
                    int before=_target.productInfoArray[row+1], moved;
                    try { _target.EmployeeAddsItemToRow(row,count); }
                    finally
                    {
                        moved=Math.Max(0,Math.Min(count,_target.productInfoArray[row+1]-before));
                        employee.NetworkboxNumberOfProducts=employee.boxNumberOfProducts-moved;
                        _placed+=moved;
                    }
                    // Count progress only after observing an actual transfer.
                    // Leave a refused box in hand for a different destination.
                    if(moved==0)failed=true;
                    else
                    {
                        employee.restockerExperience+=employee.restockerValue;
                        _nextItem=Time.time+Manager.employeeItemPlaceWait;
                        _deadline=Time.time+180;
                        if(employee.boxNumberOfProducts==0 || Row(_target,out _)<0)return Finish(employee,out detail);
                    }
                }
            }
            if(!failed)
            {
                detail=new ModText.Message("正在送往貨架 {0}。",ShelfId);
                return CompanionProgress.Running;
            }
            if(_placed>0)return Finish(employee,out detail);
            if(RequiredPair.HasValue){detail="貨架已移除。";return CompanionProgress.Failed;}
            _target=null; ShelfId=null;
            _retry="貨架已變動或無法到達，仍在跟隨，請重新指定。";
        }
        if(!follow()){detail="無法到達房主所在位置。";return CompanionProgress.Failed;}
        detail=_retry??Holding(employee);
        return CompanionProgress.Running;
    }
}
