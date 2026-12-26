using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using StarterAssets;
using UnityEngine;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

internal sealed class CompanionAim
{
    internal Data_Container Shelf;
    internal BoxData Box;
    internal Vector3? Floor;
    internal string Id;
    internal GameObject HostBox;
    internal int HostProduct,HostUnits,GroundProduct,GroundUnits;
    internal float At;
    internal static CompanionAim Capture(CompanionWorkWorld world)
    {
        var aim=new CompanionAim{At=Time.unscaledTime};
        var player=FirstPersonController.Instance;
        if(player==null)return aim;
        var host=CompanionWorkWorld.Player;
        if(host!=null && host.equippedItem==1)
        {aim.HostBox=host.instantiatedOBJ;aim.HostProduct=host.extraParameter1;aim.HostUnits=host.extraParameter2;}
        var camera=player.GetComponentInChildren<Camera>()??Camera.main;
        if(camera==null)return aim;
        foreach(var hit in Physics.RaycastAll(camera.transform.position,camera.transform.forward,15f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
        {
            var collider=hit.collider;
            if(collider.transform.IsChildOf(player.transform))continue;
            var box=collider.GetComponentInParent<BoxData>();
            var shelf=collider.GetComponentInParent<Data_Container>();
            if(box!=null && NPC_Manager.Instance?.boxesOBJ!=null && box.transform.parent==NPC_Manager.Instance.boxesOBJ.transform)
            {aim.Box=box;aim.GroundProduct=box.productID;aim.GroundUnits=box.numberOfProducts;}
            else if((aim.Id=world.ShelfId(shelf))!=null)aim.Shelf=shelf;
            else if(world.Employee!=null && hit.normal.y>.95f && collider.GetComponentInParent<NPC_Info>()==null &&
                new EmployeeNavigation(world.Employee.gameObject).TrySample(hit.point,out var floor) &&
                Mathf.Abs(floor.y-hit.point.y)<.16f && (floor-hit.point).sqrMagnitude<.25f)aim.Floor=floor;
            break;
        }
        return aim;
    }
}

internal static partial class SettingsPanelUI
{
    private static GameObject _quick;
    internal static bool QuickOpen=>_quick!=null && _quick.activeSelf;
    internal static void CloseQuick()
    {
        if(!QuickOpen)return;
        _quick.SetActive(false);UnityEngine.Object.Destroy(_quick);_quick=null;
        if(_backdrop!=null)_backdrop.SetActive(false);
        CompanionInputCapture.HoldUntilReleased();ReleasePlayer();
    }
    internal static void OpenQuick(CompanionAim aim)
    {
        if(PanelOpen || Companion==null || FirstPersonController.Instance==null || !FirstPersonController.Instance.enabled)return;
        if(_panel==null)BuildPanel();
        if(_canvas==null)return;
        var world=Companion.WorkWorld;
        _quick=NewRect(_canvas.transform,"QuickOrders",new Vector2(790,514),Vector2.zero,new Color(.045f,.095f,.14f,.98f));
        var root=_quick.transform;
        var teal=new Color(.1f,.37f,.37f);var blue=new Color(.15f,.27f,.4f);var gold=new Color(.48f,.31f,.14f);
        NewRect(root,"Accent",new Vector2(5,514),new Vector2(-392,0),new Color(.35f,.88f,.78f));
        string title=aim.Box!=null && aim.Box.productID>=0?CompanionWorkWorld.ProductName(aim.Box.productID)+" × "+aim.Box.numberOfProducts:
            aim.Shelf!=null?ModText.Format("指向貨架：{0}",aim.Id)+CompanionWorkWorld.ShelfZones(aim.Shelf):ModText.Get(aim.Floor.HasValue?"已指向地面":"同伴派工");
        var heading=NewText(root,"",21,new Vector2(-48,220),new Vector2(635,40),TextAnchor.MiddleLeft);
        heading.supportRichText=false;heading.color=new Color(.55f,.95f,.85f);
        heading.text=Companion.SpeakerName+"   /   "+title;
        AddButton(root,"離開",new Vector2(318,220),new Vector2(96,34),blue,CloseQuick);
        var hint=NewText(root,"",16,new Vector2(0,177),new Vector2(732,40),TextAnchor.MiddleLeft);
        hint.supportRichText=false;hint.text=Companion.QuickHint;
        void Button(int i,string label,string action,Color color)
        {
            var pos=new Vector2((i%3-1)*247,128-49*(i/3));
            AddButton(root,label,pos,new Vector2(235,40),color,()=>{
                CloseQuick();Companion?.Quick(action,aim,"");
            });
        }
        if(aim.Shelf!=null)
        {
            Button(0,"檢查庫存","shelf_info",teal);
            Button(1,world.HasBox?"放到所指貨架":"補滿這座貨架",world.HasBox?"place_box":"restock",teal);
            Button(2,"請同事補貨","delegate",teal);
            Button(3,"標記搬貨來源","mark_source",blue);
            Button(4,"從標記處搬到這裡","move_here",blue);
            Button(5,"清空貨架並入倉","clear_shelf",gold);
        }
        else if(aim.Box!=null)
        {
            Button(0,"撿起來跟我","pick_box",teal);Button(1,"拿去入倉","box_store",teal);
            Button(2,"拿去補貨","box_stock",teal);Button(3,"撿起來交給我","box_give",blue);
        }
        else
        {
            if(aim.Floor.HasValue)Button(0,"在這裡等我","wait_here",teal);
            if(aim.Floor.HasValue)Button(1,"把箱子放在這裡","drop_box",teal);
            Button(2,"巡視附近貨架","walk",teal);
            Button(3,"整理倉庫","tidy",blue);Button(4,"缺貨與採購建議","shortages",blue);
            Button(5,Companion.Monitoring?"關閉值班提醒":"開啟值班提醒",Companion.Monitoring?"monitor_off":"monitor_on",blue);
        }
        Button(6,"過來一下","come",blue);Button(7,"跟著我","follow",blue);Button(8,"原地等候","stay",blue);
        Button(9,"接過我手上的箱子","hand_over",teal);Button(10,"把貨箱交給我","give_box",teal);
        Button(11,"回原職","return",gold);
        Button(12,"營業報告","report",blue);Button(13,"巡店與補貨","patrol",blue);Button(14,"打招呼／派工","visit",blue);
        Button(15,Companion.AreaActive?"停止區域巡店":"定期巡視這一區",Companion.AreaActive?"area_off":"area_on",teal);
        Button(16,"調度建議","staff_advice",blue);
        string favorite=Companion.Favorite;
        NewText(root,"瞄準地面後可送多箱，例如 牛奶*2,雞蛋*3",15,new Vector2(0,-164),new Vector2(732,34),TextAnchor.MiddleLeft);
        var entry=CompanionInput(root,new Vector2(-159,-208),new Vector2(414,36),"",160);
        if(favorite!=null)
        {
            var fill=AddButton(root,"",new Vector2(247,-117),new Vector2(235,40),teal,()=>entry.text=favorite);
            var tag=NewText(fill.transform,"",14,Vector2.zero,new Vector2(230,36),TextAnchor.MiddleCenter);
            tag.supportRichText=false;tag.text=ModText.Format("常拿 · {0}",CompanionWorkWorld.ProductName(int.Parse(favorite)));
        }
        else Button(17,"停止計畫","return",gold);
        AddButton(root,"拿一箱跟我",new Vector2(133,-208),new Vector2(156,36),blue,()=>{var text=entry.text;CloseQuick();Companion?.Quick("fetch_box",aim,text);});
        AddButton(root,"送清單到這裡",new Vector2(293,-208),new Vector2(150,36),teal,()=>{var text=entry.text;CloseQuick();Companion?.Quick("deliver_list",aim,text);});
        _backdrop.SetActive(true);CapturePlayer();
    }
}

internal sealed partial class DeepSeekCompanion
{
    private readonly ConfigEntry<KeyboardShortcut> _quickKey,_callKey;
    private CompanionAim _chatAim;
    private Data_Container _marked;
    private bool BoxPending=>_plan.Requested?.Kind=="carry" || _plan.Active?.Kind=="carry" ||
        (_plan.Requested?.Order as CompanionOrder)?.From!=null || WorkWorld.Carrying;
    internal string QuickHint=>(_plan.Total>1?_plan.Progress(ModText.English)+" · ":"")+_plan.Status.ToString()+(_marked==null?"":"   ·   "+ModText.Format("搬貨來源 {0}",WorkWorld.ShelfId(_marked)));
    internal void Quick(string action,CompanionAim aim,string query)
    {
        if(!BetterSupermarketPlugin.IsHost || !BetterSupermarketPlugin.EnablePlugin || _bound==null || _memory==null)return;
        if(action=="visit" && CanVisit(_bound)){SettingsPanelUI.OpenVisit(_bound);return;}
        try
        {
            var result=Command(action,query,aim);
            _status=result.Notice;_nextHarnessState=0;
            CompanionGameChat.Notice(SpeakerName,_status.ToString());
        }
        catch(Exception error){BetterSupermarketPlugin.Log.LogWarning("Quick order: "+error);ChatError("原生任務未能開始。");}
    }
    private CompanionToolResult Command(string action,string query,CompanionAim aim)
    {
        if(_bound==null || _bound.employeeDismissed || NPC_Manager.Instance==null || NPC_Manager.Instance.employeesOnRiot ||
           !BetterSupermarketPlugin.IsHost || Time.timeScale<=0)return "員工目前不可用。";
        if(aim==null || aim==_chatAim && Time.unscaledTime-aim.At>90)aim=new CompanionAim();
        var world=WorkWorld;
        var shelf=aim.Shelf;
        if((action=="clear_shelf" || action=="mark_source" || action=="move_here") && !string.IsNullOrWhiteSpace(query) && query!="selected")
            shelf=world.ResolveShelf(query.Trim().ToUpperInvariant());
        string id=world.ShelfId(shelf);
        if(action=="staff_advice")return world.StaffAdvice();
        if(action=="area_off")
        {
            StopArea();
            if(_areaRunning && _plan.Automatic && _plan.Owns)_plan.Cancel();
            _areaRunning=false;
            return "已停止區域巡店。";
        }
        if(action=="area_on")
        {
            if(!aim.Floor.HasValue)return "請先瞄準可行走的地面。";
            if(AfterClosing)return "已打烊，請在明天指定區域。";
            if(BoxPending || _assistantMode || _plan.Owns && !_plan.Automatic)return "請先結束當前差事或跟隨。";
            _area=aim.Floor.Value;_areaDay=GameData.Instance.gameDay;_nextRound=0;
            return "營業時有空就巡視此處周圍 12 公尺，打烊後停止。";
        }
        if(action=="report" || action=="shortages"){PartnerReport();return Report(action=="shortages");}
        if(action=="monitor_on" || action=="monitor_off")
        {
            _monitor=action=="monitor_on";
            PartnerQuiet(!_monitor);
            _mutedDay=_monitor?-1:GameData.Instance.gameDay;
            _nextAlert=0;
            return Monitoring?"已開啟本次值班提醒。":"已關閉本次值班提醒。";
        }
        if(action=="shelf_info")return id==null?new ModText.Message("請指向一般商品貨架。"):world.ShelfReport(id);
        if(action=="visit")return "請靠近我再打招呼。";
        if(action=="place_box" || action=="restock" || action=="delegate")
        {
            if(id==null)return "請指向一般商品貨架。";
            return AssistantTask(action,id);
        }
        if(action=="mark_source")
        {
            if(id==null)return "請指向一般商品貨架。";
            _marked=shelf;return new ModText.Message("搬貨來源 {0}",id);
        }
        if(action=="return" || action=="follow" || action=="fetch_box")return AssistantTask(action,query);
        if(action=="give_box"){if(CompanionWorkWorld.Player?.equippedItem==0)ManualBoxControl();return world.Redirect("give",default);}
        if(action=="drop_box" || action=="deliver_list")
        {
            if(!aim.Floor.HasValue)return "請先瞄準可行走的地面。";
            if(action=="drop_box"){ManualBoxControl();return world.Redirect("drop",aim.Floor.Value);}
        }
        if(action=="come" && world.HasBox){ManualBoxControl();return world.Redirect("hold",default);}
        if(action=="stay" || action=="wait_here" || action=="come")
        {
            Vector3 point=_bound.transform.position;
            if(action=="come")
            {
                var player=FirstPersonController.Instance;if(player==null)return "指定位置無法到達。";
                var host=player.transform;
                var route=new EmployeeNavigation(_bound.gameObject);
                bool Spot(float forward,float side,out Vector3 sampled)
                {
                    var candidate=host.position+host.forward*forward+host.right*side;
                    return route.TrySample(candidate,out sampled) &&
                        (sampled-candidate).sqrMagnitude<.25f && route.CanReach(sampled) &&
                        route.CanTravel(host.position,sampled) &&
                        Visible(EyePosition(),sampled+Vector3.up*1.25f,player);
                }
                if(!Spot(1.85f,.35f,out point) && !Spot(1.55f,-.85f,out point) &&
                    !Spot(1.55f,.85f,out point) && !Spot(0,1.65f,out point) &&
                    !Spot(0,-1.65f,out point))return "指定位置無法到達。";
            }
            else if(action=="wait_here" && aim.Floor.HasValue)point=aim.Floor.Value;
            if(world.HasBox){ManualBoxControl();return world.Redirect("wait",point);}
            if(BoxPending)return "已有取箱任務，請先上架或停止計畫。";
            return RunOne(new CompanionOrder{To="wait",Point=point});
        }
        if(BoxPending)return "已有取箱任務，請先上架或停止計畫。";
        if(action=="clear_shelf" || action=="move_here")
        {
            bool move=action=="move_here";
            if(id==null)return "請指向一般商品貨架。";
            if(move && _marked==null)return "請先標記搬貨來源。";
            var error=world.ShelfTrips(move?_marked:shelf,move?shelf:null,move,out var steps);
            if(error!=null)return error;
            return QueuePlan(steps);
        }
        if(action=="hand_over")
        {
            var host=CompanionWorkWorld.Player;
            if(host==null || host.instantiatedOBJ==null || !CompanionRunPolicy.CanTake(host.equippedItem,
               host.extraParameter1,host.extraParameter2,aim.HostProduct,aim.HostUnits,host.instantiatedOBJ==aim.HostBox))return "請拿著有商品的一般貨箱。";
            return RunOne(new CompanionOrder{From="player",To="hold",Product=host.extraParameter1,Units=host.extraParameter2,InHand=host.instantiatedOBJ});
        }
        if(action=="pick_box" || action=="box_store" || action=="box_stock" || action=="box_give")
        {
            var box=aim.Box;
            if(box==null || box.numberOfProducts<=0 || box.productID!=aim.GroundProduct || box.numberOfProducts!=aim.GroundUnits)return "請指向地上有商品的一般貨箱。";
            string mode=action=="box_store"?"store":action=="box_stock"?"stock":action=="box_give"?"give":"hold";
            var target=mode=="stock"?world.NearestShelf(box.productID,box.transform.position):null;
            if(mode=="stock" && target==null)return "請選擇有相同商品標籤且還有空位的貨架。";
            if(mode=="give" && CompanionWorkWorld.Player?.equippedItem!=0)return "請先空出雙手。";
            return RunOne(new CompanionOrder{From="ground",To=mode,Box=box,Product=box.productID,Units=box.numberOfProducts,Target=target});
        }
        if(action=="deliver_list")
        {
            if(!CompanionRunPolicy.Parse(query,out var names))return "格式例如 牛奶*2,雞蛋*3，最多 24 箱。";
            var steps=new List<CompanionStep>();
            foreach(var name in names)
            {
                var error=world.ResolveBox(name,out int product);
                if(error!=null)return error;
                steps.Add(new CompanionOrder{From="warehouse",To="drop",Product=product,Point=aim.Floor.Value}.Step());
            }
            if(!world.EnoughBoxes(steps))return "倉庫可用箱數不足，未開始搬運。";
            return QueuePlan(steps);
        }
        if(action=="walk")return Patrol(false,aim.Floor,false);
        if(action=="tidy" || action=="patrol")return Patrol(action=="tidy",aim.Floor);
        return "原生任務未能開始。";
    }
    private CompanionToolResult RunOne(CompanionOrder job)=>QueuePlan(new List<CompanionStep>{job.Step()});
}
