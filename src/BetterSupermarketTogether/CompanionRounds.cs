using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    internal Action<bool> ServiceStarted { get; set; }
    private static bool Broken(GameObject obj) => obj!=null &&
        (obj.GetComponent<Data_Container>()?.isBroken==true || obj.GetComponent<CardboardBaler>()?.isBroken==true);

    private bool Assigned(GameObject obj)
    {
        if(Manager.employeeParentOBJ==null)return true;
        foreach(Transform t in Manager.employeeParentOBJ.transform)
        {
            var worker=t.GetComponent<NPC_Info>();
            if(worker==null || worker==_employee || worker.taskPriority!=5 || worker.employeeDismissed ||
                worker.currentFurnitureToFix!=obj)continue;
            if(worker.state==1 || worker.state==2 || worker.state==-1 && worker.playingCoroutine)return true;
        }
        return false;
    }

    // A round visits a bounded number of objects near its original anchor, even if the host walks away.
    private IEnumerable<CompanionStep> ServiceStops(Vector3 center,EmployeeNavigation nav,float radiusSquared=144)
    {
        if(Manager.brokenFurnitureList!=null)
        {
            foreach(var item in Manager.brokenFurnitureList.Where(Broken)
                .OrderBy(obj=>(obj.transform.position-center).sqrMagnitude))
            {
                var spot=item.transform.Find("Standspot");
                if(spot==null || (spot.position-center).sqrMagnitude>radiusSquared || Assigned(item) || !nav.CanReach(spot.position))continue;
                yield return new CompanionOrder{To="fix",Fixture=item,Point=spot.position}.Step();
                break;
            }
        }
        int total=0;
        foreach(var trash in UnityEngine.Object.FindObjectsByType<TrashSpawn>(FindObjectsSortMode.None)
            .Where(t=>t!=null && t.isServer && !t.cleanerIsAfterIt && (t.transform.position-center).sqrMagnitude<=radiusSquared)
            .OrderBy(t=>(t.transform.position-center).sqrMagnitude))
        {
            if(!nav.CanReach(trash.transform.position))continue;
            yield return new CompanionOrder{To="clean",Fixture=trash.gameObject,Point=trash.transform.position}.Step();
            if(++total>=2)break;
        }
    }

    private CompanionProgress Service(out ModText.Message detail)
    {
        var job=_order;var item=job.Fixture;
        bool clean=job.To=="clean";
        detail="目標已處理或已由其他人接手。";
        if(item==null)return CompanionProgress.Complete;
        var debris=clean?item.GetComponent<TrashSpawn>():null;
        var spot=clean?item.transform:item.transform.Find("Standspot");
        bool live=clean ? debris!=null && debris.isServer && !debris.cleanerIsAfterIt :
            Broken(item) && Manager.brokenFurnitureList!=null && Manager.brokenFurnitureList.Contains(item);
        if(job.Sent)
        {
            if(!live){detail=job.Label;return CompanionProgress.Complete;}
            if(Time.time>job.Due){detail="尚未確認處理結果。";return CompanionProgress.Failed;}
            detail=job.Label;return CompanionProgress.Running;
        }
        if(!live || spot==null || (!clean && Assigned(item)) || (spot.position-job.Point).sqrMagnitude>1)return CompanionProgress.Complete;
        if(_employee.equippedItem!=0)return CompanionProgress.Failed;
        if(!Reach(spot.position,out bool blocked,clean))
        {
            job.Due=0;
            if(blocked){detail="指定位置無法到達。";return CompanionProgress.Failed;}
            detail=job.Label;return CompanionProgress.Running;
        }
        detail=job.Label;
        if(job.Due==0)
        {
            job.Due=Time.time+(clean?1.5f:Mathf.Clamp(8-_employee.technicianLevel*.1f,2,8));
            ServiceStarted?.Invoke(clean);
        }
        if(Time.time<job.Due)return CompanionProgress.Running;
        job.Sent=true;job.Due=Time.time+5;
        if(clean)debris.ClearTrashFromCleanerRobot();
        else if(item.GetComponent<Data_Container>() is Data_Container rack)rack.CmdFixBreakingEvent();
        else item.GetComponent<CardboardBaler>().CmdFixBreakingEvent();
        return CompanionProgress.Running;
    }


}
