using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;
internal static class LifeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        string[] names={"DeepSeek 娘","DeepSeek","DS"};
        check(CompanionMoments.Cue("DeepSeek 娘！",names)==CompanionMotionMath.Listen &&
            CompanionMoments.Cue("@DS，辛苦了！",names)==CompanionMotionMath.Praise,"address and praise are distinct");
        check(CompanionMoments.Cue("DeepSeeker",names)<0 && CompanionMoments.Cue("不是做得好",names)<0 &&
            CompanionMoments.Cue("買兩箱牛奶",names)<0,"unrelated words trigger no reaction");
        var moments=new CompanionMoments();
        check(!moments.Attention(1,false) && moments.Attention(1,true) && !moments.Attention(2,true),"attention has a cooldown");
        check(!moments.Fatigue(1,true,false,35) && !moments.Fatigue(4,false,false,35) &&
            moments.Fatigue(6,false,true,35) && !moments.Fatigue(10,false,true,35),"fatigue waits for empty, settled hands and triggers once");
        moments.Completed(20);
        check(!moments.TakeReturn(25,false) && moments.TakeReturn(26,true) && !moments.TakeReturn(27,true),"return after safe handoff only once");
        moments.Completed(40);
        check(!moments.TakeReturn(105,true),"stale task report never calls employee back");
        check(!moments.Close(120,5,false,true) && moments.Close(120,5,true,true) &&
            !moments.Close(160,5,true,true) && moments.Close(161,6,true,true),"one close approach per day");
        check(CompanionMoments.StaffStepAside(1.1f,.1f,1.12f,1) && !CompanionMoments.StaffStepAside(1,.1f,1,.1f) &&
            !CompanionMoments.StaffStepAside(-1,1,1.41f,1),"preserve escort behavior for ordinary staff");
        check(!CompanionMoments.StepAside(0,0,0,1.1f) && !CompanionMoments.StepAside(0,0,0,.7f),
            "standing face to face no longer pushes the companion out of view");
        check(!CompanionMoments.StepAside(.025f,.03f,.2f,.4f),"ignore small position jitter");
        check(!CompanionMoments.StepAside(0,-.6f,0,1) && !CompanionMoments.StepAside(.4f,0,0,1.4f),
            "no dodge when walking away or across the view");
        check(CompanionMoments.StepAside(0,.3f,.4f,1.6f) && CompanionMoments.StepAside(-.4f,0,-1,.3f),
            "yield on actual approach even when moving sideways or backwards");
        check(!CompanionMoments.StepAside(0,.5f,.66f,1) && !CompanionMoments.StepAside(.4f,0,1.81f,0),
            "outside walking corridor or too far ahead");
        check(!CompanionMoments.StepAside(0,9,0,1) && !CompanionMoments.StepAside(float.NaN,0,1,0),
            "no dodge on teleport or invalid movement");
        for(int degrees=0;degrees<360;degrees+=15)
        {
            float x=(float)Math.Cos(degrees*Math.PI/180),z=(float)Math.Sin(degrees*Math.PI/180);
            check(!CompanionMoments.StepAside(0,0,x,z) && CompanionMoments.StepAside(.4f*x,.4f*z,x,z) &&
                !CompanionMoments.StepAside(.4f*x,.4f*z,-z,x),"camera-independent travel test "+degrees);
        }
        check(!CompanionMoments.RoundDue(true,true,true,true,5,4) && !CompanionMoments.RoundDue(true,false,false,true,5,4) &&
            !CompanionMoments.RoundDue(true,true,false,false,5,4) && CompanionMoments.RoundDue(true,true,false,true,5,4),
            "area round requires open store and unoccupied employee");
        foreach(int pose in new[]{CompanionMotionMath.Listen,CompanionMotionMath.Praise,CompanionMotionMath.Wipe,CompanionMotionMath.RubShoulder,CompanionMotionMath.Clean,CompanionMotionMath.Fix})
        {
            var frame=CompanionMotionMath.Sample(pose,1.4f,3,1);
            var stop=CompanionMotionMath.Sample(pose,1.4f,3,0);
            check(frame.Pitch>0 && frame.Weight>0 && stop.Pitch==0 && stop.Smile==0 && stop.EarL==0,"body and expression fade for pose "+pose);
        }
        var gate=new CompanionLifePolicy();
        gate.Observe(0,true);
        check(!gate.HelpDue(15),"help waits through initial cooldown");
        check(gate.HelpDue(30),"settled idle companion can help");
        gate.HelpAttempt(30);
        check(!gate.HelpDue(209) && gate.HelpDue(210),"help attempts have three minute cooldown");
        gate.Observe(211,false);gate.Observe(212,true);
        check(!gate.HelpDue(226) && gate.HelpDue(227),"new native activity resets idle settling");
        var pref=new CompanionBehaviorPreferences();
        gate.ObservePose(227,true);
        check(gate.NextPose(228,pref,false)<0 && gate.NextPose(229,pref,false)==0,"first stretch after two settled seconds");
        gate.Started(229,0,1,1);
        check(CompanionLifePolicy.Light(gate.NextPose(250,pref,false)) && gate.NextPose(251,pref,false)==2,"rotate full poses with a 22 second upper interval");
        gate.Defer(252);
        check(!gate.HelpDue(1000) && CompanionLifePolicy.Light(gate.NextPose(1000,pref,false)),"intervention prevents help and full poses without new observation");
        gate.Reset();gate.Observe(0,false);gate.ObservePose(0,true);
        check(gate.NextPose(2,pref,false)==0 && !gate.HelpDue(60),"manual rest permits visual gestures without lending the employee");
        gate.Reset();gate.ObservePose(0,false);
        check(gate.NextPose(3,pref,false)==CompanionMotionMath.EarFlick,"a working companion can flick ears");
        gate.Started(3,CompanionMotionMath.EarFlick,0,1);
        check(gate.NextPose(11,pref,false)<0 && gate.NextPose(12,pref,false)==1,"busy reaction spacing and rotation");
        pref.Frequency="關";
        check(gate.NextPose(500,pref,true)<0,"master off suppresses all automatic poses");
        check(!CompanionLifePolicy.CanPose(2,0,1,false,true) && !CompanionLifePolicy.CanPose(2,0,0,true,true),"even direct requests respect motion and held stock");
        check(CompanionLifePolicy.CanPose(0,1,0,false,false) && !CompanionLifePolicy.CanPose(2,4,0,false,false),"automatic full gestures distinguish rest and active work");
        check(CompanionLifePolicy.Light(11) && CompanionLifePolicy.Light(1) && !CompanionLifePolicy.Light(0) && !CompanionLifePolicy.Light(5),"carrying permits only hands-free poses");
        gate.Reset();gate.Observe(500,true);
        check(!gate.HelpDue(529) && gate.HelpDue(530),"shop reset does not inherit stale cooldown clock");
        check(CompanionLifePolicy.Idle(0,1,0,false,false,0,false),"native rest state may gesture");
        check(CompanionLifePolicy.Idle(3,-1,0,true,true,0,false),"known uncommitted storage wait can be considered");
        check(!CompanionLifePolicy.Idle(3,1,0,false,false,0,false),"committed empty-handed box pickup is not idle");
        check(!CompanionLifePolicy.Idle(1,3,0,false,false,0,false),"cashier at assigned checkout is not borrowed");
        check(!CompanionLifePolicy.Idle(4,1,0,false,false,0,false) && !CompanionLifePolicy.Idle(7,1,0,false,false,0,false),"security patrol and production remain dedicated");
        check(!CompanionLifePolicy.Idle(0,1,1,false,false,0,false),"carried items prevent idle gestures");
        check(!CompanionLifePolicy.Idle(0,1,0,false,false,0,true),"walking prevents idle gestures");
        check(!CompanionLifePolicy.Idle(3,-1,0,true,false,0,false),"unknown wait cannot be borrowed");
        check(!CompanionLifePolicy.Idle(5,-1,0,true,true,2,false),"repair coroutine is not idle");
        check(!CompanionStep.TryParse(JObject.Parse("{steps:[{kind:'restock',rowPair:0,oneDelivery:true}]}"),false,out _),"internal proactive fields cannot expand API tool schema");
    }
}
