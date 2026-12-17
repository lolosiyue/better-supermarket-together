using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

// Use the game's own validated first-person hit. Leave other action buttons, customers,
// shelving and the chat FSM (which also uses Send_Data) alone.
[HarmonyPatch(typeof(Fsm), nameof(Fsm.SendEventToFsmOnGameObject),
    new[] { typeof(GameObject), typeof(string), typeof(FsmEvent) })]
internal static class EmployeeVisitPatch
{
    private static bool Prefix(Fsm __instance, GameObject __0, string __1, FsmEvent __2)
    {
        if (__1 != "Behaviour" || __0 == null ||
            !CompanionVisitPolicy.IsEmployeeClick(__instance.Name, __1, __2?.Name) ||
            !BetterSupermarketPlugin.IsHost || !BetterSupermarketPlugin.EnablePlugin) return true;
        var employee = __0.GetComponentInParent<NPC_Info>();
        if (employee == null || !employee.isEmployee || employee.employeeDismissed) return true;
        if (SettingsPanelUI.PanelOpen || CompanionInputCapture.Blocked || Time.timeScale <= 0) return false;
        var companion = BetterSupermarketPlugin.Instance?.Companion;
        if (companion != null && employee == companion.BoundEmployee)
            SettingsPanelUI.OpenVisit(employee);
        else
            BetterSupermarketPlugin.PendingNotification = "\u0060" + CompanionChatPolicy.Plain(employee.NPCName) +
                "  ·  " + ModText.Get(CompanionProtocol.RoleLabels[Mathf.Clamp(employee.taskPriority, 0, 7)]);
        return false;
    }
}

internal static partial class SettingsPanelUI
{
    private static GameObject _visit, _visitWork, _visitSocial;
    private static Text _visitName, _visitHint, _visitThirdText;
    private static Button _visitWave, _visitThanks, _visitThird;
    private static Button _ear, _stretch, _skirt, _yawn, _wipe, _shoulder;
    private static NPC_Info _visitor;
    private static int _visitFrame;
    internal static bool VisitOpen => _visit != null && _visit.activeSelf;

    internal static void OpenVisit(NPC_Info employee)
    {
        if (PanelOpen || Companion == null || !Companion.CanVisit(employee)) return;
        if (_panel == null) BuildPanel();
        if (_canvas == null) return;
        if (_visit == null) BuildVisit();
        _visitor = employee;
        _visitFrame = Time.frameCount;
        _visit.SetActive(true);
        _backdrop.SetActive(true);
        CapturePlayer();
        _visitWork.SetActive(true);
        _visitSocial.SetActive(false);
        RefreshVisit();
    }

    internal static void CloseVisit()
    {
        if (!VisitOpen) return;
        _visit.SetActive(false);
        _backdrop.SetActive(false);
        _visitor = null;
        CompanionInputCapture.HoldUntilReleased();
        ReleasePlayer();
    }

    private static void RefreshVisit()
    {
        if (!VisitOpen) return;
        if (Companion == null || !Companion.CanVisit(_visitor)) { CloseVisit(); return; }
        _visitName.text = Companion.SpeakerName + "    ·    " +
            ModText.Get(CompanionProtocol.RoleLabels[Mathf.Clamp(_visitor.taskPriority, 0, 7)]);
        if (_visitWork.activeSelf)
        {
            _visitHint.text = Companion.DispatchHint;
            return;
        }
        bool ears=Companion.CanShowPose(CompanionMotionMath.EarFlick);
        bool body=ears && Companion.CanShowPose(0);
        _visitHint.text = ears && !body ? ModText.Get("等她停下並空出雙手，就能做全身動作。") : Companion.VisitHint;
        SetButtonEnabled(_ear,ears);
        SetButtonEnabled(_stretch,body);
        SetButtonEnabled(_skirt,body);
        SetButtonEnabled(_yawn,body);
        SetButtonEnabled(_wipe,body);
        SetButtonEnabled(_shoulder,body);
        _visitThirdText.text = Companion.VisitChoice;
        bool ready = Companion.VisitReady && Time.frameCount > _visitFrame;
        SetButtonEnabled(_visitWave, ready);
        SetButtonEnabled(_visitThanks, ready);
        SetButtonEnabled(_visitThird, ready && Companion.VisitChoiceEnabled);
    }

    private static void ChooseVisit(string action)
    {
        if (!VisitOpen || !_visitSocial.activeSelf || Time.frameCount == _visitFrame || Companion == null || !Companion.VisitReady) return;
        var employee = _visitor;
        CloseVisit();
        if (Companion != null && Companion.CanVisit(employee)) Companion.Visit(action);
    }

    private static void ChoosePose(int kind)
    {
        if(!VisitOpen || !_visitSocial.activeSelf || Time.frameCount==_visitFrame || Companion==null)return;
        if(Companion.ShowPose(_visitor,kind))CloseVisit();
    }

    private static void ChooseWork(string job)
    {
        if (!VisitOpen || !_visitWork.activeSelf || Time.frameCount == _visitFrame || Companion == null) return;
        var employee = _visitor;
        CloseVisit();
        Companion.Dispatch(employee, job);
    }

    private static void ShowSocial(bool social)
    {
        if (!VisitOpen || Companion == null || !Companion.CanVisit(_visitor)) return;
        _visitWork.SetActive(!social);
        _visitSocial.SetActive(social);
        if (social) Companion.LookAtVisitor();
        RefreshVisit();
    }

    private static void BuildVisit()
    {
        _visit = NewRect(_canvas.transform, "EmployeeVisit", new Vector2(658,322), new Vector2(0,-132),
            new Color(.045f,.105f,.15f,.97f));
        var root = _visit.transform;
        NewRect(root, "Accent", new Vector2(5,322), new Vector2(-326,0), new Color(.34f,.87f,.78f));
        _visitName = NewText(root,"",21,new Vector2(-37,128),new Vector2(526,34),TextAnchor.MiddleLeft);
        _visitName.supportRichText = false;
        _visitName.color = new Color(.58f,.96f,.87f);
        _visitHint = NewText(root,"",16,new Vector2(0,91),new Vector2(600,34),TextAnchor.MiddleLeft);
        _visitHint.supportRichText = false;
        AddButton(root,"離開",new Vector2(261,128),new Vector2(82,30),new Color(.19f,.26f,.32f),CloseVisit);

        _visitWork = NewStretch(root, "Dispatch");
        var teal = new Color(.1f,.36f,.39f);
        var blue = new Color(.15f,.27f,.4f);
        var gold = new Color(.51f,.33f,.14f);
        var size = new Vector2(192,44);
        void Job(int slot, string label, string job, Color color)
        {
            var pos = new Vector2((slot % 3 - 1) * 204, 42 - 52 * (slot / 3));
            AddButton(_visitWork.transform, label, pos, size, color, () => ChooseWork(job));
        }
        Job(0, "補貨", "restock", teal);
        Job(1, "收銀", "checkout", teal);
        Job(2, "入倉", "storage", teal);
        Job(3, "生產送料", "production", teal);
        Job(4, "研究解鎖（送樣 1 件）", "research", gold);
        Job(5, "網購包裝", "orders", teal);
        Job(6, "維修", "repair", teal);
        Job(7, "保安／撿貨", "security", teal);
        Job(8, "休息 2 分鐘", "rest", blue);
        Job(9, "跟著我", "follow", blue);
        Job(10, "回原職", "return", blue);
        AddButton(_visitWork.transform,"招呼與擊掌",new Vector2(204,-114),size,blue,()=>ShowSocial(true));

        _visitSocial = NewStretch(root, "Social");
        var social = _visitSocial.transform;
        _visitWave = AddButton(social,"揮揮手",new Vector2(-153,42),new Vector2(294,44),teal,()=>ChooseVisit("wave"));
        _visitThanks = AddButton(social,"辛苦了",new Vector2(153,42),new Vector2(294,44),teal,()=>ChooseVisit("thanks"));
        _visitThird = AddButton(social,"",new Vector2(0,-10),new Vector2(600,44),
            gold,()=>ChooseVisit(Companion.AfterClosing ? "highfive" : "promise"));
        _visitThirdText = NewText(_visitThird.transform,"",16,Vector2.zero,new Vector2(550,40),TextAnchor.MiddleCenter);
        var small=new Vector2(144,44);
        _ear=AddButton(social,"動動耳朵",new Vector2(-228,-62),small,teal,()=>ChoosePose(CompanionMotionMath.EarFlick));
        _stretch=AddButton(social,"伸懶腰",new Vector2(-76,-62),small,teal,()=>ChoosePose(0));
        _skirt=AddButton(social,"整理裙擺",new Vector2(76,-62),small,teal,()=>ChoosePose(2));
        _yawn=AddButton(social,"打哈欠",new Vector2(228,-62),small,teal,()=>ChoosePose(8));
        _wipe=AddButton(social,"擦擦汗",new Vector2(-204,-114),size,teal,()=>ChoosePose(CompanionMotionMath.Wipe));
        _shoulder=AddButton(social,"揉揉肩",new Vector2(0,-114),size,teal,()=>ChoosePose(CompanionMotionMath.RubShoulder));
        AddButton(social,"返回派工",new Vector2(204,-114),size,blue,()=>ShowSocial(false));
        _visit.SetActive(false);
    }
}
