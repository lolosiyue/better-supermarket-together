using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private readonly CompanionInitiativePolicy _initiative=new();
    private bool _mindBridge;
    private float _mindBridgeAt,_mindSpeechAt;
    private bool MindReady=>HarnessReady && _mindBridge && Time.unscaledTime-_mindBridgeAt<16;
    private int MindPhase=>AfterClosing?2:GameData.Instance.isSupermarketOpen?1:0;
    private string MindFocus=>MindReady && PartnerActive && _memory.HarnessInitiative?_initiative.Focus(Time.unscaledTime):null;
    internal string MindLabel=>ModText.Get(_memory?.HarnessInitiative==true?"自主思考：開":"自主思考：關");
    private bool MayThink()=>MindReady && PartnerActive && _memory.HarnessInitiative && StaffWorld.Authorized &&
        Time.timeScale>0 && !_assistantMode && !AreaActive && !AutoResearch && !_riceBreak.Active &&
        !_avatar.ReactingToVisit && !WorkWorld.Remodel && !SettingsPanelUI.Typing && !SettingsPanelUI.PanelOpen &&
        !SettingsPanelUI.QuickOpen && (!_plan.HandingOff || _plan.Automatic) && (!_plan.Owns || _plan.Automatic && Building==null) &&
        !BoxPending && _partnerDay==GameData.Instance.gameDay && Time.time>=_directingUntil;
    private bool MindTalk()=>GameChatEnabled && _memory.CareHints && !_memory.Partner.Quiet &&
        _memory.Partner.Current?.Quiet!=true && _mutedDay!=_partnerDay && !PartnerBusy && MaySpeak() &&
        Time.unscaledTime>=_mindSpeechAt && Time.time>=_noteAt &&
        _presence.IdleFor(Time.unscaledTime)<CompanionPresencePolicy.AwaySeconds;
    private bool CanVisitHost(Demand d)
    {
        var host=CompanionWorkWorld.Player;
        if(host==null || !Behavior.Company || PartnerBusy || _urgent || !CanAssist() || _mood.Energy<40 ||
            !_dispatch.Available(BoundIndex,Time.time) || d==null || d.Broken>0 || d.Customers>1 || d.Parcels>0 ||
            d.ProductionJobs>0 || d.EmptyRows>0 || d.Boxes>0 || CompanionDutyPolicy.ProtectRole(d,_bound.taskPriority))return false;
        float distance=(host.transform.position-_bound.transform.position).sqrMagnitude;
        return distance>12 && distance<3600;
    }
    private void ResetMind()
    {
        _initiative.Reset();_mindBridge=false;_mindBridgeAt=0;
    }
    internal void ToggleMind()
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return;
        if (!HarnessEnabled) { Status = "請先連接 Harness。"; return; }
        _memory.HarnessInitiative=!_memory.HarnessInitiative;
        _initiative.Reset();Persist();_nextHarnessState=0;
        _status=MindLabel;
    }
    private string MindSummary
    {
        get
        {
            if(_memory?.HarnessInitiative!=true)return MindLabel;
            if(!MindReady)return ModText.Get("本機值班 · 等待 Harness 自主思考連線");
            if(_initiative.Pending!=null)return ModText.Get("正在根據店況考慮下一步");
            int target=CompanionInitiativePolicy.Target(MindFocus);
            if(target>=0)return ModText.Format("Harness 優先補貨：{0}",CompanionWorkWorld.ProductName(target));
            var label=MindFocus switch
            {
                "patrol"=>"巡視貨架","restock"=>"補貨","clean"=>"清理地面垃圾","checkout"=>"收銀",
                "orders"=>"網購包裝","production"=>"生產","storage"=>"入倉","visit"=>"來看看店長",
                _=>"依現場需求安排"
            };
            return ModText.Format("Harness 值班重點：{0}",ModText.Get(label));
        }
    }
    private void AddInitiative(JObject state)
    {
        if(!MayThink()){_initiative.Invalidate();return;}
        var d=MindPhase==1?_pressure:null;
        if(MindPhase==1 && (d==null || Time.time-_pressureAt>10))return;
        var day=GameData.Instance.gameDay;
        var signal=string.Join("/",MindPhase,Math.Min(2,(d?.Customers??0)/2),d?.Broken>0,d?.EmptyRows>0,
            d?.Boxes>0,d?.ProductionJobs>0,d?.Parcels>0,_pendingText.Length>0,_issue.Length>0);
        var choices=CompanionInitiativePolicy.Choices(d,CanVisitHost(d),AfterClosing);
        var id=_initiative.Offer(Time.unscaledTime,day,MindPhase,signal,true,MindTalk(),choices);
        if(id==null)return;
        state["initiative"]=new JObject{
            ["id"]=id,["day"]=day,["phase"]=MindPhase,["allow_speech"]=_initiative.Speech,
            ["choices"]=new JArray(choices),["pressure"]=d==null?null:new JObject{
                ["queue"]=d.Customers,["free_tills"]=d.FreeTills,["broken"]=d.Broken,["orders"]=d.Parcels,
                ["production"]=d.ProductionJobs,["empty_with_supply"]=d.EmptyRows,["boxes"]=d.Boxes,
                ["shelf_choices"]=new JArray(CompanionInitiativePolicy.Products(d).Select(id=>new JObject{
                    ["code"]="sku"+id,["name"]=CompanionWorkWorld.ProductName(id),
                    ["recurring"]=_memory.Growth.Familiar(id,false),
                    ["average_sold"]=WorkWorld.Average.TryGetValue(id,out var average)?(int?)average:null
                })),
                ["staff_by_role"]=new JArray(d.Staff),["supporting"]=SupportTotal
            }
        };
    }
    private void MindReply(JObject item)
    {
        if(!MayThink() || (string)item["shop_id"]!=_shopId || (string)item["id"]!=_initiative.Pending ||
            _initiative.Pending==null || item["day"]?.Type!=JTokenType.Integer || (int)item["day"]!=GameData.Instance.gameDay)return;
        string choice=(string)item["focus"];
        // Recount before accepting a model suggestion. A role is still assigned only by the live dispatcher.
        var d=MindPhase==1?WorkWorld.DispatchDemand():null;
        if(d!=null)AdjustOwnerPressure(d);
        var options=CompanionInitiativePolicy.Choices(d,CanVisitHost(d),AfterClosing);
        if(!_initiative.Apply((string)item["id"],_partnerDay,MindPhase,choice,Time.unscaledTime,options,out bool speak))return;
        _nextHarnessState=0;
        if(choice=="visit" && CanVisitHost(d))
        {
            var step=new CompanionStep{Kind="follow",Seconds=18,Company=true};
            QueuePlan(new List<CompanionStep>{step},true);
            _companyPlan=_plan.Requested==step;
        }
        if(choice=="patrol" || choice=="restock" || choice=="clean" || CompanionInitiativePolicy.Target(choice)>=0)_dutyPolicy.Review(Time.time,choice=="patrol");
        var raw=item["text"]?.Type==JTokenType.String?(string)item["text"]:null;
        if(!speak || !MindTalk() || string.IsNullOrWhiteSpace(raw) || raw.Length>100 || raw.IndexOfAny(new[]{'\r','\n','<','>'})>=0)return;
        var line=CompanionChatPolicy.TakeEmotion(raw,out string emotion).Trim();
        if(line.Length==0 || CompanionChatPolicy.IsSkip(line))return;
        if(emotion!=null)_avatar.Face.Express(Time.time,emotion,.65f,4);
        // Proactive conversation is private to the host, even in a public lobby.
        CompanionGameChat.Say(SpeakerName,line,false,_gameChatTyping.Value);
        _remarkGate.Used(Time.unscaledTime);_mindSpeechAt=Time.unscaledTime+240;
        _noteAt=_dispatchChatAt=Math.Max(_dispatchChatAt,Time.time+120);
    }
}
