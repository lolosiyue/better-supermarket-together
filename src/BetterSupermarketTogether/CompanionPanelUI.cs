using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

internal static partial class SettingsPanelUI
{
    private static GameObject _page4;
    private static Text _connection, _statusText, _binding, _preferences, _workStatus;
    private static Text _linkLabel, _linkHint, _researchLabel,_dispatchLabel,_partnerLabel,_mindLabel,_careLabel,_sweepLabel;
    private static Button _confirmBuild;
    private static bool _companionOpen;
    internal static bool Typing => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.GetComponent<InputField>()?.isFocused == true;
    private static DeepSeekCompanion Companion => BetterSupermarketPlugin.Instance?.Companion;

    internal static void OpenCompanion()
    {
        if (!BetterSupermarketPlugin.IsHost || Companion == null) return;
        CloseVisit();
        if (_companionOpen) { TogglePanel(); return; }
        Companion.WorkWorld.PointAtShelf();
        if (_panel == null) BuildPanel();
        if (_panel == null) return;
        if (_page4 == null) BuildCompanionPage();
        _panel.SetActive(true); _backdrop?.SetActive(true);
        ShowPage(4);
        _companionOpen = true;
        CapturePlayer();
        RefreshCompanion();
    }

    internal static void CloseCompanion()
    {
        if (!_companionOpen) return;
        Companion?.CancelConsent();
        Companion?.DropQuote();
        _companionOpen = false;
        if (_page4 != null) _page4.SetActive(false);
    }

    internal static void RefreshCompanion()
    {
        if (!_companionOpen || _binding == null || Companion == null) return;
        _connection.text = Companion.HarnessStatus;
        _linkLabel.text = Companion.LinkLabel;
        _linkHint.text = Companion.LinkHint;
        _statusText.text = (Companion.QuoteReady?Companion.BuildSummary:Companion.Status) + "\n" + Companion.AvatarStatus;
        _preferences.text = Companion.Preferences;
        _workStatus.text = Companion.BuildSummary+"\n"+Companion.WorkStatus;
        _sweepLabel.text=Companion.SweepLabel;
        _confirmBuild.interactable=Companion.QuoteReady;
        _binding.text = Companion.BindingLabel;
        _partnerLabel.text = Companion.PartnerLabel;
        _mindLabel.text = Companion.MindLabel;
        _dispatchLabel.text = Companion.DispatchLabel;
        _careLabel.text = Companion.CareLabel;
        _researchLabel.text = ModText.Get(Companion.AutoResearch ? "自動研究：開" : "自動研究：關");
    }

    private static void BuildCompanionPage()
    {
        _page4 = NewStretch(_panel.transform, "DeepSeekCompanion");
        var parent = _page4.transform;
        NewText(parent, "DeepSeek 娘 · 超市同伴", 22, new Vector2(-315, 292), new Vector2(350, 32), TextAnchor.MiddleLeft);
        var dispatch=AddButton(parent,"自主調度：開",new Vector2(-42,292),new Vector2(178,32),new Color(.14f,.39f,.52f),()=>Companion.ToggleDispatch());
        _dispatchLabel=dispatch.GetComponentInChildren<Text>();
        AddButton(parent, "賣場規劃師", new Vector2(145,292), new Vector2(174,32), new Color(.08f,.43f,.39f), () => ShowPage(7));
        AddButton(parent, "返回", new Vector2(355,292), new Vector2(85,32), new Color(.2f,.35f,.55f), () => ShowPage(1));
        _binding = NewText(parent, "", 15, new Vector2(-100,249), new Vector2(770,28), TextAnchor.MiddleLeft);
        AddButton(parent, "解除綁定", new Vector2(415,249), new Vector2(130,30), new Color(.4f,.3f,.35f), () => Companion.Unbind());
        NewText(parent, "員工編號", 14, new Vector2(-435,212), new Vector2(110,28), TextAnchor.MiddleLeft);
        var index = CompanionInput(parent, new Vector2(-335,212), new Vector2(90,30), "1", 4);
        index.contentType = InputField.ContentType.IntegerNumber;
        AddButton(parent, "綁定員工", new Vector2(-205,212), new Vector2(140,30), new Color(.15f,.4f,.55f), () => {
            if (int.TryParse(index.text, out int number)) Companion.Bind(number - 1);
        });
        var research = AddButton(parent, "自動研究：關", new Vector2(15,212), new Vector2(180,30), new Color(.16f,.44f,.34f), () => Companion.ToggleResearch());
        _researchLabel = research.GetComponentInChildren<Text>();
        AddButton(parent,"停止計畫",new Vector2(230,212),new Vector2(150,30),new Color(.5f,.25f,.3f),()=>Companion.StopWork());
        AddButton(parent,"指向貨架",new Vector2(410,212),new Vector2(150,30),new Color(.2f,.35f,.5f),()=>Companion.SelectShelf());
        _connection = NewText(parent, "", 18, new Vector2(-213,170), new Vector2(534,28), TextAnchor.MiddleLeft);
        _mindLabel=AddButton(parent,"自主思考：關",new Vector2(169,173),new Vector2(200,28),new Color(.22f,.37f,.56f),()=>Companion.ToggleMind()).GetComponentInChildren<Text>();
        _partnerLabel=AddButton(parent,"店長協作：開",new Vector2(380,173),new Vector2(200,28),new Color(.15f,.4f,.55f),()=>Companion.TogglePartner()).GetComponentInChildren<Text>();
        _linkLabel=AddButton(parent,"連接 Harness",new Vector2(-385,142),new Vector2(190,28),new Color(.21f,.37f,.48f),
            ()=>{Companion.ToggleHarness();RefreshCompanion();}).GetComponentInChildren<Text>();
        _linkHint=NewText(parent,"",15,new Vector2(-4,142),new Vector2(542,26),TextAnchor.MiddleLeft);
        var care=AddButton(parent,"貼心提醒：開",new Vector2(380,142),new Vector2(200,28),new Color(.15f,.4f,.55f),()=>Companion.ToggleCare());
        _careLabel=care.GetComponentInChildren<Text>();
        NewText(parent,"商品名稱或編號",16,new Vector2(-385,106),new Vector2(190,30),TextAnchor.MiddleLeft);
        var product=CompanionInput(parent,new Vector2(-130,106),new Vector2(310,32),"",80);
        AddButton(parent,"拿一箱跟我",new Vector2(145,106),new Vector2(210,32),new Color(.16f,.44f,.34f),()=>Companion.BoxCommand("fetch_box",product.text));
        AddButton(parent,"放到所指貨架",new Vector2(370,106),new Vector2(214,32),new Color(.2f,.35f,.55f),()=>Companion.BoxCommand("place_box","selected"));
        NewText(parent, "工作計畫", 16, new Vector2(-421,65), new Vector2(110,30), TextAnchor.MiddleLeft);
        AddButton(parent,"拆除預覽",new Vector2(-285,65),new Vector2(150,30),new Color(.24f,.36f,.55f),()=>{Companion.PreviewBuild();RefreshCompanion();});
        _confirmBuild=AddButton(parent,"確認付費拆除",new Vector2(-103,65),new Vector2(192,30),new Color(.62f,.22f,.14f),()=>{Companion.ConfirmBuild();RefreshCompanion();});
        _confirmBuild.interactable=false;
        NewText(parent, "行為偏好", 16, new Vector2(113,65), new Vector2(174,30), TextAnchor.MiddleLeft);
        var sweep=AddButton(parent,"自動清碎片：關",new Vector2(347,65),new Vector2(255,30),new Color(.14f,.39f,.52f),()=>Companion.ToggleSweep());
        _sweepLabel=sweep.GetComponentInChildren<Text>();
        _workStatus = CompanionReadout(parent, "WorkPlanViewport", new Vector2(-240,-70), new Vector2(470,226), 16);
        _preferences = CompanionReadout(parent, "PreferencesViewport", new Vector2(250,-70), new Vector2(450,226), 16);
        _statusText = NewText(parent, "", 15, new Vector2(0,-248), new Vector2(960,98), TextAnchor.MiddleLeft);
        _binding.supportRichText = _workStatus.supportRichText = _preferences.supportRichText = _statusText.supportRichText = false;
        _page4.SetActive(false);
    }

    private static Text CompanionReadout(Transform parent,string name,Vector2 position,Vector2 size,int fontSize)
    {
        var viewport=NewRect(parent,name,size,position,new Color(.05f,.07f,.1f,.3f));viewport.AddComponent<RectMask2D>();
        var scroll=viewport.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
        var text=NewText(viewport.transform,"",fontSize,Vector2.zero,new Vector2(size.x-12,0),TextAnchor.UpperLeft);
        text.resizeTextForBestFit=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;
        var rect=text.rectTransform;rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(1,1);rect.pivot=new Vector2(.5f,1);
        rect.sizeDelta=new Vector2(-12,0);rect.anchoredPosition=new Vector2(0,-4);
        text.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport=viewport.GetComponent<RectTransform>();scroll.content=rect;return text;
    }

    private static InputField CompanionInput(Transform parent, Vector2 position, Vector2 size, string value, int limit)
    {
        var box = NewRect(parent, "Input", size, position, new Color(.95f,.95f,.95f));
        var input = box.AddComponent<InputField>();
        var text = NewText(box.transform, "", 15, Vector2.zero, size - new Vector2(14,4), TextAnchor.MiddleLeft);
        text.color = Color.black; text.supportRichText = false;
        input.textComponent = text; input.characterLimit = limit; input.text = value;
        return input;
    }
}
