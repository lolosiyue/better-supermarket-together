using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using NQuaternion = System.Numerics.Quaternion;

namespace BetterSupermarketTogether;

// Retarget evaluated bone poses, including native Animation Rigging/hand IK. The
// original Animator keeps running; generic animation curves never target VRM paths.
internal sealed class CompanionPoseBridge
{
    private sealed class Link
    {
        internal Transform Source, Target;
        internal Quaternion SourceBind, TargetBind;
    }
    private readonly Transform _root, _visual;
    private readonly Animator _animator;
    private readonly AnimatorCullingMode _originalCulling;
    private readonly List<Link> _links = new List<Link>();
    private readonly Quaternion _alignment;
    private readonly Transform _sourceHips, _targetHips;
    private readonly Transform _torso, _neck, _head;
    private readonly NQuaternion _neckBindOffset, _headBindOffset;
    private readonly Quaternion _neckRest;
    private readonly bool _neckMapped;
    private readonly Vector3 _sourceHipBind, _targetHipBind;
    private readonly Vector3 _sourceFeet, _targetFeet;
    private readonly float _positionScale;
    private sealed class Limb
    {
        internal Transform Upper, Lower, End, Source;
        internal Vector3 Offset;
        internal bool Hand,Right;
    }
    private readonly List<Limb> _limbs = new List<Limb>();
    private float _gripWeight;
    private Limb _rightArm;
    private sealed class Palm
    {
        internal Quaternion Offset;
        internal readonly List<(Transform Joint, Quaternion BindRotation, float Curl)> Fingers =
            new List<(Transform, Quaternion, float)>();
    }
    private readonly Palm[] _palms=new Palm[2];
    private readonly List<(Transform Joint,Quaternion BindRotation)> _unmapped=new List<(Transform,Quaternion)>();
    internal CompanionMotionMath.Pose Motion { get; private set; }

    // The spoon tip follows the head, including the tilt during a bite.
    // VRM +Z is reflected into the Unity head frame.
    internal Vector3 SpoonTarget(Transform head, float height) =>
        head.position + head.rotation * (height * new Vector3(0,.014f,-.067f));

    internal int Count => _links.Count;

    internal static Dictionary<string, Transform> Map(Animator animator, IEnumerable<string> roles, bool upperChest)
    {
        var transforms = animator.GetComponentsInChildren<Transform>(true);
        var result = new Dictionary<string, Transform>();
        foreach (string role in roles)
        {
            Transform bone = null;
            if (animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            {
                string unityName = role;
                if (role.EndsWith("ThumbMetacarpal")) unityName = role.Replace("Metacarpal", "Proximal");
                else if (role.EndsWith("ThumbProximal")) unityName = role.Replace("Proximal", "Intermediate");
                unityName = char.ToUpperInvariant(unityName[0]) + unityName.Substring(1);
                if (Enum.TryParse(unityName, out HumanBodyBones humanBone)) bone = animator.GetBoneTransform(humanBone);
            }
            if (bone == null)
            {
                string name = CompanionRigPolicy.Find(role, transforms.Select(x => x.name), upperChest);
                if (name != null) bone = transforms.First(x => x.name == name);
            }
            if (bone != null) result[role] = bone;
        }
        return result;
    }

    internal CompanionPoseBridge(Animator source, Transform visual, Dictionary<string, Transform> target)
    {
        _animator = source; _root = source.transform; _visual = visual;
        var mapped = Map(source, target.Keys, target.ContainsKey("upperChest"));
        var missing = CompanionRigPolicy.Required.Where(x => !mapped.ContainsKey(x) || !target.ContainsKey(x)).ToArray();
        if (missing.Length != 0) throw new InvalidOperationException("Missing mapped bones: " + string.Join(",", missing));
        var rest = new Dictionary<Transform, Matrix4x4>();
        foreach (var renderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.sharedMesh == null) continue;
            var poses = renderer.sharedMesh.bindposes; var bones = renderer.bones;
            for (int i = 0; i < Math.Min(poses.Length,bones.Length); i++)
                if (bones[i] != null && !rest.ContainsKey(bones[i]))
                    rest[bones[i]] = _root.worldToLocalMatrix * renderer.transform.localToWorldMatrix * poses[i].inverse;
        }
        foreach (string role in CompanionRigPolicy.Required)
            if (!rest.ContainsKey(mapped[role])) throw new InvalidOperationException("Missing native bind pose: " + role);
        var targetRest = target.ToDictionary(x => x.Key, x => visual.worldToLocalMatrix * x.Value.localToWorldMatrix);
        Func<string,Vector3> s = key => Position(rest[mapped[key]]);
        Func<string,Vector3> t = key => Position(targetRest[key]);
        Quaternion sourceFrame = Frame(s), targetFrame = Frame(t);
        _alignment = sourceFrame * Quaternion.Inverse(targetFrame);
        float sourceHeight = Vector3.Dot(s("head") - (s("leftFoot") + s("rightFoot"))*.5f, sourceFrame * Vector3.up);
        float targetHeight = Vector3.Dot(t("head") - (t("leftFoot") + t("rightFoot"))*.5f, targetFrame * Vector3.up);
        if (sourceHeight <= .01f || targetHeight <= .01f) throw new InvalidOperationException("Invalid rig height");
        _positionScale = targetHeight / sourceHeight;
        visual.rotation = _root.rotation * _alignment;
        float scale = sourceHeight * Mathf.Abs(_root.lossyScale.y) / targetHeight / Mathf.Max(.001f,Mathf.Abs(visual.parent.lossyScale.y));
        visual.localScale = Vector3.one * scale;
        // Match foot height while retaining the employee's world position and yaw.
        _sourceFeet = (s("leftFoot") + s("rightFoot"))*.5f;
        _targetFeet = (t("leftFoot") + t("rightFoot"))*.5f;
        visual.position = _root.TransformPoint(_sourceFeet) - visual.TransformVector(_targetFeet);
        foreach (var pair in target)
        {
            if (!mapped.TryGetValue(pair.Key,out var bone) || !rest.TryGetValue(bone,out var bind)) continue;
            Quaternion targetBind = targetRest[pair.Key].rotation;
            string child = AimChild(pair.Key, target.Keys);
            if (child != null && mapped.ContainsKey(child) && rest.ContainsKey(mapped[child]))
            {
                Vector3 td = t(child) - t(pair.Key), sd = Quaternion.Inverse(_alignment) * (s(child) - s(pair.Key));
                if (td.sqrMagnitude > 1e-8f && sd.sqrMagnitude > 1e-8f) targetBind = Quaternion.FromToRotation(td, sd) * targetBind;
            }
            _links.Add(new Link { Source=bone, Target=pair.Value, SourceBind=bind.rotation, TargetBind=targetBind });
        }
        _links.Sort((a,b) => Depth(a.Target).CompareTo(Depth(b.Target)));
        _sourceHips=mapped["hips"]; _targetHips=target["hips"];
        _torso = target.TryGetValue("upperChest",out var upperChest) ? upperChest :
            target.TryGetValue("chest",out var chest) ? chest : target["spine"];
        _head = target["head"];
        var inverseTorso = Quaternion.Inverse(_torso.rotation);
        _headBindOffset = ToNumerics(inverseTorso * _head.rotation);
        if (target.TryGetValue("neck",out var neck))
        {
            _neck = neck;
            _neckBindOffset = ToNumerics(inverseTorso * neck.rotation);
            _neckRest = neck.localRotation;
            _neckMapped = _links.Any(link => link.Target == neck);
        }
        _sourceHipBind=s("hips"); _targetHipBind=t("hips");
        foreach (string side in new[] { "left", "right" })
        {
            string foot=side+"Foot";
            Vector3 offset=_root.InverseTransformVector(visual.TransformPoint(t(foot))-_root.TransformPoint(s(foot)));
            AddLimb(side+"UpperLeg",side+"LowerLeg",foot,false,offset,mapped,target);
            AddLimb(side+"UpperArm",side+"LowerArm",side+"Hand",true,Vector3.zero,mapped,target);
        }
        _rightArm = _limbs.Find(x => x.Hand && x.Right);
        BindHands(target);
        foreach(var pair in target)
            if (!_links.Any(link=>link.Target==pair.Value) && pair.Value!=_neck)
                _unmapped.Add((pair.Value,pair.Value.localRotation));
        _originalCulling=source.cullingMode; source.cullingMode=AnimatorCullingMode.AlwaysAnimate;
    }

    private void AddLimb(string upper,string lower,string end,bool hand,Vector3 offset,Dictionary<string,Transform> source,Dictionary<string,Transform> target)
    {
        if(!target.ContainsKey(upper) || !target.ContainsKey(lower) || !target.ContainsKey(end) || !source.ContainsKey(end))return;
        // Preserve the VRM ankle's bind-height offset, but use the game's actual stride.
        _limbs.Add(new Limb { Upper=target[upper],Lower=target[lower],End=target[end],Source=source[end],Offset=offset,Hand=hand,Right=end.StartsWith("right") });
    }

    internal bool Apply(bool carrying=false)
    {
        if (_animator == null || _root == null || _visual == null || _sourceHips == null || _targetHips == null) return false;
        Motion=default;
        foreach(var bone in _unmapped)bone.Joint.localRotation=bone.BindRotation;
        // Optional unmapped neck bones never receive a fresh animation sample.
        if (_neck != null && !_neckMapped) _neck.localRotation = _neckRest;
        Quaternion inverseRoot=Quaternion.Inverse(_root.rotation);
        _visual.rotation = _root.rotation * _alignment;
        _visual.position = _root.TransformPoint(_sourceFeet) - _visual.TransformVector(_targetFeet);
        foreach (var link in _links)
        {
            if (link.Source == null || link.Target == null) return false;
            Quaternion q=FromNumerics(CompanionRigPolicy.Rotation(ToNumerics(inverseRoot*link.Source.rotation),ToNumerics(link.SourceBind),ToNumerics(_alignment),ToNumerics(link.TargetBind)));
            link.Target.rotation=_visual.rotation*q;
        }
        Vector3 movement=_root.InverseTransformPoint(_sourceHips.position)-_sourceHipBind;
        _targetHips.position=_visual.TransformPoint(_targetHipBind+Quaternion.Inverse(_alignment)*movement*_positionScale);
        _gripWeight=Mathf.MoveTowards(_gripWeight,carrying?1:0,Time.deltaTime*8);
        foreach(var limb in _limbs)
        {
            float weight=limb.Hand?_gripWeight:1;
            if(weight<=0 || limb.Source==null || limb.End==null)continue;
            Vector3 goal=Vector3.Lerp(limb.End.position,limb.Source.position+_root.TransformVector(limb.Offset),weight);
            SolveLimb(limb,goal);
        }
        return true;
    }

    private void BindHands(Dictionary<string,Transform> bones)
    {
        for(int i=0;i<2;i++)
        {
            string side=i==1?"right":"left";
            if(!bones.TryGetValue(side+"Hand",out var wrist) ||
               !bones.TryGetValue(side+"MiddleProximal",out var middle) ||
               !bones.TryGetValue(side+"IndexProximal",out var index) ||
               !bones.TryGetValue(side+"LittleProximal",out var little))continue;
            var along=middle.position-wrist.position;
            var normal=(i==1?1:-1)*Vector3.Cross(little.position-index.position,along);
            if(normal.sqrMagnitude<1e-10f)continue;
            var palm=_palms[i]=new Palm{Offset=Quaternion.Inverse(Quaternion.LookRotation(normal,along))*wrist.rotation};
            foreach(string finger in new[]{"Index","Middle","Ring","Little","Thumb"})
                foreach(string part in new[]{"Metacarpal","Proximal","Intermediate","Distal"})
                    if(bones.TryGetValue(side+finger+part,out var joint))
                        palm.Fingers.Add((joint,joint.localRotation,finger=="Thumb"?0:part=="Proximal"?54:part=="Intermediate"?73:39));
        }
    }

    internal void Body(CompanionMotionMath.Pose motion,Dictionary<string,Transform> human,Transform root,bool headOnly=false)
    {
        Motion=motion;
        if(headOnly)return;
        // Shift the centre of gravity slightly while keeping the currently sampled foot targets.
        // Never displace the worker, navigation agent or held items.
        if(motion.Weight>0 && _gripWeight<=0)
        {
            var hips=human["hips"];
            var left=human["leftFoot"].position;
            var right=human["rightFoot"].position;
            float scale=Vector3.Distance(human["head"].position,(left+right)*.5f);
            var shift=root.right*(motion.Roll*.0022f-motion.Skirt*.0009f)
                     -root.forward*(motion.Pitch*.00135f)-root.up*(.001f*Mathf.Abs(motion.Pitch)+.001f*Mathf.Abs(motion.Roll));
            hips.position+=scale*shift;
            foreach(var leg in _limbs)
                if(!leg.Hand)SolveLimb(leg,leg.Right?right:left);
        }
        var tilt=Quaternion.AngleAxis(motion.Yaw,root.up)*Quaternion.AngleAxis(motion.Pitch,root.right)
            *Quaternion.AngleAxis(motion.Roll,root.forward);
        var spine=human["spine"];
        if(human.TryGetValue("chest",out var chest))
        {
            spine.rotation=Quaternion.Slerp(Quaternion.identity,tilt,.42f)*spine.rotation;
            chest.rotation=Quaternion.Slerp(Quaternion.identity,tilt,.58f)*chest.rotation;
        }
        else spine.rotation=tilt*spine.rotation;
        if(human.TryGetValue("leftShoulder",out var l))l.rotation=Quaternion.AngleAxis(-motion.Shoulders,root.forward)*l.rotation;
        if(human.TryGetValue("rightShoulder",out var r))r.rotation=Quaternion.AngleAxis(motion.Shoulders,root.forward)*r.rotation;
    }

    private void ShapeHand(bool right,Transform wrist,Vector3 normal,Vector3 along,float weight,float curl)
    {
        var palm=_palms[right?1:0];
        if(palm==null || weight<=0)return;
        var axis=Vector3.Cross(along,normal);
        if(axis.sqrMagnitude<1e-9f)return;
        wrist.rotation=Quaternion.Slerp(wrist.rotation,Quaternion.LookRotation(normal,along)*palm.Offset,weight);
        foreach(var finger in palm.Fingers)
        {
            var joint=finger.Joint;
            joint.localRotation=Quaternion.Slerp(joint.localRotation,finger.BindRotation,weight);
            if(curl>0 && finger.Curl>0)
                joint.rotation=Quaternion.AngleAxis(finger.Curl*curl*weight,axis)*joint.rotation;
        }
    }

    internal void Carry(CompanionMotionMath.Pose pose,Dictionary<string,Transform> human,Transform root,float grip)
    {
        Body(pose,human,root);
        if(grip<=0)return;
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Source==null || arm.End==null)continue;
            // Preserve the native box IK targets, including the game's own dimensions and walking motion.
            var side=arm.Right?root.right:-root.right;
            var wrist=arm.End.rotation;
            SolveLimb(arm,Vector3.Lerp(arm.End.position,arm.Source.position,grip));
            arm.End.rotation=wrist;
            ShapeHand(arm.Right,arm.End,(-side+root.up*.3f).normalized,root.forward,grip*.38f,.45f);
        }
    }

    private bool _tracking;
    private NQuaternion _lastHead, _lastNeck;

    internal void SmoothHead(float dt)
    {
        var frame=_root.rotation;
        var inverse=Quaternion.Inverse(frame);
        var head=ToNumerics(inverse*_head.rotation);
        var neck=_neck==null ? NQuaternion.Identity : ToNumerics(inverse*_neck.rotation);
        if(_tracking)
        {
            head=CompanionRigPolicy.Follow(_lastHead,head,dt,150);
            neck=CompanionRigPolicy.Follow(_lastNeck,neck,dt,95);
        }
        _lastHead=head; _lastNeck=neck; _tracking=true;
        if(_neck!=null)_neck.rotation=frame*FromNumerics(neck);
        _head.rotation=frame*FromNumerics(head);
    }

    internal void AlignRestingHead()
    {
        // Capture both world rotations before moving the parent so its correction
        // is not applied twice. Head and neck limits are both relative to the torso.
        var torso = ToNumerics(_torso.rotation);
        var head = ToNumerics(_head.rotation);
        if (_neck != null)
            _neck.rotation = FromNumerics(CompanionRigPolicy.RestingRotation(torso,_neckBindOffset,ToNumerics(_neck.rotation),5f));
        _head.rotation = FromNumerics(CompanionRigPolicy.RestingRotation(torso,_headBindOffset,head,10f));
    }

    internal void Greet(CompanionMotionMath.Gesture pose, float weight, Vector3 up, Vector3 facing, Vector3? eye)
    {
        var arm = _rightArm;
        if (arm == null || weight <= 0) return;
        var shoulder = arm.Upper.position;
        float reach = Vector3.Distance(shoulder,arm.Lower.position) + Vector3.Distance(arm.Lower.position,arm.End.position);
        var side = Vector3.Cross(up,facing).normalized;
        var target = shoulder + reach * (side*pose.Wrist.X + up*pose.Wrist.Y + facing*pose.Wrist.Z);
        var originalUpper = arm.Upper.localRotation;
        var originalLower = arm.Lower.localRotation;
        var originalWrist = arm.End.rotation;
        // Solve at full extension, then blend the joint angles. A linear wrist path would
        // fold the arm through the torso when the starting hand hangs beside the hip.
        SolveLimb(arm,target,side*.65f - up + facing*.18f);
        var normal = facing;
        if (eye.HasValue && (eye.Value-target).sqrMagnitude > .001f)
            normal = Vector3.RotateTowards(facing,(eye.Value-target).normalized,28*Mathf.Deg2Rad,0);
        var fingers = Quaternion.AngleAxis(-pose.Roll,normal)*up;

        arm.Upper.localRotation = Quaternion.Slerp(originalUpper,arm.Upper.localRotation,weight);
        arm.Lower.localRotation = Quaternion.Slerp(originalLower,arm.Lower.localRotation,weight);
        arm.End.rotation=originalWrist;
        ShapeHand(true,arm.End,normal,fingers,weight,0);
    }

    private static void SolveLimb(Limb limb,Vector3 goal,Vector3? elbowDirection=null)
    {
        if(limb.Upper==null || limb.Lower==null)return;
        var a=limb.Upper.position; var b=limb.Lower.position; var c=limb.End.position;
        System.Numerics.Vector3? hint = elbowDirection.HasValue ? ToVector(elbowDirection.Value) : null;
        if(!CompanionMotionMath.Solve(ToVector(a),ToVector(b),ToVector(c),ToVector(goal),out var bend,out var tip,hint))return;
        Quaternion endRotation=limb.End.rotation;
        limb.Upper.rotation=Quaternion.FromToRotation(b-a,FromVector(bend)-a)*limb.Upper.rotation;
        limb.Lower.rotation=Quaternion.FromToRotation(limb.End.position-limb.Lower.position,FromVector(tip)-limb.Lower.position)*limb.Lower.rotation;
        limb.End.rotation=endRotation;
    }
    internal void PoseHand(bool right,Vector3 goal,float weight,Vector3 normal=default,Vector3 along=default,
        float curl=0,bool stretch=false)
    {
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Right!=right || weight<=0)continue;
            var rest=arm.End.localRotation;
            SolveLimb(arm,Vector3.Lerp(arm.End.position,goal,weight));
            if(stretch)
            {
                // Travel with the forearm through the vertical instead of flipping the wrist 180 degrees.
                arm.End.localRotation=rest;
                var palm=_palms[right?1:0];
                if(palm!=null)
                {
                    var axis=arm.End.rotation*Quaternion.Inverse(palm.Offset)*Vector3.up;
                    var dir=arm.End.position-arm.Lower.position;
                    arm.End.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,dir),weight)*arm.End.rotation;
                }
            }
            else if(normal.sqrMagnitude>0)ShapeHand(right,arm.End,normal,along,weight,curl);
        }
    }
    private static System.Numerics.Vector3 ToVector(Vector3 v) => new System.Numerics.Vector3(v.x,v.y,v.z);
    private static Vector3 FromVector(System.Numerics.Vector3 v) => new Vector3(v.X,v.Y,v.Z);

    internal void Restore() { if (_animator != null) _animator.cullingMode=_originalCulling; }
    private static Vector3 Position(Matrix4x4 m) => m.GetColumn(3);
    private static Quaternion Frame(Func<string,Vector3> p)
    {
        Vector3 up=(p("head")-p("hips")).normalized;
        Vector3 right=(p("rightUpperLeg")-p("leftUpperLeg")).normalized;
        return Quaternion.LookRotation(Vector3.Cross(right,up).normalized,up);
    }
    private static int Depth(Transform t) { int n=0; while(t.parent!=null) { n++;t=t.parent; } return n; }
    private static NQuaternion ToNumerics(Quaternion q) => new NQuaternion(q.x,q.y,q.z,q.w);
    private static Quaternion FromNumerics(NQuaternion q) => new Quaternion(q.X,q.Y,q.Z,q.W);
    private static string AimChild(string role,ICollection<string> roles)
    {
        switch(role)
        {
            case "hips": return "spine";
            case "spine": return roles.Contains("chest")?"chest":"head";
            case "chest": return roles.Contains("upperChest")?"upperChest":roles.Contains("neck")?"neck":"head";
            case "upperChest": return roles.Contains("neck")?"neck":"head";
            case "neck": return "head";
        }
        if(role.EndsWith("Shoulder")) return role.Replace("Shoulder","UpperArm");
        if(role.EndsWith("UpperArm")) return role.Replace("UpperArm","LowerArm");
        if(role.EndsWith("LowerArm")) return role.Replace("LowerArm","Hand");
        if(role.EndsWith("UpperLeg")) return role.Replace("UpperLeg","LowerLeg");
        if(role.EndsWith("LowerLeg")) return role.Replace("LowerLeg","Foot");
        return null;
    }
}
