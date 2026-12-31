using BetterSupermarketTogether;
using UnityEngine;
using UnityEngine.SceneManagement;
using static BetterSupermarketTogether.DemolishableManager;

internal static class Program
{
    static int Main()
    {
        try { Run();return 0; }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    static void Check(bool result,string reason)
    {
        if(!result)throw new Exception(reason);
        Console.WriteLine("PASS "+reason);
    }
    static void Run()
    {
        DeepSeekCompanion c=null;
        GameData game=null;
        DemolishableManager m=null;
        Transform pillar=null,beam=null;
        void Start()
        {
            Time.time=0;Calls.Clear();UnityEngine.Object.Heaps.Clear();
            SceneManager.Layout="Layout_3_Plaza";
            BetterSupermarketPlugin.IsHost=true;
            CompanionWorkWorld.Player=new();
            c=BetterSupermarketPlugin.Instance.Companion=new();
            game=GameData.Instance=new GameData();
            m=game.Manager;
            pillar=m.demolishableParentRootOBJ.transform.Child();
            beam=m.demolishableParentRootOBJ.transform.Child();
            pillar.Marker=new Demolishable();beam.Marker=new Demolishable();
            pillar.Child(4);beam.Child(9,6);
        }
        CompanionProgress Tick(float seconds=.25f)
        {
            Time.time+=seconds;return c.WorkWorld.Tick(c.Job);
        }
        CompanionProgress Finish()
        {
            for(int i=0;i<120;i++)
            {
                m.Finish?.Invoke();
                var progress=Tick();
                if(progress!=CompanionProgress.Running)return progress;
            }
            throw new Exception("unbounded job");
        }
        Start();
        Check(!DemolitionJob.Intact(null,2,0) && !DemolitionJob.Intact("1",1,0) &&
            !DemolitionJob.Intact("00x",3,0) && !DemolitionJob.Intact("0",2,0) &&
            !DemolitionJob.Intact("",1,-1) && !DemolitionJob.Intact("0",1,1),"invalid or committed native slots blocked");
        Check(!DemolitionJob.Affordable(double.NaN,500) && !DemolitionJob.Affordable(-1,500) &&
            !DemolitionJob.Affordable(0,float.PositiveInfinity) && DemolitionJob.Affordable(0,0),"invalid prices and funds blocked");
        c.ConfirmBuild();Check(c.Job==null,"confirmation without preview is inert");
        c.PreviewBuild();Check(c.QuoteReady && c.BuildSummary.Contains("150") && Calls.Count==0 && game.gameFunds==1000,"preview only reports cost");
        c.ConfirmBuild();Check(c.Job.Paid && !c.QuoteReady && c.Job.Total==2,"confirm locks exactly two targets");
        Tick();Tick(1);Check(game.gameFunds==900 && Calls.SequenceEqual(["strike"]),"one charge while native destruction pending");
        Check(c.PendingRemoval(m,0,0) && !c.PendingRemoval(m,1,0),"duplicate guard scoped to the committed item");
        Tick(.5f);Check(Calls.Count==1,"wait for delayed native debris");
        Check(Finish()==CompanionProgress.Complete && c.Job.Cleared==6 && c.Job.Done==2 &&
            c.Job.Spent==150 && game.gameFunds==850,"both original structures and all fragments completed");
        Check(Calls.SequenceEqual(["strike","clear","clear","clear","strike","clear","clear","clear"]),"clear each heap before the next charge");
        c.Stop();c.PreviewBuild();Check(!c.QuoteReady,"completed map cannot be charged again");
        Start();game.gameFunds=149;c.PreviewBuild();Check(!c.QuoteReady,"insufficient total budget never starts partial work");
        Start();c.PreviewBuild();Time.time=91;c.ConfirmBuild();Check(c.Job==null,"stale quote blocked");
        Start();c.PreviewBuild();game.gameFunds=140;c.ConfirmBuild();Check(c.Job==null,"lower wallet rechecked");
        Start();c.PreviewBuild();m.demolishingCosts[1]++;c.ConfirmBuild();Check(c.Job==null,"price change invalidates quote");
        Start();c.PreviewBuild();pillar[0]=new GameObject().transform;c.ConfirmBuild();Check(c.Job==null,"same index replacement cannot be demolished");
        Start();c.PreviewBuild();c.ConfirmBuild();Tick();game.gameFunds=0;
        Check(Tick(1)==CompanionProgress.Failed && Calls.Count==0,"spend between approach and impact blocked");
        Start();c.PreviewBuild();c.ConfirmBuild();Tick();m.demolishableValues[0]="1";Tick(1);
        Check(Calls.Count==0,"host got there first, no duplicate charge");
        Start();c.PreviewBuild();c.ConfirmBuild();Tick();Tick(1);
        Check(Tick(7)==CompanionProgress.Failed && Calls.Count==1,"missing native confirmation never resends");
        Start();c.PreviewBuild();c.ConfirmBuild();Tick();c.Stop();c.Sweep();
        Check(c.Job==null && Calls.Count==0,"stop cancels without subsequent debit");
        Start();c.PreviewBuild();c.ConfirmBuild();Tick();game.gameDay++;
        Check(Tick(1)==CompanionProgress.Failed && Calls.Count==0,"new day cannot inherit payment approval");
        Start();SceneManager.Layout="Other";c.PreviewBuild();Check(!c.QuoteReady,"unsupported map preview blocked");
        Start();BetterSupermarketPlugin.IsHost=false;c.PreviewBuild();Check(!c.QuoteReady,"client cannot preview paid demolition");
        Start();CompanionWorkWorld.Player.Allowed=false;c.PreviewBuild();Check(!c.QuoteReady,"native demolition permission required");
        Start();pillar[0].gameObject.Visible=false;c.PreviewBuild();c.ConfirmBuild();
        Check(c.Job.Total==1 && c.Job.Budget==50,"hidden regions excluded from quote");
        Start();DemolishDebrisControl.Spawn(5);
        int strokes=0;float aim=0;
        c.WorkWorld.StartDebrisStroke=target=>{strokes++;aim=target.x;return .94f;};
        c.ToggleSweep();c.Sweep();Tick();
        Check(strokes==0 && Calls.Count==0,"stop before reaching for rubble");
        Tick();Tick(.91f);
        Check(strokes==1 && aim==5 && Calls.Count==0,"aim at actual fragment and wait for brush contact");
        Tick(.04f);
        Check(Calls.SequenceEqual(["clear"]),"remove one piece at contact");
        Tick(.50f);
        Check(strokes==1 && Calls.Count==1,"do not restart the stroke during recovery");
        Check(Finish()==CompanionProgress.Complete && strokes==3 && Calls.Count==3,"one full stroke per fragment");
        Start();DemolishDebrisControl.Spawn(5);c.Sweep();Check(c.Job==null,"automatic cleanup defaults off");
        c.ToggleSweep();c.Sweep();Check(c.Job!=null && !c.Job.Paid && !c.Job.Strike(),"cleanup job cannot strike a pillar");
        Check(Finish()==CompanionProgress.Complete && Calls.SequenceEqual(["clear","clear","clear"]) &&
            game.gameFunds==1000 && pillar[0].gameObject.activeSelf,"free cleanup preserves structures and money");
        c._plan.Cancel();Time.time+=8;DemolishDebrisControl.Spawn(8);c.Sweep();
        Check(c.Job!=null,"watch picks up the next manually demolished heap");
        c.ToggleSweep();Check(c.Job==null,"turning cleanup off cancels free job");
        Start();DemolishDebrisControl.Spawn(4);c._assistantMode=true;c._plan.Active=new CompanionStep{Kind="follow"};
        c.ToggleSweep();c.Sweep();Check(c.Job!=null && !c.Job.Paid && c._assistantMode,"empty-handed following allows a temporary cleanup");
        Start();DemolishDebrisControl.Spawn(4);c._assistantMode=true;c._plan.Active=new CompanionStep{Kind="carry"};
        c.ToggleSweep();c.Sweep();Check(c.Job==null,"a carry errand has priority over automatic cleanup");
        Start();DemolishDebrisControl.Spawn(110);DemolishDebrisControl.Spawn(5);c.ToggleSweep();c.Sweep();
        Check(Finish()==CompanionProgress.Failed && c.Job.Cleared==3 && c.Job.Skipped.Count==3,"blocked fragments reported and reachable work finished");
        Start();DemolishDebrisControl.Spawn(5);c.ToggleSweep();c._bound.equippedItem=1;c.Sweep();
        Check(c.Job==null,"no interrupt while carrying");
        c._bound.equippedItem=0;Time.time+=4;c.Sweep();Tick();CompanionWorkWorld.Player.Allowed=false;
        Check(Tick(1)==CompanionProgress.Failed && Calls.Count==0,"permission revoked stops cleanup");
    }
}
