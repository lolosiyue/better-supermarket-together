using System.Numerics;
using BetterSupermarketTogether;

internal static class MotionChecks
{
    private static void CheckApronAndRest(Action<bool,string> check)
    {
        var face=new CompanionFacePolicy(new Random(3));
        foreach(int hz in new[]{24,30,60,90,120,144})
        {
            bool valid=true;
            float last=0;
            for(int i=0;i<=5*hz;i++)
            {
                var p=CompanionMotionMath.Sample(2,i/(float)hz,5,1);
                valid &= p.ApronLeft>=0 && p.ApronLeft<=1 && p.ApronRight>=0 && p.ApronRight<=1 &&
                    p.ApronHem>=0 && p.ApronHem<=1 && p.ApronFold>=0 && p.ApronFold<=1 &&
                    p.ApronContact>=0 && p.ApronContact<=1 && Math.Abs(p.ApronHem-last)*hz<4;
                last=p.ApronHem;
            }
            check(valid && last==0,"apron lifts and settles continuously at "+hz+" Hz");
        }
        var lift=CompanionMotionMath.Sample(2,.92f,5,1);
        var draw=CompanionMotionMath.Sample(2,1.75f,5,1);
        var low=CompanionMotionMath.Sample(2,2.10f,5,1);
        var second=CompanionMotionMath.Sample(2,3.21f,5,1);
        check(lift.ApronLeft>lift.ApronRight && lift.ApronRight>lift.ApronHem && lift.ApronFold>.9f,
            "each hand picks up the panel before the loose hem follows");
        check(draw.ApronHem>.9f && draw.ApronContact==1 && low.ApronHem>low.ApronLeft &&
            low.Smooth>.90f && low.Pitch>10 && low.Flare>2 && draw.Skirt>0,
            "hands follow the panel as the torso leans, independently of the skirt");
        check(second.ApronLeft>0 && second.ApronRight>second.ApronLeft && second.ApronRight<.75f,
            "second pass is smaller and asymmetric");
        var channels=face.Update(1.75,.016,draw);
        check(channels["apronLeft"]==draw.ApronLeft && channels["apronRight"]==draw.ApronRight &&
            channels["apronHem"]==draw.ApronHem && channels["apronFold"]==draw.ApronFold,
            "four cloth channels follow pose values");
        var stopped=face.Update(1.77,.016,CompanionMotionMath.Sample(2,1.75f,5,0));
        check(stopped["apronLeft"]==0 && stopped["apronRight"]==0 && stopped["apronHem"]==0 &&
            stopped["apronFold"]==0 && face.Update(1.80,.016)["apronHem"]==0,
            "no residual cloth motion when a task interrupts smoothing");
        var sweep=CompanionMotionMath.Sample(CompanionMotionMath.Rubble,.94f,CompanionMotionMath.SweepDuration,1);
        var end=CompanionMotionMath.Sample(CompanionMotionMath.Rubble,CompanionMotionMath.SweepDuration,CompanionMotionMath.SweepDuration,1);
        check(sweep.ApronContact==1 && sweep.ApronLeft>.3f && sweep.ApronRight==0 &&
            sweep.ApronFold>.2f && sweep.ApronHem>.1f && sweep.Crouch>.95f,
            "brush hand stays free while the other hand gathers the lace");
        check(end.ApronContact==0 && end.ApronLeft==0 && end.ApronHem==0 && end.ApronFold==0 &&
            CompanionMotionMath.Sample(CompanionMotionMath.Rubble,.94f,CompanionMotionMath.SweepDuration,0).ApronContact==0,
            "standing up or interrupting a sweep releases the apron");
        check(CompanionMotionMath.RicePropScale(.82f)==0 && CompanionMotionMath.RicePropScale(.91f)>.5f &&
            CompanionMotionMath.RicePropScale(1)==1 && CompanionMotionMath.RicePropScale(-1)==0,
            "the bowl and spoon appear together after the hands reach them");
        check(CompanionMotionMath.BrushPropScale(.74f)==0 && CompanionMotionMath.BrushPropScale(.86f)>.4f &&
            CompanionMotionMath.BrushPropScale(1)==1 && CompanionMotionMath.BrushPropScale(0)==0,
            "the broom opens from a secure grip and retreats when released");
        var listen=CompanionMotionMath.Sample(CompanionMotionMath.Listen,1,1.95f,1);
        var shy=CompanionMotionMath.Sample(6,1.2f,2.4f,1);
        var curious=CompanionMotionMath.Sample(7,1,2,1);
        var tired=CompanionMotionMath.Sample(CompanionMotionMath.Fatigue,2,4.25f,1);
        var rest=CompanionMotionMath.Sample(CompanionMotionMath.Unwind,.5f,2,1);
        var release=CompanionMotionMath.Sample(CompanionMotionMath.Unwind,1.55f,2,1);
        check(shy.Shoulders>8 && curious.Roll<-7 && listen.Pitch>10 && listen.Yaw>9,
            "shy shrug, curious tilt and listening lean use distinct body poses");
        check(tired.CloseEyes>.9f && tired.Shoulders<0 && tired.Pitch>11 &&
            rest.Shoulders>5 && release.Shoulders<0 && rest.Pitch<0 && release.Pitch>0,
            "fatigue slumps while unwinding raises and releases the shoulders");
        var policy=new CompanionLifePolicy();
        var pref=new CompanionBehaviorPreferences {Stretch=false,Skirt=false};
        policy.ObservePose(0,true);
        check(policy.NextPose(3,pref,true)==8,"a tired shift still has a yawn");
        policy.Started(3,8,0,1);
        check(policy.NextPose(27,pref,true)==CompanionMotionMath.Fatigue &&
            policy.NextPose(27,pref,false)!=CompanionMotionMath.Fatigue,"eye rub requires fatigue and a settled worker");
        policy.ObservePose(27,false);
        check(policy.NextPose(31,pref,true)!=CompanionMotionMath.Fatigue,"active work preempts full-body fatigue");
        policy.ObservePose(32,true);
        pref.Yawn=false;
        check(policy.NextPose(40,pref,true)!=CompanionMotionMath.Fatigue,"respect the tired gesture setting");
        pref.Yawn=true;pref.Frequency="關";
        check(policy.NextPose(60,pref,true)<0,"the master switch also silences the new gestures");
        check(policy.CoolDownPose()==CompanionMotionMath.Unwind && policy.CoolDownPose()==4,
            "a quiet exhale alternates with the original shoulder roll");
        policy.Reset();
        check(policy.CoolDownPose()==CompanionMotionMath.Unwind,"a new companion resets the post-work cycle");
        check(CompanionMotionMath.TrayDrop>.31f && CompanionMotionMath.TrayDrop<.43f &&
            CompanionMotionMath.TrayReach>0 && CompanionMotionMath.TrayReach<.1f,
            "the carried tray clears the apron at waist height");
    }

    private static void CheckDressClearance(Action<bool,string> check)
    {
        check(CompanionMotionMath.WideStance(.18f)==0 && CompanionMotionMath.WideStance(.265f)==1 &&
            Math.Abs(CompanionMotionMath.WideStance(.225f)-.5f)<.00001f,
            "ordinary footsteps keep the resting hip width and a wide step lifts both cloth and arms");
        check(CompanionMotionMath.SquatLift(.60f,1)==0 && CompanionMotionMath.SquatLift(-1,0)==0 &&
            Math.Abs(CompanionMotionMath.SquatLift(.32f,1)-.20f)<.00001f &&
            Math.Abs(CompanionMotionMath.SquatLift(1.04f,2)-.03f)<.00001f,
            "deep squat relief has a scale-aware soft limit and leaves standing poses untouched");
        check(CompanionMotionMath.GripInset(1.1f,false)==0 &&
            CompanionMotionMath.GripInset(.95f,true)==.004f &&
            CompanionMotionMath.GripInset(1.025f,true)>0 &&
            CompanionMotionMath.GripInset(1.025f,true)<CompanionMotionMath.GripInset(1.025f,false),
            "only the visual wrist closes the small avatar gap, with a smaller inset for trays");
        check(CompanionMotionMath.Airborne(1,0)==0 && CompanionMotionMath.Airborne(-1,1)==0 &&
            CompanionMotionMath.Airborne(.06f,1)==0 && CompanionMotionMath.Airborne(.31f,1)==1,
            "grounded ankles keep the native contact, airborne correction is bounded");
        check(CompanionMotionMath.Standing(-1)==0 && CompanionMotionMath.Standing(.34f)==0 &&
            CompanionMotionMath.Standing(.86f)==1 && CompanionMotionMath.Standing(1)==1,
            "falls and inversions release the upright pose");
        check(CompanionMotionMath.Standing(1,0)==0 && CompanionMotionMath.Standing(1,-1)==0 &&
            CompanionMotionMath.Standing(1,.915f)==1 && CompanionMotionMath.Standing(.60f,.70f)>0 &&
            CompanionMotionMath.Standing(.60f,.70f)<1,
            "sideways and inverted rigs blend out of upright corrections");
        check(CompanionMotionMath.PanelAngle(-1,.25f,0)==0 &&
            CompanionMotionMath.PanelAngle(0,.25f,0)==0 &&
            CompanionMotionMath.PanelAngle(.05f,.5f,10)==0 &&
            CompanionMotionMath.PanelAngle(.5f,-1,0)==58 &&
            Math.Abs(CompanionMotionMath.PanelAngle(.2f,.2f,5)-40)<.0001f,
            "side panel clearance uses the bind angle and clamps extreme knees");
        bool valid=true;
        for(int step=-100;step<=100;step++)
        {
            float x=step*.01f;
            CompanionMotionMath.PanelLift(x,0,-.8f,out float front,out float back);
            valid &= front>=0 && front<=38 && back>=0 && back<=28;
            if(x<0)valid &= front==0;
            if(x>0)valid &= back==0;
            if(x>.4f)valid &= front==38;
            if(x<-.4f)valid &= back==28;
        }
        CompanionMotionMath.PanelLift(.08f,.09f,-.8f,out float a,out float b);
        CompanionMotionMath.PanelLift(0,-.26f,-.49f,out float c,out float d);
        check(valid && a==0 && b==0 && c==0 && d>0,
            "front panels respond to a leading knee and the back panels clear a raised heel");
    }

    private static void CheckCuffs(Action<bool,string> check)
    {
        var raw=new byte[]{0,1,2};
        var indices=new CompanionMeshAccessor(raw,0,0,3,0,0,3,5121,1,false);
        int[] source=indices.Triangles(126738);
        int[] lined=indices.Triangles(126738,false,CompanionCuffs.Lining);
        check(lined.Length==207 && source.SequenceEqual(new[]{2,1,0}) && source.SequenceEqual(lined.Take(3)) &&
            lined.Skip(3).SequenceEqual(CompanionCuffs.Lining),"retain the original surface and add two cuff linings");
        var seen=new HashSet<int>();
        for(int side=0;side<2;++side)
        {
            var faces=lined.Skip(3+side*102).Take(102).ToArray();
            var ids=faces.Distinct().ToArray();
            check(ids.Length==24 && ids.All(i=>i>=0 && i<126738),"two existing twelve-vertex loops per sleeve");
            check(ids.All(i=>seen.Add(i)),"the two sleeves share no skin vertices");
            var edges=new HashSet<(int a,int b)>();
            bool noRepeats=true;
            for(int i=0;i<faces.Length;i+=3)
                for(int j=0;j<3;++j)
                {
                    int a=faces[i+j],b=faces[i+(j+1)%3];
                    noRepeats &= a!=b && edges.Add((a,b));
                }
            var rim=edges.Where(e=>!edges.Contains((e.b,e.a))).ToArray();
            check(noRepeats && rim.Length==12,"adjacent faces have opposite winding and leave only the outer rim");
            check(rim.Select(e=>e.a).Distinct().Count()==12 && rim.Select(e=>e.b).Distinct().Count()==12,
                "each rim vertex has one incoming and one outgoing edge");
            int cursor=rim.FirstOrDefault().a;
            var loop=new HashSet<int>();
            while(loop.Add(cursor) && loop.Count<=12)cursor=rim.FirstOrDefault(e=>e.a==cursor).b;
            check(loop.Count==12 && cursor==rim.FirstOrDefault().a,"a single closed rim fits each cuff");
        }
        foreach (var bad in new[]{new[]{0,1,3},new[]{-1,1,2},new[]{0,1},CompanionCuffs.Lining})
        {
            bool rejected=false;
            try { indices.Triangles(3,false,bad); } catch (System.IO.IOException) { rejected=true; }
            check(rejected,"reject malformed lining triangles or the wrong mesh");
        }
    }

    private static void CheckStride(Action<bool,string> check)
    {
        foreach(int hz in new[]{24,30,60,90,120,144})
        {
            float dt=1f/hz;
            foreach(float speed in new[]{.55f,1.35f,1.85f,2.24f,2.68f,3.5f,5f,8f,12f})
            {
                var gait=new CompanionStride();
                bool bounded=true,alternating=true;
                for(int i=0;i<4*hz;i++)
                {
                    float old=gait.Phase;
                    gait.Update(speed*dt,dt,true);
                    float advance=gait.Phase-old;
                    if(advance<0)advance++;
                    var left=gait.Foot(false);
                    var right=gait.Foot(true);
                    bounded &= gait.Phase>=0 && gait.Phase<1 && gait.Weight>=0 && gait.Weight<=1 &&
                        gait.Run>=0 && gait.Run<=1 && advance<=CompanionStride.MaxCadence*dt+.00001f &&
                        left.Out>.05f && right.Out>.05f && Math.Abs(left.Forward)<.56f && Math.Abs(right.Forward)<.56f &&
                        left.Height>-.02f && left.Height<.38f && right.Height>-.02f && right.Height<.38f &&
                        Math.Abs(left.Pitch)<65 && Math.Abs(right.Toes)<65;
                    var other=gait;
                    other.Phase=(other.Phase+.5f)%1;
                    var shoe=other.Foot(false);
                    alternating &= Math.Abs(shoe.Forward-right.Forward)<.0001f &&
                        Math.Abs(shoe.Height-right.Height)<.0001f && Math.Abs(shoe.Pitch-right.Pitch)<.001f;
                }
                string label=speed+" m/s at "+hz+" Hz";
                check(bounded && alternating && gait.Weight==1,"bounded alternating steps "+label);
                check((speed>2.72f ? gait.Run==1 : speed<=1.57f ? gait.Run==0 : gait.Run>0 && gait.Run<1),
                    "walk and run blend "+label);
                // A flat part of the sole must stay put in world space, even
                // when the employee can travel faster than a normal running pace.
                float contact=.566f+(CompanionStride.RunStance-.566f)*gait.Run;
                gait.Phase=contact*.5f;
                var first=gait.Foot(false);
                const float slice=.0005f;
                gait.Update(speed*slice,slice,true);
                var next=gait.Foot(false);
                check(Math.Abs(next.Forward-first.Forward+speed*slice)<.00001f,
                    "no backward slide at midstance "+label);
                var snapshot=gait;
                gait.Update(10,0,true);
                gait.Update(float.NaN,dt,true);
                gait.Update(17,dt,true);
                gait.Update(1,.5f,true);
                check(gait.Phase==snapshot.Phase && gait.Weight==snapshot.Weight && gait.Run==snapshot.Run,
                    "pause, invalid sample and teleport are not footsteps "+label);
                for(int i=0;i<hz;i++)gait.Update(speed*dt,dt,false);
                check(gait.Phase==0 && gait.Weight==0 && gait.Run==0,"release into non-walk animation "+label);
            }
            var still=new CompanionStride();
            for(int i=0;i<hz;i++)still.Update(0,dt,true);
            check(still.Weight==0,"a stationary walking animator stays at rest "+hz);
        }
    }

    internal static void Run(Action<bool,string> check)
    {
        CheckStride(check);
        CheckCuffs(check);
        CheckRestingHead(check);
        CheckDressClearance(check);
        foreach(int hz in new[]{30,60,144})
        {
            float last=0;
            for(int i=0;i<=2*hz;i++)
            {
                var p=CompanionMotionMath.Sample(CompanionMotionMath.Rubble,i/(float)hz,CompanionMotionMath.SweepDuration,1);
                if(p.Crouch<0 || p.Crouch>1 || p.Sweep<last || p.Sweep>1)
                    throw new Exception("Rubble pose discontinuity");
                last=p.Sweep;
            }
            var hit=CompanionMotionMath.Sample(CompanionMotionMath.Rubble,CompanionMotionMath.SweepContact,CompanionMotionMath.SweepDuration,1);
            var recovered=CompanionMotionMath.Sample(CompanionMotionMath.Rubble,CompanionMotionMath.SweepDuration,CompanionMotionMath.SweepDuration,1);
            check(hit.Crouch>.99f && Math.Abs(hit.Sweep-.5f)<.03f && recovered.Crouch==0 && last==1,"brush crosses the fragment at contact and recovers at "+hz+" Hz");
        }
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
        CheckApronAndRest(check);
        var yawn=face.Update(1.6,.016,CompanionMotionMath.Sample(8,1.6f,3.2f,1));
        check(yawn["aa"]>.8 && yawn["blink"]>.9,"eyes close and mouth opens while yawning");
        bool bite=false; int taken=0; double chew=0; bool valid=true;
        for(int i=0;i<=480;i++)
        {
            float t=i/60f;
            var rice=CompanionMotionMath.Sample(CompanionMotionMath.Rice,t,8,1);
            var frame=face.Update(t,1d/60,rice);
            if(bite && !rice.HasBite){taken++;valid &= rice.Lift>.99 && rice.CloseEyes>.96 && frame["aa"]>.12;}
            bite=rice.HasBite; chew=Math.Max(chew,frame["ou"]);
            valid &= frame.Values.All(v=>v>=0 && v<=1);
        }
        check(valid && taken==3 && chew>.25,"three timed spoonfuls, relaxed eyes, mouth opening and chewing");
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
