using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    private bool ApproachBuild(Transform target,out Vector3 point)
    {
        var nav=new EmployeeNavigation(_employee.gameObject);
        Vector3 center=DemolitionJob.Ground(target,_employee.transform.position.y);
        point=center;
        if(!nav.Ready)return false;
        // A pillar often cuts a hole in the navigation mesh. Try both sides of the aisle.
        for(int i=-1;i<8;i++)
        {
            Vector3 candidate=i<0?center:center+Quaternion.Euler(0,45*i,0)*Vector3.forward*1.6f;
            if(nav.TrySample(candidate,out point) && (point-center).sqrMagnitude<=5.29f && nav.CanReach(point))return true;
        }
        return false;
    }
    private CompanionProgress BuildTick(DemolitionJob job,out ModText.Message detail)
    {
        detail="施工中止，請確認房主權限、同伴和地圖。";
        if(!DemolitionJob.Permission() || _employee!=job.Worker || _employee.equippedItem!=0 ||
            (job.Paid && (GameData.Instance.gameDay!=job.Day || !DemolitionJob.EligibleScene())))return CompanionProgress.Failed;
        float now=Time.time;
        detail=job.Label;
        if(job.Sent)
        {
            if(now<job.NextScan)return CompanionProgress.Running;
            if(!job.Matches(job.Current,false) || job.Current.Target.gameObject.activeSelf)
            {
                if(now<_order.Deadline)return CompanionProgress.Running;
                detail="原版未確認拆除，已停止施工，請檢查現場。";return CompanionProgress.Failed;
            }
            job.Done++;job.Parts.Remove(job.Current);job.Current=null;job.Sent=false;job.Heaps=null;
        }
        if(now<job.NextScan)return CompanionProgress.Running;
        if(!job.LivePiece()){job.Piece=null;job.Heap=null;}
        if(job.Current!=null && !job.Matches(job.Current,true))
        {
            if(job.Matches(job.Current,false))
            {
                job.Parts.Remove(job.Current);job.Current=null;job.Heaps=null;
                job.NextScan=now+1;return CompanionProgress.Running;
            }
            detail="柱樑或價格已變更，請重新預覽。";return CompanionProgress.Failed;
        }
        if(job.Current==null && job.Piece==null)
        {
            job.Heaps??=DemolitionJob.Scan();
            job.Pick(_employee.transform.position);
            if(job.Current==null && job.Piece==null)
            {
                if(job.Parts.Count>0 || job.Skipped.Count>0)
                {
                    detail=new ModText.Message("部分位置無法到達或已改變，請檢查現場。{0}",job.Label);
                    return CompanionProgress.Failed;
                }
                detail=job.Label;return CompanionProgress.Complete;
            }
            var target=job.Current?.Target??job.Piece;
            _order.Due=0;_order.NextMove=0;_order.Arrived=false;_order.Deadline=now+75;
            if(!ApproachBuild(target,out _order.Point))return SkipBuild(job);
        }
        if(!Reach(_order.Point,out bool blocked,true))
        {
            _order.Due=0;
            return blocked?SkipBuild(job):CompanionProgress.Running;
        }
        var actual=job.Current?.Target??job.Piece;
        if(actual==null || (DemolitionJob.Ground(actual,_employee.transform.position.y)-_employee.transform.position).sqrMagnitude>16)
            return SkipBuild(job);
        if(_order.Due==0)
        {
            _order.Due=now+(job.Current==null ? .5f : 1f);
            ServiceStarted?.Invoke(job.Current==null);
            return CompanionProgress.Running;
        }
        if(now<_order.Due)return CompanionProgress.Running;
        if(job.Current==null)
        {
            if(!job.ClearPiece()){detail="碎片狀態未確認，已停止本輪清理。";return CompanionProgress.Failed;}
            job.Piece=null;job.Heap=null;
        }
        else
        {
            if(!job.Strike()){detail="未能確認拆除，已停止。請檢查店款與柱樑再預覽。";return CompanionProgress.Failed;}
            // Both the networked debris and the disappearance of the structure are delayed.
            job.NextScan=now+1;_order.Deadline=now+6;
        }
        return CompanionProgress.Running;
    }
    private static CompanionProgress SkipBuild(DemolitionJob job)
    {
        if(job.Current!=null)
        {
            if(job.Current.Target!=null)job.Skipped.Add(job.Current.Target.GetInstanceID());
            job.Parts.Remove(job.Current);job.Current=null;
        }
        else if(job.Piece!=null)job.Skipped.Add(job.Piece.GetInstanceID());
        job.Piece=null;job.Heap=null;
        return CompanionProgress.Running;
    }
}
