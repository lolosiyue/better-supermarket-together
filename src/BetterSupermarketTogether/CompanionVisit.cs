using StarterAssets;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private CompanionVisitPolicy _visits = new CompanionVisitPolicy();
    internal bool VisitReady => _visits.Ready(Time.unscaledTime);
    internal bool AfterClosing => GameData.Instance != null && !GameData.Instance.isSupermarketOpen &&
                                  GameData.Instance.timeOfDay >= 22.5f;
    private bool HandsFree => _bound != null && _bound.equippedItem == 0 && !_riceBreak.Active;

    internal bool CanVisit(NPC_Info employee)
    {
        var player = FirstPersonController.Instance;
        return BetterSupermarketPlugin.IsHost && BetterSupermarketPlugin.EnablePlugin && GameData.Instance != null &&
            Time.timeScale > 0 && _shopId != null && employee != null && employee == _bound && employee.isEmployee &&
            !employee.employeeDismissed && player != null &&
            (employee.transform.position - player.transform.position).sqrMagnitude <= 25f;
    }

    internal string DispatchHint
    {
        get
        {
            if (NPC_Manager.Instance == null || NPC_Manager.Instance.employeesOnRiot)
                return ModText.Get("未接受計畫：員工不可用或罷工中。");
            if (_plan.Phase == CompanionPlanPhase.Stopping && _plan.Owns) return _plan.Status.ToString();
            if (_plan.Phase == CompanionPlanPhase.Failed || _plan.Phase == CompanionPlanPhase.Completed)
                return _plan.Status.ToString();
            if (_plan.Requested is CompanionStep step)
                return ModText.Format(_plan.Phase == CompanionPlanPhase.Waiting
                    ? "交接後開始：{0}" : "目前：{0}", step.Label);
            return ModText.Get("選一項工作，做完一輪後回原職。");
        }
    }

    internal void Dispatch(NPC_Info employee, string job)
    {
        // A different binding or a despawn between mouse down and mouse up invalidates the click.
        if (!CanVisit(employee) || ResolveEmployee(out _) != employee) return;
        if (job == "return")
        {
            StopCompanionWork();
        }
        else
        {
            var result = job == "research" ? QueueResearch(null, false) :
                job == "follow" ? AssistantTask("follow", null) : AssignRole(job);
            _status = result.Notice;
        }
        _nextHarnessState = 0;
        BetterSupermarketPlugin.PendingNotification = "`" + CompanionChatPolicy.Plain(SpeakerName) + "  ·  " + _status;
    }

    internal bool CanShowPose(int kind)
    {
        return _avatar.Ready && !_riceBreak.Active && NPC_Manager.Instance!=null &&
            !NPC_Manager.Instance.employeesOnRiot &&
            (kind==CompanionMotionMath.EarFlick || CompanionLife.CanPose(_bound,true));
    }

    internal bool ShowPose(NPC_Info employee,int kind)
    {
        if(!CanVisit(employee) || !CanShowPose(kind))return false;
        _avatar.React(kind,EyePosition());
        return true;
    }

    internal void LookAtVisitor()
    {
        _visits.Day(GameData.Instance.gameDay);
        if (!VisitReady) return;
        _welcome.Clear();
        _stare.Reset();
        _avatar.Face.Express(Time.time, "happy", .55f, 2);
        if (HandsFree && CompanionLife.CanPose(_bound)) _avatar.React(_visits.Yesterday && !_visits.Waved && !_visits.Promised && !_visits.Finished ? 5 : 7, EyePosition());
    }

    private Vector3 EyePosition() => Camera.main != null ? Camera.main.transform.position :
        FirstPersonController.Instance.transform.position + Vector3.up * 1.6f;

    internal string VisitHint
    {
        get
        {
            if (_visits.Finished) return ModText.Get("今天的收工擊掌，完成！");
            if (AfterClosing && _visits.Promised)
                return ModText.Get(HandsFree ? "她還記得白天的約定，正等你舉手。" : "她還記得約定，等她空出手再擊掌吧。");
            if (_visits.Promised) return ModText.Get("你們約好了，打烊後再來找她擊掌。");
            if (_visits.Yesterday && !_visits.Waved)
                return ModText.Get(_avatar.Waving ? "她朝你晃了晃手，還記得昨天收工時的擊掌。" : "她還記得昨天收工時的擊掌。");
            if (!HandsFree) return ModText.Get("她手上正忙，還是朝你笑了一下。");
            if (_visits.Thanked) return ModText.Get("剛才那句「辛苦了」，她還記著。");
            if (AfterClosing) return ModText.Get("今天也一起守到打烊了。");
            return ModText.Get(_visits.Waved ? "又碰面了。要不要約個收工暗號？" : "她注意到你走近，微微歪了歪頭。");
        }
    }

    internal string VisitChoice => ModText.Get(AfterClosing
        ? _visits.Finished ? "今天已擊掌" : HandsFree ? "收工擊掌" : "等她空出手"
        : _visits.Promised ? "已約好收工擊掌" : "約好收工擊掌");
    internal bool VisitChoiceEnabled => AfterClosing ? HandsFree && !CompanionLife.Moving(_bound) && !_visits.Finished : !_visits.Promised;

    private void TickVisits()
    {
        _visits.Day(GameData.Instance.gameDay);
        if (!_visits.Remind(AfterClosing)) return;
        BetterSupermarketPlugin.PendingNotification = "\u0060" + ModText.Format("打烊了。別忘了和 {0} 約好的擊掌！", CompanionChatPolicy.Plain(SpeakerName));
    }

    internal void Visit(string action)
    {
        if (!CanVisit(_bound)) return;
        int day = GameData.Instance.gameDay;
        _visits.Day(day);
        if (!_visits.Choose(action, AfterClosing, HandsFree && !CompanionLife.Moving(_bound), Time.unscaledTime, out bool first)) return;
        bool highFive = action == "highfive";
        bool thanks = action == "thanks";
        int pose = highFive ? 9 : thanks ? CompanionMotionMath.Praise : action == "promise" ? 6 : 5;
        bool posed=HandsFree && !CompanionLife.Moving(_bound) && _avatar.React(pose, EyePosition());
        _avatar.Face.Express(Time.time, thanks ? "relaxed" : "happy", highFive ? 1 : .82f, 3.5f);

        string feedback = highFive ? (_visits.Promised ? "啪！你們兌現了今天的收工約定。" : "啪！今天也一起收工了。")
            : action == "promise" ? "約好了，打烊後回來找她擊掌。"
            : action=="wave" && !posed ? "她正忙，朝你笑了一下。"
            : !posed ? "她手上正忙，還是朝你笑了一下。"
            : thanks ? "聽到你的「辛苦了」，她笑著點了點頭。"
            : first ? "她也朝你揮了揮手。" : "她認出你來，又笑了一下。";
        BetterSupermarketPlugin.PendingNotification = "\u0060" + ModText.Get(feedback);
        if (!first) return;

        string role = CompanionProtocol.Roles[Mathf.Clamp(_bound.taskPriority, 0, 7)];
        string description = highFive ? (_visits.Promised ? "The host came back after closing and kept your high-five promise." : "You and the host high-fived after closing.")
            : action == "promise" ? "You and the host agreed to high-five when the store closes today."
            : thanks ? "The host came over to thank you for your work." : "The host came over and waved to you.";
        _mood.Event(Time.time, description, highFive ? 6 : 3);
        Observe(action, role);
        if (!HarnessReady || !GameChatEnabled) return;
        var body = ShopEnvelope();
        body["visit"] = action;
        body["text"] = description;
        HarnessPost("event", body, null);
    }
}
