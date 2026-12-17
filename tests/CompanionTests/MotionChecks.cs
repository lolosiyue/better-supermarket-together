using System.Numerics;
using BetterSupermarketTogether;

internal static class MotionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        CheckRestingHead(check);
        var visibility=new CompanionGazePolicy();
        check(visibility.Visible(1,true,true) && visibility.Visible(1.21,false,true) && !visibility.Visible(1.4,false,true),
            "a single missed 5 Hz sample does not drop gaze");
        check(!visibility.Visible(2,true,false),"a deliberate pose releases eye contact immediately");
        foreach(int fps in new[]{30,60,144})
        {
            var filtered=Quaternion.Identity;
            var side=Quaternion.CreateFromAxisAngle(Vector3.UnitY,MathF.PI/2);
            float max=0;
            for(int i=0;i<fps*2;i++)
            {
                var q=CompanionRigPolicy.Follow(filtered,i<fps ? side : Quaternion.Identity,1f/fps,150);
                max=MathF.Max(max,2*MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(filtered,q)),0,1))*180/MathF.PI);
                filtered=q;
            }
            check(max<=150f/fps+.02f && MathF.Abs(filtered.W)>.9999f,"bounded turns and smooth return at "+fps+" FPS");
            check(CompanionRigPolicy.Follow(filtered,side,0,150)==filtered,"paused head holds its last pose");
        }
        CheckGreetings(check);
        var face=new CompanionFacePolicy(new Random(1));
        var flick=CompanionMotionMath.Sample(CompanionMotionMath.EarFlick,.755f,1.85f,1);
        var expression=face.Update(.755,.016,flick);
        check(expression["earR"]>.98 && expression["earL"]<.6 && flick.Roll!=0,"ears flick independently with head motion");
        check(face.Update(.8,.016)["earR"]==0,"ear morph returns to rest");
        var stroke=CompanionMotionMath.Sample(2,1.25f,5,1);
        check(stroke.Flare>10 && stroke.Pitch>10 && stroke.Skirt>5,"skirt sweep follows the torso");
        var yawn=face.Update(1.6,.016,CompanionMotionMath.Sample(8,1.6f,3.2f,1));
        check(yawn["aa"]>.8 && yawn["blink"]>.9,"eyes close and mouth opens while yawning");
        bool bite=false; int taken=0; double chew=0; bool valid=true;
        for(int i=0;i<=480;i++)
        {
            float t=i/60f;
            var rice=CompanionMotionMath.Sample(CompanionMotionMath.Rice,t,8,1);
            var frame=face.Update(t,1d/60,rice);
            if(bite && !rice.HasBite){taken++;valid &= rice.Lift>.99 && frame["aa"]>.12;}
            bite=rice.HasBite; chew=Math.Max(chew,frame["ou"]);
            valid &= frame.Values.All(v=>v>=0 && v<=1);
        }
        check(valid && taken==3 && chew>.25,"three timed spoonfuls, mouth opening and chewing");
        check(face.Update(9,.016)["ou"]==0,"no residual chewing after interruption");
        var root=Vector3.Zero; var joint=new Vector3(.6f,.8f,0); var end=new Vector3(1.2f,0,0);
        var goal=new Vector3(.8f,.2f,.3f);
        bool ok=CompanionMotionMath.Solve(root,joint,end,goal,out var bend,out var tip);
        check(ok && Vector3.Distance(tip,goal)<1e-5f,"reachable grip reaches native hand target");
        check(MathF.Abs(Vector3.Distance(root,bend)-1)<1e-5f && MathF.Abs(Vector3.Distance(bend,tip)-1)<1e-5f,"grip correction preserves both bone lengths");
        CompanionMotionMath.Solve(root,joint,end,new Vector3(8,0,0),out bend,out tip);
        check(tip.X<2 && tip.X>1.99f && bend.Y>=0,"unreachable grip clamps without stretching or elbow reversal");
        check(!CompanionMotionMath.Solve(root,root,end,goal,out _,out _),"zero-length bones safely skip IK");
        check(!CompanionMotionMath.Solve(root,joint,end,root,out _,out _),"goal at limb root safely skips IK");
        var random=new Random(31); bool lengths=true,finite=true;
        for(int i=0;i<1000;i++)
        {
            goal=new Vector3((float)random.NextDouble()*6-3,(float)random.NextDouble()*6-3,(float)random.NextDouble()*6-3);
            CompanionMotionMath.Solve(root,joint,end,goal,out bend,out tip);
            lengths &= MathF.Abs(bend.Length()-1)<1e-4f && MathF.Abs(Vector3.Distance(bend,tip)-1)<1e-4f;
            finite &= float.IsFinite(bend.X+bend.Y+bend.Z+tip.X+tip.Y+tip.Z);
        }
        check(lengths && finite,"1000 varied foot/grip goals remain finite and preserve limb lengths");
        CompanionMotionMath.Solve(root,Vector3.UnitY,Vector3.UnitY*2,new Vector3(0,1.5f,0),out bend,out tip);
        check(float.IsFinite(bend.X+bend.Y+bend.Z) && Vector3.Distance(tip,new Vector3(0,1.5f,0))<1e-5f,"straight limb has stable fallback bend plane");
    }

    private static void CheckRestingHead(Action<bool,string> check)
    {
        static Quaternion Turn(float degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY,degrees*MathF.PI/180);
        static bool Same(Quaternion a,Quaternion b) => MathF.Abs(Quaternion.Dot(a,b))>.999999f;
        // A non-aligned bind pose must remain correct even when the worker turns around.
        var offset=Quaternion.CreateFromYawPitchRoll(-1.3f,.45f,1.1f);
        foreach (int heading in new[]{0,90,179,-160})
        {
            var torso=Turn(heading);
            var neutral=torso*offset;
            Quaternion Rest(Quaternion delta) => CompanionRigPolicy.RestingRotation(torso,offset,torso*delta*offset,10f);
            check(Same(Rest(Turn(90)),neutral) && Same(Rest(Turn(-90)),neutral),
                "side-facing idle head returns to its torso at heading "+heading);
            check(Same(Rest(Quaternion.CreateFromAxisAngle(Vector3.UnitZ,MathF.PI/2)),neutral),
                "sideways roll resets to calibrated head orientation at heading "+heading);
            check(Same(Rest(Turn(6)),torso*Turn(6)*offset),"small native head movements survive at heading "+heading);
        }
        bool bounded=true;
        foreach(float max in new[]{5f,10f})
        for(int degrees=-180;degrees<=180;degrees++)
        {
            var rotation=CompanionRigPolicy.RestingRotation(Quaternion.Identity,offset,Turn(degrees)*offset,max);
            float angle=MathF.Acos(MathF.Min(1,MathF.Abs(Quaternion.Dot(rotation,offset))))*360/MathF.PI;
            bounded &= angle<=max+.01f && MathF.Abs(CompanionRigPolicy.PassiveYaw(degrees))<=18;
        }
        check(bounded,"idle neck, head and passive gaze remain bounded through 360 degrees");
        check(CompanionRigPolicy.PassiveYaw(12)==12 && CompanionRigPolicy.PassiveYaw(-12)==-12 &&
            CompanionRigPolicy.PassiveYaw(60)<CompanionRigPolicy.PassiveYaw(45) &&
            CompanionRigPolicy.PassiveYaw(70)==0 && CompanionRigPolicy.PassiveYaw(-90)==0 &&
            CompanionRigPolicy.PassiveYaw(179)==0,"passive gaze returns to centre at the sides and behind");
    }

    private static void CheckGreetings(Action<bool,string> check)
    {
        var waveLeft=CompanionMotionMath.Greeting(false,.90f);
        var waveRight=CompanionMotionMath.Greeting(false,1.20f);
        check(waveLeft.Roll < -15 && waveRight.Roll > 25 && waveRight.Wrist.X-waveLeft.Wrist.X > .25f,
            "wave uses both wrist roll and a visible forearm sweep");
        check(CompanionMotionMath.Greeting(false,1.50f).Roll < -15 &&
              CompanionMotionMath.Greeting(false,1.80f).Roll > 25, "wave completes a second sweep");
        var ready=CompanionMotionMath.Greeting(true,.66f);
        var tap=CompanionMotionMath.Greeting(true,.965f);
        var recoil=CompanionMotionMath.Greeting(true,1.22f);
        check(ready.Weight==1 && ready.Tap==0 && tap.Tap==1 && tap.Wrist.Z-ready.Wrist.Z>.3f &&
              recoil.Wrist.Z<ready.Wrist.Z && recoil.Tap==0, "high five waits, reaches, then recoils before lowering");
        foreach(bool high in new[]{false,true})
        {
            float duration=high ? CompanionMotionMath.HighFiveSeconds : CompanionMotionMath.WaveSeconds;
            check(CompanionMotionMath.Greeting(high,0).Weight==0 &&
                  CompanionMotionMath.Greeting(high,duration).Weight==0,"gesture starts and ends on native animation");
            bool valid=true;
            foreach(float scale in new[]{.8f,1f,1.2f})
            foreach(int yaw in new[]{-85,-45,0,45,85})
            {
                // Bundled arm lengths in metres. Native hand swings must not change the elbow plane.
                float a=.250568f*scale, b=.246031f*scale;
                var rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,yaw*MathF.PI/180);
                var pole=Vector3.Transform(new Vector3(.65f,-1,.18f),rotation);
                var shoulder=new Vector3(1.1f,1.4f,-.4f);
                var previous=Vector3.Zero;
                for(int frame=0; frame<=duration*120;frame++)
                {
                    var pose=CompanionMotionMath.Greeting(high,frame/120f);
                    var target=shoulder+Vector3.Transform(pose.Wrist*(a+b),rotation);
                    var joint=shoulder+Vector3.UnitX*a*(frame%2==0 ? 1 : -1);
                    valid &= CompanionMotionMath.Solve(shoulder,joint,joint+Vector3.UnitZ*b,target,out var elbow,out var tip,pole);
                    valid &= pose.Weight>=0 && pose.Weight<=1 && Vector3.Distance(tip,target)<1e-5f &&
                        MathF.Abs(Vector3.Distance(elbow,shoulder)-a)<1e-5f &&
                        MathF.Abs(Vector3.Distance(tip,elbow)-b)<1e-5f &&
                        (frame==0 || Vector3.Distance(previous,elbow)<.025f*scale);
                    previous=elbow;
                }
            }
            check(valid, (high?"high five":"wave")+" preserves reach and elbow continuity at 120 Hz across 15 views and scales");
        }
    }
}
