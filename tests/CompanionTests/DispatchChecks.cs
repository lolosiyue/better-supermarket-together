using UnityEngine;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    internal static void DispatchChecks(Action<bool,string> check)
    {
        var prior=GameData.Instance;
        bool initialHost=Mirror.NetworkServer.active;
        try
        {
            Mirror.NetworkServer.active=true;
            var game=GameData.Instance=new GameData();game.AcceptOpen();
            NPC_Manager m=null;
            DeepSeekCompanion c=null;
            NPC_Info[] workers=null;
            Data_Container till=null;
            void Setup(params int[] roles)
            {
                Time.time=0;game.SetBoundaryClock(10);
                OrderPackaging.Instance=null;CompanionGameChat.Notices=0;
                workers=roles.Select(r=>new NPC_Info(r)).ToArray();
                m=NPC_Manager.Instance=new NPC_Manager{initialEmployeesSpawnIsFinished=true,isServer=true,
                    employeesArray=workers.Select(e=>e.gameObject).ToArray(),priorityArray=roles.ToArray()};
                till=new Data_Container{checkoutQueue=[true,true,true,true]};
                m.checkoutOBJ.transform.Add(new Transform{Item=till});
                c=new DeepSeekCompanion{_bound=workers[0]};
                BetterSupermarketPlugin.Instance=new BetterSupermarketPlugin{Companion=c};
            }
            void Tick(int seconds)
            {
                Time.time=seconds;c._plan.Tick(seconds,c.WorkWorld);c.TickDispatch();c.StaffWorld.Queue.Tick(seconds,c.StaffWorld);
            }
            Setup(0,0);
            till.checkoutQueue=[];
            c._testDuty=true;c.AdaptPressure=c.ObservePressure;
            var day=c._memory.Partner.Start(game.gameDay);
            var shelf=new CompanionStep{Kind="work",Completion="duration",Role="restock",Seconds=6};
            c.WorkWorld.Next=new CompanionDuty{Kind=CompanionDutyPolicy.Job.Empty,Step=shelf,Key=10};
            Tick(0);c.TickDuty();Tick(3);c.TickDuty();
            check(c._plan.Automatic && c._plan.Active==shelf && day.Commands==0,"no commands: first shift starts its own shelf job");
            c.WorkWorld.Verified=true;
            Tick(9);c.TickDuty();
            check(day.Handled==1 && day.Commands==0,"independent delivery counted only after confirmation");
            Tick(10);c.TickDuty();check(day.Handled==1,"independent result not counted twice");
            c.WorkWorld.Next=new CompanionDuty{Kind=CompanionDutyPolicy.Job.Clean,Key=11,Step=shelf};
            c.WorkWorld.Verified=false;
            Tick(13);c.TickDuty();Tick(19);c.TickDuty();
            check(day.Handled==1 && !c._dutyPolicy.Available(11,19),"another worker finishing first causes recheck without credit");
            Tick(20);c.TickDuty();
            var manual=new CompanionStep{Kind="work",Completion="duration",Role="production",Seconds=30};
            c.QueuePlan([manual],false);Tick(25);c.TickDuty();
            check(!c._plan.Automatic && c._plan.Active==manual,"personal orders win over autonomous work");
            Setup(0,0);
            c._testDuty=true;c.AdaptPressure=c.ObservePressure;
            c._memory.Partner.Start(game.gameDay);
            till.checkoutQueue=[true,true];
            Tick(0);Tick(5);
            check(c.SupportTotal==1 && m.priorityArray.Contains(1),"unattended checkout gets relief at two customers without chat");
            c.PauseDispatch();Tick(6);c.TickDuty();Tick(15);c.TickDuty();
            check(!c._plan.Owns && c.SupportTotal==0 && c.DispatchPaused,"stop suppresses independent restarts");
            Setup(4,4,3,3);
            Tick(0);check(c.SupportTotal==0,"one short queue spike does not move anyone");
            Tick(5);check(m.priorityArray.SequenceEqual([1,4,3,3]) && c.SupportStep!=null,"companion on security rotation helps at checkout, leaving a guard");
            m.brokenFurnitureList.Add(new GameObject());
            Tick(10);Tick(15);
            check(m.priorityArray.SequenceEqual([1,4,5,3]) && c.SupportTotal==2,"second issue borrows idle surplus storage worker");
            check(c.RolesForSave(m,m.priorityArray).SequenceEqual([4,4,3,3]) &&
                m.priorityArray.SequenceEqual([1,4,5,3]),"snapshot restores both posts without mutating live roles");
            check(CompanionGameChat.Notices==1,"nearby incidents do not flood the chat");
            OrderPackaging.Instance=new OrderPackaging{isOrderDepartmentActivated=true,ordersData=["a","b"]};
            Tick(20);Tick(25);check(c.SupportTotal==2 && !m.priorityArray.Contains(6),"no third concurrent helper");
            workers[2].equippedItem=1;workers[2].technicianExperience++;
            Tick(26);check(m.priorityArray[2]==5,"worker with a box waits for safe handoff");
            workers[2].equippedItem=0;Tick(27);
            check(m.priorityArray[2]==3,"actual experience triggers original duty restoration");
            c.ToggleDispatch();Tick(28);
            check(m.priorityArray.SequenceEqual([4,4,3,3]) && !c.DispatchEnabled,"switching off restores the companion");
            Setup(4,2);Tick(0);Tick(5);check(c.SupportTotal==0,"last guard and last restocker stay on duty");
            Setup(4,4);workers[0].state=4;workers[1].chasingThief=true;
            Tick(0);Tick(5);check(c.SupportTotal==0,"no borrowing while chasing or picking up goods");
            Setup(4,4,3,3);c._assistantMode=true;
            workers[1].moving=true;workers[2].cashierLevel=1;workers[3].cashierLevel=8;
            Tick(0);Tick(5);check(m.priorityArray.SequenceEqual([4,4,3,1]) && !c._plan.Owns,"preserve following and prefer the skilled available helper");
            m.priorityArray[3]=workers[3].taskPriority=6;
            check(c.RolesForSave(m,m.priorityArray)[3]==6,"snapshot preserves an intervening manual edit");
            Tick(6);
            check(m.priorityArray[3]==6 && c.SupportTotal==0,"manual change supersedes the temporary duty");
            Setup(0,0);Tick(0);c.ProtectManual(0);c.ProtectManual(1);Tick(5);
            check(c.SupportTotal==0,"explicit roster edits protected for this shift");
            game.gameDay++;Tick(10);Tick(15);
            check(c.SupportStep!=null,"next shift can help again");
            c.PauseDispatch();Tick(16);Tick(100);
            check(c.DispatchPaused && !c._plan.Owns && m.priorityArray[0]==0,"stop does not immediately start another job");
            Setup(0,3,3);c._mood.Energy=25;till.isCheckoutClosed=true;
            m.manufacturingProducersList.Add(new GameObject(new ManufacturingProduction{productQueue=[0]}));
            Tick(0);Tick(5);check(m.priorityArray.SequenceEqual([0,7,3]),"tired companion delegates unclaimed production work");
            c.StaffWorld.Queue.Enqueue([new CompanionStaffOrder{Id="E1",Role="orders",Completion="continuous"}],6,c.StaffWorld);
            Tick(6);c.ToggleDispatch();Tick(7);
            check(m.priorityArray[1]==6,"manual order replaces relief and survives disable");
            Setup(0,0);till.isOccupiedByNPCCashier=true;
            var table=new ManufacturingProduction{productQueue=[0,1,2],claimed=true};
            m.manufacturingProducersList.Add(new GameObject(table));Tick(0);Tick(5);
            check(c.SupportTotal==0,"no vacant till or employee work on an auto-claimed tray");
            table.claimed=false;table.ready=true;Tick(10);Tick(15);
            check(c.SupportTotal==0,"producing machines do not request extra staff");
            Setup(0,0);till.isCheckoutClosed=true;
            m.shelvesOBJ.transform.Add(new Transform{Item=new Data_Container{productInfoArray=[9,0]}});
            Tick(0);Tick(5);check(c.SupportTotal==0,"empty retail shelf without reserve does not borrow staff");
            m.storageOBJ.transform.Add(new Transform{Item=new Data_Container{productInfoArray=[9,4]}});
            Tick(10);Tick(15);check(m.priorityArray[0]==2,"empty labelled row and matching stock trigger relief");
            game.SetBoundaryClock(22.5f);Tick(16);Tick(17);
            check(m.priorityArray[0]==0,"closing ends support");
            Setup(0,0);c._assistantMode=true;Tick(0);Tick(5);
            Tick(94);check(m.priorityArray[1]==1,"no-progress job stays inside the 90-second window");
            Tick(95);check(m.priorityArray[1]==0,"no-progress job returns at timeout");
            Setup(0,0);c.Behavior.Help=false;Tick(0);Tick(5);check(c.SupportTotal==0,"proactive help preference respected");
            c.Behavior.Help=true;Mirror.NetworkServer.active=false;Tick(10);Tick(15);check(c.SupportTotal==0,"no client-side staffing");
            Mirror.NetworkServer.active=true;m.employeesOnRiot=true;Tick(20);Tick(25);check(c.SupportTotal==0,"no staffing during a strike");
            m.employeesOnRiot=false;m.priorityArray=[0,0,0];Tick(30);Tick(35);check(c.SupportTotal==0,"mismatched native roster arrays are skipped");
            Setup(4,1,1,1,1,2,2,2,2,2,2,2,3,3,3,4,5,6,6,7,7,7,7,7,7);
            till.checkoutQueue=Enumerable.Repeat(true,8).ToArray();
            workers[0].state=4;
            Tick(0);Tick(5);
            check(m.priorityArray[0]==4 && m.priorityArray.Count(x=>x==1)==5 && m.priorityArray[16]==5,
                "day 50 roster with no resting workers covers checkout without interrupting pickup or borrowing the only technician");
            till.checkoutQueue=[false];Tick(10);Tick(15);
            check(c.SupportTotal==1,"short lull does not recall support");
            Tick(20);Tick(21);
            check(c.SupportTotal==0 && m.priorityArray.Count(x=>x==1)==4,"three quiet scans restore staff");
            Setup(0,0);till.isCheckoutClosed=true;
            OrderPackaging.Instance=new OrderPackaging{isOrderDepartmentActivated=true,ordersData=["order1"]};
            Tick(0);Tick(5);
            check(m.priorityArray[0]==6 && !c.CanChangeDispatchBinding(),"rebinding waits for the current packing relief to return");
            Tick(6);Tick(7);check(c.CanChangeDispatchBinding() && m.priorityArray[0]==0,"safe rebind after relief");
            var receiving=new CompanionDispatchPolicy.Demand{Boxes=3};
            check(receiving.Needs(3) && !receiving.CanLend(3),"receiving backlog requests help");
            Setup(0,0);till.isCheckoutClosed=true;
            for(int i=0;i<3;i++)
            {
                game.gameDay++;
                for(int t=0;t<=30;t+=5)Tick(i*60+t);
                if(i<2)
                {
                    till.isCheckoutClosed=false;Tick(i*60+35);Tick(i*60+40);
                    till.isCheckoutClosed=true;
                }
            }
            check(c._memory.Growth.Level==2 && c._memory.Growth.Peak(1,10),"observed three real shifts and two sustained morning rushes");
            check(c.GrowthSummary.Contains("10:00"),"F7 lists observed rush hours");
            till.isCheckoutClosed=false;till.checkoutQueue=[true,true,true];Tick(155);
            check(c.SupportTotal==0,"learned rush still waits for sustained live demand");
            Tick(160);check(c.SupportTotal==1,"learned rush covers a three-person queue");
            c._remarkGate.Reset();
            check(c.OfferReturnBrief() && !c.OfferReturnBrief(),"one live return briefing per day");
            var host=CompanionWorkWorld.Player=new MockHost();
            void Rack(int index,int product,int units,float x,float z)
            {
                var rack=new Data_Container{productInfoArray=[product,units]};
                rack.standSpot.position=new Vector3{x=x,z=z};
                m.shelvesOBJ.transform.Add(new Transform{Item=rack,Index=index});
            }
            Rack(99,9,0,2,0);Rack(1,8,0,3,0);Rack(2,9,10,4,0);Rack(3,9,2,0,8);
            var message=c.WorkWorld.BoxTip(9,8);
            check(message!=null && message.WireText.Contains("item9") && message.WireText.Contains("10") &&
                message.WireText.Contains("8"),"tip skips claimed and wrong rows and prefers room for the whole box");
            var first=message.WireText;
            Camera.main.transform.eulerAngles=new Vector3{y=90};
            check(first!=c.WorkWorld.BoxTip(9,8).WireText,"bearing tracks camera rotation");
            Camera.main.transform.eulerAngles=default;
            c._remarkGate.Reset();c.TickCare();
            Time.time+=11;c.TickCare();check(c._memory.Growth.Today.Hints==0,"no premature box tip");
            host.instantiatedOBJ=new GameObject();Time.time++;c.TickCare();Time.time+=11;c.TickCare();
            check(c._memory.Growth.Today.Hints==0,"switching boxes restarts the hold timer");
            Time.time++;c.TickCare();Time.time+=200;c.TickCare();
            check(c._memory.Growth.Today.Hints==1 && host.equippedItem==1 && host.extraParameter2==8,"one tip leaves the actual box untouched");
            c.ToggleCare();check(!c._memory.CareHints && c.DispatchEnabled,"care switch independent of scheduling");
            CompanionWorkWorld.Player=null;
            var gate=new CompanionDispatchPolicy();gate.Assigned(1,2,10);
            check(!gate.Available(2,159) && gate.Available(2,160),"150-second personal cooldown");
            foreach(var action in new[]{"dispatch_on","dispatch_off","dispatch_status","debris_on","debris_off","debris_status","training_status","partner_status","partner_on","partner_off"})
            {
                var arguments=new JObject{["action"]=action,["query"]=""};
                var call=CompanionHarnessProtocol.Call("dispatch","assistant_task",arguments);
                check(CompanionProtocol.ValidateCall(call,out _,out _) &&
                    CompanionToolPolicy.ChangesWork("assistant_task",arguments)==(action!="dispatch_status" && action!="debris_status" && action!="training_status" && action!="partner_status"),"Harness validates "+action);
            }
        }
        finally
        {
            GameData.Instance=prior;Mirror.NetworkServer.active=initialHost;NPC_Manager.Instance=null;
            BetterSupermarketPlugin.Instance=null;OrderPackaging.Instance=null;
        }
    }
}
