using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private DemolitionJob _buildQuote;
    private bool _sweepDebris,_sweepPaused,_partnerSweep;
    private ModText.Message _lastSiteResult;
    private float _nextSweep;
    private DemolitionJob Building=>_plan.Requested?.Order as DemolitionJob;
    internal string SweepLabel=>ModText.Get(_sweepDebris?"自動清碎片：開":"自動清碎片：關");
    internal bool QuoteReady=>_buildQuote!=null && Time.unscaledTime<=_buildQuote.Expires && _bound==_buildQuote.Worker;
    internal string BuildSummary=>QuoteReady?_buildQuote.Quote.ToString():Building?.Label.ToString()??
        (_lastSiteResult==null?SweepLabel:SweepLabel+" · "+_lastSiteResult.ToString());
    internal bool PendingRemoval(DemolishableManager manager,int g,int i)
    {
        var job=_plan.Active?.Order as DemolitionJob;
        return job!=null && job.Paid && job.Manager==manager && job.Current!=null &&
            job.Current.Group==g && job.Current.Index==i && job.Matches(job.Current,false);
    }
    internal void DropQuote()=>_buildQuote=null;
    private void ResetBuilding(){DropQuote();_sweepDebris=_sweepPaused=_partnerSweep=false;_nextSweep=0;_lastSiteResult=null;}
    private bool FinishSiteBeforeBinding()
    {
        if(_plan.Active?.Order is not DemolitionJob && Building==null)return true;
        ResetBuilding();_plan.Cancel();Status="請等施工交接完成後，再變更綁定。";return false;
    }
    internal void ToggleSweep()=>_status=SetSweep(!_sweepDebris);
    private ModText.Message SetSweep(bool on)
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return "員工目前不可用。";
        if(on && (_bound==null || !DemolitionJob.Permission()))return "請由有拆除權限的房主綁定同伴後再試。";
        _sweepPaused=!on;_partnerSweep=false;_sweepDebris=on;_nextSweep=0;_nextHarnessState=0;
        if(!on && Building?.Paid==false)_plan.Cancel();
        return on?"本次進店會自動清理建築碎片，清理不收費、不拆柱樑。":"已關閉自動清碎片。已確認的拆除工程可用停止計畫中止。";
    }
    internal void PreviewBuild()
    {
        DropQuote();
        if(Building?.Paid==true){_status=Building.Label;return;}
        _buildQuote=DemolitionJob.Preview(_bound,out _status);
    }
    internal void ConfirmBuild()
    {
        var quote=_buildQuote;DropQuote();
        if(quote==null || !quote.CanStart(_bound) || _memory==null || !StaffWorld.Authorized ||
            Building?.Paid==true)
        {Status="預覽已過期或店況已變，未開始施工，請重新預覽。";return;}
        if(BoxPending || _riceBreak.Active || AreaActive || AutoResearch || _avatar.ReactingToVisit ||
            (_plan.Owns && Building==null && !_plan.Automatic && _plan.Requested?.Kind!="follow"))
        {Status="請先完成或停止目前的差事，再重新預覽。";return;}
        _lastSiteResult=null;
        _status=QueuePlan(new List<CompanionStep>{quote.Step()}).Notice;
    }
    private void TickSweep()
    {
        if(_buildQuote!=null && !QuoteReady)DropQuote();
        if(!_sweepDebris || Time.time<_nextSweep || _bound==null || !StaffWorld.Authorized)return;
        bool following=_assistantMode && _plan.Requested?.Kind=="follow" && _plan.Active==_plan.Requested && !BoxPending;
        if((!following && (_plan.Owns || _assistantMode)) || AreaActive || AutoResearch || _riceBreak.Active || _avatar.ReactingToVisit ||
            SettingsPanelUI.PanelOpen || SettingsPanelUI.QuickOpen || SettingsPanelUI.Typing)return;
        _nextSweep=Time.time+3;
        try
        {
            if(!DemolitionJob.Permission() || !WorkWorld.Safe || _bound.equippedItem!=0 || (!following && !ReadyToHelp(_bound)))return;
            var heaps=DemolitionJob.Scan();
            if(!DemolitionJob.HasWork(heaps))return;
            _lastSiteResult=null;
            var job=new DemolitionJob{Worker=_bound,Heaps=heaps};
            _status=QueuePlan(new List<CompanionStep>{job.Step()},true).Notice;
            _nextSweep=Time.time+6;
        }
        catch(Exception e){_nextSweep=Time.time+30;BetterSupermarketPlugin.Log.LogWarning("Debris check: "+e.Message);}
    }
}

// The host can click the same part during the short native destruction delay.
// Only reject a duplicate of the companion's current, already committed part.
[HarmonyPatch(typeof(DemolishableManager),"UserCode_CmdDemolishItem__Int32__Int32")]
internal static class CompanionDuplicateRemoval
{
    private static bool Prefix(DemolishableManager __instance,int __0,int __1)=>
        BetterSupermarketPlugin.Instance?.Companion?.PendingRemoval(__instance,__0,__1)!=true;
}
