using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static BetterSupermarketTogether.CompanionPartnerPolicy;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private readonly Dictionary<int,Retry> _retries=new();
    internal void WatchRecovery(NPC_Info e)
    {
        if(e==null || !PartnerActive || e.taskPriority<1 || e.taskPriority>7 || e.employeeDismissed)return;
        int key=e.GetInstanceID();
        if(!_retries.TryGetValue(key,out var tracker))
        {
            if(_retries.Count>=128)_retries.Clear();
            _retries[key]=tracker=new Retry();
        }
        if(tracker.Failed(e.taskPriority,CompanionTrainingSession.Raw(e,e.taskPriority-1),Time.time))
            PartnerBlocked(CompanionProtocol.Limit(e.NPCName??"",60),e.taskPriority);
    }
    private bool PartnerActive=>_memory?.PartnerEnabled==true && DispatchEnabled && !DispatchPaused &&
        BetterSupermarketPlugin.EnablePlugin && BetterSupermarketPlugin.IsHost && _bound!=null &&
        !_bound.employeeDismissed && GameData.Instance!=null && NPC_Manager.Instance!=null && !NPC_Manager.Instance.employeesOnRiot && Behavior.Help;
    private bool PartnerBusy=>_memory?.PartnerEnabled==true && DispatchEnabled && !DispatchPaused &&
        (Time.time<_craftUntil || WorkWorld.Remodel || _desk!=null && _desk.activeInHierarchy ||
         _till!=null && Time.time-_scanAt<10 || _displaying || Time.time<_directingUntil);
    private GameObject _desk,_builder;
    private Data_Container _till;
    private float _scanAt,_firstScan,_directingUntil,_partnerSave,_surveyAt,_noteAt,_attentionAt,_briefAt;
    private int _partnerDay=-1,_manualRole;
    private long _baselineWork;
    private bool _partnerDirty,_approached;
    private float _retryPartner,_yieldAt,_demolitionUntil;
    private string _forecast="",_morning="",_issue="";
    private ModText.Message _unresolved;
    private CompanionStep _manualWatch;
    private Shift TodayPartner()
    {
        if(!PartnerActive)return null;
        var day=GameData.Instance.gameDay;
        if(_partnerDay!=day)
        {
            DiscardPartnerJobs();
            _partnerDay=day;_till=null;_surveyAt=_noteAt=_briefAt=0;_forecast=_morning=_issue="";
            _unresolved=null;_partnerDirty=true;
        }
        return _memory.Partner.Start(day);
    }
    private void Changed(){_partnerDirty=true;_nextHarnessState=0;}
    private void ConnectPartner()
    {
        StaffWorld.Queue.Requested=AssistantStaff.Requested=PartnerRequested;
        StaffWorld.Queue.Verified=AssistantStaff.Verified=PartnerVerified;
        StaffWorld.Queue.Blocked=AssistantStaff.Blocked=PartnerBlocked;
        AdaptPressure=d=>{
            if(!PartnerActive)return;
            AdjustOwnerPressure(d);
            ObservePressure(d);
        };
    }
    private void AdjustOwnerPressure(CompanionDispatchPolicy.Demand d)
    {
        if(_till!=null && Time.time-_scanAt<10)
        {
            if(!_till.isOccupiedByNPCCashier && !_till.isCheckoutClosed && !_till.isBroken)
                d.FreeTills=Math.Max(0,d.FreeTills-1);
            d.CoverTill=_scanAt-_firstScan>=25;
        }
        var b=_memory.Partner;int h=(int)GameData.Instance.timeOfDay;
        d.EarlyCheckout|=b.OftenAt(1,h);
        d.EarlyStock|=b.OftenAt(2,h);
        d.EarlyOrders|=b.OftenAt(6,h);
        if(_craftDemand>0)d.ProductionJobs+=_craftDemand;
        if(PartnerBusy)
        {
            d.EarlyOrders=true;d.EarlyStock=true;
            if(_till==null || Time.time-_scanAt>=10)d.EarlyCheckout=true;
        }
    }
    private void PartnerRequested(int role)
    {
        if(TodayPartner()==null)return;
        _initiative.Player(Time.unscaledTime);
        _memory.Partner.Requested(role,(int)GameData.Instance.timeOfDay);_directingUntil=Time.time+45;Changed();
    }
    private void PartnerVerified(int role)
    {
        var day=TodayPartner();if(day==null || role<1 || role>7)return;
        Plus(ref day.Progress);Changed();
    }
    private void PartnerBlocked(string who,int role)
    {
        var day=TodayPartner();if(day==null || role<0 || role>7)return;
        Plus(ref day.Blocked);
        _unresolved=new ModText.Message("未能確認 {0} 的{1}進度，請檢查職務和通道。",who,new ModText.Message(CompanionProtocol.RoleLabels[role]));
        _issue=_unresolved.ToString();Changed();
    }
    private void ManualBoxControl()
    {
        _prepared=null;_partnerStep=null;WorkWorld.ClearPreparedRow();
    }
    private void PlayerPlan(List<CompanionStep> steps)
    {
        _manualWatch=null;_prepared=null;
        foreach(var step in steps)
        {
            int role=step.Kind=="work"?Array.IndexOf(CompanionProtocol.Roles,step.Role):
                step.Kind=="restock"?2:step.Kind=="research"?7:step.Kind=="carry"?3:0;
            PartnerRequested(role);
        }
    }
    private void TrackPlayerWork()
    {
        var step=_plan.Active;
        if(_plan.Automatic || _plan.HandingOff || step==null || step.Kind!="work" && step.Kind!="restock"){_manualWatch=null;return;}
        if(_manualWatch!=step)
        {
            _manualWatch=step;_manualRole=step.Kind=="restock"?2:Array.IndexOf(CompanionProtocol.Roles,step.Role);
            _baselineWork=WorkWorld.InitialXp;
        }
        if(_manualRole>0 && CompanionTrainingSession.Raw(_bound,_manualRole-1)>_baselineWork)
        {PartnerVerified(_manualRole);_manualRole=0;}
    }
    private void PartnerResult()
    {
        if(!PartnerActive || _plan.Automatic)return;
        var s=_plan.Active;
        if(_plan.Phase==CompanionPlanPhase.Failed)
        {
            var day=TodayPartner();if(day==null)return;
            Plus(ref day.Blocked);_issue=_plan.Status.ToString();Changed();
        }
        else if(s!=null && (_manualWatch!=s || _manualRole>0) && (s.Kind=="work" || s.Kind=="restock"))
        {
            int role=s.Kind=="restock"?2:Array.IndexOf(CompanionProtocol.Roles,s.Role);
            if(role>0 && CompanionTrainingSession.Raw(_bound,role-1)>WorkWorld.InitialXp)PartnerVerified(role);
        }
    }
    private void PartnerReport()
    {
        var day=TodayPartner();if(day==null)return;
        Plus(ref day.Reports);_directingUntil=Time.time+45;Changed();
    }
    private void PartnerQuiet(bool quiet)
    {
        var day=TodayPartner();if(day==null)return;
        if(!quiet)foreach(var d in _memory.Partner.History)d.Quiet=false;
        day.Quiet=quiet;Changed();
    }
    internal string PartnerLabel=>ModText.Get(_memory?.PartnerEnabled==true?"店長協作：開":"店長協作：關");
    internal void TogglePartner()=>_status=SetPartner(_memory?.PartnerEnabled!=true);
    private ModText.Message SetPartner(bool on)
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return "員工目前不可用。";
        _memory.PartnerEnabled=on;
        if(!on)DiscardPartnerJobs();
        Persist();_nextHarnessState=0;
        return !on?"店長協作：關":PartnerActive?"店長協作：開":"店長協作已設定，請開啟自主調度和主動幫忙。";
    }
    private string PartnerSummary
    {
        get
        {
            if(!PartnerActive)return _memory?.PartnerEnabled==true?ModText.Get("店長協作暫停"):PartnerLabel;
            var book=_memory.Partner;var d=book.Current;
            int role=book.Favorite;
            var line=ModText.Format("今日交代 {0} 項 · 同事與我有進度 {1} 項 · 異常 {2} 項 · 首擺 {3} 款",d?.Commands??0,d?.Progress??0,d?.Blocked??0,d?.FirstDisplays??0);
            if(role!=0)line+="\n"+ModText.Format("近兩週常交代：{0}（{1} 天）",ModText.Get(CompanionProtocol.RoleLabels[role]),book.Days(role));
            if(book.Quiet)line+=" · "+ModText.Get("減少提醒");
            return string.Join("\n",new[]{MindSummary,DutySummary,line,_issue,_pendingText,_morning,_forecast}.Where(x=>!string.IsNullOrEmpty(x)));
        }
    }
    private JObject PartnerState()
    {
        var b=_memory?.Partner;
        if(!PartnerActive || b==null)return new JObject{["active"]=false};
        return new JObject{["active"]=true,["harness_focus"]=MindFocus,["autonomous"]=true,["duty"]=_duty?.Description.WireText,
            ["last_duty"]=_lastDuty?.WireText,["autonomous_tasks_verified"]=b.Current?.Handled??0,
            ["patrol_visits"]=b.Current?.Visits??0,["support_progress"]=b.Current?.Relief??0, ["reserve_first_display"]=true,
            ["frequent_role"]=b.Favorite==0?null:CompanionProtocol.Roles[b.Favorite],
            ["quiet"]=b.Quiet,["busy"]=PartnerBusy,["summary"]=PartnerSummary,
            ["pending_display_ids"]=new JArray(b.Pending.Where(x=>x<Crafted).OrderBy(x=>x).Take(64)),
            ["pending_crafted_ids"]=new JArray(b.Pending.Where(x=>x>=Crafted).Select(x=>x-Crafted).OrderBy(x=>x).Take(64)),
            ["last_problem"]=_issue,["purchase_advice_only"]=_forecast};
    }
    internal void PartnerDesk(GameObject canvas){if(PartnerActive)_desk=canvas;}
    internal void PartnerBuilder(GameObject canvas){if(_builder!=canvas && PartnerActive)_builder=canvas;}
    internal void PartnerScan(Data_Container till)
    {
        if(!PartnerActive || till==null || till.isOccupiedByNPCCashier || till.isCheckoutClosed ||
            till.transform.parent!=NPC_Manager.Instance.checkoutOBJ?.transform)return;
        var host=CompanionWorkWorld.Player;
        if(host==null || !host.isLocalPlayer || (host.transform.position-till.transform.position).sqrMagnitude>9)return;
        if(till!=_till || Time.time-_scanAt>=10)_firstScan=Time.time;
        _till=till;_scanAt=Time.time;
    }
    internal void PartnerRubble()
    {
        if(!PartnerActive || _sweepPaused || !DemolitionJob.Permission())return;
        _demolitionUntil=Time.time+30;
        if(_sweepDebris)return;
        _partnerSweep=_sweepDebris=true;_nextSweep=Time.time+1;
    }
    private void DiscardPartnerJobs()
    {
        if(_partnerSweep){_partnerSweep=_sweepDebris=false;if(Building?.Paid==false)_plan.Cancel();}
        WorkWorld.Remodel=false;_yieldAt=_demolitionUntil=0;_retries.Clear();
        _initiative.Cancel();ResetDuty();ClearDisplays();_manualWatch=null;_directingUntil=0;
    }
    private void ResetPartner()
    {
        ResetMind();
        if(_partnerDirty && _memory!=null)Persist();
        _partnerDirty=false;DiscardPartnerJobs();
        _desk=_builder=null;_till=null;_partnerDay=-1;_attentionAt=_partnerSave=_retryPartner=0;
        _approached=false;_unresolved=null;_forecast=_morning=_issue="";
    }
    private void TickPartner()
    {
        if(Time.time<_retryPartner)return;
        try
        {
            var day=TodayPartner();
            if(day==null){DiscardPartnerJobs();_desk=_builder=null;_till=null;return;}
            var host=CompanionWorkWorld.Player;
            if(host==null || !host.isLocalPlayer || !host.isServer)return;
            float now=Time.time;
            WorkWorld.Remodel=_builder!=null && _builder.activeInHierarchy;
            if(!day.Desk && _desk!=null && _desk.activeInHierarchy){day.Desk=true;Changed();}
            TrackPlayerWork();
            if(now>=_surveyAt)
            {
                _surveyAt=now+8;
                SurveyDisplays();
                CheckBrief(day,host,now);
            }
            // A short follow uses the same sampled side-step as normal escort, without
            // entering persistent follow or displacing a job the player requested.
            if(now>=_yieldAt && (WorkWorld.Remodel || now<_demolitionUntil))
            {
                _yieldAt=now+4;
                var offset=_bound.transform.position-host.transform.position;
                bool inWay=WorkWorld.Remodel && offset.sqrMagnitude<6.25f;
                if((inWay || now<_demolitionUntil && offset.sqrMagnitude>25 && now+2<_nextSweep) &&
                    CanAssist(true) && _dispatch.Available(BoundIndex,now))
                    StartPartner(new CompanionStep{Kind="follow",Seconds=3,Company=true});
            }
            TickDisplays(host,now);
            if(_partnerDirty && now>=_partnerSave){Persist();_partnerSave=now+20;_partnerDirty=_memoryWriteFailed;}
        }
        catch(Exception ex)
        {
            DiscardPartnerJobs();_surveyAt=_retryPartner=Time.time+45;
            BetterSupermarketPlugin.Log.LogWarning("Manager support: "+ex.Message);
        }
    }
    private bool Note(Shift d,ModText.Message msg,bool urgent=false)
    {
        if(!_memory.CareHints || d.Quiet || _mutedDay==d.Day || !MaySpeak() || Time.time<_noteAt ||
            SettingsPanelUI.QuickOpen || SettingsPanelUI.PanelOpen || SettingsPanelUI.Typing ||
            _presence.IdleFor(Time.unscaledTime)>=CompanionPresencePolicy.AwaySeconds ||
            !urgent && (_memory.Partner.Quiet || d.Notes>=2 || PartnerBusy && !AfterClosing))return false;
        SayLocal(msg);_noteAt=Time.time+180;_dispatchChatAt=Math.Max(_dispatchChatAt,_noteAt);
        Plus(ref d.Notes);Changed();return true;
    }
    private void CheckBrief(Shift d,PlayerNetwork player,float now)
    {
        var b=_memory.Partner;
        if(_unresolved!=null && Note(d,_unresolved,true))_unresolved=null;
        if(_memory.Growth.Days==100 && _memory.Growth.Today!=null && !b.Century &&
            Note(d,"店長，今天是我們一起值班的第 100 天。新品的位置還是留給你選。"))
        {b.Century=true;Persist();}
        if(AfterClosing)
        {
            if(_forecast.Length==0)_forecast=WorkWorld.DailyReport(true,out _,out _,out _).ToString();
            if(!d.Closing && !Monitoring && _closeReported!=d.Day)
            {
                ModText.Message msg=b.WantsReport?new ModText.Message("{0}",_forecast):
                    d.FirstDisplays>0?new ModText.Message("今天你親自擺了 {0} 款新品，明天我會留意補貨。",d.FirstDisplays):
                    d.Progress>0?new ModText.Message("今天交代的工作中，有 {0} 項看到了實際進度。明天的採購建議已整理好。",d.Progress):
                    d.Handled+d.Relief>0?new ModText.Message("今天我巡店處理了 {0} 件事，另有 {1} 次支援看到進度。明天的採購建議放在 F7。",d.Handled,d.Relief):null;
                if(msg!=null && Note(d,msg)){d.Closing=true;Persist();}
            }
            return;
        }
        if(_newNotice && _pendingText.Length>0 && Note(d,new ModText.Message("{0}",_pendingText)))_newNotice=false;
        if(GameData.Instance.isSupermarketOpen || d.Brief || now<_briefAt)return;
        _briefAt=now+8;
        var tables=NPC_Manager.Instance.manufacturingProducersList;
        if(tables==null)return;
        bool near=false;int queued=0,busy=0,free=0;
        foreach(var obj in tables)
        {
            var t=obj!=null?obj.GetComponent<ManufacturingProduction>():null;
            if(t==null || !t.isServer)continue;
            if((obj.transform.position-player.transform.position).sqrMagnitude<16)near=true;
            queued+=t.productQueue?.Count??0;
            if(ProductionLifecycle.ReadyOrProducing(t))busy++;else if(t.productQueue?.Count==0)free++;
        }
        if(!near)return;
        if(!d.Morning){d.Morning=true;Changed();}
        if(!b.MorningHabit)return;
        var report=new ModText.Message("開店前生產部：排程 {0} 項 · 製作中或已完成 {1} 台 · 空機 {2} 台",queued,busy,free);
        _morning=report.ToString();
        if(Note(d,report)){d.Brief=true;Persist();}
    }
    private void PartnerGreeting(bool near,Vector3 eye,CompanionBehaviorPreferences behavior)
    {
        bool arrived=near && !_approached;_approached=near;
        if(!arrived || !PartnerActive || PartnerBusy || Time.time<_attentionAt || !BodyFree(behavior) ||
            !behavior.Nod || !_avatar.CanIdlePose || CompanionLife.Moving(_bound))return;
        _attentionAt=Time.time+90;
        _avatar.Face.Express(Time.time,"happy",.56f,1.75f);
        _avatar.BeginIdlePose(_random.NextDouble()<.5?CompanionMotionMath.Listen:CompanionMotionMath.EarFlick,eye);
    }
}
