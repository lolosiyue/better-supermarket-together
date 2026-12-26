using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static BetterSupermarketTogether.CompanionDutyPolicy;
using static BetterSupermarketTogether.CompanionDispatchPolicy;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    internal CompanionDuty InspectAisles(CompanionDutyPolicy policy,CompanionGrowth growth,Period period,float now,string focus=null)
    {
        if(_employee==null || Manager==null || Shelves==null || Manager.storageOBJ==null)return null;
        var nav=new EmployeeNavigation(_employee.gameObject);
        if(!nav.Ready)return null;
        var center=_employee.transform.position;
        CompanionDuty service=null;
        foreach(var step in ServiceStops(center,nav,float.MaxValue))
        {
            var job=(CompanionOrder)step.Order;
            if(job.Fixture==null)continue;
            int key=job.Fixture.GetInstanceID();
            if(!policy.Available(key,now))continue;
            service=new CompanionDuty{Kind=job.To=="fix"?Job.Repair:Job.Clean,Step=step,Key=key};
            break;
        }
        if(service?.Kind==Job.Repair || service?.Kind==Job.Clean && focus=="clean")return service;
        RestockAssignments.Collect(Manager,_employee.gameObject,false,out var claimed,out var reserved);
        var supply=new HashSet<int>();
        foreach(Transform node in Manager.storageOBJ.transform)
        {
            var s=node.GetComponent<Data_Container>();var a=s?.productInfoArray;
            if(s==null || s.isBroken || !s.isServer || s.standSpot==null || a==null || a.Length%2!=0)continue;
            for(int i=0;i<a.Length;i+=2)
                if(a[i]>=0 && a[i+1]>0 && !reserved.Contains(SmarterRestockerTaskPatch.SlotKey(node.GetSiblingIndex(),i)))
                    supply.Add(a[i]);
        }
        var player=Player;
        int preferred=CompanionInitiativePolicy.Target(focus);
        int n=Shelves.childCount,score=0;
        float nearest=float.MaxValue;
        int patrolIndex=-1;
        Data_Container patrol=null;
        CompanionDuty best=null;
        for(int k=0;k<n;k++)
        {
            int index=(policy.Cursor+k)%n;
            if(claimed.Contains(index))continue;
            var node=Shelves.GetChild(index);var rack=node.GetComponent<Data_Container>();
            if(rack==null || !rack.isServer || rack.isBroken || !node.gameObject.activeInHierarchy ||
                rack.standSpot==null || !policy.Available(rack.GetInstanceID(),now))continue;
            var a=rack.productInfoArray;
            if(a==null || a.Length%2!=0)continue;
            float distance=(rack.standSpot.position-center).sqrMagnitude;
            for(int i=0;i<a.Length;i+=2)
            {
                int id=a[i],count=a[i+1];
                if(id<0 || count<0 || BoxSize(id)<=0 || !Accepts(_employee,rack,i,id) ||
                    player!=null && player.equippedItem==1 && player.extraParameter1==id)continue;
                if(patrol==null && distance>6){patrol=rack;patrolIndex=index;}
                if(!supply.Contains(id) || period==Period.Closing && count!=0)continue;
                int capacity=Manager.GetMaxProductsPerRow(index,id);
                int rank=Priority(count,capacity,growth?.Familiar(id,false)==true,period==Period.Preparing || focus=="restock");
                if(rank>=3 && id==preferred)rank=5;
                if(rank<score || rank==score && distance>=nearest)continue;
                score=rank;nearest=distance;
                best=new CompanionDuty{Rack=rack,Pair=i,Product=id,Before=count,Key=rack.GetInstanceID()};
            }
        }
        var kind=Decide(false,score>=3,service!=null,score>0,patrol!=null && policy.CanPatrol(now));
        if(kind==Job.Clean || kind==Job.None)return service;
        var target=kind==Job.Patrol?patrol:best.Rack;
        if(!nav.CanReach(target.standSpot.position)){policy.Skip(target.GetInstanceID(),now);return service;}
        if(kind==Job.Patrol)
        {
            policy.Cursor=(patrolIndex+1)%n;
            var visit=new CompanionOrder{To="patrol",Source=target,Point=target.standSpot.position,Quiet=true}.Step();
            visit.Shelf=Id(target);
            return new CompanionDuty{Kind=kind,Rack=target,Key=target.GetInstanceID(),Step=visit};
        }
        best.Kind=kind;
        best.Step=new CompanionStep{Kind="restock",Shelf=Id(target),RowPair=best.Pair,Product=best.Product,OneDelivery=true};
        return best;
    }

    internal bool DutyVerified(CompanionDuty task)
    {
        if(task.Kind==Job.Patrol)return task.Rack!=null && task.Rack.transform.parent==Shelves &&
            task.Rack.standSpot!=null && ((CompanionOrder)task.Step.Order).Arrived;
        if(task.Kind==Job.Repair || task.Kind==Job.Clean)
        {
            var j=(CompanionOrder)task.Step.Order;
            return j.Sent && (j.Fixture==null || (task.Kind==Job.Repair ? !Broken(j.Fixture) :
                j.Fixture.GetComponent<TrashSpawn>()?.isServer==false));
        }
        var a=task.Rack?.productInfoArray;
        if(task.Rack==null || task.Rack.transform.parent!=Shelves ||
            !CompanionPartnerPolicy.Ready(a,task.Pair,task.Product))return false;
        return _goals.Any(g=>g.Shelf==task.Rack && g.Pair==task.Pair && g.Product==task.Product && g.Quota.Delivered>0)
            && (a[task.Pair+1]>task.Before || Experience()>_baseline);
    }
}
