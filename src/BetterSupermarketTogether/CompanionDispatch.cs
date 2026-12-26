using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    // Read counters directly. Building a full shop/Harness snapshot here would also
    // serialize every shelf label every five seconds.
    internal Demand DispatchDemand()
    {
        var m=Manager;
        var d=new Demand();
        foreach(var obj in m.employeesArray)
        {
            var e=obj!=null?obj.GetComponent<NPC_Info>():null;
            if(e!=null && e.isEmployee && !e.employeeDismissed && e.taskPriority>=0 && e.taskPriority<8)d.Staff[e.taskPriority]++;
        }
        if(m.checkoutOBJ!=null)foreach(Transform child in m.checkoutOBJ.transform)
        {
            var till=child.GetComponent<Data_Container>();
            if(till==null || till.isBroken || till.isCheckoutClosed)continue;
            if(!till.isOccupiedByNPCCashier)d.FreeTills++;
            if(till.checkoutQueue!=null)d.Customers+=till.checkoutQueue.Count(x=>x);
        }
        d.Broken=m.brokenFurnitureList?.Count(x=>x!=null)??0;
        var online=OrderPackaging.Instance;
        if(online!=null && online.isOrderDepartmentActivated)
            d.Parcels=online.ordersData?.Count(x=>!string.IsNullOrEmpty(x))??0;
        if(m.boxesOBJ!=null)foreach(Transform child in m.boxesOBJ.transform)
        {
            var box=child.GetComponent<BoxData>();
            if(box!=null && box.isServer && box.productID>=0 && box.numberOfProducts>0)d.Boxes++;
        }
        // Count work an extra person can take, not every recipe queued behind a busy machine.
        if(m.manufacturingProducersList!=null)foreach(var obj in m.manufacturingProducersList)
        {
            var table=obj!=null?obj.GetComponent<ManufacturingProduction>():null;
            if(table!=null && table.isServer && table.productQueue?.Count>0 &&
                !table.assignedToEmployee && !ProductionLifecycle.ReadyOrProducing(table) &&
                !ProductionLifecycle.AutoClaimed(table))d.ProductionJobs++;
        }
        if(m.manufacturingBoxesOBJ!=null)foreach(Transform child in m.manufacturingBoxesOBJ.transform)
        {
            var box=child.GetComponent<ManufacturingBoxData>();
            if(box!=null && box.numberOfProducts>0)d.ProductionJobs++;
        }
        if(m.storageOBJ==null || Shelves==null)return d;
        var supply=new HashSet<int>();
        foreach(Transform child in m.storageOBJ.transform)
        {
            var rack=child.GetComponent<Data_Container>();
            if(rack==null || rack.isBroken || !rack.isServer || rack.standSpot==null)continue;
            var a=rack.productInfoArray;
            if(a==null || a.Length%2!=0)continue;
            for(int i=0;i<a.Length;i+=2)if(a[i]>=0 && a[i+1]>0)supply.Add(a[i]);
        }
        foreach(Transform child in Shelves)
        {
            var rack=child.GetComponent<Data_Container>();
            if(rack==null || rack.isBroken || !rack.isServer || rack.standSpot==null)continue;
            var a=rack.productInfoArray;
            if(a==null || a.Length%2!=0)continue;
            for(int i=0;i<a.Length;i+=2)
                if(a[i+1]==0 && supply.Contains(a[i]))
                {
                    d.EmptyRows++;
                    if(d.EmptyProducts.Count<128)d.EmptyProducts.Add(a[i]);
                }
        }
        return d;
    }
}

internal sealed partial class DeepSeekCompanion
{
    private readonly CompanionDispatchPolicy _dispatch=new();
    private int _dispatchDay=-1,_dispatchPaused=-1;
    private float _dispatchAt,_dispatchChatAt,_nextGrowthSave;
    internal string GrowthSummary
    {
        get
        {
            var g=_memory?.Growth;
            if(g==null)return "";
            string skill=g.Level==3?"熟悉常缺商品與常搬貨箱":g.Level==2?"已學會尖峰支援與貨箱指路，滿 7 天熟悉商品":"滿 3 天學會尖峰支援與貨箱指路";
            var summary=ModText.Format("一起工作 {0} 天 · Lv.{1} · {2}",g.Days,g.Level,ModText.Get(skill));
            if(g.Level<2 || g.Today==null)return summary;
            var peaks=new List<string>(3);
            for(int h=0;h<23 && peaks.Count<3;h++)
            {
                foreach(int role in Priorities)
                {
                    if(peaks.Count==3)break;
                    if(g.Peak(role,h))peaks.Add(ModText.Get(CompanionProtocol.RoleLabels[role])+" "+h.ToString("00")+":00");
                }
            }
            return peaks.Count==0?summary:summary+"\n"+ModText.Format("近期常忙的時段：{0}",string.Join(" · ",peaks));
        }
    }
    private ModText.Message _dispatchLast;
    internal bool DispatchEnabled=>_memory?.AutoDispatch==true;
    internal bool DispatchPaused=>GameData.Instance!=null && _dispatchPaused==GameData.Instance.gameDay;
    private CompanionStep SupportStep=>_plan.Automatic && !_plan.HandingOff && _plan.Active?.Support==true?_plan.Active:null;
    private int SupportTotal=>StaffWorld.Queue.SupportCount+(SupportStep==null?0:1);
    internal string DispatchLabel=>ModText.Get(!DispatchEnabled?"自主調度：關":DispatchPaused?"自主調度：暫停":"自主調度：開");
    private string DispatchSummary=>DispatchLabel+(DispatchEnabled && !Behavior.Help?" · "+ModText.Get("主動幫忙已關閉"):"")+" · "+ModText.Format("支援中 {0} 人",SupportTotal)+
        (_dispatchLast==null?"":"\n"+ModText.Format("上次調度：{0}",_dispatchLast));

    internal int[] RolesForSave(NPC_Manager manager,int[] roles)
    {
        var own=WorkWorld.SavedOriginal;
        if(roles==null || manager!=NPC_Manager.Instance || (!own.HasValue && StaffWorld.Queue.SupportCount==0))return roles;
        var copy=(int[])roles.Clone();
        int i=BoundIndex;
        if(own.HasValue && _bound!=null && !_bound.employeeDismissed && i>=0 && i<copy.Length &&
            manager.employeesArray!=null && i<manager.employeesArray.Length && manager.employeesArray[i]==_bound.gameObject &&
            _bound.taskPriority==copy[i])copy[i]=own.Value;
        StaffWorld.RestoreSupportSnapshot(copy);
        return copy;
    }
    private bool CanChangeDispatchBinding()
    {
        if(!WorkWorld.SupportOriginal.HasValue && StaffWorld.Queue.SupportCount==0)return true;
        RecallDispatch();
        _dispatchAt=Time.time+15;
        _status="請等支援人員安全回任後，再變更綁定。";
        return false;
    }
    internal void ToggleDispatch()=>SetDispatch(!DispatchEnabled || DispatchPaused);
    private ModText.Message SetDispatch(bool enabled)
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return "員工目前不可用。";
        _memory.AutoDispatch=enabled;
        _dispatchPaused=-1;
        if(!enabled){RecallDispatch();_memory.Growth.ForgetSample();_dispatch.ForgetPressure();}
        _dispatchAt=0;
        Persist();
        _nextHarnessState=0;
        _status=enabled && !Behavior.Help?"自主調度已設定，請先開啟主動幫忙。":enabled?"已開啟本店自主調度，營業時會安排短期支援。":"已關閉本店自主調度，支援人員會在安全交接後回任。";
        return _status;
    }
    internal void PauseDispatch()
    {
        if(GameData.Instance!=null && DispatchEnabled)_dispatchPaused=GameData.Instance.gameDay;
        _memory?.Growth.ForgetSample();_dispatch.ForgetPressure();
        RecallDispatch();
    }
    private void RecallDispatch()
    {
        if(SupportStep!=null)_plan.Cancel();
        StaffWorld.Queue.RecallSupport();
    }
    private void ResetDispatch()
    {
        _nextGrowthSave=0;
        _dispatch.Reset();_dispatchPaused=_dispatchDay=-1;_dispatchLast=null;_dispatchAt=_dispatchChatAt=0;
    }
    private void ProtectManual(int index)
    {
        if(index<0 || WorkWorld.ChangingNativeRole || StaffWorld.ChangingNativeRole || AssistantStaff.ChangingRole)return;
        _dispatch.Protect(index,double.PositiveInfinity);
    }

    internal Action<Demand> AdaptPressure;
    private void TickDispatch()
    {
        var game=GameData.Instance;
        if(_dispatchDay!=game.gameDay)
        {
            ResetCare();
            _dispatch.Reset();_dispatchDay=game.gameDay;_dispatchLast=null;_dispatchAt=_dispatchChatAt=0;
            RecallDispatch();
        }
        var m=NPC_Manager.Instance;
        bool open=StaffWorld.Authorized && game.isSupermarketOpen && game.timeOfDay>=0 && game.timeOfDay<22.5f &&
            _bound!=null && !_bound.employeeDismissed;
        var growth=_memory?.Growth;
        if(growth!=null && BetterSupermarketPlugin.IsHost)
        {
            bool earned=growth.Attend(game.gameDay,Time.time,open);
            if(earned || growth.Dirty && Time.time>=_nextGrowthSave)
            {
                Persist();_nextGrowthSave=Time.time+60;_nextHarnessState=0;
            }
        }
        if(!DispatchEnabled || DispatchPaused || !open)
        { if(SupportTotal>0)RecallDispatch();return; }
        float now=Time.time;
        if(now<_dispatchAt)return;
        _dispatchAt=now+5;
        try
        {
            if(!Behavior.Help){RecallDispatch();growth?.ForgetSample();_dispatch.ForgetPressure();return;}
            if(m.employeesArray==null || m.priorityArray==null || m.priorityArray.Length>m.employeesArray.Length ||
                BoundIndex<0 || BoundIndex>=m.priorityArray.Length || m.employeesArray[BoundIndex]!=_bound.gameObject)return;
            StaffWorld.Prune();
            var demand=WorkWorld.DispatchDemand();
            int hour=(int)game.timeOfDay;
            growth?.Learn(demand,hour);
            growth?.Anticipate(demand,hour);
            AdaptPressure?.Invoke(demand);
            CompanionInitiativePolicy.Adapt(demand,MindFocus);
            _dispatch.Observe(demand);
            StaffWorld.Queue.RecallSupport(_dispatch);
            if(SupportStep is CompanionStep own && _dispatch.Relieved(Array.IndexOf(CompanionProtocol.Roles,own.Role)))_plan.Cancel();
            if(SettingsPanelUI.PanelOpen || SettingsPanelUI.QuickOpen || SettingsPanelUI.Typing ||
                SupportTotal>=Limit || _plan.HandingOff || _avatar.ReactingToVisit)return;
            foreach(int role in CompanionInitiativePolicy.Prefer(PartnerActive?_memory.Partner.Rank(Priorities):Priorities,MindFocus))
            {
                if(!_dispatch.Due(role,now) || StaffWorld.Queue.Supporting(role) || SupportStep?.Role==CompanionProtocol.Roles[role])continue;
                if(TryDispatch(m,demand,role,now))break;
            }
        }
        catch(Exception ex)
        {
            _dispatchAt=now+30;
            BetterSupermarketPlugin.Log.LogWarning("Companion relief: "+ex.Message);
        }
    }

    private bool TryDispatch(NPC_Manager m,Demand demand,int role,float now)
    {
        int chosen=-1,score=-1;
        string id=null;
        for(int i=0;i<m.priorityArray.Length;i++)
        {
            if(!_dispatch.Available(i,now))continue;
            var obj=m.employeesArray[i];
            var e=obj!=null?obj.GetComponent<NPC_Info>():null;
            if(e==null || !e.isEmployee || e.employeeDismissed || e.equippedItem!=0 || e.taskPriority==role ||
                e.taskPriority!=m.priorityArray[i] || AssistantStaff.World(e)!=null)continue;
            if(!demand.CanLend(e.taskPriority) && !(e==_bound && PartnerActive &&
                CompanionDutyPolicy.CanBorrowSelf(demand,e.taskPriority,role)))continue;
            bool self=e==_bound;
            if(self && (_plan.Owns || _assistantMode || _riceBreak.Active || AutoResearch || AreaActive ||
                _mood.Energy<40 || !WorkWorld.Safe || _avatar.ReactingToVisit))continue;
            if(!ReadyToHelp(e))continue;
            int rank=Rank(self,e.taskPriority,role switch
            {
                Checkout=>e.cashierLevel,Repair=>e.technicianLevel,Orders=>e.orderingLevel,
                Production=>e.manufacturingLevel,Stock=>e.restockerLevel,Storage=>e.storageLevel,_=>0
            });
            if(rank<=score)continue;
            string candidate=self?null:StaffWorld.SupportId(i,e);
            if(!self && candidate==null)continue;
            chosen=i;score=rank;id=candidate;
        }
        if(chosen<0)return false;
        if(id==null)
        {
            var step=new CompanionStep{Kind="work",Role=CompanionProtocol.Roles[role],Completion="duration",Seconds=Seconds,Support=true};
            QueuePlan(new List<CompanionStep>{step},true);
            if(SupportStep!=step)return false;
        }
        else if(!StaffWorld.Queue.TrySupport(id,role,now,StaffWorld))return false;
        _dispatch.Assigned(role,chosen,now);
        var reason=role switch
        {
            Checkout=>new ModText.Message("有 {0} 人排隊",demand.Customers),
            Repair=>new ModText.Message("有 {0} 件設備待修",demand.Broken),
            Orders=>new ModText.Message("有 {0} 張網購訂單",demand.Parcels),
            Production=>new ModText.Message("生產部有 {0} 項工作待接手",demand.ProductionJobs),
            Stock=>new ModText.Message("有 {0} 列售罄，倉庫有貨",demand.EmptyRows),
            _=>new ModText.Message("地上有 {0} 箱貨",demand.Boxes)
        };
        if(MindFocus==null && !demand.Normal(role) && demand.Early(role) && !PartnerBusy && !demand.UnattendedTill && !demand.UnattendedBoxes && !(role==Checkout && demand.CoverTill))
            reason=new ModText.Message("這個時段常忙，{0}",reason);
        var task=new ModText.Message(CompanionProtocol.RoleLabels[role]);
        _dispatchLast=id==null?new ModText.Message("{0}，我先去支援{1}。",reason,task):
            new ModText.Message("{0}，我請 {1} 號同事去支援{2}。",reason,chosen+1,task);
        _nextHarnessState=0;
        if((!PartnerActive || !_memory.Partner.Quiet && _memory.CareHints && _memory.Partner.Current?.Quiet!=true && !PartnerBusy) && now>=_dispatchChatAt && MaySpeak() && _presence.IdleFor(Time.unscaledTime)<CompanionPresencePolicy.AwaySeconds)
        {
            SayLocal(_dispatchLast);
            _dispatchChatAt=now+Math.Max(120,3600f/_remarksPerHour.Value);
        }
        return true;
    }

    private bool MaySpeak()=>GameChatEnabled && _remarkGate.Ready(Time.unscaledTime,_remarksPerHour.Value);
    private void SayLocal(ModText.Message message)
    {
        CompanionGameChat.Notice(SpeakerName,message.ToString());
        _remarkGate.Used(Time.unscaledTime);
    }

    private static bool ReadyToHelp(NPC_Info e)
    {
        if(e.taskPriority!=CompanionDispatchPolicy.Security && e.taskPriority!=Production)return CompanionLife.Idle(e);
        if(e.chasingThief || e.currentChasedThiefOBJ!=null || CompanionLife.Moving(e))return false;
        if(e.taskPriority==Production && ProductionLifecycle.AssignedTable(e)!=null)return false;
        // Security 2 chases a thief, 4 picks up dropped goods. Neither can be borrowed.
        if(e.state==-1)return e.playingCoroutine && RestockAssignments.TryGetWaitTarget(e,out int target) && target==0;
        return !e.playingCoroutine && (e.state==0 || e.taskPriority==CompanionDispatchPolicy.Security && e.state==1);
    }
}
