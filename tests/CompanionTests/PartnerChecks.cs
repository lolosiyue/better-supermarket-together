using BetterSupermarketTogether;
using Newtonsoft.Json;
using static BetterSupermarketTogether.CompanionPartnerPolicy;

internal static class PartnerChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var mind=new CompanionInitiativePolicy();
        string[] actions=["auto","clean","visit"];
        string Offer(double now,string signal="calm",bool speech=true)=>mind.Offer(now,8,1,signal,true,speech,actions);
        check(Offer(0)==null && Offer(44)==null,"Harness warmup has no immediate model call");
        var ticket=Offer(45);
        check(ticket!=null && ticket==Offer(49),"one decision lease across repeated snapshots");
        check(!mind.Apply("old",8,1,"clean",50,actions,out _) && mind.Pending==ticket,"old reply cannot consume a new turn");
        check(mind.Apply(ticket,8,1,"clean",55,actions,out var speak) && speak && mind.Focus(56)=="clean" &&
            mind.Focus(145)==null && !mind.Apply(ticket,8,1,"clean",58,actions,out _),"one-use decision, 90-second focus");
        check(Offer(226)==null,"steady shop receives a longer quiet interval");
        ticket=Offer(227,"rush");
        check(ticket!=null && !mind.Apply(ticket,8,1,"purchase",228,actions,out _),"never accept arbitrary tools or purchases");
        ticket=Offer(408,"new");
        check(!mind.Apply(ticket,8,1,"visit",410,["auto"],out _),"reject a visit after conditions change");
        ticket=Offer(600,"busy");
        mind.Player(610);
        check(!mind.Apply(ticket,8,1,"auto",611,actions,out _),"a player order invalidates pending advice");
        ticket=Offer(800,"quiet",false);
        check(mind.Apply(ticket,8,1,"clean",805,actions,out speak) && !speak,"silent decision can still work");
        ticket=Offer(1000,"late");
        check(ticket!=null && !mind.Apply(ticket,8,1,"auto",1075,actions,out _) && Offer(1200,"busy")==null,
            "expire at 75s and limit to six new turns per hour");
        mind.Reset();
        check(Offer(1300)==null && Offer(1500)==null,"switching stores cannot evade quota");
        ticket=Offer(3700);
        check(ticket!=null && !mind.Apply(ticket,9,1,"auto",3701,actions,out _),"no next-day reply");
        var scene=new CompanionDispatchPolicy.Demand{Boxes=1,Customers=2,FreeTills=1,Parcels=1,ProductionJobs=1};
        check(CompanionInitiativePolicy.Choices(scene,false,false).Contains("production") &&
            !CompanionInitiativePolicy.Choices(scene,false,false).Contains("visit") &&
            CompanionInitiativePolicy.Choices(null,false,true).SequenceEqual(["auto"]),"choices reflect actual demand and closing");
        scene.EmptyProducts.UnionWith([2,3,4,7,100000,-1]);
        check(CompanionInitiativePolicy.Choices(scene,false,false).Where(s=>s.StartsWith("sku")).SequenceEqual(["sku2","sku3","sku4"]),
            "only three real retail stockouts with supply can be selected");
        CompanionInitiativePolicy.Adapt(scene,"checkout");
        check(scene.Needs(1),"real queue plus Harness priority requests early help");
        scene.Customers=0;check(!scene.Needs(1),"priority alone cannot invent a queue");
        check(CompanionInitiativePolicy.Prefer(CompanionDispatchPolicy.Priorities,"storage").Take(3).SequenceEqual([1,5,3]),
            "model cannot overrule urgent checkout and repairs");
        var schedule=new CompanionDutyPolicy();
        schedule.Begin(1,CompanionDutyPolicy.Period.Preparing,0);
        check(!schedule.Due(2,true) && !schedule.Due(3,false) && schedule.Due(3,true),"opening checks respect warmup and manual occupation");
        check(CompanionDutyPolicy.Priority(5,10,false,true)>0 && CompanionDutyPolicy.Priority(5,10,false,false)<0 &&
            CompanionDutyPolicy.Priority(5,10,true,false)>0,"frequent stockouts trigger preventive work earlier without commands");
        check(CompanionDutyPolicy.Priority(-1,12,true,true)<0 && CompanionDutyPolicy.Priority(2,0,true,true)<0 &&
            CompanionDutyPolicy.Priority(int.MaxValue-1,int.MaxValue,true,true)<0,"reject invalid and effectively full shelves");
        check(CompanionDutyPolicy.CanYield(CompanionDutyPolicy.Job.Patrol,true,false,true) &&
            !CompanionDutyPolicy.CanYield(CompanionDutyPolicy.Job.Low,false,false,true) &&
            !CompanionDutyPolicy.CanYield(CompanionDutyPolicy.Job.Clean,true,false,true),"urgent work preempts only interruptible plans");
        var unstaffed=new CompanionDispatchPolicy.Demand{Boxes=1};
        CompanionDutyPolicy.Cover(unstaffed);
        check(unstaffed.Needs(3) && !unstaffed.Needs(1),"one unattended delivery triggers storage, without inventing checkout demand");
        for(int i=0;i<5000;i++)schedule.Skip(i,i);
        check(schedule.BlockedCount==128 && !schedule.Available(4999,5000),"failed destinations stay bounded without losing recent cooldowns");
        schedule.Begin(1,CompanionDutyPolicy.Period.Closing,6000);
        schedule.Started(CompanionDutyPolicy.Job.Clean,6003);
        schedule.Started(CompanionDutyPolicy.Job.Repair,6012);
        check(!schedule.CanPatrol(6022) && !schedule.Due(6022,true),"no endless rounds after closing");
        schedule.Begin(2,CompanionDutyPolicy.Period.Preparing,6023);
        check(schedule.Due(6026,true) && schedule.BlockedCount==0,"new day clears old targets and resumes without an order");
        var retry=new Retry();
        check(!retry.Failed(2,10,1) && !retry.Failed(2,10,2) && !retry.Failed(2,10,5) &&
            retry.Failed(2,10,11) && !retry.Failed(2,10,15),"repeated failed recovery gives one warning, ignoring bursts");
        check(!retry.Failed(2,11,18) && !retry.Failed(2,11,22) && !retry.Failed(7,11,27) &&
            !retry.Failed(7,11,35) && !retry.Failed(7,11,161),"progress, reassignment and timeout reset recovery checks");
        var book=new CompanionPartnerPolicy();
        check(book.Start(-1)==null && book.Current==null,"ignore invalid business day");
        var d=book.Start(1);
        for(int i=0;i<64;i++)book.Requested(7,14);
        check(book.Days(7)==1 && book.Favorite==0 && d.Commands==64,"a batch cannot establish a habit in one day");
        check(book.Start(1)==d,"same day reload does not create another vote");
        d.Morning=true;d.Reports=2;d.Quiet=true;
        check(!book.MorningHabit && !book.WantsReport && !book.Quiet,"one visit or one mute is temporary");
        book.Survey([0,1,2,-1,100000],new HashSet<int>{1},new HashSet<int>{1,2});
        check(book.Pending.SetEquals([2]) && book.Known.Count==3,"baseline only marks unlisted deliveries");
        book.Survey([0,1,2,3],new HashSet<int>{1},new HashSet<int>());
        check(book.Pending.SetEquals([2,3]),"a new unlock stays pending until a destination exists");
        book.Display(3,true);book.Display(2,false);book.Display(1,false);
        check(!book.HandsOn(3) && d.FirstDisplays==2 && d.Personal.SequenceEqual([1]),"first display is separate from routine personal stocking");
        book.Display(3,true);book.Display(3,false);book.Display(Crafted+3,true);
        check(d.FirstDisplays==3 && !d.Personal.Contains(3) && !Empty(Crafted+3,Crafted+3,1,0,true,true),
            "retail and crafted first displays with the same ID are independent and never double counted");
        var copy=JsonConvert.DeserializeObject<CompanionPartnerPolicy>(JsonConvert.SerializeObject(book))!;
        d=copy.Start(2);copy.Requested(7,14);copy.Display(1,false);d.Morning=true;d.Reports=1;d.Quiet=true;
        check(copy.Valid() && copy.Favorite==7 && copy.HandsOn(1) && !copy.HandsOn(3),"store reload learns repeated preferences across two different days");
        check(copy.OftenAt(7,14) && !copy.OftenAt(7,13) && !copy.OftenAt(7,-1) && !copy.OftenAt(2,14),"learn specific request time without fabricating other hours");
        check(copy.Quiet && copy.WantsReport && copy.MorningHabit,"learn repeated signals");
        check(copy.Rank(CompanionDispatchPolicy.Priorities).SequenceEqual([1,5,7,6,2,3]),"production preference never preempts checkout or repair");
        check(new CompanionMemory().Partner.History.Count==0 && book.Favorite==0,"other shop is isolated");
        copy.Start(1);
        check(copy.Known.Count==0 && copy.Favorite==0 && !copy.Quiet,"rollback removes future votes and catalogue");
        for(int day=2;day<=2000;day++)copy.Start(day);
        check(copy.Valid() && copy.History.Count==14 && copy.Current.Day==2000 && !copy.HandsOn(1),"2000 shifts have bounded memory and expire old habits");
        for(int i=0;i<10500;i++)copy.Requested(1);
        check(copy.Valid() && copy.Current.Commands==9999,"saturate repeated commands safely");
        copy.Current.Roles=null;check(!copy.Valid(),"reject invalid role array");
        check(Placed([0,3],0,0,1,2,0),"successful first placement including product zero");
        check(!Placed([0,3],0,0,1,2,2) && !Placed([0,1],0,0,1,2,0) && !Placed([1,2],0,0,0,2,0),
            "labels alone, other workers and failed placement do not teach a preference");
        check(!Ready(null,0,1) && !Ready([1],0,1) && !Ready([1,1,2],1,1) && !Ready([1,1],int.MaxValue,1) &&
            !Ready([1,-1],0,1) && !Ready([1,0],-2,1),"invalid slot and sentinel guards");
        check(Empty(0,0,1,0,true,true) && !Empty(0,0,1,1,true,true) && !Empty(0,0,1,-1,true,true) &&
            !Empty(0,0,1,0,false,true) && !Empty(0,0,1,0,true,false) && !Empty(1,0,1,0,true,true) &&
            !Empty(0,0,16,0,true,true),"only the original nearby empty retail carton can transfer");
        check(Prepare(2,6,2,3,true,true) && !Prepare(1,6,2,3,true,true) && !Prepare(2,5,2,3,true,true) &&
            !Prepare(2,6,2,3,true,false) && !Prepare(2,6,2,3,false,true),"one extra box needs repeated stocking and genuine headroom");
        var pressure=new CompanionDispatchPolicy.Demand{Customers=2,CoverTill=true};
        check(!pressure.Needs(1),"player checkout cannot use an occupied till");
        pressure.FreeTills=1;check(pressure.Needs(1),"extended checkout relief with another free till");
        pressure.Customers=1;check(!pressure.Needs(1),"single customer never triggers relief");
    }
}
