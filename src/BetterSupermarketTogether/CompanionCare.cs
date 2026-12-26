using System;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    // One read-only scan when a reminder is actually due. Re-evaluate the rack, row,
    // capacity and bearing from the live scene rather than caching a shelf instance.
    internal ModText.Message BoxTip(int product,int units)
    {
        var player=Player;
        var camera=Camera.main;
        if(player==null || camera==null || _employee==null || Shelves==null || Manager==null ||
           player.equippedItem!=1 || player.extraParameter1!=product || player.extraParameter2!=units)return null;
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out var taken,out _);
        int space=0,row=0;
        float distance=float.MaxValue;
        Vector3 offset=Vector3.zero;
        foreach(Transform child in Shelves)
        {
            var rack=child.GetComponent<Data_Container>();
            if(rack==null || rack.standSpot==null || rack.isBroken || !rack.isServer || taken.Contains(child.GetSiblingIndex()))continue;
            var items=rack.productInfoArray;
            if(items==null || items.Length%2!=0)continue;
            var delta=rack.standSpot.position-player.transform.position;
            delta.y=0;
            float d=delta.sqrMagnitude;
            for(int i=0;i<items.Length;i+=2)
            {
                if(items[i]!=product || items[i+1]<0)continue;
                int room=Manager.GetMaxProductsPerRow(child.GetSiblingIndex(),product)-items[i+1];
                if(!CompanionBoxHint.Better(room,d,space,distance,units))continue;
                space=room;row=i/2+1;distance=d;offset=delta;
            }
        }
        if(space<=0 || distance<2.25f)return null;
        Vector3 relative=Quaternion.Inverse(Quaternion.Euler(0,camera.transform.eulerAngles.y,0))*offset;
        string bearing=CompanionBoxHint.Direction(relative.x,relative.z);
        return new ModText.Message("你拿的{0}，{1}約 {2} 公尺有貨架，第 {3} 格還能放 {4} 件。",
            Name(product),new ModText.Message(bearing),Mathf.RoundToInt(Mathf.Sqrt(distance)),row,space);
    }
}

internal sealed partial class DeepSeekCompanion
{
    private readonly CompanionBoxHint _boxHint=new();
    private float _careCheck;
    internal string CareLabel=>ModText.Get(_memory?.CareHints==true?"貼心提醒：開":"貼心提醒：關");
    internal void ToggleCare()
    {
        if(!BetterSupermarketPlugin.IsHost || _memory==null)return;
        _memory.CareHints=!_memory.CareHints;
        PartnerQuiet(!_memory.CareHints);
        ResetCare();Persist();_nextHarnessState=0;
        _status=_memory.CareHints?"已開啟回來時的店況摘要與貨箱指路。":"已關閉店況摘要與貨箱指路，自主調度維持原設定。";
    }
    private void ResetCare(){_boxHint.Clear();_careCheck=0;}
    private bool CanCare()=>BetterSupermarketPlugin.EnablePlugin && BetterSupermarketPlugin.IsHost &&
        _bound!=null && !_bound.employeeDismissed && _memory?.CareHints==true && _memory.Growth.Today!=null &&
        GameChatEnabled && _remarksPerHour.Value>0 && StaffWorld.Authorized && GameData.Instance!=null &&
        GameData.Instance.isSupermarketOpen && GameData.Instance.timeOfDay>=0 && GameData.Instance.timeOfDay<22.5f &&
        !SettingsPanelUI.PanelOpen && !SettingsPanelUI.QuickOpen && !SettingsPanelUI.Typing;
    private bool OfferReturnBrief()
    {
        if(!CanCare() || _memory.Growth.Today.Welcomed || !MaySpeak())return false;
        try
        {
            var d=WorkWorld.DispatchDemand();
            var text=new ModText.Message("歡迎回來！現在有 {0} 人排隊、{1} 件設備待修、{2} 張網購訂單，{3} 人正在支援。",
                d.Customers,d.Broken,d.Parcels,SupportTotal);
            SayLocal(text);
            _memory.Growth.Welcomed();Persist();
            return true;
        }
        catch(Exception ex){BetterSupermarketPlugin.Log.LogWarning("Return briefing: "+ex.Message);return false;}
    }
    private void TickCare()
    {
        if(Time.time<_careCheck)return;
        _careCheck=Time.time+1;
        try
        {
            var host=CanCare() && Behavior.Help && !DispatchPaused ? CompanionWorkWorld.Player:null;
            if(host==null || !host.isLocalPlayer || host.equippedItem!=1 || host.instantiatedOBJ==null)
            {_boxHint.Clear();return;}
            if(!_boxHint.Due(_memory.Growth,host.extraParameter1,host.instantiatedOBJ.GetInstanceID(),
                host.extraParameter2,Time.time) || !MaySpeak())return;
            var message=WorkWorld.BoxTip(host.extraParameter1,host.extraParameter2);
            if(message==null)return;
            SayLocal(message);_boxHint.Shown();_memory.Growth.Hinted();Persist();
        }
        catch(Exception ex)
        {
            _boxHint.Clear();_careCheck=Time.time+60;
            BetterSupermarketPlugin.Log.LogWarning("Box tip: "+ex.Message);
        }
    }
}
