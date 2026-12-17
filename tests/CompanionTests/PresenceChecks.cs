using BetterSupermarketTogether;

internal static class PresenceChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(CompanionVisitPolicy.IsEmployeeClick("Interact_behaviour","Behaviour","Send_Data") &&
            !CompanionVisitPolicy.IsEmployeeClick("Chat","Behaviour","Send_Data") &&
            !CompanionVisitPolicy.IsEmployeeClick("Interact_behaviour","Behaviour2","Send_Data") &&
            !CompanionVisitPolicy.IsEmployeeClick("Interact_behaviour","Behaviour","FINISHED"),
            "only native primary interaction qualifies for employee visits");
        var visit = new CompanionVisitPolicy();
        visit.Day(7);
        check(visit.Choose("wave",false,true,0,out var first) && first,"wave is a new encounter");
        check(!visit.Ready(2.49) && visit.Ready(2.5),"visit buttons unlock when the reaction finishes");
        check(!visit.Choose("wave",false,true,1,out _) && visit.Choose("wave",false,true,3,out first) && !first,
            "holding or repeating clicks cannot create extra memories");
        check(visit.Choose("thanks",false,false,6,out first) && first && visit.Thanked,"busy staff can acknowledge thanks without dropping stock");
        check(!visit.Choose("highfive",false,true,9,out _) && visit.Choose("promise",false,true,9,out _),"promise precedes a closing high five");
        check(!visit.Remind(false) && visit.Remind(true) && !visit.Remind(true),"closing reminder fires once");
        check(!visit.Choose("highfive",true,false,12,out _) && visit.Choose("highfive",true,true,12,out _),"hands must be free to high-five");
        check(!visit.Choose("highfive",true,true,16,out _) && visit.Finished,"only one closing high five per day");
        visit.Day(8);
        check(visit.Yesterday && !visit.Promised && !visit.Finished,"yesterday's fulfilled promise becomes today's greeting");
        visit.Merge(8,Newtonsoft.Json.Linq.JObject.Parse("{day:7,actions:['promise']}"));
        check(!visit.Promised,"late response cannot restore an expired promise");
        visit.Merge(8,Newtonsoft.Json.Linq.JObject.Parse("{day:8,actions:['promise']}"));
        check(visit.Promised && visit.Remind(true),"same-day reload restores the appointment from Harness");
        visit.Day(9);
        check(!visit.Yesterday,"missed appointment is never called a kept promise");
        var welcome=new CompanionWelcome();
        welcome.Begin(3);
        check(!welcome.Take(4,true,false) && welcome.Take(5,true,true) && !welcome.Take(6,true,true),
            "first encounter consumes the welcome even when busy");
        welcome.Begin(7);
        check(!welcome.Take(19,true,true),"no stale welcome after twelve seconds");
        welcome.Begin(20);
        check(!welcome.Take(21,false,true) && !welcome.Take(22,true,true),"disabled greeting cannot replay later");
        check(!CompanionWavePolicy.TaskFree(true,false,false,false) &&
              !CompanionWavePolicy.TaskFree(false,true,false,false) &&
              !CompanionWavePolicy.TaskFree(false,false,true,false) &&
              CompanionWavePolicy.TaskFree(false,false,true,true),"follow, rice and jobs block waves while a genuine rest permits them");
        foreach(int fps in new[]{30,60,144})
        {
            var wave=new CompanionWavePolicy();
            double dt=1d/fps;
            for(int k=0;k<fps*2;k++)wave.Observe(dt,true,2*dt);
            check(!wave.Settled,"actual travel blocks a wave despite stale navigation velocity at "+fps);
            for(int k=0;k<fps-1;k++)wave.Observe(dt,true,0);
            check(!wave.Settled,"brief path stops do not allow waving at "+fps);
            wave.Observe(dt,true,0);wave.Observe(dt,true,0);
            check(wave.Settled,"a full stop allows a wave at "+fps);
            wave.Observe(dt,false,0);
            check(!wave.Settled,"work cancels even a stationary wave at "+fps);
            for(int k=0;k<=fps;k++)wave.Observe(dt,true,0);
            wave.Observe(dt,true,dt*1.5);
            check(!wave.Settled,"running interrupts an existing wave at "+fps);
        }
        var gaze=new CompanionGazePolicy();double t=0;
        void Step(double seconds,bool available,bool working){for(double end=t+seconds;t<end-1e-9;t+=.05)gaze.Update(t,.05,available,working,0);}
        Step(.5,true,false);
        check(gaze.Looking && Math.Abs(gaze.Weight-1)<1e-9,"idle companion turns to meet the player's eyes");
        Step(3.4,true,false);
        check(gaze.Looking,"eye contact is held for several seconds");
        Step(.5,true,false);
        check(!gaze.Looking && gaze.Weight==0,"she glances away naturally after a while");
        Step(1,true,false);Step(.5,true,false);
        check(gaze.Looking && gaze.Weight>.9,"and looks back again");
        Step(.5,false,false);
        check(gaze.Weight==0,"gaze releases when the player leaves view");
        Step(.5,true,true);
        check(Math.Abs(gaze.Weight-.6)<1e-9,"while working she only half-turns for a glance");
        Step(1.5,true,true);
        check(!gaze.Looking,"working glances are brief");

        var stare=new CompanionStarePolicy();
        check(!stare.Observe(0,true) && !stare.Observe(1.9,true) && stare.Observe(2,true),"two seconds of staring triggers a reaction");
        check(!stare.Observe(5,true),"continuous staring does not repeat the reaction");
        stare.Observe(6,false);stare.Observe(6.6,false);
        check(!stare.Observe(7,true) && !stare.Observe(9.5,true),"reaction cooldown prevents spam");
        stare.Observe(70,false);stare.Observe(70.6,false);
        check(!stare.Observe(71,true) && stare.Observe(73,true),"after looking away and the cooldown she reacts again");
        stare.Reset();
        check(!stare.Observe(100,true) && stare.Observe(102,true),"reset re-arms stare reactions");

        var presence=new CompanionPresencePolicy();
        check(presence.Observe(0,true)==0 && presence.Observe(10,true)==0,"normal activity is not a return");
        check(presence.Observe(100,false)==0 && presence.Observe(150,true)==0,"short pauses are not a return");
        check(presence.Observe(400,true)==250,"activity after three idle minutes is a return");
        presence.Reset();
        check(presence.Observe(1000,true)==0,"reset starts a new session baseline");

        var all=CompanionBehaviorPreferences.Resolve(new string[0]);
        check(all.Gaze && all.Company && all.GreetOn && all.StareOn && all.YawnOn,"companionship behaviors default on");
        var off=CompanionBehaviorPreferences.Resolve(new[]{"不要一直看著我","不要跟著我","行為偏好｜迎接我：關","行為偏好｜被注視反應：關","不要打哈欠"});
        check(!off.Gaze && !off.Company && !off.GreetOn && !off.StareOn && !off.YawnOn && off.Nod,"companionship behaviors can be switched off individually");
        var quiet=CompanionBehaviorPreferences.Resolve(new[]{"行為偏好｜小動作頻率：關"});
        check(quiet.Gaze && quiet.Company && !quiet.GreetOn && !quiet.StareOn && !quiet.YawnOn,"gesture master off silences gestures but keeps eye contact and company");
        check(all.Signature!=off.Signature && (bool)off.Snapshot()["look_at_player"]==false,"new preferences are part of signature and snapshot");

        var life=new CompanionLifePolicy();
        life.Observe(0,true);
        check(!life.CompanyDue(10) && life.CompanyDue(20),"after-hours company waits for settled idleness");
        life.CompanyAttempt(20);
        check(!life.CompanyDue(30) && life.CompanyDue(40),"company walks are spaced out");
        life.Defer(40);life.Observe(41,true);
        check(!life.CompanyDue(90) && life.CompanyDue(100),"player requests defer company");
        life.Observe(101,false);
        check(!life.CompanyDue(200),"working cancels company");
    }
}
