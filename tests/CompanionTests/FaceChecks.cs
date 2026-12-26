using BetterSupermarketTogether;

internal static class FaceChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const double dt=1/60.0;
        var face=new CompanionFacePolicy(new Random(7));
        int blinks=0;double peak=0,longest=0,run=0;bool closed=false;
        for(double t=0;t<60;t+=dt)
        {
            double blink=face.Update(t,dt)["blink"];peak=Math.Max(peak,blink);
            if(blink>0)run+=dt;else{longest=Math.Max(longest,run);run=0;}
            if(blink>.99 && !closed){blinks++;closed=true;}if(blink<.5)closed=false;
        }
        check(blinks>=10 && blinks<=36 && peak>.99,"she blinks naturally every few seconds: "+blinks+" in a minute");
        check(longest>.15 && longest<.4,"a blink is quick, about a fifth of a second");
        var tired=new CompanionFacePolicy(new Random(7)){Tired=true};
        double tiredLongest=0;run=0;
        for(double t=0;t<60;t+=dt){if(tired.Update(t,dt)["blink"]>0)run+=dt;else{tiredLongest=Math.Max(tiredLongest,run);run=0;}}
        check(tiredLongest>longest*1.3,"tired blinks are slower");

        face=new CompanionFacePolicy(new Random(1));
        face.SetBase("happy",.35);
        IReadOnlyDictionary<string,double> w=null!;
        for(double t=0;t<1;t+=dt)w=face.Update(t,dt);
        check(Math.Abs(w["happy"]-.35)<1e-6 && w["sad"]==0,"resting face follows mood");
        face.Express(1,"sad",.6,2);
        for(double t=1;t<1.5;t+=dt)w=face.Update(t,dt);
        check(Math.Abs(w["sad"]-.6)<1e-6 && w["happy"]==0,"a reaction replaces the resting face quickly");
        for(double t=1.5;t<4;t+=dt)w=face.Update(t,dt);
        check(w["sad"]==0 && Math.Abs(w["happy"]-.35)<1e-6,"after the reaction she returns to her resting face");
        face.Express(4,"HAPPY",1,5);face.Express(4,"unknown",1,5);
        bool blinkSeen=false;
        for(double t=4;t<9;t+=dt){w=face.Update(t,dt);if(t>4.5 && w["blink"]>0)blinkSeen=true;}
        check(!blinkSeen,"a full smile (closed happy eyes) suppresses blinking");

        face=new CompanionFacePolicy(new Random(3));
        face.SetBase("happy",1);
        double open=0,maxEmotion=0;
        face.Speak(0,2);
        for(double t=0;t<2;t+=dt){w=face.Update(t,dt);open=Math.Max(open,CompanionFacePolicy.Visemes.Max(v=>w[v]));if(t>1)maxEmotion=Math.Max(maxEmotion,w["happy"]);}
        check(open>.2 && maxEmotion<=CompanionFacePolicy.TalkingEmotionCap+1e-9 && face.Talking(1.9),"talking moves the mouth and softens the emotion");
        var shapes=new HashSet<string>();face.Speak(2,3);
        for(double t=2;t<5;t+=dt){w=face.Update(t,dt);foreach(var v in CompanionFacePolicy.Visemes)if(w[v]>.3)shapes.Add(v);}
        check(shapes.Count>=3,"speech cycles through several mouth shapes");
        for(double t=5;t<5.5;t+=dt)w=face.Update(t,dt);
        check(!face.Talking(5.5) && CompanionFacePolicy.Visemes.All(v=>w[v]==0),"the mouth closes when she stops talking");
        face.Reset();w=face.Update(6,dt);
        check(w["happy"]==0 && CompanionFacePolicy.Visemes.All(v=>w[v]==0),"reset returns to a neutral face");

        var layered = new CompanionFacePolicy(new Random(7));
        layered.SetBase("happy",.35);
        double strongest=0, lidTotal=0;
        for(double t=0;t<15;t+=dt)
        {
            w=layered.Update(t,dt);
            strongest=Math.Max(strongest,w["blink"]);
            lidTotal=Math.Max(lidTotal,w["blink"]+w["happyEyes"]);
        }
        check(Math.Abs(w["happy"]-.35)<1e-8 && w["happyEyes"]<.05, "Tide Star resting smile keeps the eyes open");
        check(strongest>.94 && lidTotal<=1.0000001,"Tide Star can fully blink while smiling without crossing the lids");
        var eyes=Enumerable.Range(0,101).Select(i=>CompanionFacePolicy.SmilingEyes(i*.01)).ToArray();
        check(eyes[0]==0 && eyes[72]<.2 && eyes[95]==1 && eyes.Zip(eyes.Skip(1),(a,b)=>a<=b).All(x=>x),
              "Tide Star lid curve is monotone from neutral to a broad grin");
        check(Math.Abs(w["smileWide"] - .042875)<1e-8 && Math.Abs(w["smileSoft"] - .307125)<1e-8,
              "a resting smile moves the mouth corners before opening the jaw");
        layered.Express(15,"happy",1,4);
        for(double t=15;t<16;t+=dt)w=layered.Update(t,dt);
        check(w["happyEyes"]==1 && w["blink"]==0, "Tide Star joyful eyes close once");
        check(w["smileSoft"]==0 && w["smileWide"]==1, "a full grin reaches the authored mouth pose");
        var gesture=new CompanionMotionMath.Pose { Weight=1, Smile=.95f, CloseEyes=.74f };
        w=layered.Update(16,dt,gesture);
        check(w["blink"]>=.739 && w["blink"]+w["happyEyes"]<=1.0000001, "Tide Star gesture closure stays in range");
        layered.Speak(16,2);
        for(double t=16;t<17;t+=dt)w=layered.Update(t,dt);
        check(w["happyEyes"]<.10 && w["happy"]<=.5 && w["happy"]>0, "Tide Star keeps eye contact while speaking");
        check(w.ContainsKey("smileWide") && w.ContainsKey("smileSoft") && w.ContainsKey("lookLeft"), "star channels stay active during speech");

        var focus = new CompanionFacePolicy(new Random(17));
        focus.LookAt(.3,.4,.866,1);
        w=focus.Update(0,dt);
        double first=w["lookLeft"];
        check(first>0 && first<.19 && w["lookUp"]>first && w["lookDown"]==0 && w["lookRight"]==0,
              "gaze eases toward the visible player in head-local space");
        for(int i=1;i<=18;i++) w=focus.Update(i*dt,dt);
        double steady=w["lookLeft"];
        check(steady>.59 && steady<.62 && w["lookUp"]>.73, "gaze settles on a stationary target");
        focus.LookAt(.65,.36,-.669,1);
        w=focus.Update(.32,dt);
        check(w["lookLeft"]>0 && w["lookLeft"]<steady, "a target behind her lets the eyes drift back to centre");
        focus.LookAt(-.6,-.42,.68,1);
        for(int i=20;i<=41;i++) w=focus.Update(i*dt,dt);
        check(w["lookRight"]>.8 && w["lookDown"]>.51 && w["lookLeft"]==0 && w["lookUp"]==0 &&
              Math.Pow(w["lookRight"],2)+Math.Pow(w["lookDown"],2)<=1, "opposite diagonal stays within the eye sockets");
        focus.LookAt(double.NaN,.7,.6,1);
        for(int i=42;i<80;i++) w=focus.Update(i*dt,dt);
        check(w["lookRight"]<.0001 && w["lookDown"]<.0001 && w["lookLeft"]==0 && w["lookUp"]==0, "invalid gaze clears smoothly");
        focus.LookAt(.3,.4,.866,1);
        focus.Reset();
        w=focus.Update(0,dt);
        check(w["lookLeft"]+w["lookRight"]+w["lookUp"]+w["lookDown"]==0, "a new avatar starts looking straight ahead");
        var thanks = CompanionMotionMath.Sample(CompanionMotionMath.Praise,1.56f,2,1);
        w=focus.Update(.1,dt,thanks);
        check(thanks.Wink==1 && w["blinkRight"]>.4 && w["blinkLeft"]==0 &&
              w["blinkRight"]+w["blink"]+w["happyEyes"]<=1.000001, "a wink only closes the right eye once");
        w=focus.Update(.3,dt,CompanionMotionMath.Sample(CompanionMotionMath.Praise,2,2,1));
        check(w["blinkRight"]==0 && w["blinkLeft"]==0, "the wink ends with the gesture");
        bool isolated=true;
        for(int k=0;k<=17;k++) if(k!=CompanionMotionMath.Praise)
            isolated &= CompanionMotionMath.Sample(k,1.56f,2,1).Wink==0;
        check(isolated, "other tasks and gestures never trigger the praise wink");

        check(CompanionChatPolicy.TakeEmotion("[happy] 補好了啦",out var e)=="補好了啦" && e=="happy","leading expression tag sets the face and is hidden");
        check(CompanionChatPolicy.TakeEmotion("［SAD］唉\n[sad]真的",out e)=="唉\n真的" && e=="sad","full-width and repeated tags are removed");
        check(CompanionChatPolicy.TakeEmotion("[neutral] ok",out e)=="ok" && e==null,"neutral tag means no expression");
        check(CompanionChatPolicy.TakeEmotion("好 [test] 喔",out e)=="好 [test] 喔" && e==null && CompanionChatPolicy.TakeEmotion(null,out e)=="","unknown brackets are kept and null is safe");
    }
}
