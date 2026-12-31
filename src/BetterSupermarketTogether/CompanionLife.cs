using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using StarterAssets;

namespace BetterSupermarketTogether;

internal sealed class CompanionLife
{
    private NPC_Info _employee;
    private string _settings;
    private CompanionSocialPolicy _social=new CompanionSocialPolicy();
    private readonly CompanionLifePolicy _gate=new CompanionLifePolicy();
    private readonly System.Random _random=new System.Random();
    internal void Reset() { _employee=null;_settings=null;_social=new CompanionSocialPolicy();_gate.Reset(); }
    internal void Defer() => _gate.Defer(Time.time);
    internal CompanionStep Tick(NPC_Info employee, bool eligible, bool animate, CompanionBehaviorPreferences preferences, CompanionWorkWorld world, CompanionAvatar avatar, bool tired=false, bool storeClosed=false, bool companyAnyway=false, CompanionGrowth growth=null,bool independent=false)
    {
        if(employee!=_employee){_employee=employee;_settings=null;_social=new CompanionSocialPolicy();_gate.Reset();avatar.StopIdlePose();}
        bool idle=eligible && Idle(employee);
        _gate.Observe(Time.time,idle);
        if(_settings!=preferences.Signature)
        {
            if(_settings!=null)avatar.StopIdlePose();
            _settings=preferences.Signature;
        }
        bool help=preferences.Help && !independent;
        bool visual=animate && avatar.Ready && employee!=null && employee.isEmployee &&
            !employee.employeeDismissed && NPC_Manager.Instance!=null && !NPC_Manager.Instance.employeesOnRiot && preferences.Frequency!="關";
        _gate.ObservePose(Time.time,visual && CanPose(employee));
        if(!visual)avatar.StopIdlePose();
        bool working=employee!=null && (employee.equippedItem!=0 || employee.state>1 && employee.state!=10);
        _social.Observe(Time.time,idle,working,Experience(employee));
        var player=FirstPersonController.Instance;
        bool near=employee!=null && player!=null && (player.transform.position-employee.transform.position).sqrMagnitude<12.25f;
        bool nodAllowed=visual && employee!=null && employee.equippedItem==0 && employee.taskPriority!=4 && !employee.employeeDismissed &&
            preferences.Nod && preferences.Frequency!="關" && avatar.CanIdlePose;
        nodAllowed=nodAllowed && !Moving(employee) && CanPose(employee);
        if(nodAllowed && near)
        {
            Vector3 from=employee.transform.position+Vector3.up*1.4f,to=player.transform.position+Vector3.up*1.4f;
            nodAllowed=Vector3.Dot(employee.transform.forward,to-from)>0 && new EmployeeNavigation(employee.gameObject).IsNear(player.transform.position,3.5f) &&
                (!Physics.Linecast(from,to,out var hit,~0,QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(player.transform));
        }
        bool nod=_social.Encounter(Time.time,near,nodAllowed);
        if(nod)avatar.BeginIdlePose(3,player.transform.position+Vector3.up*1.4f);
        if(idle && _social.Relax(Time.time,visual && preferences.Relax && avatar.CanIdlePose))
            avatar.BeginIdlePose(_gate.CoolDownPose());
        if(visual && avatar.CanIdlePose)
        {
            int kind=_gate.NextPose(Time.time,preferences,tired);
            if(kind>=0 && kind!=CompanionMotionMath.EarFlick && !CanPose(employee))kind=CompanionMotionMath.EarFlick;
            if(kind>=0 && avatar.BeginIdlePose(kind))
                _gate.Started(Time.time,kind,_random.NextDouble(),preferences.IntervalScale);
        }
        if(!idle)return null;
        // After hours or while resting, wander over and keep the player company for a minute at a time.
        if(preferences.Company && (independent ? companyAnyway : storeClosed || employee.taskPriority==0 || companyAnyway) && player!=null && _gate.CompanyDue(Time.time))
        {
            float distance=(player.transform.position-employee.transform.position).sqrMagnitude;
            if(distance>36 && distance<3600)
            {
                _gate.CompanyAttempt(Time.time);avatar.StopIdlePose();
                return new CompanionStep{Kind="follow",Seconds=60,Company=true};
            }
        }
        if(help && employee.taskPriority!=2 && _gate.HelpDue(Time.time))
        {
            _gate.HelpAttempt(Time.time);
            var step=world.FindHelpingTask(growth);
            if(step!=null){avatar.StopIdlePose();return step;}
        }
        return null;
    }
    internal static bool Moving(NPC_Info employee)
    {
        var agent=employee.GetComponent<NavMeshAgent>();
        return agent==null || !agent.enabled || !agent.isOnNavMesh || agent.pathPending || agent.velocity.sqrMagnitude>.01f ||
            agent.hasPath && agent.remainingDistance>agent.stoppingDistance+.1f;
    }
    internal static bool CanPose(NPC_Info employee,bool requested=false)
    {
        return employee!=null && employee.isEmployee && !employee.employeeDismissed &&
            NPC_Manager.Instance!=null && !NPC_Manager.Instance.employeesOnRiot &&
            CompanionLifePolicy.CanPose(employee.taskPriority,employee.state,employee.equippedItem,Moving(employee),requested);
    }
    private static long Experience(NPC_Info e)=>e==null?0:(long)e.cashierExperience+e.restockerExperience+e.storageExperience+
        e.securityExperience+e.technicianExperience+e.orderingExperience+e.manufacturingExperience;
    internal static bool NativeIdle(NPC_Info employee)
    {
        var manager=NPC_Manager.Instance;
        if(employee==null || manager==null || !employee.isEmployee || employee.employeeDismissed || manager.employeesOnRiot)return false;
        bool moving=Moving(employee);
        bool known=RestockAssignments.TryGetWaitTarget(employee,out int wait);
        return CompanionLifePolicy.Idle(employee.taskPriority,employee.state,employee.equippedItem,employee.playingCoroutine,known,wait,moving);
    }
    internal static bool Idle(NPC_Info employee)
    {
        if(!NativeIdle(employee))return false;
        var manager=NPC_Manager.Instance;
        // Conservative checks: never borrow a cashier assigned to a till or a busy specialist.
        switch(employee.taskPriority)
        {
            case 1:
                if(employee.employeeAssignedCheckoutIndex>=0 || manager.checkoutOBJ==null)return false;
                foreach(Transform child in manager.checkoutOBJ.transform)
                {var c=child.GetComponent<Data_Container>();if(c!=null && !c.isCheckoutClosed && !c.isOccupiedByNPCCashier)return false;}
                return true;
            case 3: return manager.boxesOBJ!=null && manager.boxesOBJ.transform.childCount==0;
            case 5:
                var props=GameData.Instance?.GetComponent<NetworkSpawner>()?.levelPropsOBJ;
                return (manager.brokenFurnitureList?.Count??0)==0 && props!=null && props.transform.childCount>9 && props.transform.GetChild(9).childCount==0;
            case 6: return OrderPackaging.Instance==null || OrderPackaging.Instance.ordersData==null || !OrderPackaging.Instance.ordersData.Any(x=>!string.IsNullOrEmpty(x));
            default:return true;
        }
    }
}
