using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using NQuaternion = System.Numerics.Quaternion;

namespace BetterSupermarketTogether;

// Retarget evaluated bone poses, including native Animation Rigging/hand IK. The
// original Animator keeps running; generic animation curves never target VRM paths.
internal sealed partial class CompanionPoseBridge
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
    private readonly Transform _torso, _neck, _head, _waist;
    private readonly NQuaternion _neckBindOffset, _headBindOffset;
    private readonly Quaternion _neckRest;
    private readonly bool _neckMapped;
    private readonly Vector3 _sourceHipBind, _targetHipBind;
    private readonly Vector3 _sourceFeet, _targetFeet;
    private readonly float _positionScale;
    private sealed class Limb
    {
        internal Transform Upper, Lower, End, Source, Clavicle;
        internal Quaternion ClavicleRest, RestPalm;
        internal Vector3 RestWrist, GripInRoot;
        internal bool HeldTray;
        internal float Free;
        internal Vector3 Offset;
        internal bool Hand,Right;
    }
    private readonly List<Limb> _limbs = new List<Limb>();
    private float _gripWeight, _stride, _breath, _jog;
    private Limb _leftArm, _rightArm;
    private sealed class Palm
    {
        internal Quaternion Offset;
        internal Transform ThumbBase, ThumbJoint, ThumbTip;
        internal readonly List<(Transform Joint, Quaternion BindRotation, float Curl, int Slot)> Fingers =
            new List<(Transform, Quaternion, float, int)>();
    }
    // Flexion at base, middle and end, ordered index through little finger.
    // Their differing lengths need different arcs around the same object.
    private static readonly float[] BowlBends = { .9f,11.1f,3f, 7.4f,7f,2.25f, 2.3f,7.3f,3.1f, 0,3f,1.9f };
    private static readonly float[] BowlSpread = { -3.54f,3.64f,9.18f,16.67f };
    private static readonly float[] BrushBends = { 48.5f,62.8f,37, 59,70,36.4f, 44.7f,73.3f,31, 31,56.5f,33.7f };
    internal float BindHeight { get; }
    private readonly Palm[] _palms=new Palm[2];
    private readonly List<(Transform Joint,Quaternion BindRotation)> _unmapped=new List<(Transform,Quaternion)>();
    internal CompanionMotionMath.Pose Motion { get; private set; }

    // The spoon tip follows the head, including the tilt during a bite.
    // VRM +Z is reflected into the Unity head frame.
    internal Vector3 SpoonTarget(Transform head, float height) =>
        head.position + head.rotation * (height * new Vector3(0,.014f,-.0615f));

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
        _waist = target["spine"];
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
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || !target.TryGetValue(arm.Right?"rightShoulder":"leftShoulder",out var clavicle))continue;
            arm.Clavicle=clavicle;
            arm.ClavicleRest=clavicle.localRotation;
        }
        _leftArm = _limbs.Find(x => x.Hand && !x.Right);
        _rightArm = _limbs.Find(x => x.Hand && x.Right);
        BindHeight=Vector3.Distance(target["head"].position,(target["leftFoot"].position+target["rightFoot"].position)*.5f);
        BindHands(target);
        target.TryGetValue("leftToes",out _leftToe);
        target.TryGetValue("rightToes",out _rightToe);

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

    private float Upright() => CompanionMotionMath.Standing(
        Vector3.Dot(_targetHips.up,_root.up),-Vector3.Dot(_targetHips.forward,_root.forward));

    internal bool Apply(bool carrying=false,bool tray=false,bool moving=false)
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
        _gripWeight=Mathf.MoveTowards(_gripWeight,carrying?1:0,Time.deltaTime*4.1f);
        // In falls and acrobatic emotes the feet may be overhead. Avoid
        // treating them as a sprint or forcing those knees into a standing pose.
        float upright=Upright();
        // With deeply folded knees, the short native outfit can drop right
        // down to the heels. Ease the visual pelvis up before solving the feet,
        // preserving planted ankles and leaving ordinary strides untouched.
        if(upright>0)
        {
            float scale=_visual.lossyScale.x;
            float elevation=Vector3.Dot(_targetHips.position-_visual.TransformPoint(_targetFeet),_root.up);
            float gap=CompanionMotionMath.SquatLift(elevation,scale);
            if(gap>0)_targetHips.position+=_root.up*(gap*upright);
        }
        float stride=0;
        foreach(var leg in _limbs)
        {
            if(leg.Hand || leg.Source==null)continue;
            float extent=Vector3.Distance(leg.Upper.position,leg.Lower.position)+Vector3.Distance(leg.Lower.position,leg.End.position);
            float heel=Vector3.Dot(leg.Source.position-_root.TransformPoint(_sourceFeet),_root.up);
            stride=Mathf.Max(stride,Mathf.InverseLerp(.116f*extent,.31f*extent,heel));
        }
        stride*=upright;
        _stride=Mathf.Lerp(_stride,stride,1-Mathf.Exp(-Time.deltaTime*(stride>_stride?24:6)));
        // Let the arms catch up over several steps of the animator. A raised
        // ankle alone must not rotate a relaxed palm straight into a running fist.
        float running=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.91f,_stride));
        _jog=Mathf.MoveTowards(_jog,running,Time.deltaTime*4.2f);
        // A quiet transfer of support through the spine and pelvis. The
        // leg pass below solves both ankles back onto the sampled foot plants.
        _breath=(_breath+Mathf.Clamp(Time.deltaTime,0,.08f)*1.74f)%(Mathf.PI*20);
        float calm=upright*(1-_gripWeight)*(1-_stride);
        if(calm>0)
        {
            float sway=Mathf.Sin(.40f*_breath);
            float breath=Mathf.Sin(_breath);
            _targetHips.position+=_visual.lossyScale.x*calm*(_root.right*.011f*sway-_root.up*.002f*(1-breath));
            _waist.rotation=Quaternion.AngleAxis(-1.35f*sway*calm,_root.forward)*_waist.rotation;
            _torso.rotation=Quaternion.AngleAxis(-1.12f*breath*calm,_root.right)
                *Quaternion.AngleAxis(1.42f*Mathf.Sin(.70f*_breath)*calm,_root.up)*_torso.rotation;
        }
        Travel(moving,upright);
        foreach(var limb in _limbs)
        {
            if(limb.Hand && _gripWeight<1)
            {
                if(_gait<1)DrapeArm(limb,upright);
                if(_gait>0)Swing(limb);
            }
            float weight=limb.Hand?_gripWeight:upright;
            if(limb.Source==null || limb.End==null)continue;
            if(!limb.Hand && weight<=0) { LimitHighKick(limb);continue; }
            if(weight<=0)continue;
            Vector3 target;
            if(limb.Hand && carrying)
            {
                target=GripPoint(limb,tray);
                limb.GripInRoot=_root.InverseTransformPoint(target);
                limb.HeldTray=tray;
            }
            else if(limb.Hand)
            {
                // Native IK releases immediately. Fade from the previous grip
                // in employee space so a turned wrist cannot cut through the apron.
                target=_root.TransformPoint(limb.GripInRoot);
            }
            else target=limb.Source.position+_root.TransformVector(limb.Offset);
            Vector3 goal=Vector3.Lerp(limb.End.position,target,weight);
            if(limb.Hand)
            {
                var side=limb.Right?_root.right:-_root.right;
                var elbow=side*.85f-_root.forward*1.08f-_root.up*.63f;
                SolveLimb(limb,goal,Vector3.Lerp((limb.Lower.position-limb.Upper.position).normalized,elbow,_gripWeight));
                SupportContainer(limb,limb.HeldTray,_gripWeight);
            }
            else
            {
                // Retain the native air correction outside locomotion, then fade
                // to the companion's own planted foot and toe roll during travel.
                var up=_root.up;
                var forward=_root.forward;
                var side=limb.Right?_root.right:-_root.right;
                var ground=_visual.TransformPoint(_targetFeet);
                float reach=Vector3.Distance(limb.Upper.position,limb.Lower.position)+Vector3.Distance(limb.Lower.position,limb.End.position);
                float height=Vector3.Dot(goal-ground,up);
                float air=upright*CompanionMotionMath.Airborne(height,reach);
                goal-=air*(.35f*height*up+.34f*Vector3.Dot(goal-ground,forward)*forward);
                if(_gait>0)PlaceShoes(limb,ref goal);
                var hint=Vector3.Lerp((limb.Lower.position-limb.Upper.position).normalized,forward+side*.14f,upright);
                SolveLimb(limb,goal,hint);
                LimitHighKick(limb);
            }
        }
        if(_gripWeight<1)
            foreach(var arm in _limbs)
                if(arm.Hand && arm.End!=null && _gait<1)ClearWaist(arm,upright);
        return true;
    }

    // For low reaches on a turned or crouching body, guide the whole wrist
    // around the cloth. Use the pelvis frame for a fall. Keep occupied hands
    // on the native item's targets.
    private void ClearWaist(Limb arm,float upright)
    {
        var palm=_palms[arm.Right?1:0];
        if(palm==null)return;
        var frame=Quaternion.Slerp(_targetHips.rotation,_visual.rotation,upright);
        var up=frame*Vector3.up;
        var side=(arm.Right?-1:1)*(frame*Vector3.right);
        var forward=-(frame*Vector3.forward);
        var hips=_targetHips.position;
        float scale=_visual.lossyScale.x;
        if(scale<.0001f)return;
        var wrist=arm.End.position;
        var axis=arm.End.rotation*Quaternion.Inverse(palm.Offset)*Vector3.up;
        var grip=(wrist-hips)/scale;
        float h=Vector3.Dot(grip,up);
        if(h>.44f)return;
        var projected=Vector3.ProjectOnPlane(grip,up);
        float radius=projected.magnitude;
        float risk=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.995f,.50f,arm.Free));
        float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,.11f,h));
        float gather=0,span=0;
        foreach(var limb in _limbs)
        {
            if(limb.Hand)continue;
            var knee=(limb.Lower.position-hips)/scale;
            var ankle=(limb.End.position-hips)/scale;
            span=Mathf.Max(span,Mathf.Max(Mathf.Abs(Vector3.Dot(knee,side)),Mathf.Abs(Vector3.Dot(ankle,side))));
            gather+=Vector3.Dot(knee,forward);
            risk=Mathf.Max(risk,low*Mathf.InverseLerp(.27f,.35f,Vector3.ProjectOnPlane(knee,up).magnitude));
        }
        risk=Mathf.Max(risk,low*Mathf.InverseLerp(.162f,.347f,gather)*.46f);
        risk=Mathf.Max(risk,Mathf.InverseLerp(.265f,.199f,radius)*Mathf.InverseLerp(.317f,.19f,h));
        float wide=CompanionMotionMath.WideStance(span);
        risk=Mathf.Max(risk,wide*Mathf.InverseLerp(.35f,.20f,h));
        if(risk<=0)return;
        float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.27f,h));
        float danger=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f+.12f*wide,.42f+.10f*wide,radius));
        float shift=reach*danger*(1-_gripWeight)*risk*(1-_gait);
        if(shift<=0)return;
        var aim=(projected+side*.185f+forward*.146f).normalized;
        var arc=hips+scale*(aim*Mathf.Max(radius,.412f)+up*Mathf.Max(h,.270f));
        var goal=Vector3.Lerp(wrist,arc,shift);
        var elbow=Vector3.Lerp((arm.Lower.position-arm.Upper.position).normalized,side*.87f-forward*.24f-up*.07f,shift);
        SolveLimb(arm,goal,elbow);
        var along=aim+up*.38f;
        arm.End.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,along),shift*.85f)*arm.End.rotation;
        arm.RestWrist=arm.End.position-hips;
        arm.RestPalm=arm.End.rotation;
    }

    // Preserve both planted ankles. Deep kicks, lifts and rotations on a
    // shared emote controller need a shorter airborne arc in the long dress.
    private void LimitHighKick(Limb leg)
    {
        var current=leg.Lower.position-leg.Upper.position;
        var down=-_targetHips.up;
        if(Vector3.Dot(current.normalized,down)>.49f)return;
        float height=Vector3.Dot(leg.End.position-_visual.TransformPoint(_targetFeet),_root.up);
        float air=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.37f,height/current.magnitude));
        float fall=1-Upright();
        air=Mathf.Max(fall,air);
        if(air<=0)return;
        var ankle=leg.End.position;
        var foot=leg.End.rotation;
        var maximum=Mathf.Lerp(61,45,Mathf.InverseLerp(.49f,.19f,Vector3.Dot(current.normalized,down)));
        var desired=Vector3.RotateTowards(down,current.normalized,maximum*Mathf.Deg2Rad,0);
        var tilt=Quaternion.FromToRotation(current,desired);
        leg.Upper.rotation=Quaternion.Slerp(Quaternion.identity,tilt,air)*leg.Upper.rotation;
        var toFoot=ankle-leg.Lower.position;
        if(toFoot.sqrMagnitude>1e-7f)
            leg.Lower.rotation=Quaternion.FromToRotation(leg.End.position-leg.Lower.position,toFoot)*leg.Lower.rotation;
        var shin=leg.End.position-leg.Lower.position;
        var limit=Vector3.RotateTowards(down,shin.normalized,15*Mathf.Deg2Rad,0);
        var weight=air*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.415f,Vector3.Dot(current.normalized,down)));
        leg.Lower.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(shin,limit),weight)*leg.Lower.rotation;
        leg.End.rotation=foot;
    }

    // A native worker's narrow hips leave a relaxed wrist inside this flared dress.
    // Follow the native swing around the outside of the skirt. Preserve reaches above
    // the waist, tool targets and the two-handed pickup transition.
    private void DrapeArm(Limb arm,float free)
    {
        var up=_root.up;
        var forward=_root.forward;
        var side=arm.Right?_root.right:-_root.right;
        float reach=Vector3.Distance(arm.Upper.position,arm.Lower.position)+Vector3.Distance(arm.Lower.position,arm.End.position);
        arm.Free=0;
        if(reach<.001f)return;
        var delta=(arm.End.position-arm.Upper.position)/reach;
        float down=-Vector3.Dot(delta,up);
        float blend=free*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.67f,down));
        if(blend<=0)return;
        arm.Free=blend;
        float swing=Mathf.Clamp(Vector3.Dot(delta,forward),-.74f,.88f);
        float outwards=Mathf.Clamp(Vector3.Dot(delta,side)-.16f,-.1f,.25f);
        if(arm.Clavicle!=null)
        {
            var upper=arm.Upper.rotation;
            arm.Clavicle.localRotation=Quaternion.Slerp(arm.Clavicle.localRotation,arm.ClavicleRest,.72f*blend*(1-_gripWeight));
            arm.Upper.rotation=upper;
        }
        var shoulder=arm.Upper.position;
        var waist=_waist.position;
        var pad=Vector3.Dot(shoulder-waist,forward)/reach;
        float breathe=Mathf.Sin(_breath+(arm.Right?.37f:-.24f))*(1-_stride);
        float depth=Mathf.Clamp(.304f+.78f*swing+.13f*pad+.042f*_stride+.020f*breathe,-.28f,.84f);
        float width=Mathf.Max(.36f,.707f-.72f*depth*depth+.11f*outwards+.008f*breathe);
        float lift=.133f+.31f*swing*swing+_stride*(.075f+.23f*depth)+.010f*breathe;
        // The forward wrist and the lead knee pass the same apron panel.
        // Give the fingertips a little clearance at the top of each swing.
        float margin=.060f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.45f,depth));
        var goal=waist+reach*((width+.32f*margin)*side+(depth+margin)*forward)
            +up*(Vector3.Dot(shoulder-waist,up)-reach*(1-lift-.56f*margin));
        var pole=side*.109f-forward*.90f-up*.17f;
        float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.46f,depth));
        var along=-up+side*(.525f-.346f*front)+forward*(.045f+.56f*front+.39f*_stride);
        // On a run bend the elbows behind the waist. Keep the opposing arm
        // swing sampled from the employee, with the thumb leading the relaxed fist.
        float jog=_jog;
        var runner=shoulder+reach*(forward*(.342f+.72f*swing)+side*(.174f-.095f*swing)-up*(.382f-.29f*swing));
        goal=Vector3.Lerp(goal,runner,jog);
        pole=Vector3.Lerp(pole,side*.235f-forward-up*.27f,jog);
        along=Vector3.Lerp(along,forward+up*(.17f+.90f*swing)-side*.12f,jog);
        var inward=Vector3.Lerp(-side-forward*(depth*2.15f),-side+up*.15f,jog);
        var normal=Vector3.ProjectOnPlane(inward,along.normalized);
        PoseHand(arm.Right,goal,blend,normal,along,.168f+.236f*jog+.024f*breathe,elbow:pole);
        arm.RestWrist=arm.End.position-_targetHips.position;
        arm.RestPalm=arm.End.rotation;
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
            bones.TryGetValue(side+"ThumbMetacarpal",out palm.ThumbBase);
            bones.TryGetValue(side+"ThumbProximal",out palm.ThumbJoint);
            bones.TryGetValue(side+"ThumbDistal",out palm.ThumbTip);
            foreach(string finger in new[]{"Index","Middle","Ring","Little","Thumb"})
                foreach(string part in new[]{"Metacarpal","Proximal","Intermediate","Distal"})
                    if(bones.TryGetValue(side+finger+part,out var joint))
                        {
                            float degrees=finger=="Thumb"?0:part=="Proximal"?54:part=="Intermediate"?73:39;
                            // Curl the little finger first, with less bend at the index.
                            float bend=finger=="Index"?.78f:finger=="Middle"?.95f:finger=="Ring"?1.08f:1.19f;
                            int digit=finger=="Index"?0:finger=="Middle"?1:finger=="Ring"?2:3;
                            int slot=finger=="Thumb" || part=="Metacarpal" ? -1 :
                                3*digit+(part=="Proximal"?0:part=="Intermediate"?1:2);
                            palm.Fingers.Add((joint,joint.localRotation,degrees*bend,slot));
                        }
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
            if(motion.Crouch>0)
                shift=(root.right*.018f-root.forward*.060f-root.up*.078f)*motion.Crouch;
            hips.position+=scale*shift;
            foreach(var leg in _limbs)
            {
                if(leg.Hand)continue;
                // With a nearly straight bind pose the knee pole is ambiguous. Keep it
                // in front, slightly open to the outside, and keep the sampled sole planted.
                var pole=root.forward+root.right*((leg.Right?.14f:-.14f)*(1+.65f*motion.Crouch));
                SolveLimb(leg,leg.Right?right:left,pole);
            }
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
        // A nod, shoulder roll or bow must not swing the free hand through the apron.
        // Let the wrist settle with the waist and leave room for the next hand gesture.
        if(_gripWeight>0 || motion.Weight<=0)return;
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Free<=0)continue;
            var side=arm.Right?root.right:-root.right;
            var weight=arm.Free*.94f;
            var home=_targetHips.position+arm.RestWrist;
            var goal=Vector3.Lerp(arm.End.position,home,weight);
            var pole=Vector3.Lerp((arm.Lower.position-arm.Upper.position).normalized,
                side*.126f-root.forward*.90f-root.up*.17f,motion.Weight);
            SolveLimb(arm,goal,pole);
            arm.End.rotation=Quaternion.Slerp(arm.End.rotation,arm.RestPalm,weight);
        }
    }

    private void ShapeHand(bool right,Transform wrist,Vector3 normal,Vector3 along,float weight,float curl,bool turnPalm=false,float[] bends=null)
    {
        var palm=_palms[right?1:0];
        if(palm==null || weight<=0)return;
        var axis=Vector3.Cross(along,normal);
        if(axis.sqrMagnitude<1e-9f)return;
        var target=Quaternion.LookRotation(normal,along)*palm.Offset;
        if(turnPalm)
        {
            // Route a half turn through a forward reach, avoiding the two equal
            // shortest paths when the hanging fingers have to point straight up.
            var halfway=Quaternion.LookRotation((right?-_root.right:_root.right)-_root.up*.16f,_root.forward)*palm.Offset;
            var a=Quaternion.Slerp(wrist.rotation,halfway,weight);
            var b=Quaternion.Slerp(halfway,target,weight);
            wrist.rotation=Quaternion.Slerp(a,b,weight);
        }
        else wrist.rotation=Quaternion.Slerp(wrist.rotation,target,weight);
        axis=wrist.rotation*Quaternion.Inverse(palm.Offset)*Vector3.right;
        foreach(var finger in palm.Fingers)
        {
            var joint=finger.Joint;
            joint.localRotation=Quaternion.Slerp(joint.localRotation,finger.BindRotation,weight);
            float turn=bends!=null && finger.Slot>=0 ? bends[finger.Slot] : finger.Curl*curl;
            if(turn>0)joint.rotation=Quaternion.AngleAxis(turn*weight,axis)*joint.rotation;
        }
    }

    internal void SupportBowl(Vector3 goal,float weight)
    {
        PoseHand(false,goal,weight,_root.up,_root.right+.862f*_root.forward,bends:BowlBends);
        var palm=_palms[0];
        if(palm==null || _leftArm==null || weight<=0)return;
        var frame=_leftArm.End.rotation*Quaternion.Inverse(palm.Offset);
        GatherFingers(palm,frame,-weight,BowlSpread);
    }

    internal void WrapBrush(Vector3 normal,Vector3 along,float weight)
    {
        if(_rightArm==null || weight<=0)return;
        var wrist=_rightArm.End;
        ShapeHand(true,wrist,normal,along,weight,0,bends:BrushBends);
        // The thumb goes behind the shaft, then opposes the index finger.
        var across=Vector3.Cross(normal,along).normalized;
        var toJoint=.951f*normal-.237f*across+.199f*along;
        var toTip=.353f*normal+.605f*across+.714f*along;
        OpposeThumb(_palms[1],toJoint,toTip,weight);
    }

    private static void OpposeThumb(Palm hand,Vector3 toJoint,Vector3 toTip,float weight)
    {
        if(hand==null || hand.ThumbBase==null || hand.ThumbJoint==null || hand.ThumbTip==null)return;
        var q=Quaternion.FromToRotation(hand.ThumbJoint.position-hand.ThumbBase.position,toJoint);
        hand.ThumbBase.rotation=Quaternion.Slerp(Quaternion.identity,q,weight)*hand.ThumbBase.rotation;
        q=Quaternion.FromToRotation(hand.ThumbTip.position-hand.ThumbJoint.position,toTip);
        hand.ThumbJoint.rotation=Quaternion.Slerp(Quaternion.identity,q,weight)*hand.ThumbJoint.rotation;
    }

    // Fold the fingers toward a common point on the palm. Mirroring the
    // lateral axes keeps the knuckles symmetrical on both hands.
    private static void GatherFingers(Palm hand,Quaternion frame,float weight,float[] spread,float[] twist=null)
    {
        var along=frame*Vector3.up;
        var normal=frame*Vector3.forward;
        foreach(var finger in hand.Fingers)
        {
            if(finger.Slot<0 || finger.Slot%3!=0)continue;
            int i=finger.Slot/3;
            var tilt=twist==null?Quaternion.identity:Quaternion.AngleAxis(twist[i]*weight,along);
            var turn=Quaternion.AngleAxis(spread[i]*weight,normal);
            finger.Joint.rotation=tilt*turn*finger.Joint.rotation;
        }
    }

    // Grip coordinates are in a palm frame (across, along, normal). The
    // handle stays in the same three-finger cradle as the wrist turns.
    private static readonly float[] SpoonBends = { 32.8f,50.2f,19.2f,55.6f,55.9f,22f,24.3f,48.5f,19f,19.9f,39.4f,15f };
    private static readonly float[] SpoonSpread = { -1.2f,3.8f,7.4f,11.2f };
    private static readonly float[] SpoonTwist = { -0.5f,-12f,-10.3f,-18.9f };
    private static readonly Vector3 SpoonPinch = new Vector3(-0.01714f,0.05134f,0.02694f);
    private static readonly Vector3 SpoonAxis = new Vector3(-0.92938f,0.23889f,0.28299f).normalized;

    internal const float SpoonTail = .030f;
    internal const float SpoonBowl = .102f;

    internal Vector3 HoldSpoon(Vector3 bite,Vector3 guide,float height,float weight,ref Vector3 direction)
    {
        var rest=Quaternion.LookRotation(SpoonAxis,Vector3.up);
        var frame=Quaternion.LookRotation(direction,guide)*Quaternion.Inverse(rest);
        var pinch=bite-direction*((SpoonBowl-SpoonTail)*height);
        var goal=pinch-frame*(SpoonPinch*height);
        PoseHand(true,goal,weight,frame*Vector3.forward,frame*Vector3.up,bends:SpoonBends);
        var palm=_palms[1];
        if(palm==null || _rightArm==null)return pinch;
        var wrist=_rightArm.End;
        frame=wrist.rotation*Quaternion.Inverse(palm.Offset);
        GatherFingers(palm,frame,weight,SpoonSpread,SpoonTwist);
        var proximal=frame*new Vector3(-0.36507f,0.66381f,0.6351f);
        var distal=frame*new Vector3(0.21044f,0.5997f,0.76662f);
        OpposeThumb(palm,proximal,distal,weight);
        direction=frame*SpoonAxis;
        return wrist.position+frame*(SpoonPinch*height);
    }

    internal void TouchCloth(bool right,Vector3 shift)
    {
        if(shift.sqrMagnitude<1e-10f || _gripWeight>0)return;
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Right!=right)continue;
            var pose=arm.End.rotation;
            var side=right?_root.right:-_root.right;
            var guide=side*.75f-_root.forward*.64f+_root.up*.16f;
            var pole=Vector3.Lerp((arm.Lower.position-arm.Upper.position).normalized,guide,Motion.ApronContact);
            SolveLimb(arm,arm.End.position+shift,pole);
            arm.End.rotation=pose;
        }
    }

    // All five native two-hand containers share a pair of surface targets.
    // Only orient the fingers around the side or the raised rim. The targets,
    // item transform and employee state remain owned by the game.
    // The container and its two native IK markers have a fixed span. The
    // avatar scales with the employee. On smaller rigs the finger pads fall
    // a few millimetres short. Offset only the visual wrist, bounded at 4 mm.
    internal static Vector3 TrayOffset(Transform frame) =>
        frame.TransformVector(new Vector3(0,-CompanionMotionMath.TrayDrop,CompanionMotionMath.TrayReach));

    private Vector3 GripPoint(Limb arm,bool tray)
    {
        float inset=CompanionMotionMath.GripInset(_visual.lossyScale.x,tray);
        var goal=arm.Source.position+(arm.Right?-_root.right:_root.right)*inset;
        return tray ? goal+TrayOffset(_root) : goal;
    }

    private void SupportContainer(Limb arm,bool tray,float blend)
    {
        var side=arm.Right?_root.right:-_root.right;
        var forward=_root.forward;
        var normal=-side-forward*(tray?.017f:.085f)+_root.up*(tray?.212f:.124f);
        var fingers=forward-_root.up*(tray?.06f:.16f);
        ShapeHand(arm.Right,arm.End,normal,fingers,blend,.032f);
    }

    internal void Carry(CompanionMotionMath.Pose pose,Dictionary<string,Transform> human,Transform root,float grip)
    {
        Body(pose,human,root);
        if(grip<=0)return;
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Source==null || arm.End==null)continue;
            // Preserve the native box IK targets, including the game's own dimensions and walking motion.
            var wrist=arm.End.rotation;
            var side=arm.Right?root.right:-root.right;
            var pole=Vector3.Lerp((arm.Lower.position-arm.Upper.position).normalized,
                side*.86f-root.forward*1.08f-root.up*.63f,grip);
            SolveLimb(arm,Vector3.Lerp(arm.End.position,GripPoint(arm,false),grip),pole);
            arm.End.rotation=wrist;
            SupportContainer(arm,false,grip);
        }
    }

    private bool _tracking;
    private NQuaternion _lastHead, _lastNeck;

    internal void SmoothHead(float dt)
    {
        // A somersault or fall must carry the neck with the rib cage.
        // Retain the original filtered employee frame while standing or walking.
        float upright=Upright();
        var frame=Quaternion.Slerp(_torso.rotation*Quaternion.Inverse(_alignment),_root.rotation,upright);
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
        ClearRaisedHands();
    }

    // Unoccupied native emotes can place the hands on a much smaller head,
    // or close them past one another. Preserve the animated elbow directions.
    private void ClearRaisedHands()
    {
        if(_leftArm==null || _rightArm==null || _gripWeight>0 || Motion.Weight>0)return;
        float scale=_visual.lossyScale.x;
        if(scale<.0001f)return;
        var up=_root.up;
        float tilt=Vector3.Dot(_head.up,up);
        var centre=_head.position+_head.up*(.062f*scale);
        var left=_leftArm.End.position;
        var right=_rightArm.End.position;
        var delta=left-right;
        if(delta.sqrMagnitude<.21f*.21f*scale*scale)
        {
            float weight=ClearanceBlend(.205f,.11f,delta.magnitude/scale);
            var across=(_leftArm.Upper.position-_rightArm.Upper.position).normalized;
            float gap=Vector3.Dot(across,delta)/scale;
            var spread=across*(.5f*Mathf.Max(0,.15f-gap)*weight*scale);
            left+=spread;
            right-=spread;
        }
        ClearHead(_leftArm,left,centre,scale,tilt);
        ClearHead(_rightArm,right,centre,scale,tilt);
    }

    private static float ClearanceBlend(float from,float to,float value) =>
        Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,value));

    private void ClearHead(Limb arm,Vector3 goal,Vector3 centre,float scale,float tilt)
    {
        var offset=(goal-centre)/scale;
        float radius=offset.magnitude;
        float crown=Vector3.Dot(offset,_head.up);
        // Hand positions are in the unscaled model's metres. Add clearance
        // around the headband when lying down. Ease into the limit.
        float prone=ClearanceBlend(.61f,.17f,tilt);
        float top=ClearanceBlend(.07f,.17f,crown);
        float limit=.274f+.11f*top*prone;
        if(radius<limit)
        {
            var side=arm.Right?_root.right:-_root.right;
            var outward=(offset+.023f*side).normalized;
            float shift=limit-radius;
            float pad=shift<.07f ? shift*shift/.14f : shift-.035f;
            goal+=(outward-_head.forward*(.53f*top*(1-prone)))*(pad*scale);
        }
        // A bent torso swings the long locks over the shoulders. Follow the
        // nearer side of the hair, keeping planted hands at their floor height.
        float behind=-Vector3.Dot(offset,_head.forward);
        if(crown<-.21f && tilt<.986f && behind<.058f && behind>-.22f)
        {
            var up=_root.up;
            float floor=Vector3.Dot(_head.position-_visual.TransformPoint(_targetFeet),up)/scale;
            float brace=ClearanceBlend(.72f,.51f,floor);
            float low=ClearanceBlend(-.21f,-.26f,crown);
            float back=ClearanceBlend(.058f,-.057f,behind)*ClearanceBlend(-.22f,-.135f,behind);
            float trail=ClearanceBlend(.435f,.36f,Mathf.Abs(Vector3.Dot(offset,_head.right)));
            trail*=ClearanceBlend(.986f,.941f,tilt)*Mathf.Max(brace,ClearanceBlend(.52f,.86f,tilt));
            float depth=Mathf.Lerp(.054f,-.024f,ClearanceBlend(-.02f,-.11f,behind));
            var adjust=Vector3.ProjectOnPlane(-_head.forward,up).normalized*Mathf.Lerp(depth,.119f,brace);
            goal+=scale*low*back*trail*adjust;
        }
        if((goal-arm.End.position).sqrMagnitude<1e-10f)return;
        SolveLimb(arm,goal);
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
        SolveLimb(arm,target,side*.47f - up + facing*.06f);
        var normal = facing;
        if (eye.HasValue && (eye.Value-target).sqrMagnitude > .001f)
            normal = Vector3.RotateTowards(facing,(eye.Value-target).normalized,28*Mathf.Deg2Rad,0);
        var fingers = Quaternion.AngleAxis(-pose.Roll,normal)*up;

        arm.Upper.localRotation = Quaternion.Slerp(originalUpper,arm.Upper.localRotation,weight);
        arm.Lower.localRotation = Quaternion.Slerp(originalLower,arm.Lower.localRotation,weight);
        arm.End.rotation=originalWrist;
        ShapeHand(true,arm.End,normal,fingers,weight,.074f+.035f*Mathf.Sin(pose.Roll*.05f));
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
        float curl=0,bool stretch=false,Vector3? elbow=null,bool turnPalm=false,float[] bends=null)
    {
        foreach(var arm in _limbs)
        {
            if(!arm.Hand || arm.Right!=right || weight<=0)continue;
            var rest=arm.End.localRotation;
            if(elbow.HasValue)
            {
                // Blend the solved joint rotations so the elbow pole never snaps on entry or exit.
                var upper=arm.Upper.localRotation;
                var lower=arm.Lower.localRotation;
                var wrist=arm.End.rotation;
                SolveLimb(arm,goal,elbow);
                arm.Upper.localRotation=Quaternion.Slerp(upper,arm.Upper.localRotation,weight);
                arm.Lower.localRotation=Quaternion.Slerp(lower,arm.Lower.localRotation,weight);
                arm.End.rotation=wrist;
            }
            else SolveLimb(arm,Vector3.Lerp(arm.End.position,goal,weight));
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
            else if(normal.sqrMagnitude>0)
            {
                ShapeHand(right,arm.End,normal,along,weight,curl,turnPalm,bends);
                EaseWrist(arm);
            }
        }
    }
    // A target can be reachable with either elbow, but still require an
    // impossible wrist bend. Gradually bring the metacarpals into line with
    // the solved forearm. Do not change a box or tray's prescribed grip.
    private void EaseWrist(Limb arm)
    {
        var palm=_palms[arm.Right?1:0];
        if(palm==null)return;
        var wrist=arm.End;
        var fingers=wrist.rotation*Quaternion.Inverse(palm.Offset)*Vector3.up;
        var forearm=(wrist.position-arm.Lower.position).normalized;
        float dot=Vector3.Dot(fingers,forearm);
        if(dot>=.809017f)return;
        float angle=(float)Math.Acos(Mathf.Clamp(dot,-1,1));
        const float start=36*Mathf.Deg2Rad, band=14*Mathf.Deg2Rad;
        float limit=start+band*(1-Mathf.Exp((start-angle)/band));
        var correction=Quaternion.FromToRotation(fingers,forearm);
        wrist.rotation=Quaternion.Slerp(Quaternion.identity,correction,1-limit/angle)*wrist.rotation;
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
            // The native pelvis has a built-in posterior tilt. Preserve its animated
            // delta without imposing that rest angle on the waist and every skirt panel.
            case "hips": return null;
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
