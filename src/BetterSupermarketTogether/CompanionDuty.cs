using System;
using System.Collections.Generic;
using UnityEngine;
using static BetterSupermarketTogether.CompanionDutyPolicy;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

internal sealed class CompanionDuty
{
    internal Job Kind;
    internal int Key;
    internal CompanionStep Step;
    internal Data_Container Rack;
    internal int Pair,Product,Before;
    internal float Started;
    internal ModText.Message Description=>Kind switch
    {
        Job.Repair=>new ModText.Message("巡店維修"),
        Job.Clean=>new ModText.Message("清理地面垃圾"),
        Job.Patrol=>new ModText.Message("巡查貨架 {0}",Step.Shelf),
        _=>new ModText.Message(Kind==Job.Empty?"補回售罄商品：{0}":"提前補貨：{0}",CompanionWorkWorld.ProductName(Product))
    };
}

internal sealed partial class DeepSeekCompanion
{
    private readonly CompanionDutyPolicy _dutyPolicy=new();
    private CompanionDuty _duty;
    private Demand _pressure;
    private float _pressureAt,_dutyRetry;
    private ModText.Message _lastDuty;
    private bool _urgent;
    private void ResetDuty()
    {
        if(_duty!=null && _plan.Automatic && _plan.Requested==_duty.Step && !_plan.HandingOff)_plan.Cancel();
        _duty=null;_pressure=null;_urgent=false;_dutyPolicy.Reset();_lastDuty=null;_dutyRetry=0;
    }
    private void ObservePressure(Demand demand)
    {
        Cover(demand);
        _pressure=demand;_pressureAt=Time.time;
        _urgent=demand.Needs(Checkout) || demand.Needs(Repair) || demand.Needs(Orders);
        if(!_urgent || SupportTotal>0)return;
        // Routine visits may yield. Never override a player plan, take a box away or interrupt a service call.
        if(_plan.Automatic && !_plan.HandingOff && (_companyPlan && _plan.Active?.Company==true ||
            _duty!=null && _plan.Requested==_duty.Step && CanYield(_duty.Kind,_bound.equippedItem==0,_plan.HandingOff,_urgent)))
        {
            _companyPlan=false;_plan.Cancel();
        }
    }
    private void ReliefObserved(int role)
    {
        if(!PartnerActive || role<1 || role>7)return;
        var d=_memory.Partner.Current;
        if(d==null || d.Day!=GameData.Instance.gameDay)return;
        CompanionPartnerPolicy.Plus(ref d.Relief);
        _lastDuty=new ModText.Message("支援已有工作進度：{0}",new ModText.Message(CompanionProtocol.RoleLabels[role]));
        Changed();
    }
    private void FinishDuty(Outcome result)
    {
        var task=_duty;_duty=null;
        _dutyPolicy.End(task.Kind,task.Key,result,Time.time);
        var d=_memory.Partner.Current;
        if(d==null || result==Outcome.Interrupted)return;
        if(result==Outcome.Verified)
        {
            if(task.Kind==Job.Patrol)CompanionPartnerPolicy.Plus(ref d.Visits);
            else CompanionPartnerPolicy.Plus(ref d.Handled);
        }
        _lastDuty=new ModText.Message(result==Outcome.Verified?"已核對：{0}":
            result==Outcome.Changed?"現場已改變，重新檢查：{0}":"稍後再檢查：{0}",task.Description);
        Changed();
    }
    private void CheckDutyResult()
    {
        try { ReadDutyResult(); }
        catch(Exception ex)
        {
            if(_duty!=null)FinishDuty(Outcome.Changed);
            BetterSupermarketPlugin.Log.LogWarning("Independent shift result: "+ex.Message);
        }
    }
    private void ReadDutyResult()
    {
        if(_duty==null)return;
        if(!_plan.Automatic || _plan.Requested!=_duty.Step){FinishDuty(Outcome.Interrupted);return;}
        if(_plan.Phase==CompanionPlanPhase.Failed){FinishDuty(Outcome.Failed);return;}
        if(_plan.Phase==CompanionPlanPhase.Completed)
            FinishDuty(WorkWorld.DutyVerified(_duty)?Outcome.Verified:Outcome.Changed);
    }
    private string DutySummary
    {
        get
        {
            var d=_memory.Partner.Current;
            string summary=ModText.Format("自主值班 · 巡查 {0} 次 · 處理 {1} 件 · 支援有進度 {2} 次",d?.Visits??0,d?.Handled??0,d?.Relief??0);
            var note=_duty?.Description??_lastDuty;
            return note==null?summary:summary+"\n"+note.ToString();
        }
    }
    private void TickDuty()
    {
        float now=Time.time;
        if(now<_dutyRetry)return;
        try
        {
            if(!PartnerActive || !StaffWorld.Authorized || _memory.Partner.Current?.Day!=GameData.Instance.gameDay)
            {if(_duty!=null)ResetDuty();return;}
            var game=GameData.Instance;
            var period=AfterClosing?Period.Closing:game.isSupermarketOpen?Period.Trading:Period.Preparing;
            _dutyPolicy.Begin(game.gameDay,period,now);
            if(period!=Period.Trading){_pressure=null;_urgent=false;}
            CheckDutyResult();
            if(_duty!=null)
            {
                if(now-_duty.Started>100 && !_plan.HandingOff)
                {FinishDuty(Outcome.Failed);_plan.Cancel();}
                return;
            }
            if(_plan.Owns || _assistantMode || _bound.equippedItem!=0 || _riceBreak.Active || AreaActive ||
                AutoResearch || _avatar.ReactingToVisit || _mood.Energy<35 || !_dispatch.Available(BoundIndex,now) ||
                WorkWorld.Remodel || _displaying || now<_craftUntil || now<_demolitionUntil)return;
            if(period==Period.Trading && (_pressure==null || now-_pressureAt>10 ||
                _urgent && SupportTotal==0 || ProtectRole(_pressure,_bound.taskPriority) && _bound.taskPriority!=Stock))return;
            if(!_dutyPolicy.Due(now,!SettingsPanelUI.QuickOpen && !SettingsPanelUI.PanelOpen && !SettingsPanelUI.Typing) || !CanAssist())return;
            var task=WorkWorld.InspectAisles(_dutyPolicy,_memory.Growth,period,now,MindFocus);
            if(task==null || period==Period.Trading && _urgent && task.Kind==Job.Patrol)return;
            _duty=task;task.Started=now;_dutyPolicy.Started(task.Kind,now);
            QueuePlan(new List<CompanionStep>{task.Step},true);
            if(_plan.Phase==CompanionPlanPhase.Failed || _plan.Requested!=task.Step)
                FinishDuty(Outcome.Failed);
            else CheckDutyResult();
            _nextHarnessState=0;
        }
        catch(Exception ex)
        {
            ResetDuty();_dutyRetry=now+45;
            BetterSupermarketPlugin.Log.LogWarning("Independent shift: "+ex.Message);
        }
    }
}
