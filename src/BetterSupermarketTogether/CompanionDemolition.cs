using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterSupermarketTogether;

// A quote owns exact scene objects, not a standing authorization to remove future construction.
internal sealed class DemolitionJob : ICompanionOrder
{
    internal sealed class Part
    {
        internal Transform Target;
        internal int Group,Index;
        internal float Cost;
    }
    internal readonly List<Part> Parts=new();
    internal readonly HashSet<int> Skipped=new();
    internal DemolishableManager Manager;
    internal NPC_Info Worker;
    internal bool Paid;
    internal int Day,Done,Cleared,Total;
    internal double Budget,Spent;
    internal float Expires,NextScan,SettleAt;
    internal bool Sweeping;
    internal Part Current;
    internal Transform Piece;
    internal DemolishDebrisControl Heap;
    internal DemolishDebrisControl[] Heaps;
    internal bool Sent;
    internal ModText.Message Quote;
    public ModText.Message Label=>Paid?new ModText.Message("拆柱樑 {0}/{1} · 清理 {2} 塊 · 已花 ${3}",Done,Total,Cleared,Spent):
        new ModText.Message("清理建築碎片 · 已清 {0} 塊",Cleared);
    internal CompanionStep Step()=>new CompanionStep{Kind="order",Order=this};

    internal static bool Permission()
    {
        var p=CompanionWorkWorld.Player;
        return BetterSupermarketPlugin.EnablePlugin && BetterSupermarketPlugin.IsHost && GameData.Instance!=null &&
            GameData.Instance.isServer && p!=null && p.isLocalPlayer && p.isServer &&
            p.GetComponent<PlayerPermissions>()?.RequestMP()==true;
    }
    internal static bool EligibleScene()
    {
        var scene=SceneManager.GetActiveScene().name;
        return scene=="Layout_0_Classic" || scene=="Layout_3_Plaza";
    }
    internal static bool Affordable(double price,float funds)=>price>=0 && price<=float.MaxValue &&
        funds>=price && !float.IsInfinity(funds);

    // The native server charges before it tests the existing removal bit.
    // Refuse truncated, unknown or already-written entries even during the visual delay.
    internal static bool Intact(string bits,int count,int index)=>
        index>=0 && index<count && bits!=null && (bits.Length==0 ||
        bits.Length==count && bits[index]=='0' && bits.All(c=>c=='0' || c=='1'));

    internal bool Matches(Part part,bool checkIntact)
    {
        if(part==null || part.Target==null || Manager==null || !Manager.isServer || GameData.Instance==null ||
            GameData.Instance.GetComponent<DemolishableManager>()!=Manager || Manager.demolishableParentRootOBJ==null ||
            Manager.demolishingCosts==null || Manager.demolishableValues==null || !EligibleScene())return false;
        var root=Manager.demolishableParentRootOBJ.transform;
        int g=part.Group,i=part.Index;
        if(g<0 || g>1 || g>=root.childCount || g>=Manager.demolishableValues.Length ||
            g>=Manager.demolishingCosts.Length || Manager.demolishingCosts[g]!=part.Cost)return false;
        var parent=root.GetChild(g);
        if(i<0 || i>=parent.childCount || parent.GetChild(i)!=part.Target || parent.GetComponent<Demolishable>()==null)return false;
        var bits=Manager.demolishableValues[g];
        return checkIntact ? part.Target.gameObject.activeInHierarchy && Intact(bits,parent.childCount,i) :
            bits!=null && bits.Length==parent.childCount && bits[i]=='1';
    }
    internal static DemolitionJob Preview(NPC_Info employee,out ModText.Message result)
    {
        result="請由有拆除權限的房主綁定同伴後再試。";
        if(!Permission() || employee==null || employee.employeeDismissed)return null;
        if(!EligibleScene()){result="拆除成就只適用於經典與廣場地圖。";return null;}
        var m=GameData.Instance.GetComponent<DemolishableManager>();
        var a=AchievementsManager.Instance;
        result="柱樑資料未就緒或已變更，請稍後重新預覽。";
        if(m==null || !m.isServer || m.demolishableParentRootOBJ==null || m.demolishingCosts==null ||
            m.demolishingCosts.Length<2 || m.demolishableValues==null || m.demolishableValues.Length<2 || a==null)return null;
        var root=m.demolishableParentRootOBJ.transform;
        int[] goal={a.layoutNumberOfPillars,a.layoutNumberOfBeams};
        if(root.childCount<2 || goal[0]<0 || goal[1]<0 || (goal[0]==0 && goal[1]==0))return null;
        var job=new DemolitionJob{Manager=m,Worker=employee,Day=GameData.Instance.gameDay,Paid=true,Expires=Time.unscaledTime+90};
        int[] count={0,0};
        int missing=0;
        for(int g=0;g<2;g++)
        {
            var parent=root.GetChild(g);
            if(goal[g]==0)continue;
            if(parent.GetComponent<Demolishable>()==null || goal[g]>parent.childCount ||
                parent.childCount>4096 || !Affordable(m.demolishingCosts[g],float.MaxValue))return null;
            int done=0;
            for(int i=0;i<parent.childCount;i++)if(!parent.GetChild(i).gameObject.activeSelf)done++;
            int need=Math.Max(0,goal[g]-done);
            for(int i=0;i<parent.childCount && count[g]<need;i++)
            {
                var obj=parent.GetChild(i);
                if(!obj.gameObject.activeInHierarchy)continue;
                var part=new Part{Target=obj,Group=g,Index=i,Cost=m.demolishingCosts[g]};
                if(!job.Matches(part,true))return null;
                job.Parts.Add(part);job.Budget+=part.Cost;count[g]++;
            }
            missing+=need-count[g];
        }
        job.Total=job.Parts.Count;
        if(job.Total==0)
        {
            result=missing==0?"原版柱樑數量已達標，剩餘碎片可另開自動清理。":"目前沒有可拆的柱樑，請先確認區域已開放。";
            return null;
        }
        float cash=GameData.Instance.gameFunds;
        if(!Affordable(job.Budget,cash))
        {
            result=new ModText.Message("柱 {0}、樑 {1}，需要 ${2}，店款 ${3} 不足，未施工。",count[0],count[1],job.Budget,cash);
            return null;
        }
        job.Quote=result=new ModText.Message("永久拆除柱 {0}、樑 {1} · 費用上限 ${2} · 店款 ${3} · 尚不可拆 {4}。請在 90 秒內確認。",
            count[0],count[1],job.Budget,cash,missing);
        return job;
    }

    internal bool CanStart(NPC_Info employee)=>Paid && employee!=null && employee==Worker && !employee.employeeDismissed &&
        Time.unscaledTime<=Expires && Permission() && GameData.Instance.gameDay==Day && Parts.Count>0 &&
        Affordable(Budget,GameData.Instance.gameFunds) && Parts.All(p=>Matches(p,true));

    internal static DemolishDebrisControl[] Scan()=>UnityEngine.Object.FindObjectsByType<DemolishDebrisControl>(FindObjectsSortMode.None);
    internal static bool Active(DemolishDebrisControl h)=>h!=null && h.isServer && h.debrisParentOBJ!=null &&
        h.debrisParentOBJ.activeInHierarchy;
    internal static bool HasWork(DemolishDebrisControl[] heaps)
    {
        foreach(var h in heaps)if(Active(h))
            foreach(Transform piece in h.debrisParentOBJ.transform)if(piece.gameObject.activeInHierarchy)return true;
        return false;
    }
    internal bool LivePiece()=>Active(Heap) && Piece!=null && Piece.gameObject.activeInHierarchy &&
        Piece.parent==Heap.debrisParentOBJ.transform;
    internal static Vector3 Ground(Transform t,float floor)
    {
        var c=t.GetComponent<Collider>();
        var point=c!=null && c.enabled?c.bounds.center:t.position;
        point.y=floor;return point;
    }
    internal void Pick(Vector3 here)
    {
        float best=float.PositiveInfinity;
        Piece=null;Heap=null;Current=null;
        foreach(var h in Heaps)if(Active(h))
        {
            foreach(Transform piece in h.debrisParentOBJ.transform)
            {
                if(!piece.gameObject.activeInHierarchy || Skipped.Contains(piece.GetInstanceID()))continue;
                float d=(Ground(piece,here.y)-here).sqrMagnitude;
                if(d>=best)continue;
                best=d;Piece=piece;Heap=h;
            }
        }
        if(Piece!=null)return;
        foreach(var p in Parts)
        {
            if(p.Target==null || !p.Target.gameObject.activeInHierarchy)continue;
            float d=(Ground(p.Target,here.y)-here).sqrMagnitude;
            if(d>=best)continue;
            best=d;Current=p;
        }
    }
    // Invoke the same server handlers as the host's hammer, synchronously on the Unity
    // thread, so no second queued request can slip between validation and the debit.
    private static readonly MethodInfo Remove=AccessTools.Method(typeof(DemolishDebrisControl),"UserCode_CmdRemoveDebris__Int32");
    private static readonly MethodInfo Demolish=AccessTools.Method(typeof(DemolishableManager),"UserCode_CmdDemolishItem__Int32__Int32");
    internal bool ClearPiece()
    {
        if(!Permission() || !LivePiece() || Remove==null)return false;
        int i=Piece.GetSiblingIndex();
        var parent=Heap.debrisParentOBJ.transform;
        if(i<0 || i>=parent.childCount || parent.GetChild(i)!=Piece)return false;
        Remove.Invoke(Heap,new object[]{i});
        if(Piece!=null && Piece.gameObject.activeSelf)return false;
        Cleared++;return true;
    }
    internal bool Strike()
    {
        if(!Paid || Sent || Demolish==null || !Permission() || GameData.Instance.gameDay!=Day ||
            !Matches(Current,true) || !Parts.Contains(Current) || !Affordable(Current.Cost,GameData.Instance.gameFunds) ||
            Spent+Current.Cost>Budget)return false;
        Sent=true;
        Demolish.Invoke(Manager,new object[]{Current.Group,Current.Index});
        if(!Matches(Current,false))return false;
        Spent+=Current.Cost;
        return true;
    }
}
