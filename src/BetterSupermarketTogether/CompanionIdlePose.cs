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
    internal bool Light => CompanionLifePolicy.Light(_kind);
    internal bool IsVisit { get; }
    internal bool IsNod => _kind==3;
    internal bool IsWave => _kind==5;
    internal bool IsHighFive => _kind==9;
    internal CompanionIdlePose(int kind,float now,Vector3? lookTarget=null,bool visit=false)
    {
        IsVisit=visit; _kind=kind; _started=now; _lookTarget=lookTarget;
        _duration=kind switch
        {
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
        float release=IsWave?.18f:.3f;
        // Freeze the waving hand at interruption. Continuing its rising curve during
        // the fade would lift the arm further after the worker starts running.
        float elapsed=(IsWave && _stop>=0 ? _stop : now)-_started;
        if(elapsed>=_duration || _stop>=0 && now-_stop>=release)return false;
        // The first ear flick peaks at 0.355 s, before the longer body fade reaches full weight.
        float ramp=_kind==CompanionMotionMath.EarFlick?.24f:.65f;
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
            head.rotation=Quaternion.AngleAxis(8*weight,forward)*head.rotation;
        }
        else if(_kind==7)
        {
            // Curious head tilt toward the player.
            float tilt=Mathf.Sin(Mathf.Clamp01(elapsed/_duration)*Mathf.PI);
            head.rotation=Quaternion.AngleAxis(TargetYaw(head,forward,up,35)*weight,up)*head.rotation;
            head.rotation=Quaternion.AngleAxis(-14*tilt*weight,forward)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Clean)
        {
            float slide=Mathf.SmoothStep(.14f,-.075f,Mathf.InverseLerp(.26f,1.12f,elapsed));
            var reach=hips.position+height*(forward*.29f-up*.21f+right*slide);
            bridge.PoseHand(true,reach,weight,-up,forward,.42f);
            bridge.PoseHand(false,hips.position+height*(forward*.115f-up*.105f-right*.115f),weight,-up,forward,.15f);
            head.rotation=Quaternion.AngleAxis(15*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Fix)
        {
            float tap=Mathf.Sin(elapsed*9);
            var reach=hips.position+height*(forward*.295f+up*.095f);
            bridge.PoseHand(true,reach+height*(right*.059f+up*(.025f*tap)),weight,forward,up+right*.28f*tap,.42f);
            bridge.PoseHand(false,reach-right*height*.07f,weight,forward,up,.25f);
            head.rotation=Quaternion.AngleAxis(8*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.Listen || _kind==CompanionMotionMath.Praise)
        {
            float tilt=Mathf.Sin(elapsed/_duration*Mathf.PI)*weight;
            float yaw=TargetYaw(head,forward,up,32);
            _visitorYaw=Mathf.Lerp(_visitorYaw,yaw,1-Mathf.Exp(-Time.deltaTime*7));
            head.rotation=Quaternion.AngleAxis(_visitorYaw*weight,up)*Quaternion.AngleAxis(-7*tilt,forward)*head.rotation;
            if(_kind==CompanionMotionMath.Praise)
            {
                var chest=human.TryGetValue("chest",out var joint)?joint.position:Vector3.Lerp(hips.position,head.position,.57f);
                bridge.PoseHand(true,chest+height*(forward*.108f+right*.035f+up*.03f),weight,-forward,up-right,.24f);
                head.rotation=Quaternion.AngleAxis(9*tilt,right)*head.rotation;
            }
        }
        else if(_kind==CompanionMotionMath.Wipe)
        {
            float t=Mathf.SmoothStep(-.035f,.093f,Mathf.InverseLerp(.75f,2.28f,elapsed));
            var forehead=head.position+height*(forward*.102f+up*.079f+right*t);
            bridge.PoseHand(true,forehead,weight,-forward,-right+up*.12f,.16f);
            head.rotation=Quaternion.AngleAxis(-8*weight,right)*head.rotation;
        }
        else if(_kind==CompanionMotionMath.RubShoulder)
        {
            var shoulder=human["leftUpperArm"].position;
            float knead=Mathf.Sin(elapsed*6.4f);
            bridge.PoseHand(true,shoulder+height*(forward*.064f+right*.027f+up*(.017f+.009f*knead)),weight,
                -up-forward*.4f,-right,.44f);
            head.rotation=Quaternion.AngleAxis(10*weight,forward)*head.rotation;
        }
        else if(_kind==8)
        {
            // Yawn: hand over the mouth, head tips back.
            float bump=Mathf.Sin(Mathf.Clamp01(elapsed/_duration)*Mathf.PI);
            bridge.PoseHand(true,head.position+height*(forward*.103f-up*.026f+right*.052f),weight,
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
            bridge.PoseHand(false,human["leftHand"].position+up*height*.045f*lift+right*height*.025f,weight);
            bridge.PoseHand(true,human["rightHand"].position+up*height*.045f*lift-right*height*.025f,weight);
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
            bridge.PoseHand(false,head.position+up*height*.28f-right*height*.16f+forward*height*.04f,weight,stretch:true);
            bridge.PoseHand(true,head.position+up*height*.28f+right*height*.16f+forward*height*.04f,weight,stretch:true);
            head.rotation=Quaternion.AngleAxis(-6*weight,right)*head.rotation;
        }
        else
        {
            float stroke=.5f-.5f*Mathf.Cos(Mathf.Clamp01(elapsed/_duration)*4*Mathf.PI);
            Vector3 center=hips.position+forward*height*(.15f+.06f*stroke)-up*height*(.025f+.11f*stroke);
            bridge.PoseHand(false,center-right*height*(.115f+.038f*stroke),weight,-forward+.55f*right,-up+.28f*forward,.08f);
            bridge.PoseHand(true,center+right*height*(.115f+.038f*stroke),weight,-forward-.55f*right,-up+.28f*forward,.08f);
            head.rotation=Quaternion.AngleAxis(12*weight,right)*head.rotation;
        }
        return true;
    }

    private float TargetYaw(Transform head,Vector3 forward,Vector3 up,float limit)
    {
        if(!_lookTarget.HasValue)return 0;
        return Mathf.Clamp(Vector3.SignedAngle(forward,Vector3.ProjectOnPlane(_lookTarget.Value-head.position,up),up),-limit,limit);
    }
}
