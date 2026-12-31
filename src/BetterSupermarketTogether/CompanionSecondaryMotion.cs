using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

// Bounded, world-space secondary motion for the bundled VRM's authored chains.
// This deliberately retains movement inertia instead of locking simulation to spring centers.
internal sealed class CompanionSecondaryMotion
{
    private sealed class Guard
    {
        internal Transform Bone;
        internal Vector3 Offset, Tail;
        internal float Radius;
    }
    private sealed class Joint
    {
        internal Transform Bone;
        internal Quaternion Rest;
        internal Vector3 Axis, Current, Previous, Gravity;
        internal float Stiffness, Drag, Radius, Limit, Fabric;
        internal float Front, Back, Bias, Pickup, Follow, Spread;
        internal Panel Panel;
        internal bool Hair, Flow;
        internal Transform Hanger;
        internal Quaternion BindInRoot;
        internal Guard[] Guards;
    }
    // One shared angular constraint per skirt seam. This keeps the apron
    // and both underlying layers together, even in a sideways crouch.
    private sealed class Panel
    {
        internal float Across, Depth, Slope, Lift;
        internal Vector3 Hinge;
    }
    private readonly List<Panel> _panels=new List<Panel>();
    private readonly List<Joint> _joints = new List<Joint>();
    private readonly Transform _root,_hips, _leftKnee, _rightKnee, _leftFoot, _rightFoot;
    private float _frontL, _frontR, _backL, _backR, _sideL, _sideR;
    private Vector3 _lastPosition;
    private Quaternion _lastRotation;
    private float _previousStep=1f/60;
    private bool _ready;
    internal int Count => _joints.Count;

    internal CompanionSecondaryMotion(JToken extension,Transform[] nodes,Transform root,Transform hips)
    {
        _root=root; _hips=hips;
        if(!(extension?["springs"] is JArray springs))return;
        var guards=new List<Guard>();
        foreach(var c in (JArray)extension["colliders"] ?? new JArray())
        {
            JToken shape=c["shape"]?["sphere"] ?? c["shape"]?["capsule"];
            if(shape==null)continue;
            Vector3 offset=Vector(shape["offset"]);
            guards.Add(new Guard { Bone=nodes[(int)c["node"]],Offset=offset,
                Tail=shape["tail"]==null?offset:Vector(shape["tail"]),Radius=(float)(shape["radius"]??0) });
        }
        // These auxiliary weights are exclusive to Tide Star's fitted panels.
        foreach(var node in nodes)
        {
            if(node==null)continue;
            switch(node.name)
            {
                case "leftLowerLeg": _leftKnee=node; break;
                case "rightLowerLeg": _rightKnee=node; break;
                case "leftFoot": _leftFoot=node; break;
                case "rightFoot": _rightFoot=node; break;
            }
        }
        var used=new HashSet<int>();
        foreach(var spring in springs)
        {
            var selected=new List<Guard>();
            foreach(var group in (JArray)spring["colliderGroups"] ?? new JArray())
                foreach(var index in (JArray)extension["colliderGroups"][(int)group]["colliders"])
                    selected.Add(guards[(int)index]);
            var joints=(JArray)spring["joints"];
            string name=(string)spring["name"]??"";
            bool skirt=name.StartsWith("skirt");
            bool hair=name.StartsWith("hair");
            bool side=name.Contains("outer");
            var hanger=nodes[(int)joints[0]["node"]].parent;
            var guardList=selected.ToArray();
            Panel panel=null;
            if(skirt)
            {
                float sign=name.EndsWith("_L") ? -1 : name.EndsWith("_R") ? 1 : 0;
                float across=name.Contains("side") ? 1 : side ? .84f : .49f;
                float depth=sign==0 ? 1 : name.Contains("side") ? 0 : side ? .543f : .872f;
                if(name.Contains("back"))depth=-depth;
                panel=new Panel {Across=sign*across,Depth=depth,Slope=sign==0 ? 13 : side ? 20 : 17};
                _panels.Add(panel);
            }
            // End markers define the preceding segment; rotating them cannot deform a chain.
            for(int i=0;i+1<joints.Count;i++)
            {
                var j=joints[i]; int index=(int)j["node"];
                if(!used.Add(index))continue;
                Transform bone=nodes[index],child=nodes[(int)joints[i+1]["node"]];
                Vector3 axis=bone.InverseTransformPoint(child.position);
                if(axis.sqrMagnitude<1e-10f)continue;
                _joints.Add(new Joint { Bone=bone,Rest=bone.localRotation,Axis=axis,
                    Gravity=Vector(j["gravityDir"])*(float)(j["gravityPower"]??0),
                    Stiffness=(float)(j["stiffness"]??1),Drag=Mathf.Clamp01((float)(j["dragForce"]??.5f)),
                    Radius=(float)(j["hitRadius"]??0),Guards=guardList,
                    Panel=panel, Hanger=hanger, BindInRoot=Quaternion.Inverse(root.rotation)*bone.rotation,
                    Hair=hair, Flow=name.StartsWith("hair_side_") || name.StartsWith("hair_back"), Follow=skirt?.14f : name.Contains("temple") || name.Contains("ahoge") ? .94f : Mathf.Max(.36f,1-i*.17f),
                    Front=name.StartsWith("skirt_front")?(side?.66f:1):0,
                    Back=name.StartsWith("skirt_back")?(side?.69f:1):0,
                    Spread=name.StartsWith("skirt_side") ? 1 : side ? .75f : .23f,
                    Bias=name.EndsWith("_L")?-1:name.EndsWith("_R")?1:0,
                    Pickup=i<4?1:i==4?.72f:i==5?.34f:.10f,
                    Fabric=name.StartsWith("skirt") ? (i==0?.46f:i==1?.30f:i==2?.17f:.07f) : 0,
                    Limit=(skirt?3+i*.72f:hair?6+i*1.6f:name=="whale_tail"?19:15)*Mathf.Deg2Rad });
            }
        }
    }

    private void LegClearance(Transform knee,Transform ankle,Vector3 forward,Vector3 up,float scale,float dt,bool reset,ref float front,ref float back,ref float side)
    {
        if(knee==null || ankle==null || _hips==null)return;
        float kneeZ=Vector3.Dot(knee.position-_hips.position,forward)/scale;
        float ankleZ=Vector3.Dot(ankle.position-_hips.position,forward)/scale;
        float lift=Vector3.Dot(ankle.position-_hips.position,up)/scale;
        // Raise the panels before the knee reaches the cloth, then let the hem
        // settle over several frames. A raised heel also needs clearance behind.
        CompanionMotionMath.PanelLift(kneeZ,ankleZ,lift,out float a,out float b);
        var relative=(knee.position-_hips.position)/scale;
        float drop=.228f-Vector3.Dot(relative,up);
        float outside=Mathf.Abs(Vector3.Dot(relative,Vector3.Cross(up,forward)));
        a=Mathf.Max(a,CompanionMotionMath.PanelAngle(kneeZ-.018f,drop,13));
        b=Mathf.Max(b,CompanionMotionMath.PanelAngle(-kneeZ+.038f,drop,12));
        float spread=CompanionMotionMath.PanelAngle(outside+.019f,drop,25);
        float release=reset ? 1 : 1-Mathf.Exp(-dt*11);
        front=a>=front ? a : Mathf.Lerp(front,a,release);
        back=b>=back ? b : Mathf.Lerp(back,b,release);
        side=spread>=side ? spread : Mathf.Lerp(side,spread,release);
    }

    private static float Raised(float left,float right,float bias)
    {
        float near=bias<0?left:right;
        return Mathf.Lerp(Mathf.Max(left,right),near,.24f*Mathf.Abs(bias));
    }

    private void FitPanels(Vector3 right,Vector3 up,Vector3 forward,float scale,float dt,bool reset)
    {
        if(_hips==null || _leftKnee==null || _rightKnee==null)return;
        var l=(_leftKnee.position-_hips.position)/scale;
        var r=(_rightKnee.position-_hips.position)/scale;
        var la=_leftFoot==null?l:(_leftFoot.position-_hips.position)/scale;
        var ra=_rightFoot==null?r:(_rightFoot.position-_hips.position)/scale;
        float heelL=.107f-Vector3.Dot(la,up),heelR=.107f-Vector3.Dot(ra,up);
        float dropL=.126f-Vector3.Dot(l,up),dropR=.126f-Vector3.Dot(r,up);
        float release=reset ? 1 : 1-Mathf.Exp(-dt*12);
        // A wide stance can pull both the outer thigh and the ankle past
        // the adjacent panel. Reserve room on that side before the knee arrives.
        float span=Mathf.Max(Mathf.Max(Mathf.Abs(Vector3.Dot(l,right)),Mathf.Abs(Vector3.Dot(r,right))),
                            Mathf.Max(Mathf.Abs(Vector3.Dot(la,right)),Mathf.Abs(Vector3.Dot(ra,right))));
        float wide=CompanionMotionMath.WideStance(span);
        foreach(var panel in _panels)
        {
            var radial=panel.Across*right+panel.Depth*forward;
            panel.Hinge=Vector3.Cross(up,radial);
            float baseRadius=-.031f+.022f*panel.Depth-wide*(.031f+.111f*Mathf.Abs(panel.Across));
            float left=CompanionMotionMath.PanelAngle(Vector3.Dot(l,radial)-baseRadius,dropL,panel.Slope);
            float rightLift=CompanionMotionMath.PanelAngle(Vector3.Dot(r,radial)-baseRadius,dropR,panel.Slope);
            float target=Mathf.Max(left,rightLift);
            float ankleL=CompanionMotionMath.PanelAngle(Vector3.Dot(la,radial)-baseRadius,heelL,panel.Slope);
            float ankleR=CompanionMotionMath.PanelAngle(Vector3.Dot(ra,radial)-baseRadius,heelR,panel.Slope);
            target=Mathf.Max(target,Mathf.Max(ankleL,ankleR));
            panel.Lift=target>panel.Lift ? target : Mathf.Lerp(panel.Lift,target,release);
        }
    }

    internal void Apply(float dt, CompanionMotionMath.Pose motion=default,float sweep=0)
    {
        if(_root==null || dt<=0)return;
        var position=_root.position;
        var rotation=_root.rotation;
        // Let the waist and long locks roll with a fallen or inverted employee.
        // During normal locomotion keep the cloth hanging from a level frame.
        float upright=_hips==null ? 1 : CompanionMotionMath.Standing(Vector3.Dot(_hips.up,_root.up),Vector3.Dot(_hips.forward,_root.forward));
        var drape=upright>=1 ? rotation : Quaternion.Slerp(_hips.rotation,rotation,upright);
        var up=drape*Vector3.up;
        var forward=-(drape*Vector3.forward);
        var right=Vector3.Cross(up,forward);
        float scale=Scale(_root);
        if(scale<.0001f)return;
        bool reset=!_ready || dt>.15f || Vector3.Distance(position,_lastPosition)>1.5f || Quaternion.Angle(rotation,_lastRotation)>100;
        Vector3 move=position-_lastPosition;
        var turn=reset?Quaternion.identity:rotation*Quaternion.Inverse(_lastRotation);
        LegClearance(_leftKnee,_leftFoot,forward,up,scale,dt,reset,ref _frontL,ref _backL,ref _sideL);
        LegClearance(_rightKnee,_rightFoot,forward,up,scale,dt,reset,ref _frontR,ref _backR,ref _sideR);
        FitPanels(right,up,forward,scale,dt,reset);
        int steps=reset?1:Mathf.CeilToInt(dt/(1f/60)); float step=reset?1f/60:dt/steps;
        for(int n=0;n<steps;n++)
        {
            foreach(var j in _joints)
            {
                Transform bone=j.Bone;
                Vector3 origin=bone.position;
                // Keep each segment inside a cone around its own authored world
                // direction. A parent rotating cannot accumulate a whole chain of errors.
                if(j.Fabric>0 || j.Hair)
                {
                    var hanger=Quaternion.Slerp(drape,j.Hanger.rotation,j.Follow);
                    var target=hanger*j.BindInRoot;
                    if(j.Fabric>0)
                    {
                        float degrees=Raised(_frontL,_frontR,j.Bias)*j.Front-Raised(_backL,_backR,j.Bias)*j.Back;
                        float spread=(j.Bias<0?_sideL:_sideR)*j.Spread;
                        var panel=j.Panel;
                        float adapt=Mathf.SmoothStep(0,1,Mathf.InverseLerp(18,36,panel.Lift));
                        var natural=Quaternion.AngleAxis(-degrees*j.Pickup,right);
                        if(spread>0 && j.Bias!=0)
                            natural=Quaternion.AngleAxis(j.Bias*spread*j.Pickup,forward)*natural;
                        if(adapt>0)
                        {
                            var fitted=Quaternion.AngleAxis(-panel.Lift*Mathf.Clamp01(j.Pickup*1.12f),panel.Hinge);
                            natural=Quaternion.Slerp(natural,fitted,adapt);
                        }
                        target=natural*target;
                        if(motion.Weight>0)
                        {
                            var radial=Vector3.ProjectOnPlane(origin-_hips.position,up).normalized;
                            var tangent=Vector3.Cross(up,radial);
                            target=Quaternion.AngleAxis(-motion.Flare*j.Fabric,tangent)
                                *Quaternion.AngleAxis(motion.Skirt*j.Fabric,radial)*target;
                        }
                    }
                    else if(j.Flow && sweep>0)
                    {
                        // The long side locks clear the rear wrist as momentum
                        // carries them back. Leave the fringe and temples alone.
                        target=Quaternion.AngleAxis(sweep,right)*target;
                    }
                    bone.rotation=target;
                }
                else bone.localRotation=j.Rest;
                Vector3 rest=bone.TransformVector(j.Axis);
                float length=rest.magnitude;
                if(length<1e-6f)continue;
                if(reset)
                {
                    j.Current=j.Previous=origin+rest;
                    continue;
                }
                if(n==0)
                {
                    // Carry most of a locomotion step with the root. Keep a small inertial lag.
                    Vector3 carry=move+(turn*(j.Current-_lastPosition)-(j.Current-_lastPosition));
                    carry*=j.Fabric>0?.86f:j.Hair?.71f:.54f;
                    j.Current+=carry; j.Previous+=carry;
                }
                Vector3 velocity=(j.Current-j.Previous)*(step/_previousStep)*Mathf.Pow(1-j.Drag,step*60);
                velocity*=1-.66f*motion.Crouch;
                Vector3 next=j.Current+velocity+(rest.normalized*j.Stiffness+j.Gravity)*scale*step;
                Vector3 direction=next-origin;
                if(direction.sqrMagnitude<1e-10f)direction=rest;
                direction=Vector3.RotateTowards(rest.normalized,direction.normalized,j.Limit,0);
                next=origin+direction*length;
                // Alternate collision and length constraints. Limit the final correction
                // as well so a fast bend or a teleport cannot turn the hem inside out.
                for(int pass=0;pass<2;pass++)
                {
                    bool contact=false;
                    foreach(var guard in j.Guards)
                    {
                        Vector3 a=guard.Bone.TransformPoint(guard.Offset), b=guard.Bone.TransformPoint(guard.Tail);
                        Vector3 segment=b-a;
                        Vector3 nearest=a+segment*(segment.sqrMagnitude>1e-10f?Mathf.Clamp01(Vector3.Dot(next-a,segment)/segment.sqrMagnitude):0);
                        float radius=(guard.Radius+j.Radius)*scale;
                        Vector3 away=next-nearest;
                        if(away.sqrMagnitude<radius*radius)
                        {
                            next=nearest+(away.sqrMagnitude>1e-10f?away.normalized:rest.normalized)*radius;
                            contact=true;
                        }
                    }
                    if(!contact)break;
                    direction=next-origin;
                    direction=direction.sqrMagnitude>1e-10f?direction.normalized:rest.normalized;
                    next=origin+Vector3.RotateTowards(rest.normalized,direction,j.Limit,0)*length;
                }
                j.Previous=j.Current; j.Current=next;
                bone.rotation=Quaternion.FromToRotation(rest,next-origin)*bone.rotation;
            }
            _previousStep=step;
        }
        _lastPosition=position; _lastRotation=rotation; _ready=true;
    }
    private static float Scale(Transform t)
    {
        var s=t.lossyScale; return Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z));
    }
    private static Vector3 Vector(JToken t) => t is JArray?new Vector3((float)t[0],(float)t[1],-(float)t[2]):Vector3.zero;
}
