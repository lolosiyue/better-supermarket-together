using UnityEngine;
using Newtonsoft.Json;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    internal static void TrainingChecks(Action<bool,string> check)
    {
        var previous=GameData.Instance;
        var previousPlugin=BetterSupermarketPlugin.Instance;
        var roster=NPC_Manager.Instance;
        bool host=Mirror.NetworkServer.active;
        try
        {
            Mirror.NetworkServer.active=true;
            var game=GameData.Instance=new GameData{gameDay=50};
            game.AcceptOpen();
            const string record="11|170|8|8|8|10|7|9|9|DeepSeek|3|5000|7000|6000|41000|1000|1000|1000";
            NPC_Info Employee()=>new NPC_Info(4)
            {
                cashierLevel=1,restockerLevel=7,storageLevel=6,securityLevel=41,technicianLevel=1,orderingLevel=1,manufacturingLevel=1,
                cashierExperience=5000,restockerExperience=7000,storageExperience=6000,securityExperience=41000,
                technicianExperience=1000,orderingExperience=1000,manufacturingExperience=1000,
                cashierValue=8,restockerValue=8,storageValue=8,securityValue=10,technicianValue=7,orderingValue=9,manufacturingValue=9
            };
            var e=Employee();var other=Employee();
            var m=NPC_Manager.Instance=new NPC_Manager{isServer=true,initialEmployeesSpawnIsFinished=true,
                employeesArray=[e.gameObject,other.gameObject],priorityArray=[4,4],hiredEmployeesData=[record,record]};
            e.transform.parent=m.employeeParentOBJ.transform;e.agent.speed=6.55f;
            other.transform.parent=m.employeeParentOBJ.transform;other.agent.speed=6.55f;
            var c=new DeepSeekCompanion{_bound=e};
            BetterSupermarketPlugin.Instance=new BetterSupermarketPlugin{Companion=c};
            var book=c._memory.Training;
            c.StaffWorld.Queue.ConfirmedWork=c.ObserveWork;
            void Attend()
            {
                game.SetBoundaryClock(9);
                for(int s=0;s<=30;s+=5)
                {
                    Time.time+=5;c._memory.Growth.Attend(game.gameDay,Time.time,true);c.TrainingTick();
                }
            }
            void Close()
            {
                game.Tick(14);c.TrainingTick();c.TrainingTick();
            }
            game.SetBoundaryClock(9);c.TrainingTick();Close();
            check(book.Settled==-1,"short shift earns no award");
            game.AcceptOpen();Attend();
            check(book.Attendance==1 && book.Bonus.Sum()==0,"first attended shift on day 50 never grants retroactive awards");
            e.restockerExperience+=300;c.TrainingTick();c.TrainingTick();
            check(book.Practice[1]==300 && book.Practice.Sum()==300,"actual work delta sampled exactly once");
            string id=c.StaffWorld.SupportId(1,other);
            check(c.StaffWorld.Queue.TrySupport(id,5,0,c.StaffWorld),"eligible helper assigned for observation");
            c.StaffWorld.Queue.Tick(1,c.StaffWorld);
            check(book.Observed.Sum()==0,"assignment alone is not observation XP");
            other.technicianExperience+=100;
            c.StaffWorld.Queue.Tick(2,c.StaffWorld);c.StaffWorld.Queue.Tick(3,c.StaffWorld);
            check(book.Observed[4]==1 && book.Observed.Sum()==1,"one confirmed delegated repair observed once");
            Close();
            check(book.Bonus.SequenceEqual([1000,350,200,200,250,200,200]) && book.Settled==50,"daily fractions, practice and observation settled once");
            check(book.Stars.SequenceEqual([1,2,1,1,2,1,1]),"gold star training for attendance, practice and observation");
            check(e.restockerExperience==7300 && e.technicianExperience==1000,"training cannot complete a native XP-based work order");
            var reload=JsonConvert.DeserializeObject<CompanionMemory>(JsonConvert.SerializeObject(c._memory));
            check(reload.Training.Valid() && !reload.Training.Begin(50) && !reload.Training.Settle(50) &&
                reload.Training.Bonus.SequenceEqual(book.Bonus),"same day reload cannot repeat awards");
            for(int i=1;i<7;i++){game.gameDay++;game.AcceptOpen();Attend();Close();}
            check(CompanionTrainingSession.Level(e,0)==2 && e.restockerLevel==8 && e.storageLevel==7 &&
                e.securityLevel==42 && e.technicianLevel==2 && e.orderingLevel==2 && e.manufacturingLevel==2,"all seven live levels grow");
            check(Enumerable.Range(0,7).Select(i=>CompanionTrainingSession.Stars(e,i)).SequenceEqual([9,9,9,10,8,10,10]),
                "all uncapped live stars grow and ten-star security stays capped");
            check(other.cashierValue==8 && other.technicianValue==7 && other.technicianLevel==1 && other.technicianExperience==1100,
                "coworker with same name retains only actual work");
            check(Math.Abs(e.agent.speed-6.60f)<.001 && other.agent.speed==6.55f,"only the trained guard refreshes native speed");
            check(CompanionTraining.RefreshNativeSpeed(7.9f,2,1,2,0,false)==7.9f &&
                Math.Abs(CompanionTraining.RefreshNativeSpeed(2.55f*.9f,2,1,2,0,true)-2.6f*.9f)<.001 &&
                CompanionTraining.RefreshNativeSpeed(12,4,90,100,1,false)==12 &&
                CompanionTraining.RefreshNativeSpeed(2.5f,1,1,20,0,false)==2.5f,"custom speeds, happiness, checkout and native speed cap respected");
            string[] row=c.ReadTrainingRow(m.hiredEmployeesData,0).Split('|');
            check(row[0]=="11" && row[1]=="170" && row[9]=="DeepSeek" && row[10]=="3" &&
                row[2]=="9" && row[5]=="10" && int.Parse(row[11])/5000==2 && int.Parse(row[14])/1000==42,
                "panel shows levels and stars without changing pay, name, hat or appearance");
            check(c.ReadTrainingRow(m.hiredEmployeesData,1)==record && m.hiredEmployeesData[0]==record &&
                c.ReadTrainingRow([record],0)==record,"source array, other worker and foreign roster untouched");
            check(c.TrainingSummary.Contains("42") && c.TrainingSummary.Contains("★10"),"F7 includes boosted security and star count");
            c.BeforeEmployeeSave();
            check(e.cashierValue==8 && e.securityLevel==41 && e.restockerLevel==7,"native save sees original data");
            check(Math.Abs(e.agent.speed-6.55f)<.001,"base speed restored when bonus removed");
            c.AfterEmployeeSave();c.BeforeEmployeeSave();c.AfterEmployeeSave();
            check(e.cashierValue==9 && e.securityLevel==42,"repeated native saves never stack");
            game.gameDay++;game.AcceptOpen();Attend();
            e.manufacturingExperience+=20;c.TrainingTick();
            check(book.Practice[6]==20 && book.Practice.Sum()==20,"fresh shift keeps only genuine new work");
            e.employeeDismissed=true;c.TrainingTick();
            check(e.cashierValue==8 && e.securityLevel==41 && c.ReadTrainingRow(m.hiredEmployeesData,0)==record,"dismissal removes only the companion bonus");
            var replacement=Employee();m.employeesArray[0]=replacement.gameObject;
            c.TrainingTick();check(replacement.restockerValue==8,"reused slot alone never authorizes a bonus");
            c._bound=replacement;c.TrainingTick();
            check(replacement.restockerValue==9 && e.restockerValue==8 && other.restockerValue==8,"bonus follows the actual new binding only");
            Mirror.NetworkServer.active=false;c.TrainingTick();
            check(replacement.restockerValue==8,"client loses host-only training effects");
            Mirror.NetworkServer.active=true;
            var fresh=new CompanionMemory();
            check(fresh.Training.Bonus.Sum()==0 && fresh.Training.Stars.Sum()==0,"separate store begins without inherited bonuses");
            var milestones=new CompanionTraining();
            foreach(int day in new[]{1,7,14,30,60,100})
            {
                int tier=Array.IndexOf(new[]{1,7,14,30,60,100},day);
                int before=milestones.Bonus[2];milestones.Begin(day);milestones.Qualify(day,day);
                milestones.Worked(day,2,100);milestones.Settle(day);
                check(milestones.Bonus[2]-before==250+60*tier,"attendance bonus at shift "+day);
            }
            var stress=new CompanionTraining();
            for(int day=1;day<=365;day++)
            {
                stress.Begin(day);stress.Qualify(day,day);
                for(int i=0;i<7;i++)
                {
                    stress.Worked(day,i,int.MaxValue);
                    for(int n=0;n<10;n++)stress.Observe(day,i+1);
                }
                if(day==1)check(stress.Observed.All(n=>n==4) && stress.Practice[0]==10000,"per-day observation and practice caps");
                stress.Settle(day);
            }
            check(stress.Valid() && Enumerable.Range(0,7).All(i=>stress.Level(i,int.MaxValue)==100 &&
                stress.EffectiveStars(i,1)==10 && stress.Bonus[i]==100*CompanionTraining.Unit(i)),"365 days cap every role at level 100 and 10 stars");
            check(!stress.Begin(55) && !stress.Settle(365),"no duplicate rewards on rewind or replay");
            check(!new CompanionTraining{Bonus=[0]}.Valid() && !new CompanionTraining{Stars=null}.Valid() &&
                !new CompanionTraining{Practice=[-1,0,0,0,0,0,0]}.Valid(),"malformed training counters rejected");
        }
        finally{GameData.Instance=previous;NPC_Manager.Instance=roster;Mirror.NetworkServer.active=host;BetterSupermarketPlugin.Instance=previousPlugin;}
    }
}
