using System.Collections.Generic;
using UnityEngine;
namespace BetterSupermarketTogether;
internal sealed class CompanionIdlePose
{
    private readonly int _kind;
    private readonly float _started,_duration;
    private float _stop=-1;
    private readonly Vector3? _lookTarget;
    private float _visitorYaw, _awaySign;
    private readonly bool _headOnly;
    internal bool Light => _headOnly || CompanionLifePolicy.Light(_kind);
    internal bool IsVisit { get; }
    internal bool IsNod => _kind==3;
    internal bool IsWave => _kind==5;
    internal bool IsRubble => _kind==CompanionMotionMath.Rubble;
    internal Vector3? GroundTarget => IsRubble && _stop<0 ? _lookTarget : null;
    internal bool IsHighFive => _kind==9;
    internal CompanionIdlePose(int kind,float now,Vector3? lookTarget=null,bool visit=false,bool headOnly=false)
    {
        IsVisit=visit; _headOnly=headOnly; _kind=kind; _started=now; _lookTarget=lookTarget;
        _duration=kind switch
        {
            CompanionMotionMath.Rubble => CompanionMotionMath.SweepDuration,
            CompanionMotionMath.Fatigue => 4.25f, CompanionMotionMath.Unwind => 2f,
            CompanionMotionMath.Clean => 1.45f, CompanionMotionMath.Fix => 1.92f,
            CompanionMotionMath.Listen => 1.95f, CompanionMotionMath.Praise => 2.55f,
            CompanionMotionMath.Wipe => 3.1f, CompanionMotionMath.RubShoulder => 3.65f,
            CompanionMotionMath.EarFlick => 1.85f,
            5 => CompanionMotionMath.WaveSeconds,
            9 => CompanionMotionMath.HighFiveSeconds,
            3 => 1.6f, 4 => 2.8f, 1 => 3.2f, 6 => 2.4f, 7 => 2f, 8 => 3.2f,
            _ => 5f
        };
    }
    internal void Stop(float now){if(_stop<0)_stop=now;}
    internal bool Apply(float now,CompanionPoseBridge bridge,Dictionary<string,Transform> human,Transform root,bool headOnly=false)
    {
        headOnly|=_headOnly;
        float release=IsWave?.18f:.3f;
        // Freeze the waving hand at interruption. Continuing its rising curve during
        // the fade would lift the arm further after the worker starts running.
        float elapsed=((IsWave || IsRubble) && _stop>=0 ? _stop : now)-_started;
        if(elapsed>=_duration || _stop>=0 && now-_stop>=release)return false;
        // The first ear flick peaks at 0.355 s, before the longer body fade reaches full weight.
        float ramp=IsRubble ? .39f : _kind==CompanionMotionMath.EarFlick?.24f:.65f;
        float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/ramp))*Mathf.SmoothStep(0,1,Mathf.Clamp01((_duration-elapsed)/ramp));
        float fade=_stop<0?1:1-Mathf.SmoothStep(0,1,(now-_stop)/release);
        weight*=fade;
        var head=human["head"];var hips=human["hips"];
        float height=Vector3.Distance(head.position,(human["leftFoot"].position+human["rightFoot"].position)*.5f);
        var up=root.up;var forward=root.forward;var right=root.right;
        bool greeting=_kind==5 || _kind==9;
        var gesture=greeting ? CompanionMotionMath.Greeting(_kind==9,elapsed) : default;
        if(greeting)weight=gesture.Weight*fade;
        bridge.Body(CompanionMotionMath.Sample(_kind,elapsed,_duration,weight),human,root,headOnly);
        if (_kind==CompanionMotionMath.EarFlick)
        {
            head.rotation=Quaternion.AngleAxis(2*(bridge.Motion.EarR-bridge.Motion.EarL),forward)*head.rotation;
        }
        else if (greeting)
        {
            var camera=Camera.main;
            Vector3? eye=camera!=null ? (Vector3?)camera.transform.position : _lookTarget;
            if (_stop<0 && eye.HasValue)
            {
                var flat=Vector3.ProjectOnPlane(eye.Value-head.position,up);
                if (flat.sqrMagnitude>.001f)
                {
                    float yaw=Vector3.SignedAngle(forward,flat,up);
                    // Keep the chosen side when the viewer passes directly behind the employee.
                    if (Mathf.Abs(yaw)>155 && Mathf.Abs(_visitorYaw)>60) yaw=Mathf.Sign(_visitorYaw)*155;
                    float limit=IsVisit ? 85f : 36f;
                    _visitorYaw=Mathf.MoveTowards(_visitorYaw,Mathf.Clamp(yaw,-limit,limit),Time.deltaTime*240);
                }
            }
            var facing=Quaternion.AngleAxis(_visitorYaw,up)*forward;
            var side=Vector3.Cross(up,facing);
            var chest=human.TryGetValue("chest",out var torso) ? torso : human["spine"];
            float twist=_visitorYaw*.37f;
            chest.rotation=Quaternion.AngleAxis(6*gesture.Tap*weight,side)
                *Quaternion.AngleAxis(twist*weight,up)*chest.rotation;
            head.rotation=Quaternion.AngleAxis((_visitorYaw-twist)*weight,up)*head.rotation;
            head.rotation=Quaternion.AngleAxis((_kind==5 ? -5 : 0)*weight,facing)*head.rotation;
            bridge.Greet(gesture,weight,up,facing,eye);
        }
        else if(_kind==6)
        {
            // Shy: meet the player's eyes, then look away and down.
            float p=Mathf.Clamp01(elapsed/_duration),away=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.6f,p));
            float yaw=TargetYaw(head,forward,up,35);
            if(_awaySign==0)_awaySign=yaw>=0?-1:1;
            yaw=Mathf.Lerp(yaw,_awaySign*22,away);
            head.rotation=Quaternion.AngleAxis(yaw*weight,up)*head.rotation;
            head.rotation=Quaternion.AngleAxis(16*away*weight,right)*head.rotation;
            head.rotation=Quaternion.AngleAxis(6*weight,forward)*head.rotation;
            if(!headOnly)
            {
                // The far hand arrives half a beat after the near one. Keep
                // the thumbs outside the hair and the fingertips below the eyes.
                var centre=head.position+height*(forward*.108f-up*(.058f+.013f*away));
                float later=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.81f,elapsed));
                // Open the hands slightly as a task interrupts the gesture.
                var offset=right*height*(.067f+.012f*away+.014f*(1-weight));
                bridge.PoseHand(true,centre+offset,weight,-forward-.58f*right,up-.46f*right,.32f,
                    elbow:right*.32f-up-forward*.23f,turnPalm:true);
                bridge.PoseHand(false,centre-offset-up*height*.018f,weight*later,-forward+.6f*right,up+.32f*right,.38f,
                    elbow:-right*.32f-up-forward*.24f,turnPalm:true);
            }
        }
        else if(_kind==7)
        {
            // Curious head tilt toward the player.
            float tilt=Mathf.Sin(Mathf.Clamp01(elapsed/_duration)*Mathf.PI);
            _visitorYaw=Mathf.Lerp(_visitorYaw,TargetYaw(head,forward,up,35),1-Mathf.Exp(-Time.deltaTime*8));
            var turn=Quaternion.AngleAxis(_visitorYaw*weight,up);
            head.rotation=turn*head.rotation;
            head.rotation=Quaternion.AngleAxis(-17*tilt*weight,forward)*head.rotation;
            if(!headOnly)
            {
                // Follow the turn without crossing the bodice on the way to the chin.
                float across=Mathf.Clamp01(Mathf.Abs(_visitorYaw)/35f);
                var chin=head.position+height*(turn*(forward*.087f+right*(.090f-.018f*tilt))-up*.078f
                    +forward*(.015f*across*across));
                bridge.PoseHand(true,chin,weight,turn*(-forward-.2f*right),turn*(up-.61f*right),.45f,
                    elbow:right*.12f-up+forward*.19f,turnPalm:true);
            }
        }
        else if(IsRubble)
        {
            var pose=bridge.Motion;
            float bend=pose.Crouch, sweep=pose.Sweep;
            var feet=(human["leftFoot"].position+human["rightFoot"].position)*.5f;
            // Keep the handle inside the bend radius as the shoulder goes down.
            var upper=human["rightUpperArm"].position;
            var goal=upper+height*(forward*(.264f+.034f*sweep)+right*(.098f-.18f*sweep)-up*(.155f-.025f*sweep));
            var arc=upper+height*(forward*.216f+right*.113f-up*.174f);
            var hand=Vector3.Lerp(arc,goal,bend);
            bridge.PoseHand(true,hand,weight,elbow:right*.48f-forward*.26f-up*.86f);
            float distance=Vector3.ProjectOnPlane((GroundTarget??feet)-feet,up).magnitude;
            CompanionSweepBrush.Frame(feet,forward,up,human["rightHand"].position,bridge.BindHeight,distance,
                pose,out _,out _,out var normal,out var along);
            bridge.WrapBrush(normal,along,Mathf.Clamp01(weight*1.185f));
            // Use the free hand to gather the apron above the opposite knee.
            var support=hips.position+height*(forward*(.228f+.064f*bend)-right*.124f+up*(.095f+.006f*bend));
            bridge.PoseHand(false,support,weight,-forward+right*.25f-up*.19f,-up+forward*.42f+right*.24f,.19f,false,-right*.75f-forward*.64f+up*.16f);
            head.rotation=Quaternion.AngleAxis(15*weight-10*bend,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Clean)
        {
            float slide=Mathf.SmoothStep(.175f,-.052f,Mathf.InverseLerp(.26f,1.12f,elapsed));
            var reach=hips.position+height*(forward*(.365f+.155f*(1-weight))+up*.019f+right*slide);
            bridge.PoseHand(true,reach,weight,-up,forward,.42f);
            bridge.PoseHand(false,hips.position+height*(forward*.239f+up*.083f-right*.164f),weight,-up,forward,.15f);
            head.rotation=Quaternion.AngleAxis(15*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Fix)
        {
            float tap=Mathf.Sin(elapsed*7.9f);
            float twist=Mathf.Cos(elapsed*7.9f);
            var reach=hips.position+height*(forward*.313f+up*.183f);
            // Brace the fixture with one hand. The other wrist turns with the tool.
            var tool=reach+height*(right*(.057f+.009f*twist)+up*(.021f*tap)+forward*(.014f*twist));
            var palm=Quaternion.AngleAxis(31*tap,forward)*(-right+.22f*up);
            bridge.PoseHand(true,tool,weight,palm,forward+.17f*up,.61f,
                elbow:right*.37f-up*.94f-forward*.24f);
            bridge.PoseHand(false,reach-height*(right*.093f+up*.031f),weight,right-up*.45f,
                forward+.34f*right,.24f,elbow:-right*.53f-up-forward*.23f);
            head.rotation=Quaternion.AngleAxis((8+1.4f*tap)*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Listen || _kind==CompanionMotionMath.Praise)
        {
            float tilt=Mathf.Sin(elapsed/_duration*Mathf.PI)*weight;
            float yaw=TargetYaw(head,forward,up,32);
            _visitorYaw=Mathf.Lerp(_visitorYaw,yaw,1-Mathf.Exp(-Time.deltaTime*7));
            head.rotation=Quaternion.AngleAxis(_visitorYaw*weight,up)*Quaternion.AngleAxis((_kind==CompanionMotionMath.Listen?3:-7)*tilt,forward)*head.rotation;
            if(_kind==CompanionMotionMath.Listen && !headOnly)
            {
                // Present the left ear to the speaker. Keep the cup outside the fin.
                var listen=Quaternion.AngleAxis(_visitorYaw*weight,up);
                var ear=head.position+height*(listen*(-right*.161f+forward*.026f)-up*.024f);
                bridge.PoseHand(false,ear,weight,listen*(forward+.56f*right),listen*(up-.19f*right),.21f,
                    elbow:-right*.85f-up*.8f,turnPalm:true);
                head.rotation=Quaternion.AngleAxis(-12*tilt,up)*head.rotation;
            }
            if(_kind==CompanionMotionMath.Praise)
            {
                var chest=human.TryGetValue("chest",out var joint)?joint.position:Vector3.Lerp(hips.position,head.position,.57f);
                bridge.PoseHand(true,chest+height*(forward*(.162f+.231f*(1-weight))+right*.035f+up*.012f),weight,-forward,up-right,.24f,elbow:right*.29f-up*.72f-forward*.41f,turnPalm:true);
                head.rotation=Quaternion.AngleAxis(9*tilt,right)*head.rotation;
            }
        }
        else if(_kind==CompanionMotionMath.Fatigue && !headOnly)
        {
            float rub=Mathf.Sin((elapsed-1.05f)*8.3f);
            float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,1.29f,elapsed))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.75f,3.68f,elapsed)));
            head.rotation=Quaternion.AngleAxis((12+2*rub)*low*weight,right)*head.rotation;
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.24f,3.27f,elapsed));
            var temple=head.position+height*(right*(.081f+.005f*rub)
                +forward*(.106f+.060f*(1-weight)-.008f*settle-.005f*rub)-up*(.040f+.005f*rub));
            bridge.PoseHand(true,temple,weight,-right-forward*.66f,up-.71f*right,.89f,
                elbow:right*.66f-up*.91f,turnPalm:true);
        }
        else if(_kind==CompanionMotionMath.Unwind && !headOnly)
        {
            float breath=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,1.43f,elapsed));
            var centre=hips.position+height*(forward*(.209f+.154f*(1-weight))+up*(.194f-.063f*breath));
            bridge.PoseHand(false,centre-height*right*.056f,weight,-forward+.19f*up+.32f*right,right-.11f*up+.35f*forward,.18f,
                elbow:-right*.88f-forward*.18f-up*.32f);
            bridge.PoseHand(true,centre+height*(right*.064f+up*.027f+forward*.025f),weight,
                -forward-.15f*up-.32f*right,-right-.41f*up+.39f*forward,.19f,elbow:right*.83f-forward*.13f-up*.23f);
            head.rotation=Quaternion.AngleAxis((-6+10*breath)*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Wipe)
        {
            float glide=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,2.28f,elapsed));
            float t=Mathf.Lerp(-.024f,.093f,glide);
            float fringe=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.057f,.783f,glide));
            var forehead=head.position+height*(forward*(.082f+.047f*fringe+.183f*(1-weight))+up*.079f+right*t);
            bridge.PoseHand(true,forehead,weight,-forward,-right+up*.34f,.21f,elbow:right*.88f-up*.43f+forward*.22f,turnPalm:true);
            head.rotation=Quaternion.AngleAxis(-8*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.RubShoulder)
        {
            // Lift the fingertips with the frill on the last shoulder roll.
            float releaseShoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.22f,2.58f,elapsed))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.64f,2.98f,elapsed)));
            float knead=Mathf.Sin(elapsed*6.4f);
            float roll=Mathf.Cos(elapsed*6.4f);
            if(human.TryGetValue("leftShoulder",out var shoulderJoint))
                shoulderJoint.rotation=Quaternion.AngleAxis((-5+3*knead)*weight,forward)*shoulderJoint.rotation;
            var shoulder=human["leftUpperArm"].position;
            bridge.PoseHand(true,shoulder+height*(forward*(.076f+.144f*(1-weight)+.005f*roll+.009f*releaseShoulder)
                +right*(.038f-.006f*knead)+up*(.031f-.003f*knead+.011f*releaseShoulder)),weight,
                -up-forward*.29f,-right+.14f*forward,.341f-.012f*knead,elbow:forward*.56f-up*.73f+right*.79f);
            head.rotation=Quaternion.AngleAxis(10*weight,forward)*head.rotation;
        }
        else if(_kind==8)
        {
            // Yawn: hand over the mouth, head tips back.
            float bump=Mathf.Sin(Mathf.Clamp01(elapsed/_duration)*Mathf.PI);
            bridge.PoseHand(true,head.position+height*(forward*(.103f+.137f*(1-weight))-up*.026f+right*.052f),weight,
                -forward+.1f*up,up-1.12f*right,.37f);
            head.rotation=Quaternion.AngleAxis(-14*bump*weight,right)*head.rotation;
        }
        else if(_kind==3)
        {
            if(_lookTarget.HasValue)
            {
                Vector3 delta=_lookTarget.Value-head.position;
                float yaw=Mathf.Clamp(Vector3.SignedAngle(forward,Vector3.ProjectOnPlane(delta,up),up),-30,30);
                head.rotation=Quaternion.AngleAxis(yaw*weight,up)*head.rotation;
            }
            head.rotation=Quaternion.AngleAxis(Mathf.Sin(Mathf.Clamp01(elapsed/_duration)*Mathf.PI)*12*weight,right)*head.rotation;
        }
        else if(_kind==4)
        {
            // Small shoulder/arm release, without pausing the native worker.
            float lift=Mathf.Sin(elapsed/_duration*Mathf.PI)*weight;
            bridge.PoseHand(false,human["leftHand"].position+up*height*.046f*lift-right*height*.009f,weight);
            bridge.PoseHand(true,human["rightHand"].position+up*height*.046f*lift+right*height*.009f,weight);
            head.rotation=Quaternion.AngleAxis(5*lift,right)*head.rotation;
        }
        else if(_kind==1)
        {
            float yaw=Mathf.Sin(elapsed/_duration*2*Mathf.PI)*10*weight;
            head.rotation=Quaternion.AngleAxis(yaw,up)*head.rotation;
            if(!headOnly && human.TryGetValue("chest",out var chest))chest.rotation=Quaternion.AngleAxis(yaw*.2f,up)*chest.rotation;
        }
        else if(_kind==0)
        {
            bridge.PoseHand(false,head.position+up*height*.28f-right*height*.16f+forward*height*.04f,weight,stretch:true,elbow:-right+forward*.5f);
            bridge.PoseHand(true,head.position+up*height*.28f+right*height*.16f+forward*height*.04f,weight,stretch:true,elbow:right+forward*.5f);
            head.rotation=Quaternion.AngleAxis(-6*weight,right)*head.rotation;
        }
        else if(_kind==2 && !headOnly)
        {
            var cloth=bridge.Motion;
            float stroke=cloth.Smooth;
            float lift=.5f*(cloth.ApronLeft+cloth.ApronRight);
            float releaseCloth=cloth.Release;
            var centre=hips.position+height*(forward*(.205f+.063f*stroke+.032f*lift+.052f*releaseCloth+.066f*(1-weight))
                +up*(.127f-.086f*stroke+.019f*lift));
            var width=right*height*(.076f+.041f*stroke+.020f*lift+.033f*releaseCloth);
            var fingers=-up+forward*(.42f+.17f*stroke);
            var pole=-forward*.64f+up*.16f;
            bridge.PoseHand(false,centre-width+up*height*.009f*cloth.ApronLeft,weight,
                -forward+.47f*right-.31f*up,fingers-.11f*right,.083f+.119f*cloth.ApronLeft,
                elbow:pole-right*.75f);
            bridge.PoseHand(true,centre+width-up*height*.006f*cloth.ApronRight,weight,
                -forward-.47f*right-.31f*up,fingers+.11f*right,.083f+.119f*cloth.ApronRight,
                elbow:pole+right*.75f);
            head.rotation=Quaternion.AngleAxis((9+5*stroke)*weight,right)*head.rotation;
        }
        return true;
    }

    private float TargetYaw(Transform head,Vector3 forward,Vector3 up,float limit)
    {
        if(!_lookTarget.HasValue)return 0;
        return Mathf.Clamp(Vector3.SignedAngle(forward,Vector3.ProjectOnPlane(_lookTarget.Value-head.position,up),up),-limit,limit);
    }
}
