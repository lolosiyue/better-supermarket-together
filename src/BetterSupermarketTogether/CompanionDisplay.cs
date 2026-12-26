using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static BetterSupermarketTogether.CompanionPartnerPolicy;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private sealed class Display
    {
        internal Data_Container Rack;
        internal int Pair,Id,Placements;
        internal float At,Next;
        internal GameObject Carton;
        internal bool Staged,Personal,NewLabel;
    }
    private readonly List<Display> _displays=new();
    private readonly HashSet<int> _listed=new(),_reserves=new(),_arrivals=new();
    private bool _surveyed;
    private ManufacturingContainer _craftRack;
    private int _craftDemand;
    private float _craftUntil;
    internal bool FreePartnerWorker(int index)=>_dispatch.Available(index,Time.time);
    private float _nextDelegate;
    private string _pendingText="";
    private bool _newNotice,_displaying;
    private Display _prepared;
    private CompanionStep _partnerStep;
    private float _preparedAt,_nextDisplay;
    private void ClearDisplays()
    {
        if(_partnerStep!=null && _plan.Requested==_partnerStep && _plan.Automatic)_plan.Cancel();
        _partnerStep=null;_prepared=null;_pendingText="";_newNotice=_displaying=false;
        _craftDemand=0;_craftRack=null;_craftUntil=0;_surveyed=false;_arrivals.Clear();_nextDelegate=0;AssistantStaff.CancelAuto();
        _displays.Clear();_listed.Clear();_reserves.Clear();_nextDisplay=0;
    }
    private void SurveyDisplays()
    {
        var m=NPC_Manager.Instance;var list=ProductListing.Instance;
        if(!StaffWorld.Authorized || list?.availableProducts==null || list.productsData==null ||
            m.shelvesOBJ==null || m.storageOBJ==null)return;
        var b=_memory.Partner;bool initialized=b.Initialized;
        var nowListed=new HashSet<int>();
        _reserves.Clear();
        foreach(Transform obj in m.storageOBJ.transform)
        {
            var a=obj.GetComponent<Data_Container>()?.productInfoArray;
            if(a==null)continue;
            for(int i=0;i+1<a.Length;i+=2)if(a[i]>=0 && a[i+1]>0)_reserves.Add(a[i]);
        }
        // Newly bought boxes may still be sitting on the pavement.
        var delivered=new HashSet<int>(_reserves);
        if(m.boxesOBJ!=null)foreach(Transform obj in m.boxesOBJ.transform)
        {
            var box=obj.GetComponent<BoxData>();
            if(box!=null && box.numberOfProducts>0 && box.productID>=0)delivered.Add(box.productID);
        }
        foreach(Transform obj in m.shelvesOBJ.transform)
        {
            var rack=obj.GetComponent<Data_Container>();var a=rack?.productInfoArray;
            if(a==null || !obj.gameObject.activeInHierarchy)continue;
            for(int i=0;i+1<a.Length;i+=2)
            {
                int id=a[i];if(id<0 || a[i+1]<0)continue;
                nowListed.Add(id);
                if(!_surveyed || !initialized || _listed.Contains(id) || a[i+1]!=0 ||
                    _displays.Any(x=>x.Rack==rack && x.Pair==i))continue;
                // An explicit new label is a destination. Never infer a destination from an empty rack.
                Remember(rack,i,id,null,false);
            }
        }
        var factory=ManufacturingBase.Instance;
        var recipes=factory?.unlockedBaseProducts;
        var crafted=new List<int>();
        _craftDemand=0;
        if(recipes!=null && m.manufacturingShelvesOBJ!=null && m.manufacturingStorageShelvesOBJ!=null)
        {
            for(int i=0;i<recipes.Length && i<100000;i++)if(recipes[i])crafted.Add(Crafted+i);
            var stock=new HashSet<(int,string)>();
            foreach(Transform node in m.manufacturingStorageShelvesOBJ.transform)
            {
                var rack=node.GetComponent<ManufacturingContainer>();var a=rack?.productInfoArray;
                if(a==null)continue;
                for(int i=0;i+1<a.Length;i+=2)if(a[i]>=0 && a[i]<recipes.Length && a[i+1]>0)
                {
                    delivered.Add(Crafted+a[i]);
                    if(i/2<(rack.combinableInfoArray?.Length??0))
                    {
                        var key=RepairPolicies.NormalizeRecipe(rack.combinableInfoArray[i/2]);
                        if(key!=null)stock.Add((a[i],key));
                    }
                }
            }
            if(m.manufacturingBoxesOBJ!=null)foreach(Transform node in m.manufacturingBoxesOBJ.transform)
            {
                var box=node.GetComponent<ManufacturingBoxData>();
                if(box!=null && box.numberOfProducts>0 && box.manufacturedProductIndex>=0 &&
                    box.manufacturedProductIndex<recipes.Length)delivered.Add(Crafted+box.manufacturedProductIndex);
            }
            foreach(Transform node in m.manufacturingShelvesOBJ.transform)
            {
                var rack=node.GetComponent<ManufacturingContainer>();var a=rack?.productInfoArray;
                if(a==null || !node.gameObject.activeInHierarchy)continue;
                for(int i=0;i+1<a.Length;i+=2)if(a[i]>=0 && a[i]<recipes.Length && a[i+1]>=0)
                {
                    nowListed.Add(Crafted+a[i]);
                    if(a[i+1]==0 && !ProtectCraft(rack) && i/2<(rack.combinableInfoArray?.Length??0) &&
                       stock.Contains((a[i],RepairPolicies.NormalizeRecipe(rack.combinableInfoArray[i/2]))))_craftDemand++;
                }
            }
        }
        _listed.Clear();_listed.UnionWith(nowListed);
        var unlocked=list.availableProducts.Where(id=>id>=0 && id<list.productsData.Length && list.productsData[id]!=null);
        if(b.Survey(unlocked.Concat(crafted),nowListed,delivered))Changed();
        var candidates=b.Pending.Where(delivered.Contains).OrderBy(id=>id).ToArray();
        _newNotice|=_surveyed && candidates.Any(id=>!_arrivals.Contains(id));
        _arrivals.Clear();_arrivals.UnionWith(candidates);_surveyed=true;
        _pendingText=candidates.Length==0?"":ModText.Format("已到貨待你首擺 {0} 款：{1}",candidates.Length,
            string.Join("、",candidates.Take(4).Select(x=>x>=Crafted?ProductionAutomation.ManufacturingName(x-Crafted):CompanionWorkWorld.ProductName(x))));
        if(candidates.Length==0)_newNotice=false;
    }
    private bool PersonalZone(int id)
    {
        var book=_memory.Partner;
        if(book.HandsOn(id))return true;
        var zone=MarketCatalog.Find(id.ToString()).Zone.Code;
        return book.History.Count(d=>d.Personal.Any(x=>x<Crafted && MarketCatalog.Find(x.ToString()).Zone.Code==zone))>=2;
    }
    private void Remember(Data_Container rack,int pair,int id,GameObject carton,bool manual)
    {
        var job=_displays.Find(x=>x.Rack==rack && x.Pair==pair);
        if(job!=null && job.Id!=id){_displays.Remove(job);job=null;}
        if(job==null)
        {
            if(_displays.Count>=32)_displays.RemoveAt(0);
            _displays.Add(job=new Display{Rack=rack,Pair=pair,Id=id,Personal=PersonalZone(id)});
        }
        job.At=Time.time;job.Carton=carton;
        if(manual)job.Placements++;else job.NewLabel=true;
        job.Next=job.At;
    }
    internal void PlacedByHost(Data_Container rack,int pair,int id,PlayerNetwork player)
    {
        if(TodayPartner()==null || !StaffWorld.Authorized || rack.transform.parent!=NPC_Manager.Instance.shelvesOBJ?.transform)return;
        var book=_memory.Partner;
        bool first=!_listed.Contains(id) || book.Pending.Contains(id) || _displays.Any(x=>x.Id==id && x.NewLabel);
        _arrivals.Remove(id);
        if(!_displays.Any(x=>x.Id==id && x.Placements>0))book.Display(id,first);
        _listed.Add(id);Remember(rack,pair,id,player.instantiatedOBJ,true);
        _surveyAt=Math.Min(_surveyAt,Time.time+1);_displaying=true;Changed();
    }
    internal bool ProtectCraft(ManufacturingContainer rack)=>Time.time<_craftUntil && _craftRack!=null && _craftRack==rack;
    internal void PlacedCraft(ManufacturingContainer rack,int id)
    {
        if(TodayPartner()==null || !StaffWorld.Authorized || rack.transform.parent!=NPC_Manager.Instance.manufacturingShelvesOBJ?.transform)return;
        int key=Crafted+id;
        _memory.Partner.Display(key,!_listed.Contains(key));
        _listed.Add(key);_craftRack=rack;_craftUntil=Time.time+(_memory.Partner.HandsOn(key)?28:10);
        _surveyAt=Math.Min(_surveyAt,Time.time+1);Changed();
    }
    internal bool LeaveSpace(Data_Container rack,int pair)
    {
        if(_displays.Count==0 || rack==null)return false;
        foreach(var job in _displays)
            if(job.Rack==rack && Ready(rack.productInfoArray,job.Pair,job.Id) &&
                ((job.Pair==pair && Time.time-job.At<(job.Personal?28:10)) ||
                 job.Placements>0 && Time.time-job.At<6 || job==_prepared))return true;
        return false;
    }
    private bool CanAssist(bool yield=false)=>!_plan.Owns && !_assistantMode && !AutoResearch && !AreaActive &&
        !_riceBreak.Active && !_avatar.ReactingToVisit && !SettingsPanelUI.QuickOpen && !SettingsPanelUI.PanelOpen &&
        !SettingsPanelUI.Typing && (yield || !WorkWorld.Remodel) && !_bound.employeeDismissed && _bound.equippedItem==0 &&
        WorkWorld.Safe && ReadyToHelp(_bound) && StaffWorld.Authorized;
    private void StartPartner(CompanionStep step)
    {
        _partnerStep=step;
        QueuePlan(new List<CompanionStep>{step},true);
        if(_plan.Requested!=step)_partnerStep=null;
    }
    private bool DisplayValid(Display j)=>j.Rack!=null && !j.Rack.isBroken && j.Rack.isServer && j.Rack.standSpot!=null &&
        j.Rack.transform.parent==NPC_Manager.Instance.shelvesOBJ?.transform && Ready(j.Rack.productInfoArray,j.Pair,j.Id);
    private void TickDisplays(PlayerNetwork host,float now)
    {
        if(_partnerStep!=null && _plan.Requested!=_partnerStep){_partnerStep=null;_prepared=null;}
        if(_prepared!=null)
        {
            var j=_prepared;
            if(!DisplayValid(j) || WorkWorld.Remodel || now-_preparedAt>100)
            { _plan.Cancel();_prepared=null;return; }
            if(WorkWorld.HasBox && (now-j.At>12 || (host.transform.position-j.Rack.transform.position).sqrMagnitude>25))
            {
                if(!WorkWorld.SendPrepared(j.Rack,j.Pair,j.Id))_plan.Cancel();
                _prepared=null;
            }
            return;
        }
        if(now<_nextDisplay)return;
        _nextDisplay=now+1;_displaying=false;
        for(int i=_displays.Count-1;i>=0;i--)
        {
            var j=_displays[i];float age=now-j.At;
            if(age>240 || !DisplayValid(j)){_displays.RemoveAt(i);continue;}
            bool near=(host.transform.position-j.Rack.transform.position).sqrMagnitude<16;
            bool same=host.equippedItem==1 && host.extraParameter1==j.Id && j.Carton!=null && j.Carton==host.instantiatedOBJ;
            if(near && j.Placements>0 && age<12)_displaying=true;
            if(now<j.Next || !StaffWorld.Authorized || WorkWorld.Remodel || SettingsPanelUI.QuickOpen ||
                SettingsPanelUI.PanelOpen || SettingsPanelUI.Typing)continue;
            bool available=CanAssist();
            if(available && age>=3 && age<20 && Empty(j.Id,host.extraParameter1,host.equippedItem,host.extraParameter2,same,near))
            {
                j.Carton=null;
                StartPartner(new CompanionOrder{From="carton",To="recycle",Product=j.Id,InHand=host.instantiatedOBJ,Due=now+15}.Step());
                return;
            }
            int count=j.Rack.productInfoArray[j.Pair+1];
            int cap=NPC_Manager.Instance.GetMaxProductsPerRow(j.Rack.transform.GetSiblingIndex(),j.Id);
            if(cap<=count){if(age>20)_displays.RemoveAt(i);continue;}
            if(!_reserves.Contains(j.Id)){j.Next=now+8;continue;}
            bool prepare=available && age<8 && !j.Staged && Prepare(j.Placements,cap,count,host.extraParameter2,near,same);
            if(!prepare && (LeaveSpace(j.Rack,j.Pair) || near && same && host.extraParameter2>0 && age<45))continue;
            j.Next=now+12;
            RestockAssignments.Collect(NPC_Manager.Instance,_bound.gameObject,false,out var busy,out _);
            if(busy.Contains(j.Rack.transform.GetSiblingIndex()))continue;
            if(prepare)
            {
                j.Staged=true;
                StartPartner(new CompanionStep{Kind="carry",Product=j.Id});
                if(_partnerStep!=null){_prepared=j;_preparedAt=now;}
            }
            else
            {
                var id=WorkWorld.ShelfId(j.Rack);if(id==null)continue;
                var step=new CompanionStep{Kind="restock",Shelf=id,RowPair=j.Pair,Product=j.Id,OneDelivery=true};
                if(available){j.Next=now+35;StartPartner(step);}
                else if(now>=_nextDelegate && AssistantStaff.Count==0 && SupportTotal<CompanionDispatchPolicy.Limit)
                {
                    _nextDelegate=now+12;
                    AssistantStaff.Dispatch(WorkWorld,step,this,true);
                }
            }
            return;
        }
    }
}

internal sealed partial class CompanionWorkWorld
{
    internal bool Remodel;
    internal void ClearPreparedRow(){if(_carry!=null && _carry.ShelfId==null)_carry.RequiredPair=null;}
    internal bool SendPrepared(Data_Container rack,int pair,int id)
    {
        if(!HasBox || _carry.Product!=id || !Ready(rack.productInfoArray,pair,id))return false;
        _carry.RequiredPair=pair;
        _carry.Place(_employee,rack,Id(rack));
        return _carry.ShelfId!=null;
    }
    private CompanionProgress TakeCarton(out ModText.Message detail)
    {
        var p=Player;var job=_order;
        detail="空箱已變動，保留你手上的物品。";
        if(p==null || !p.isLocalPlayer || !p.isServer || _employee.equippedItem!=0 || Time.time>job.Due ||
            !Empty(job.Product,p.extraParameter1,p.equippedItem,p.extraParameter2,
                job.InHand!=null && job.InHand==p.instantiatedOBJ,true))return CompanionProgress.Failed;
        if(!Reach(p.transform.position,out bool blocked,true))return blocked?CompanionProgress.Failed:CompanionProgress.Running;
        try{p.NetworkequippedItem=0;}
        finally
        {
            if(p.equippedItem==0)
            {
                p.extraParameter1=p.extraParameter2=-1;
                EquipOrder(job.Product,0);
            }
        }
        if(p.equippedItem!=0)return CompanionProgress.Failed;
        detail="已接過空箱，交回原版回收流程。";
        return CompanionProgress.Complete;
    }
}

[HarmonyPatch(typeof(ManufacturingContainer),"AddItemToRow")]
internal static class CompanionCraftDisplay
{
    private static void Prefix(ManufacturingContainer __instance,int __0,out (int units,int count) __state)
    {
        __state=default;
        if(!BetterSupermarketPlugin.EnablePlugin || !BetterSupermarketPlugin.IsHost || !__instance.isServer)return;
        var p=CompanionWorkWorld.Player;var rows=__instance.productInfoArray;
        if(p!=null && p.isServer && p.isLocalPlayer && p.equippedItem==16 && rows!=null && __0>=0 && __0<rows.Length/2)
            __state=(p.extraParameter2,Math.Max(0,rows[__0*2+1]));
    }
    private static void Postfix(ManufacturingContainer __instance,int __0,int __1,(int units,int count) __state)
    {
        if(__state.units<=0)return;
        var player=CompanionWorkWorld.Player;
        if(player==null || !Placed(__instance.productInfoArray,__0*2,__1,__state.count,__state.units,player.extraParameter2))return;
        try{BetterSupermarketPlugin.Instance?.Companion?.PlacedCraft(__instance,__1);}
        catch(Exception e){BetterSupermarketPlugin.Log.LogWarning("Craft observation: "+e.Message);}
    }
}

[HarmonyPatch(typeof(Data_Container),"AddItemToRow")]
internal static class CompanionFirstDisplay
{
    private struct Before { internal int Count,Units; internal PlayerNetwork Host; }
    private static void Prefix(Data_Container __instance,int __0,int __1,out Before __state)
    {
        __state=default;
        if(!BetterSupermarketPlugin.EnablePlugin || !BetterSupermarketPlugin.IsHost || !__instance.isServer)return;
        var p=CompanionWorkWorld.Player;var rows=__instance.productInfoArray;
        if(p==null || !p.isLocalPlayer || !p.isServer || p.equippedItem!=1 || p.extraParameter1!=__1 ||
            rows==null || __0<0 || __0>=rows.Length/2)return;
        __state=new Before{Host=p,Count=Math.Max(0,rows[__0*2+1]),Units=p.extraParameter2};
    }
    private static void Postfix(Data_Container __instance,int __0,int __1,Before __state)
    {
        var p=__state.Host;
        if(p==null || !Placed(__instance.productInfoArray,__0*2,__1,__state.Count,__state.Units,p.extraParameter2))return;
        try{BetterSupermarketPlugin.Instance?.Companion?.PlacedByHost(__instance,__0*2,__1,p);}
        catch(Exception e){BetterSupermarketPlugin.Log.LogWarning("Display observation: "+e.Message);}
    }
}
