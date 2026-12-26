using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private CompanionMoments _moments=new CompanionMoments();
    private float _nextReaction;
    private int _careCount;
    private float _returnNodUntil;
    private bool BodyFree(CompanionBehaviorPreferences behavior)=>
        BetterSupermarketPlugin.EnablePlugin && _idleGestures.Value && behavior.Frequency!="關" && _avatar.Ready &&
        _bound!=null && !_bound.employeeDismissed && _bound.equippedItem==0 && !_riceBreak.Active &&
        !NPC_Manager.Instance.employeesOnRiot && !_avatar.ReactingToVisit && CompanionLife.CanPose(_bound) &&
        (!_plan.Owns || WorkWorld.Waiting || _plan.Active?.Kind=="follow");

    internal void ReactToWords(string text)
    {
        if(_bound==null || _memory==null || NPC_Manager.Instance==null || Camera.main==null || Time.timeScale<=0)return;
        int kind=CompanionMoments.Cue(text,ChatAliases);
        if(kind<0)return;
        var behavior=Behavior;
        if(!behavior.GreetOn || !behavior.Gaze || !_idleGestures.Value || _riceBreak.Active || !_avatar.Ready)return;
        var eye=Camera.main.transform.position;
        var head=_bound.transform.position+Vector3.up*1.45f;
        var host=FirstPersonController.Instance;
        if(host==null || (eye-head).sqrMagnitude>81 || !Visible(eye,head,host) ||
            !_moments.Attention(Time.time,!_bound.employeeDismissed && !NPC_Manager.Instance.employeesOnRiot))return;
        bool praise=kind==CompanionMotionMath.Praise;
        _avatar.Face.Express(Time.time,praise?"happy":"surprised",praise?.93f:.38f,praise?3:1.2f);
        if(BodyFree(behavior))_avatar.React(kind,eye);
        else if(_avatar.CanIdlePose && !CompanionLife.Moving(_bound))_avatar.BeginIdlePose(CompanionMotionMath.EarFlick);
    }

    private void TickMoments(CompanionBehaviorPreferences behavior)
    {
        float now=Time.time;
        if(now<_nextReaction || _bound==null || !BetterSupermarketPlugin.EnablePlugin || _memory==null ||
            _bound.employeeDismissed || SettingsPanelUI.PanelOpen || NPC_Manager.Instance.employeesOnRiot)return;
        _nextReaction=now+.45f;
        bool free=!_plan.Owns && !_assistantMode && !_riceBreak.Active && !_avatar.ReactingToVisit &&
            CompanionLife.Idle(_bound);
        bool body=BodyFree(behavior);
        if(_moments.Fatigue(now,_bound.equippedItem!=0 || _bound.state>1 && _bound.state!=10,
            body && free && _avatar.CanIdlePose && behavior.Relax,_mood.Energy))
        {
            _avatar.BeginIdlePose((_careCount++%2)==0?CompanionMotionMath.Wipe:CompanionMotionMath.RubShoulder);
            return;
        }
        if(_returnNodUntil>now && _companyPlan && body && behavior.Nod && FirstPersonController.Instance!=null &&
            new EmployeeNavigation(_bound.gameObject).IsNear(FirstPersonController.Instance.transform.position,3.4f))
        {
            _avatar.React(3,EyePosition());_returnNodUntil=0;
            _avatar.Face.Express(now,"happy",.72f,2.5f);
        }
        if(PartnerBusy || DispatchPaused || !behavior.Company || !free || FirstPersonController.Instance==null || _area.HasValue && !AfterClosing)return;
        var player=FirstPersonController.Instance;
        bool close=_moments.Close(now,GameData.Instance.gameDay,AfterClosing,true);
        if(!close && !_moments.TakeReturn(now,true))return;
        if(new EmployeeNavigation(_bound.gameObject).IsNear(player.transform.position,3.4f))
        {
            if(body && behavior.Nod)_avatar.React(3,EyePosition());
            _avatar.Face.Express(now,"happy",.72f,2.5f);
            return;
        }
        if((_bound.transform.position-player.transform.position).sqrMagnitude>3600)return;
        _returnNodUntil=now+(close?60:18);
        _companyPlan=true;_life.Defer();_avatar.StopIdlePose();
        _plan.Replace(new List<CompanionStep>{new CompanionStep{Kind="follow",Seconds=close?60:18,Company=true}},true);
        _plan.Tick(now,WorkWorld);
    }
}
