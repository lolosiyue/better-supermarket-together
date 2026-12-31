using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using StarterAssets;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private readonly ConfigEntry<KeyboardShortcut> _key;
    private readonly ConfigEntry<bool> _avatarEnabled;
    private readonly CompanionAvatar _avatar;
    private readonly EmployeeRecordCache _employeeRecord=new EmployeeRecordCache();
    private static readonly string ModelPath=Path.Combine(Path.GetDirectoryName(typeof(DeepSeekCompanion).Assembly.Location),"Companion","DeepSeek-chan.vrm");
    internal string MemoryCounters=>"shelfIds="+WorkWorld.ShelfCount+" avatarResources="+(_avatar==null?0:_avatar.ResourceCount)+
        " inbox="+_harness.Pending+" requests="+_harnessPending.Count+" observations="+_observations.Count;
    private readonly CompanionRiceBreak _riceBreak;
    private readonly CompanionLife _life=new CompanionLife();
    private readonly ConfigEntry<bool> _helpEnabled,_idleGestures;
    private readonly ConfigEntry<bool> _riceEnabled;
    internal bool RiceOwns(NPC_Info employee) => _riceBreak.Owns(employee);
    internal bool NeedsSafeHandoff => _plan.HandingOff || AssistantStaff.Count>0;
    internal readonly CompanionAssistantStaff AssistantStaff=new CompanionAssistantStaff();
    private bool _assistantMode;
    private float _nextAssistantFollow;
    internal CompanionWorkWorld WorkWorld { get; } = new CompanionWorkWorld { CompanionEscort=true };
    internal CompanionStaffWorld StaffWorld { get; } = new CompanionStaffWorld();
    private readonly CompanionPlanRunner _plan = new CompanionPlanRunner();
    private readonly ConfigEntry<bool> _gameChat, _gameChatBroadcast, _gameChatTyping;
    private readonly ConfigEntry<int> _remarksPerHour;
    private readonly CompanionMood _mood = new CompanionMood();
    private readonly CompanionRemarkGate _remarkGate = new CompanionRemarkGate();
    private bool _wasRiot;
    private bool? _wasOpen;
    private int _lastGameDay = -1;
    private float _nextLonely;
    private readonly CompanionStarePolicy _stare = new CompanionStarePolicy();
    private readonly CompanionPresencePolicy _presence = new CompanionPresencePolicy();
    private readonly System.Random _random = new System.Random();
    private Vector3 _lastPlayerPos;
    private Quaternion _lastPlayerLook;
    private readonly CompanionWelcome _welcome=new CompanionWelcome();
    private bool _sessionGreeted, _companyPlan;
    // DeepSeek Harness bridge: when connected, the harness persona is the only brain.
    private readonly ConfigEntry<string> _harnessUrl, _harnessToken;
    private readonly CompanionHarnessClient _harness = new CompanionHarnessClient();
    private readonly List<KeyValuePair<Task<JObject>, Action<JObject>>> _harnessPending = new List<KeyValuePair<Task<JObject>, Action<JObject>>>();
    private float _nextHarnessHello, _nextHarnessState, _nextHarnessConfig, _harnessBudgetAt;
    private double _harnessMood = double.NaN;
    private CompanionToolBudget _harnessBudget;
    private readonly HarnessConsent _consent = new();
    private bool HarnessEnabled => _memory?.HarnessEnabled == true;
    private bool HarnessReady => HarnessEnabled && _harness.Online && _harness.Bound;
    internal string LinkLabel => ModText.Get(HarnessEnabled ? "中斷 Harness" :
        _consent.Confirming(Time.unscaledTime) ? "確認連線" : "連接 Harness");
    internal string LinkHint => ModText.Get(_consent.Confirming(Time.unscaledTime)
        ? "允許分享店況及聊天，模型可能收費。"
        : HarnessEnabled ? (_gameChat.Value ? "房主 T 訊息會傳至 Harness" : "已關閉 T 訊息轉送") : "選用功能，僅在這家店生效。");
    internal void CancelConsent() => _consent.Cancel();
    internal void ToggleHarness()
    {
        if (!BetterSupermarketPlugin.IsHost || _memory == null) return;
        if (!HarnessEnabled && !BetterSupermarketPlugin.EnablePlugin) return;
        if (!_consent.Toggle(_memory, Time.unscaledTime)) return;
        StopHarness();
        CompanionGameChat.Clear();
        Persist();
        if (_memoryWriteFailed && HarnessEnabled) _memory.SetHarness(false);
        Status = HarnessStatus;
    }
    internal string HarnessStatus => !HarnessEnabled
        ? ModText.Get(_consent.Confirming(Time.unscaledTime) ? "允許 Harness 派工及使用外部模型？" : "本機模式 · Harness 已關閉")
        : _harness.Online
        ? ModText.Get(_harness.Bound ? "DSH：已連線" : "DSH：已連線，尚未指定超市對話") : ModText.Get("DSH：未連線");
    private float _nextWorkTick, _nextStaffTick;
    private ModText.Message _lastPlanEvent;
    private int _lastPlanEventVersion=-1;
    private CompanionMemory _memory;
    private string _saveName, _memoryPath, _shopId;
    private readonly List<JObject> _observations = new List<JObject>();
    private NPC_Info _bound;
    private float _nextUiRefresh;
    private ModText.Message _status = "讀取房主商店後可綁定一名員工。";
    private bool _memoryWriteFailed;
    internal string Status { get => _status.ToString()+(_memoryWriteFailed?ModText.Get("（記憶尚未寫入磁碟）"):""); private set => _status = value; }
    internal bool GameChatEnabled => _gameChat.Value;
    internal string SpeakerName => string.IsNullOrWhiteSpace(_memory?.EmployeeName) ? ModText.Get("DeepSeek 娘") : _memory.EmployeeName;
    internal IEnumerable<string> ChatAliases => CompanionChatPolicy.DefaultAliases.Concat(new[] { _memory?.EmployeeName });
    internal string AvatarStatus => ModText.Get(_avatar.Status);
    internal string WorkStatus
    {
        get
        {
            bool english=ModText.English;
            return (_assistantMode ? ModText.Get("助理模式：差事完成後繼續跟隨。\n") : "")
                + _plan.Summary(english)+(WorkWorld.SelectedShelf!=null?"\n"+ModText.FormatFor(english,"指向貨架：{0}",WorkWorld.SelectedShelf):"")+
                "\n"+ModText.FormatFor(english,"其他員工臨時任務：{0}（待交接 {1}）",StaffWorld.Queue.Count,StaffWorld.Queue.WaitingCount)+"\n"+PartnerSummary+"\n"+GrowthSummary+"\n"+DispatchSummary+"\n"+TrainingSummary;
        }
    }
    internal bool AutoFirst => _memory?.AutoFirst == true;
    private NPC_Info _namedEmployee;
    private const string CompanionName = "DeepSeek 娘";
    internal bool AutoResearch { get; private set; }
    private float _nextResearch;
    private ModText.Message _lastDiscovery;
    internal void RecipeUnlocked(int id)
    {
        var unlocked = ManufacturingBase.Instance?.unlockedBaseProducts;
        if (_saveName == null || unlocked == null || id < 0 || id >= unlocked.Length || !unlocked[id]) return;
        _lastDiscovery = new ModText.Message("研究完成，已解鎖：{0}", ProductionAutomation.ManufacturingName(id));
        _status = _lastDiscovery;
        _nextHarnessState = 0;
    }
    internal int BoundIndex => AutoFirst ? (_bound == null ? -1 : 0) : _memory?.EmployeeIndex ?? -1;
    internal NPC_Info BoundEmployee => _bound;
    internal Sprite Portrait => _avatar.Portrait;
    internal bool UseRestCorner => _memory!=null && Behavior.RestCorner && !_plan.Owns && !_assistantMode && !_riceBreak.Active;
    internal float[] RestCorner => _memory?.RestCorner;
    internal void SaveRestCorner(Vector3 point)
    {
        if(_memory==null)return;
        _memory.RestCorner=new[]{point.x,point.y,point.z};Persist();
    }
    private CompanionBehaviorPreferences Behavior => CompanionBehaviorPreferences.Resolve(_memory?.Facts,_helpEnabled.Value,_idleGestures.Value,_riceEnabled.Value);
    internal string Preferences => Behavior.Summary(ModText.English);
    internal string BindingLabel => AutoFirst && _bound == null ? ModText.Get("等待 1 號位員工到職") : _memory == null || BoundIndex < 0 ? ModText.Get("未綁定員工") : ModText.Format("員工 {0}：{1}", BoundIndex + 1, _memory.EmployeeName) + (_bound == null ? ModText.Get("（等待員工載入／需重新綁定）") : " · " + ModText.Get(CompanionProtocol.RoleLabels[Mathf.Clamp(_bound.taskPriority, 0, 7)]));

    internal DeepSeekCompanion(BetterSupermarketPlugin owner, ConfigFile config)
    {
        ConnectPartner();
        StaffWorld.Queue.ConfirmedWork=ObserveWork;
        StaffWorld.Queue.SupportVerified=ReliefObserved;
        AssistantStaff.ConfirmedWork=ObserveWork;
        WorkWorld.StartDebrisStroke=ground=>
        {
            if(!_idleGestures.Value || Behavior.Frequency=="關" || !_avatar.Ready ||
                !CompanionLife.CanPose(_bound,true))return 0f;
            return _avatar.React(CompanionMotionMath.Rubble,ground)?CompanionMotionMath.SweepContact:0f;
        };
        WorkWorld.ServiceStarted=clean=>
        {
            if(_idleGestures.Value && Behavior.Frequency!="關" && _avatar.Ready && CompanionLife.CanPose(_bound))
                _avatar.React(clean?CompanionMotionMath.Clean:CompanionMotionMath.Fix,_bound.transform.position+_bound.transform.forward);
        };
        WorkWorld.PickupObserved=product=>Observe("pickup",product:product);
        _callKey=config.Bind("Companion","CallKey",new KeyboardShortcut(KeyCode.F6,KeyCode.LeftShift),ModText.Description("呼叫同伴過來","Call companion"));
        _quickKey=config.Bind("Companion","QuickKey",new KeyboardShortcut(KeyCode.F6),ModText.Description("準星快捷派工","Context orders at crosshair"));
        _key = config.Bind("Companion", "ChatKey", new KeyboardShortcut(KeyCode.F7), ModText.Description("房主同伴管理面板。", "Keyboard shortcut for the host companion management panel."));
        _avatarEnabled = config.Bind("Companion", "UseDeepSeekAvatar", true, ModText.Description("房主本機顯示另行安裝的 DeepSeek 娘外觀；原生員工動畫仍會運行。", "Show the separately installed DeepSeek avatar locally for the host while retaining native employee animations."));
        _avatar = owner.gameObject.AddComponent<CompanionAvatar>();
        CompanionGameChat.Spoken = line => _avatar.Face.Speak(Time.time, Mathf.Clamp(line.Length * .13f, .6f, 6f));
        _riceBreak=new CompanionRiceBreak(_avatar);
        _avatar.WaveTaskFree=()=>BetterSupermarketPlugin.EnablePlugin &&
            CompanionWavePolicy.TaskFree(_assistantMode,_riceBreak.Active,_plan.Owns,
                !_plan.HandingOff && _plan.Phase==CompanionPlanPhase.Running && _plan.Active?.Role=="rest");
        _helpEnabled=config.Bind("Companion","ProactiveHelp",true,ModText.Description("店長協作開啟時自主巡店、補貨、維修與清潔；關閉協作時只補附近貨架。","When manager assist is enabled, independently inspect, stock, repair and clean. Otherwise help nearby shelves."));
        _idleGestures=config.Bind("Companion","IdleGestures",true,ModText.Description("閒時偶爾伸懶腰、左右看看或整理裙擺；僅本機外觀。","Occasional idle stretching, looking around and smoothing the skirt. Local visual only."));
        _riceEnabled=config.Bind("Companion","RiceEasterEgg",true,ModText.Description("低頻率偷吃一份貨架米商品；每遊戲日最多一次，需同伴休息且空手。","Rarely eat one stocked rice product while the companion is resting and empty-handed; at most once per game day."));
        _gameChat=config.Bind("Companion","GameChat",true,ModText.Description("房主用 T 送出的文字會傳到已綁定的 Harness 對話。","Send host messages from native T chat to the bound Harness session."));
        _gameChatBroadcast=config.Bind("Companion","GameChatBroadcast",false,ModText.Description("同伴回覆讓所有玩家看見；關閉時只有房主本機看見。錯誤訊息永遠只顯示給房主。","Show companion replies to every player; when off only the host sees them. Errors are always host-only."));
        _gameChatTyping=config.Bind("Companion","GameChatTyping",true,ModText.Description("回覆按行分開，每行依長度稍作停頓才出現，像真人打字。","Send reply lines one by one with a pause based on length, like someone typing."));
        _remarksPerHour=config.Bind("Companion","ChatRemarksPerHour",6,new ConfigDescription(
            ModText.Description("每小時最多傳送幾次同伴搭話事件給 Harness，0 為關閉。","Maximum companion remark events sent to Harness per hour. Zero disables them."),new AcceptableValueRange<int>(0,20)));
        _harnessUrl=config.Bind("Companion","HarnessUrl","http://127.0.0.1:18791",ModText.Description("dsh-supermarket-bridge 的本機網址；只接受 127.0.0.1／localhost 的 http。","Loopback URL of dsh-supermarket-bridge; only http on 127.0.0.1/localhost is accepted."));
        _harnessToken=config.Bind("Companion","HarnessTokenFile","",ModText.Description("橋接金鑰檔路徑；留空使用 %USERPROFILE%/.dsh/plugin-data/dsh-supermarket-bridge/token。","Bridge token file; empty uses %USERPROFILE%/.dsh/plugin-data/dsh-supermarket-bridge/token."));
    }

    internal void Tick()
    {
        if (!BetterSupermarketPlugin.IsHost || GameData.Instance == null) { Reset(); return; }
        string saveName = FsmVariables.GlobalVariables.GetFsmString("CurrentFilename")?.Value;
        if (string.IsNullOrWhiteSpace(saveName)) { if (_saveName != null) Reset(); return; }
        if (_saveName != saveName)
        {
            Reset();
            _saveName = saveName;
            _shopId = CompanionProtocol.SaveKey(saveName);
            _memoryPath = Path.Combine(Paths.ConfigPath, "BetterSupermarketTogether.Companion", _shopId + ".json");
            try { _memory = CompanionMemory.Load(_memoryPath); Status = "已載入商店設定。"; }
            catch (Exception) { Status = "記憶檔無法讀取，已保留原檔。請先備份並修復或移走該 JSON 檔再重進商店。"; }
        }
        if (BetterSupermarketPlugin.EnablePlugin) CompanionGameChat.Tick();
        else CompanionGameChat.Clear();
        var employee = ResolveEmployee(out string prefab);
        if (_bound != null && employee != _bound) { SettingsPanelUI.CloseQuick(); _assistantMode=false;WorkWorld.HoldOriginalRole=false;AssistantStaff.Reset();_plan.Reset(WorkWorld);StaffWorld.Queue.CancelAll();_riceBreak.Abort();_avatar.StopIdlePose();_life.Defer(); }
        if(_bound!=employee)
        {
            ResetBuilding();
            _moments=new CompanionMoments();_nextReaction=0;_returnNodUntil=0;_careCount=0;
            StopArea();_areaRunning=false;_marked=null;_chatAim=null;
        }
        if(_bound!=employee)ResetPartner();
        if(_bound!=employee || !BetterSupermarketPlugin.EnablePlugin)_training.Detach();
        _bound = employee;
        WorkWorld.Bind(_bound);
        _avatar.WaitingForOrder=WorkWorld.Waiting;
        _avatar.Bind(_avatarEnabled.Value ? _bound : null, ModelPath);
        if (_bound != null && BetterSupermarketPlugin.EnablePlugin)
        {
            if (AutoFirst && _bound != _namedEmployee)
            {
                _namedEmployee = _bound;
                if (_bound.NPCName != CompanionName)
                    EmployeeNaming.Rename(NPC_Manager.Instance, 0, CompanionName, false);
                else
                    EmployeeNaming.Persist(NPC_Manager.Instance, 0, CompanionName);
            }
            if (_memory.SyncEmployee(prefab, _bound.NPCName)) Persist();
            TickVisits();
        }
        if(_callKey.Value.IsDown() && !CompanionInputCapture.Blocked && _bound!=null && !SettingsPanelUI.PanelOpen)
            Quick("come",null,"");
        else if(SettingsPanelUI.QuickOpen && (_quickKey.Value.IsDown() || _bound==null || !BetterSupermarketPlugin.EnablePlugin))
            SettingsPanelUI.CloseQuick();
        else if(_quickKey.Value.IsDown() && !CompanionInputCapture.Blocked && _bound!=null && BetterSupermarketPlugin.EnablePlugin && Time.timeScale>0)
            SettingsPanelUI.OpenQuick(CompanionAim.Capture(WorkWorld));
        else if (_key.Value.IsDown() && !SettingsPanelUI.Typing && !SettingsPanelUI.QuickOpen) SettingsPanelUI.OpenCompanion();
        if (!BetterSupermarketPlugin.EnablePlugin)
        {
            ResetBuilding();StopArea();_moments.ClearReturn();
            AutoResearch = false;
            _assistantMode=false;WorkWorld.HoldOriginalRole=false;AssistantStaff.Cancel();
            if(_plan.Owns)
            {
                _plan.Cancel();
                if(_bound!=null && Time.timeScale>0 && !NPC_Manager.Instance.employeesOnRiot)_plan.Tick(Time.time,WorkWorld);
            }
            StaffWorld.Queue.CancelAll();
            _riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();
        }
        else if(_bound!=null && Time.timeScale>0)
        {
            if(Time.unscaledTime>=_nextWorkTick)
            {
                _nextWorkTick=Time.unscaledTime+.2f;
                if(!NPC_Manager.Instance.employeesOnRiot)
                {
                    TickShop();
                    bool hadBox=WorkWorld.Carrying;
                    _plan.Tick(Time.time,WorkWorld);
                    if(hadBox!=WorkWorld.Carrying)_nextHarnessState=0;
                    if(!_plan.Owns)_areaRunning=false;
                    if (AutoResearch && !_plan.Owns && !_assistantMode && !_riceBreak.Active && Time.time >= _nextResearch && WorkWorld.Safe)
                    {
                        _nextResearch = Time.time + 10;
                        _status = QueueResearch(null, true).Notice;
                    }
                    if(_assistantMode && !_plan.Owns && Time.time>=_nextAssistantFollow)
                    { _nextAssistantFollow=Time.time+10;_companyPlan=false;_plan.Replace(new List<CompanionStep>{new CompanionStep{Kind="follow"}},false);_plan.Tick(Time.time,WorkWorld); }
                }
                if(WorkWorld.TakeExternalEvent()){StopArea();_moments.ClearReturn();_assistantMode=false;WorkWorld.HoldOriginalRole=false;}
                if((_plan.Phase==CompanionPlanPhase.Completed || _plan.Phase==CompanionPlanPhase.Failed) && _lastPlanEventVersion!=_plan.EventVersion && _companyPlan)
                {
                    _lastPlanEventVersion = _plan.EventVersion;
                    _companyPlan = false;
                    if (_plan.Phase == CompanionPlanPhase.Completed) Observe("company");
                }
                else if((_plan.Phase==CompanionPlanPhase.Completed || _plan.Phase==CompanionPlanPhase.Failed) && _lastPlanEventVersion!=_plan.EventVersion)
                {
                    if(_plan.Automatic && _plan.Active?.Support==true && _plan.Phase==CompanionPlanPhase.Completed)
                    {
                        int role=Array.IndexOf(CompanionProtocol.Roles,_plan.Active.Role);
                        if(role>0 && CompanionTrainingSession.Raw(_bound,role-1)>WorkWorld.InitialXp)ReliefObserved(role);
                    }
                    CheckDutyResult();
                    PartnerResult();
                    _lastPlanEvent=_plan.Status;_lastPlanEventVersion=_plan.EventVersion;
                    if(_plan.Active?.Order is DemolitionJob site)
                    {
                        _lastSiteResult=_status=_plan.Status;_nextHarnessState=0;
                        if(_plan.Phase==CompanionPlanPhase.Failed)_nextSweep=Time.time+60;
                        if(site.Paid && GameChatEnabled)CompanionGameChat.Notice(SpeakerName,_plan.Status.ToString());
                    }
                    if(!_plan.MoreSteps)
                    {
                        if(!_plan.Automatic && (_plan.Active?.Order is CompanionOrder job && job.To!="patrol" || _plan.Active?.Kind=="carry"))
                            CompanionGameChat.Notice(SpeakerName,_plan.Status.ToString());
                        PlanFeeling(_plan.Phase==CompanionPlanPhase.Completed,_plan.Automatic,_plan.Status.WireText);
                    }
                }
            }
        }
        if(NPC_Manager.Instance!=null && Time.timeScale>0 && Time.unscaledTime>=_nextStaffTick)
        {
            _nextStaffTick=Time.unscaledTime+.2f;
            TickPartner();
            TickSweep();
            TickDispatch();
            TickDuty();
            TrainingTick();
            TickCare();
            StaffWorld.Queue.Tick(Time.time,StaffWorld);
            if(!NPC_Manager.Instance.employeesOnRiot)AssistantStaff.Tick(BetterSupermarketPlugin.EnablePlugin);
            foreach(var notice in StaffWorld.Queue.Drain()) _status = notice;
            var behavior=Behavior;
            if(!behavior.Help && !_areaRunning && _plan.Automatic && _plan.Active?.OneDelivery==true && !_plan.HandingOff)_plan.Cancel();
            TickMoments(behavior);
            var help=_avatar.ReactingToVisit ? null : _life.Tick(_bound,BetterSupermarketPlugin.EnablePlugin && !DispatchPaused && !PartnerBusy && (!PartnerActive || !_urgent && _duty==null) && !AreaActive && !_plan.Owns && !_assistantMode && !_riceBreak.Active,
                BetterSupermarketPlugin.EnablePlugin && !_riceBreak.Active,behavior,WorkWorld,_avatar,_mood.Energy<40,!GameData.Instance.isSupermarketOpen,
                _presence.IdleFor(Time.unscaledTime)>=300,DispatchEnabled && !DispatchPaused ? _memory?.Growth:null,PartnerActive);
            if(help!=null)
            {
                _companyPlan=help.Company;_lastPlanEvent=null;_plan.Replace(new List<CompanionStep>{help},true);_plan.Tick(Time.time,WorkWorld);
            }
            var snack=_riceBreak.Tick(_bound,BetterSupermarketPlugin.EnablePlugin && behavior.Rice && !_avatar.ReactingToVisit && _bound!=null &&
                !_plan.Owns && !_assistantMode && !NPC_Manager.Instance.employeesOnRiot);
            if(snack!=null) { _avatar.Face.Express(Time.time,"happy",.8f,4);Feel("You secretly ate a bowl of rice from the shelf: "+snack.WireText,10,15,true); }
            if(_bound!=null && Time.timeScale>0){TickMood();TickPresence(behavior);}
            else _avatar.GazeAvailable=false;
        }
        TickHarness();
        if (Time.unscaledTime >= _nextUiRefresh) { _nextUiRefresh = Time.unscaledTime + .2f; SettingsPanelUI.RefreshCompanion(); }
    }

    private void Feel(string description,double mood,double energy,bool remark)
    {
        _mood.Event(Time.time,description,mood,energy);
        if(!remark || !_gameChat.Value || _remarksPerHour.Value<=0)return;
        if(HarnessReady && BetterSupermarketPlugin.EnablePlugin)
        {
            // She decides in her own session whether the event is worth a line (or SKIP).
            if(!_remarkGate.Ready(Time.unscaledTime,_remarksPerHour.Value))return;
            _remarkGate.Used(Time.unscaledTime);
            HarnessPost("event",new JObject{["text"]=description},null);
        }
    }

    private void PlanFeeling(bool done,bool automatic,string status)
    {
        if(automatic){if(done)Feel("You finished some work on your own: "+status,3,0,false);return;}
        if (done)
        {
            Observe("task");
            if(!_assistantMode && _plan.Active!=null && _plan.Active.Kind!="follow" && _plan.Active.Role!="rest" &&
                _plan.Active.Kind!="guide" && _plan.Active.Order is not CompanionOrder {To:"give"})
                _moments.Completed(Time.time);
        }
        _avatar.Face.Express(Time.time,done?"happy":"sad",done?.65f:.6f,done?3:4);
        Feel((done?"You finished the work the player asked for: ":"You could not finish the work the player asked for: ")+status,done?8:-8,0,true);
    }

    private void RestingFace()
    {
        var face=_avatar.Face;face.Tired=_mood.Energy<40;
        double mood=_mood.Mood;
        if(_mood.Energy<15)face.SetBase("relaxed",.55);
        else if(_mood.Energy<40)face.SetBase("relaxed",.35);
        else if(HarnessReady && !double.IsNaN(_harnessMood))
        {
            string emotion=CompanionHarnessProtocol.MoodEmotion(_harnessMood,out double intensity);
            face.SetBase(emotion,intensity);
        }
        else if(_mood.Lonely(Time.time))face.SetBase("sad",.25);
        else if(mood>=40)face.SetBase("happy",.35);
        else if(mood>=10)face.SetBase("happy",.15);
        else if(mood<=-15)face.SetBase("sad",.35);
        else face.SetBase(null,0);
    }

    private void TickMood()
    {
        bool working=_bound.equippedItem!=0 || _bound.state>1 && _bound.state!=10;
        _mood.Observe(Time.time,working,GameData.Instance.gameDay);
        RestingFace();
        WorkWorld.FollowDistance=2.2f;
        bool open=GameData.Instance.isSupermarketOpen;
        if(_wasOpen.HasValue && _wasOpen.Value!=open)Feel(open?"The store just opened for the day.":"The store just closed for the day.",open?3:5,0,true);
        _wasOpen=open;
        int dayNow=GameData.Instance.gameDay;
        if(_lastGameDay<0)_lastGameDay=dayNow;
        else if(dayNow!=_lastGameDay && BetterSupermarketPlugin.EnablePlugin && HarnessReady)
        {
            _lastGameDay=dayNow;
            HarnessPost("event",new JObject{["text"]="A new day has begun (day "+dayNow+"). This is a status notice only. Leave opening and staffing to the player."},null);
        }
        else _lastGameDay=dayNow;
        bool riot=NPC_Manager.Instance.employeesOnRiot;
        if(riot && !_wasRiot)_avatar.Face.Express(Time.time,"angry",.45f,5);
        if(riot && !_wasRiot)Feel("The employees just went on strike.",-10,0,true);
        _wasRiot=riot;
        var player=FirstPersonController.Instance;
        if(Time.unscaledTime>=_nextLonely && _mood.Lonely(Time.time) && player!=null && (player.transform.position-_bound.transform.position).sqrMagnitude<25)
        { _nextLonely=Time.unscaledTime+1800;Feel("The player is right next to you but has not talked to you for a long while.",-2,0,true); }
    }

    // Eye contact, greetings and stare reactions from what the host's camera actually sees.
    private void TickPresence(CompanionBehaviorPreferences behavior)
    {
        var player=FirstPersonController.Instance;var camera=Camera.main;
        if(player==null || camera==null){_avatar.GazeAvailable=false;return;}
        Vector3 eye=camera.transform.position,position=player.transform.position;var look=camera.transform.rotation;
        bool active=PartnerBusy || SettingsPanelUI.PanelOpen || (position-_lastPlayerPos).sqrMagnitude>.0025f || Quaternion.Angle(look,_lastPlayerLook)>1.5f;
        _lastPlayerPos=position;_lastPlayerLook=look;
        double away=_presence.Observe(Time.unscaledTime,active);
        if(!_sessionGreeted)
        {
            _sessionGreeted=true;
            const string text="The player just started playing in the store today.";
            if(behavior.GreetOn){Observe("greeting");_welcome.Begin(Time.unscaledTime);Feel(text,4,0,true);}
            else _mood.Event(Time.time,text,4);
        }
        else if(away>0)
        {
            string text="The player just came back after being away for about "+Math.Max(3,(int)(away/60))+" minutes.";
            if(behavior.GreetOn){Observe("greeting");_welcome.Begin(Time.unscaledTime);Feel(text,6,0,!OfferReturnBrief());}
            else _mood.Event(Time.time,text,6);
        }
        var body=_bound.transform;
        Vector3 head=body.position+body.up*1.45f,toHer=head-eye;float distance=toHer.magnitude;
        bool sight=distance<12 && distance>.6f && Visible(eye,head,player);
        if(sight && distance<3.5f && behavior.Gaze && BetterSupermarketPlugin.EnablePlugin &&
            !NPC_Manager.Instance.employeesOnRiot && !_riceBreak.Active &&
            Vector3.Dot(camera.transform.forward,toHer)>.6f*distance)
            WorkWorld.FaceHostAtRest(position);
        float facing=Vector3.Angle(body.forward,Vector3.ProjectOnPlane(-toHer,body.up));
        _avatar.GazeAvailable=behavior.Gaze && BetterSupermarketPlugin.EnablePlugin && sight && distance<5 && facing<CompanionRigPolicy.GazeCone;
        _avatar.GazeWorking=!CompanionLife.Idle(_bound);
        bool gesture=BetterSupermarketPlugin.EnablePlugin && _avatar.CanIdlePose && _bound.equippedItem==0 && !_bound.employeeDismissed;
        if(_welcome.Take(Time.unscaledTime,behavior.GreetOn && BetterSupermarketPlugin.EnablePlugin,
            _avatar.Ready && sight && distance<10 && facing<CompanionRigPolicy.GazeCone))
        {
            bool wave=gesture && _avatar.BeginIdlePose(5,eye);
            _avatar.Face.Express(Time.time,"happy",wave?.8f:.55f,wave?3:1.4f);
        }
        PartnerGreeting(sight && distance<3 && facing<70,eye,behavior);
        bool staring=sight && distance<6 && !SettingsPanelUI.PanelOpen && Vector3.Angle(camera.transform.forward,toHer)<7;
        if(_stare.Observe(Time.unscaledTime,staring && behavior.StareOn && gesture))
        {
            bool shy=_random.NextDouble()<.5;
            _avatar.BeginIdlePose(shy?6:7,eye);
            _avatar.Face.Express(Time.time,shy?"happy":"surprised",shy?.55f:.35f,shy?2.4f:2f);
            Feel("The player kept looking straight at you for a while.",3,0,_random.NextDouble()<.3);
        }
    }

    private bool Visible(Vector3 from,Vector3 to,FirstPersonController player)
    {
        if(!Physics.Linecast(from,to,out var hit,~0,QueryTriggerInteraction.Ignore))return true;
        return hit.transform.IsChildOf(_bound.transform) || hit.transform.IsChildOf(player.transform);
    }

    private NPC_Info ResolveEmployee(out string prefab, int? manualIndex = null)
    {
        prefab = null;
        var npc = NPC_Manager.Instance;
        int index = manualIndex ?? _memory?.DesiredIndex ?? -1;
        if (_memory == null) return null;
        if (npc == null || !npc.isServer || !npc.initialEmployeesSpawnIsFinished || index < 0 ||
            npc.employeesArray == null || index >= npc.employeesArray.Length || npc.employeesArray[index] == null ||
            npc.hiredEmployeesData == null || index >= npc.hiredEmployeesData.Length) return null;
        prefab = _employeeRecord.Prefab(npc.hiredEmployeesData[index]);
        if (prefab == null) return null;
        bool restoreManual = !manualIndex.HasValue && !AutoFirst;
        if (restoreManual && prefab != _memory.EmployeePrefab) return null;
        var result = npc.employeesArray[index].GetComponent<NPC_Info>();
        if (result == null || !result.isEmployee || result.employeeDismissed) return null;
        // During a live session the object is authoritative, allowing native renames.
        if (restoreManual && _bound != result && result.NPCName != _memory.EmployeeName) return null;
        return result;
    }

    internal void Bind(int index)
    {
        var employee = ResolveEmployee(out string prefab, index);
        if (!BetterSupermarketPlugin.EnablePlugin || employee == null)
        { Status = "請先啟用插件，並選擇已載入的在職員工。"; return; }
        if(!FinishSiteBeforeBinding() || !CanChangeDispatchBinding())return;
        ResetBuilding();
        _assistantMode=false;WorkWorld.HoldOriginalRole=false;AssistantStaff.Cancel();_plan.Reset(WorkWorld);
        StaffWorld.Queue.CancelAll();_riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();
        _lastPlanEvent=null;_lastPlanEventVersion=-1;
        _training.Detach();
        _memory.SelectEmployee(index);
        _namedEmployee = null; AutoResearch = false;
        _memory.SyncEmployee(prefab, employee.NPCName);
        _bound = employee;
        WorkWorld.Bind(employee);
        TrainingTick();
        _status = new ModText.Message("已綁定 {0}。", new ModText.LiveArgument(() => BindingLabel));
        Persist();
    }

    internal void Unbind(bool dismissed = false)
    {
        if(!dismissed && (!FinishSiteBeforeBinding() || !CanChangeDispatchBinding()))return;
        ResetBuilding();
        if (!BetterSupermarketPlugin.IsHost || _memory == null) return;
        _assistantMode=false;WorkWorld.HoldOriginalRole=false;AssistantStaff.Cancel();_plan.Reset(WorkWorld);
        StaffWorld.Queue.CancelAll();_riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();
        _lastPlanEvent=null;_lastPlanEventVersion=-1;
        _training.Detach();
        _bound = null;
        _avatar.Clear();
        _namedEmployee = null; AutoResearch = false;
        _memory.ClearEmployee(dismissed);
        Status = "已解除綁定，員工繼續目前職務。";
        Persist();
    }

    internal void Dismissed(int index) { if (BoundIndex == index) Unbind(true); }

    internal void ToggleResearch()
    {
        if (!BetterSupermarketPlugin.EnablePlugin || _bound == null) { Status = "請先啟用插件，並選擇已載入的在職員工。"; return; }
        _status = Research(AutoResearch ? "stop" : "auto", null).Notice;
    }

    private CompanionToolResult Research(string action, int? product)
    {
        if (action == "inspect")
        {
            var report = CompanionResearch.Inspect(AutoResearch);
            report["last_recipe_unlock"] = _lastDiscovery?.WireText;
            return new CompanionToolResult("已查閱研究機台。", report.ToString(Newtonsoft.Json.Formatting.None));
        }
        if (action == "stop")
        {
            AutoResearch = false;
            if (_plan.ResearchPending) _plan.Cancel();
            return "已停止送樣，機台內的研究會繼續。";
        }
        if (action == "auto")
        {
            if (_assistantMode) return "請先結束跟隨，再開啟自動研究。";
            AutoResearch = true;
            _nextResearch = 0;
            return "已開啟自動研究，工作交接後會從倉庫選取素材。";
        }
        return QueueResearch(product, false);
    }

    private CompanionToolResult QueueResearch(int? product, bool automatic)
    {
        var error = CompanionResearch.Select(_bound, product, out var job);
        if (error != null) return error;
        return QueuePlan(new List<CompanionStep> { new CompanionStep { Kind="research", Product=job.Product } }, automatic);
    }

    private CompanionToolResult Execute(string name, JObject args)
    {
        if(name=="assistant_task")return AssistantTask((string)args["action"],(string)args["query"]);
        if(name=="inspect_staff")
        {
            var data=StaffWorld.Inspect((string)args["query"],(int)args["offset"]);
            return new CompanionToolResult(new ModText.Message("已查閱員工名單，符合 {0} 人；顯示第 {1} 頁。",(int)data["total"],(int)args["offset"]/20+1),data.ToString(Newtonsoft.Json.Formatting.None));
        }
        if(name=="assign_staff")
        {
            if(!CompanionStaffOrder.TryParse(args,out var orders))return "員工派工格式無效，未執行任何指令。";
            var result=StaffWorld.Queue.Enqueue(orders,Time.time,StaffWorld);
            foreach(var order in orders)
                if(StaffWorld.Queue.Contains(order.Id) && !StaffWorld.Queue.IsSupport(order.Id))ProtectManual(StaffWorld.IndexOf(order.Id));
            return result;
        }
        if(name=="cancel_staff")
        {
            if(NPC_Manager.Instance?.employeesArray!=null)
                for(int i=0;i<NPC_Manager.Instance.employeesArray.Length;i++)if(i!=BoundIndex)ProtectManual(i);
            StaffWorld.Queue.CancelAll();return "已取消其他員工臨時派工；已開始的工作會在安全交接後恢復原職。";
        }
        if(name=="inspect_planner")return InspectPlanner((string)args["query"],(int)args["offset"]);
        if(name=="inspect_zones")
        {
            var plan=WorkWorld.ReadMarket();
            var data=plan.Inspect((string)args["query"],(int)args["offset"],ModText.English);
            return new CompanionToolResult(new ModText.Message("已查閱賣場分區，符合 {0} 款商品。",(int)data["total"]),data.ToString(Newtonsoft.Json.Formatting.None));
        }
        if(name=="inspect_shop")
        {
            var data=WorkWorld.Inspect((string)args["query"],(int)args["offset"]);
            return new CompanionToolResult(new ModText.Message("已查閱商店資料，符合 {0} 列；顯示第 {1} 頁。",(int)data["total"],(int)args["offset"]/20+1),data.ToString(Newtonsoft.Json.Formatting.None));
        }
        if (name == "research") return Research((string)args["action"], (int?)args["product_id"]);
        if (name == "store_control") return CompanionStoreControl.Run((string)args["action"]);
        if (name == "priority_layouts")
        {
            switch ((string)args["action"])
            {
                case "list": return new CompanionToolResult(new ModText.Message("已查閱員工職責設定。"), CompanionPriorityLayouts.List().ToString(Newtonsoft.Json.Formatting.None));
                case "load": return CompanionPriorityLayouts.Load((int)args["slot"]);
                case "save": return CompanionPriorityLayouts.Save((int)args["slot"]);
                case "set_all": return CompanionPriorityLayouts.SetAll((string)args["role"]);
            }
            return "未知的優先設定操作，未執行任何指令。";
        }
        if(name=="cancel_plan"){StopWork();return "已停止臨時計畫，安全交接後恢復原職。";}
        if(name=="set_plan")
        {
            if(!CompanionStep.TryParse(args,false,out var steps))return "計畫格式無效，未排入任何工作。";
            return QueuePlan(steps);
        }
        if (name == "set_behavior")
        {
            string fact = ((string)args["fact"]).Trim();
            if (!CompanionBehaviorPreferences.Store(_memory.Facts,fact,out string saved)) return "行為偏好已滿。";
            return new ModText.Message("已設定：{0}", saved);
        }
        if (name == "reset_behavior")
        {
            int index = _memory.Facts.FindIndex(x => CompanionBehaviorPreferences.Parse(x, out var key, out _) && key == (string)args["key"]);
            if (index < 0) return "沒有此行為偏好。";
            CompanionBehaviorPreferences.Forget(_memory.Facts,index); return "已移除指定偏好。";
        }
        return AssignRole((string)args["role"]);
    }

    private CompanionToolResult AssignRole(string role) =>
        QueuePlan(new List<CompanionStep> { CompanionStep.ForRole(role) });

    internal void BoxCommand(string action,string query)
    {
        if(!BetterSupermarketPlugin.IsHost || !BetterSupermarketPlugin.EnablePlugin || _memory==null)return;
        _status=AssistantTask(action,query).Notice;
        _nextHarnessState=0;
    }
    private CompanionToolResult AssistantTask(string action,string query)
    {
        if(ResolveEmployee(out _)==null || NPC_Manager.Instance.employeesOnRiot)return "員工目前不可用。";
        if(action=="partner_status")return new ModText.Message("{0}",PartnerSummary);
        if(action=="partner_on" || action=="partner_off")return SetPartner(action=="partner_on");
        if(action=="training_status")return new ModText.Message("{0}",TrainingSummary);
        if(action=="debris_on" || action=="debris_off")return SetSweep(action=="debris_on");
        if(action=="debris_status")return new ModText.Message("{0}",BuildSummary);
        if(action=="dispatch_on" || action=="dispatch_off")return SetDispatch(action=="dispatch_on");
        if(action=="dispatch_status")return new ModText.Message("{0}",GrowthSummary+"\n"+DispatchSummary);
        if(action=="return"){StopWork();return "助理模式已結束，安全交接後恢復原職。";}
        if(action=="follow" && WorkWorld.HasBox)
        {
            ManualBoxControl();
            _assistantMode=true;WorkWorld.HoldOriginalRole=true;
            return WorkWorld.Redirect("hold",default);
        }
        if(action=="follow" && BoxPending && !_plan.HandingOff)return _plan.Status;
        if(action=="follow") return QueuePlan(new List<CompanionStep>{new CompanionStep{Kind="follow"}});
        if(action=="fetch_box")
        {
            if(BoxPending)return "已有取箱任務，請先上架或停止計畫。";
            var problem=WorkWorld.ResolveBox(query,out int product);
            if(problem!=null)return problem;
            return QueuePlan(new List<CompanionStep>{new CompanionStep{Kind="carry",Product=product}});
        }
        if(action=="place_box")
        {
            if(_plan.HandingOff || !BoxPending)return "請先讓我去倉庫拿一箱商品。";
            var notice=WorkWorld.PlaceBox(query);
            if(!WorkWorld.HasBox)ManualBoxControl();
            return notice;
        }
        if(CompanionActions.Quick(action))return Command(action,query,_chatAim);
        var target=WorkWorld.Locate(query,out var report,out string error);
        if(action=="inspect" && target==null)return new CompanionToolResult(new ModText.Message("{0}",error),error+"\n"+report.ToString());
        if(action=="inspect")return new CompanionToolResult(new ModText.Message("已查閱商店資料，符合 {0} 列；顯示第 {1} 頁。",((JArray)report["matches"]??new JArray()).Count,1),report.ToString());
        if(target==null)return new CompanionToolResult(new ModText.Message("{0}",error),error+"\n"+report.ToString());
        if(action=="delegate")return AssistantStaff.Dispatch(WorkWorld,target,this);
        if(action=="guide")target.Kind="guide";
        return QueuePlan(new List<CompanionStep>{target});
    }
    private CompanionToolResult QueuePlan(List<CompanionStep> steps, bool automatic = false)
    {
        if(ResolveEmployee(out _)==null || NPC_Manager.Instance==null || NPC_Manager.Instance.employeesOnRiot)
            return "未接受計畫：員工不可用或罷工中。";
        if(_assistantMode && steps.Any(x=>x.Kind=="work" && x.Continuous))return "助理模式下請使用有限差事；先叫我回原本工作才能永久改職責。";
        var error=WorkWorld.Validate(steps);
        if(error!=null)return new ModText.Message("計畫未被接受：{0}",error);
        if(steps.Any(x=>x.Kind=="follow" && x.Seconds==0)){_assistantMode=true;WorkWorld.HoldOriginalRole=true;}
        _riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();
        if(!automatic)PlayerPlan(steps);
        if(!automatic)_dispatch.Protect(BoundIndex,steps.Any(x=>x.Continuous && x.Kind=="work")?double.PositiveInfinity:Time.time+120);
        _areaRunning=false;_moments.ClearReturn();
        _lastPlanEvent=null;_companyPlan=false;_plan.Replace(steps,automatic);
        _plan.Tick(Time.time,WorkWorld);
        var label = steps.Count == 1 ? steps[0].Label : new ModText.Message("{0}（另有 {1} 步）",steps[0].Label,steps.Count-1);
        ModText.Message notice = _plan.Phase == CompanionPlanPhase.Failed ? _plan.Status :
            _plan.Phase == CompanionPlanPhase.Completed ? _plan.Status :
            new ModText.Message(_plan.Phase == CompanionPlanPhase.Waiting ? "交接後開始：{0}" : "已開始：{0}", label);
        return new CompanionToolResult(notice,notice.WireText+"\n"+string.Join(" → ",steps.Select(x=>x.Label.WireText))+"\n"+_plan.Summary(true));
    }
    internal void StopWork()
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return;
        ResetBuilding();
        PauseDispatch();
        DiscardPartnerJobs();
        StopCompanionWork();
        AssistantStaff.Cancel();
        StaffWorld.Queue.CancelAll();
    }
    private void StopCompanionWork()
    {
        _dispatch.Protect(BoundIndex,Time.time+120);
        StopArea();
        _moments.ClearReturn();
        _riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();
        _assistantMode=false;WorkWorld.HoldOriginalRole=false;
        AutoResearch = false;
        _plan.Cancel();
        Status="已停止臨時計畫，安全交接後恢復原職。";
    }
    internal void SelectShelf() { _status=WorkWorld.PointAtShelf(); }
    internal void ExternalRoleChange(int index)
    {
        ProtectManual(index);
        if(index==BoundIndex && !WorkWorld.ChangingNativeRole){AutoResearch=false;StopArea();_moments.ClearReturn();}
        if(index==BoundIndex){_riceBreak.Abort();_avatar.StopIdlePose();_life.Defer();}
        if(AssistantStaff.ChangingRole)return;
        AssistantStaff.External(index);
        if(StaffWorld.ChangingNativeRole)return;
        StaffWorld.ExternalChange(index);
        if(!BetterSupermarketPlugin.IsHost || index<0 || index!=BoundIndex || WorkWorld.ChangingNativeRole)return;
        _assistantMode=false;WorkWorld.HoldOriginalRole=false;
        WorkWorld.ExternalChange();_plan.Reset(WorkWorld);
        Status="職務已由原生介面更改，同伴計畫已停止。";
    }
    private void Persist()
    {
        if (_memory == null || _memoryPath == null) return;
        try { _memory.Save(_memoryPath); _memory.Growth.Saved(); _memory.Training.Saved(); _memoryWriteFailed = false; }
        catch (Exception) { _memoryWriteFailed = true; Status = "商店設定未能寫入磁碟。"; }
    }
    internal void Reset()
    {
        CancelConsent();
        ResetPartner();
        if (_saveName == null && !_harness.Polling) return;
        _assistantMode=false;WorkWorld.HoldOriginalRole=false;AssistantStaff.Reset();_plan.Reset(WorkWorld);WorkWorld.Bind(null);WorkWorld.ClearTargets();
        StaffWorld.Reset();_riceBreak.Reset();_life.Reset();
        _nextWorkTick=_nextStaffTick=0;_lastPlanEvent=null;_lastPlanEventVersion=-1;
        SettingsPanelUI.CloseVisit();
        _visits = new CompanionVisitPolicy();
        _observations.Clear(); _shopId = null; _lastDiscovery = null; _namedEmployee = null; AutoResearch = false;
        SettingsPanelUI.ClosePlanner();_plannerWatch=new PlannerWatch();_plannerChange=null;
        ResetOrders();
        _training.Detach();_trainingSaveAt=0;
        if(_memory?.Growth.Dirty==true || _memory?.Training.Dirty==true)Persist();
        ResetCare();
        ResetBuilding();
        ResetDispatch();
        _areaRunning=false;
        _employeeRecord.Reset();
        _bound = null; _saveName = _memoryPath = null; _memory = null;
        _nextUiRefresh = 0;
        _memoryWriteFailed = false;
        _avatar.Clear();CompanionGameChat.Clear();_avatar.Face.Reset();
        _mood.Reset();_remarkGate.Reset();_wasOpen=null;_lastGameDay=-1;_wasRiot=false;_nextLonely=0;
        _stare.Reset();_presence.Reset();_welcome.Clear();_sessionGreeted=false;_companyPlan=false;_avatar.GazeAvailable=false;
        WorkWorld.FollowDistance=2.2f;
        StopHarness();
        SettingsPanelUI.CloseCompanion();
    }
    internal void Dispose()
    {
        Reset();
        if(_avatar!=null)_avatar.WaveTaskFree=null;
        CompanionGameChat.Spoken=null;
        _harness.Dispose();
    }

    // ---------------- DeepSeek Harness bridge ----------------

    private void StopHarness()
    {
        ResetMind();
        _harness.Stop();
        _harnessPending.Clear();
        _observations.Clear();
        _harnessMood = double.NaN;
        _harnessBudget = null;
        _nextHarnessConfig = _nextHarnessHello = _nextHarnessState = 0;
    }

    private void TickHarness()
    {
        if (!HarnessEnabled || !BetterSupermarketPlugin.EnablePlugin)
        {
            if (_harness.Polling || _harnessPending.Count != 0 || _observations.Count != 0) StopHarness();
            return;
        }
        float now=Time.unscaledTime;
        if(now>=_nextHarnessConfig)
        {
            _nextHarnessConfig=now+10;
            _harness.Configure(_harnessUrl.Value,CompanionHarnessClient.ReadToken(_harnessToken.Value));
        }
        _harness.EnsurePolling();
        for(int i=_harnessPending.Count-1;i>=0;i--)
        {
            var pending=_harnessPending[i];
            if(!pending.Key.IsCompleted)continue;
            _harnessPending.RemoveAt(i);
            var result=pending.Key.Status==TaskStatus.RanToCompletion?pending.Key.Result:null;
            try{pending.Value?.Invoke(result);}catch(Exception error){BetterSupermarketPlugin.Log.LogWarning("Harness callback failed: "+error.GetType().Name);}
        }
        if (!_harness.Polling) return;
        if(now>=_nextHarnessHello)
        {
            _nextHarnessHello=now+30;
            HarnessPost("hello",new JObject{["mod_version"]=BetterSupermarketPlugin.PluginVersion,["tools"]=CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools())},null);
        }
        if (now >= _nextHarnessState && GameData.Instance != null)
        {
            _nextHarnessState = now + 5;
            var body = ShopEnvelope();
            if (_bound != null && NPC_Manager.Instance != null)
            {
                var snapshot=HarnessState();
                AddInitiative(snapshot);
                body["state"]=snapshot;
            }
            var sent = _observations.ToArray();
            int generation=++_shiftRequest;
            var sendingShop=_shopId;
            HarnessPost("state", body, result =>
            {
                if(sendingShop!=_shopId)return;
                if(result!=null && generation>_shiftResponse)
                {
                    _shiftResponse=generation;
                    _mindBridge=(int?)result["initiative_version"]==1;
                    _mindBridgeAt=Time.unscaledTime;
                    Routine(result["routine"] as JObject);
                    ApplyProfile(result);
                }
                if ((bool?)result?["memory_saved"] == true)
                {
                    foreach (var item in sent) _observations.Remove(item);
                    if (GameData.Instance != null) _visits.Merge(GameData.Instance.gameDay, result["visits"] as JObject);
                }
            });
        }
        for(int i=0;i<10 && _harness.TryDequeue(out var item);i++)
        {
            try
            {
                switch((string)item["type"])
                {
                    case "decision": MindReply(item); break;
                    case "reply": HarnessReply((string)item["text"]); break;
                    case "mood": _harnessMood=(double?)item["mood"] ?? double.NaN; break;
                    case "tool": HarnessTool((string)item["id"],(string)item["name"],item["args"]); break;
                }
            }
            catch(Exception error){BetterSupermarketPlugin.Log.LogWarning("Harness event failed: "+error.GetType().Name);}
        }
    }

    // Only observations cross the bridge. The plugin owns the relationship and daily limits.
    private void Observe(string kind, string role = null, int? product = null)
    {
        if (!HarnessEnabled || !BetterSupermarketPlugin.EnablePlugin || _shopId == null || GameData.Instance == null) return;
        if (_observations.Count == 32) _observations.RemoveAt(0);
        var observation = new JObject {
            ["id"] = Guid.NewGuid().ToString("N"), ["kind"] = kind,
            ["day"] = GameData.Instance.gameDay, ["at"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        if (role != null)
        {
            observation["role"] = role;
            observation["minute"] = Mathf.FloorToInt(GameData.Instance.timeOfDay * 60);
            observation["closed"] = AfterClosing;
        }
        if(product.HasValue)observation["product"]=product.Value;
        _observations.Add(observation);
        _nextHarnessState = 0;
    }

    private JObject ShopEnvelope() => new JObject {
        ["shop_id"] = _shopId, ["game_day"] = GameData.Instance.gameDay,
        ["observations"] = new JArray(_observations)
    };

    private void HarnessPost(string route,JObject body,Action<JObject> done)
    {
        if (!HarnessEnabled || !_harness.Polling || _harnessPending.Count >= 32) { done?.Invoke(null); return; }
        _harnessPending.Add(new KeyValuePair<Task<JObject>,Action<JObject>>(_harness.Post(route,body),done));
    }

    // Send once even during the initial handshake. Retrying an ambiguous timeout could duplicate a turn.
    internal void SendToHarness(string text)
    {
        if (!HarnessEnabled || !GameChatEnabled || !BetterSupermarketPlugin.IsHost || !BetterSupermarketPlugin.EnablePlugin) return;
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > 1000) { ChatError("訊息長度需為 1–1000 字。"); return; }
        if (_saveName == null || GameData.Instance == null || !_harness.Polling)
        {
            ChatError("DSH 未連線，訊息未送出。");
            return;
        }
        string player = LobbyController.Instance?.LocalplayerController?.PlayerName ?? "";
        var body = ShopEnvelope();
        _initiative.Player(Time.unscaledTime);
        _chatAim=CompanionAim.Capture(WorkWorld);
        if(BoxPending){WorkWorld.SelectAim(_chatAim.Id);_nextHarnessState=0;}
        body["text"] = text;
        body["player"] = player;
        body["chat_id"] = Guid.NewGuid().ToString("N");
        HarnessPost("chat", body, result =>
        {
            if ((bool?)result?["ok"] == true)
            {
                _mood.Chatted(Time.time);
                Status = "訊息已送達 Harness。";
                return;
            }
            switch ((string)result?["reason"])
            {
                case "unbound":
                    ChatError("還沒指定 DSH 裡的超市對話：在 DSH 開一個新對話，請她把這個對話設為超市遊戲。");
                    break;
                case "session-not-found":
                    ChatError("找不到已綁定的超市對話，請在 Harness 重新綁定。");
                    break;
                default:
                    ChatError("未能確認訊息送達，請檢查 Harness 對話。");
                    break;
            }
        });
    }

    private void ChatError(string message)
    {
        Status = message;
        CompanionGameChat.Notice(SpeakerName, Status);
    }

    private void HarnessReply(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw))return;
        string answer=CompanionChatPolicy.TakeEmotion(raw,out string emotion).Trim();
        if(emotion!=null)_avatar.Face.Express(Time.time,emotion,.7f,Mathf.Clamp(answer.Length*.15f+3,3,20));
        if(answer.Length==0 || CompanionChatPolicy.IsSkip(answer))return;
        if(_gameChat.Value)CompanionGameChat.Say(SpeakerName,answer,_gameChatBroadcast.Value,_gameChatTyping.Value);
        Status="已回覆。";
    }

    // Validate each tool before changing the store. Chat itself needs no employee binding.
    private void HarnessTool(string id,string name,JToken args)
    {
        string result;bool ok=false;
        try
        {
            var call=CompanionHarnessProtocol.Call(id,name,args);
            if(!BetterSupermarketPlugin.EnablePlugin || ResolveEmployee(out _)==null || NPC_Manager.Instance==null)result="The bound employee is not available.";
            else if(!CompanionHarnessProtocol.Offered(name))result="This tool is not available through the harness.";
            else
            {
                if(_harnessBudget==null || Time.unscaledTime-_harnessBudgetAt>20)_harnessBudget=new CompanionToolBudget();
                _harnessBudgetAt=Time.unscaledTime;
                if(!_harnessBudget.AcceptHarness(new JArray(call),WorkWorld.HasBox))result=CompanionToolBudget.Rejection;
                else if(!CompanionProtocol.ValidateCall(call,out string valid,out JObject parsed))result=CompanionToolBudget.Rejection;
                else
                {
                    if(valid=="assistant_task" && (string)parsed["action"]=="place_box" && (string)parsed["query"]=="selected" &&
                        _chatAim!=null && Time.unscaledTime-_chatAim.At<90)
                        parsed["query"]=_chatAim.Id??"";
                    if(CompanionToolPolicy.ChangesWork(valid,parsed))_initiative.Player(Time.unscaledTime);
                    var outcome=Execute(valid,parsed);
                    _nextHarnessState=0;
                    _status = outcome.Notice;
                    if (valid == "set_behavior" || valid == "reset_behavior") Persist();
                    result=outcome.Wire;ok=true;
                }
            }
        }
        catch(Exception error){result="Tool failed; the result is not confirmed.";BetterSupermarketPlugin.Log.LogWarning("Harness tool failed: "+error.GetType().Name);}
        HarnessPost("tool-result",new JObject{["id"]=id,["ok"]=ok,["result"]=result},null);
    }

    // Small live snapshot for her context; detailed lookups go through the inspect tools.
    private JObject HarnessState()
    {
        var player=FirstPersonController.Instance;
        JToken distance=player==null?JValue.CreateNull():(JToken)Math.Round(Vector3.Distance(player.transform.position,_bound.transform.position),1);
        return new JObject
        {
            ["game_day"]=GameData.Instance.gameDay,["hour"]=Math.Round(GameData.Instance.timeOfDay,1),["store_open"]=GameData.Instance.isSupermarketOpen,
            ["you"]=new JObject{["employee"]=BindingLabel,["state"]=_bound.state,["carrying"]=_bound.boxNumberOfProducts,["body"]=_mood.EnergyWord,
                ["working_without_break_minutes"]=_mood.Snapshot(Time.time)["working_without_break_minutes"],["assistant_mode"]=_assistantMode},
            ["shop_assistant"]=ShopState(),["box_errand"]=WorkWorld.BoxState,
            ["player_distance_m"]=distance,["work_plan"]=_plan.Summary(true),["latest_work_event"]=_lastPlanEvent?.WireText,
            ["staff_on_strike"]=NPC_Manager.Instance.employeesOnRiot,["production"]=ProductionAutomation.Status,["auto_research"]=AutoResearch,["last_recipe_unlock"]=_lastDiscovery?.WireText,["body_preferences"]=Behavior.Snapshot(),
        };
    }
}

[HarmonyPatch(typeof(NPC_Manager), "UserCode_CmdDismissEmployeeData__Int32")]
internal static class CompanionDismissPatch
{
    private static void Prefix(int employeeIndex)
    {
        if (BetterSupermarketPlugin.IsHost) BetterSupermarketPlugin.Instance?.Companion?.Dismissed(employeeIndex);
    }
}
