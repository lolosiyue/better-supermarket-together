using UnityEngine;

namespace BetterSupermarketTogether;

// This partial owns the travelling pose only. It runs before interaction,
// carry, gaze and spring passes, so those can still use their normal targets.
internal sealed partial class CompanionPoseBridge
{
    private CompanionStride _strideCycle;
    private Vector3 _lastRoot;
    private bool _haveRoot;
    private Transform _leftToe, _rightToe;
    private float _gait, _theta;
    private CompanionStride.Step _leftStep, _rightStep;

    internal float HairSweep => _gait*Mathf.Lerp(16f,10f,_strideCycle.Run);

    private void Travel(bool moving,float upright)
    {
        var position=_root.position;
        var shift=position-_lastRoot;
        float scale=_visual.lossyScale.x;
        float travel=_haveRoot && scale>.0001f ? Vector3.ProjectOnPlane(shift,_root.up).magnitude/scale : 0;
        _lastRoot=position;
        _haveRoot=true;
        _strideCycle.Update(travel,Time.deltaTime,moving && upright>.7f);
        _gait=scale>.0001f ? _strideCycle.Weight*upright : 0;
        if(_gait<=0)return;
        var up=_root.up;
        var side=_root.right;
        var forward=_root.forward;
        var neutral=_visual.rotation;
        var centre=_visual.TransformPoint(_targetFeet);
        var w=_gait;
        float run=_strideCycle.Run;
        _theta=2*Mathf.PI*_strideCycle.Phase;
        float lateral=Mathf.Sin(_theta+.12f);
        float reach=Mathf.Cos(_theta-.045f);
        float drop=Mathf.Cos(2*_theta);
        // The pelvis rolls over the planted leg. The rib cage turns the other
        // way and the head follows a smaller arc with a short delay.
        float shiftX=-lateral*Mathf.Lerp(.026f,.015f,run);
        float rise=Mathf.Lerp(.769f-.026f*drop,.741f-.031f*Mathf.Cos(2*_theta-1.45f),run);
        var hips=centre+scale*(side*shiftX+up*rise-forward*.037f);
        _targetHips.position=Vector3.Lerp(_targetHips.position,hips,w);
        void Bend(Transform joint,float pitch,float yaw,float roll)
        {
            if(joint==null)return;
            var target=Quaternion.AngleAxis(yaw,up)*Quaternion.AngleAxis(roll,forward)
                *Quaternion.AngleAxis(pitch,side)*neutral;
            joint.rotation=Quaternion.Slerp(joint.rotation,target,w);
        }
        Bend(_targetHips,1.2f+1.7f*run,reach*(5.3f+1.1f*run),-lateral*2.8f);
        Bend(_waist,3.5f+8.5f*run,-reach*1.4f,lateral*.8f);
        Bend(_torso,2.4f+9.6f*run+.8f*drop,-Mathf.Cos(_theta+.16f)*(5.1f+3.7f*run),lateral*2.15f);
        Bend(_neck,1.8f+4.8f*run,-reach*2.5f,lateral*1.6f);
        Bend(_head,.8f+3.7f*run+.61f*Mathf.Sin(2*_theta-.56f),-Mathf.Cos(_theta-.17f)*1.85f,lateral*1.1f);
        _leftStep=_strideCycle.Foot(false);
        _rightStep=_strideCycle.Foot(true);
    }

    private void PlaceShoes(Limb leg,ref Vector3 goal)
    {
        var step=leg.Right?_rightStep:_leftStep;
        var up=_root.up;
        var forward=_root.forward;
        var side=leg.Right?_root.right:-_root.right;
        var ankle=_visual.TransformPoint(_targetFeet)+_visual.lossyScale.x*
            (side*step.Out+up*step.Height+forward*step.Forward);
        goal=Vector3.Lerp(goal,ankle,_gait);
        var yaw=Quaternion.AngleAxis(leg.Right?step.Yaw:-step.Yaw,up);
        var flat=_visual.rotation;
        leg.End.rotation=Quaternion.Slerp(leg.End.rotation,yaw*Quaternion.AngleAxis(step.Pitch,_root.right)*flat,_gait);
        var toe=leg.Right?_rightToe:_leftToe;
        if(toe!=null)toe.rotation=Quaternion.Slerp(toe.rotation,yaw*Quaternion.AngleAxis(step.Toes,_root.right)*flat,_gait);
    }

    private static readonly float[] WalkBends = { 7,18,7, 6,16,9, 7,19,9, 8,20,10 };
    private static readonly float[] RunBends = { 39,60,27, 45,63,27, 35,55,27, 33,51,24 };
    private static readonly float[] KnuckleSpread = { -2,3.5f,7.8f,12.8f };
    private static readonly float[] KnuckleTwist = { 0,-6,-9,-17 };
    private readonly float[] _swingBends = new float[12];

    private void Swing(Limb arm)
    {
        float w=_gait;
        if(w<=0 || arm.Lower==null || arm.Upper==null)return;
        var up=_root.up;
        var forward=_root.forward;
        var side=arm.Right?_root.right:-_root.right;
        float run=_strideCycle.Run;
        float sign=arm.Right?1:-1;
        float swing=sign*Mathf.Cos(_theta+.145f);
        float delayed=sign*Mathf.Cos(_theta-.11f);
        float turn=sign*Mathf.Sin(_theta-.22f);
        if(arm.Clavicle!=null)
            arm.Clavicle.localRotation=Quaternion.Slerp(arm.Clavicle.localRotation,arm.ClavicleRest,w);
        var shoulder=arm.Upper.position;
        float upper=Vector3.Distance(shoulder,arm.Lower.position);
        float lower=Vector3.Distance(arm.Lower.position,arm.End.position);
        // The elbow leads the wrist. Leave space for the side pleats at
        // mid-swing and bring the hand slightly in at the front of the stride.
        float angle=Mathf.Lerp(-8+25*swing,-30+43*swing,run)*Mathf.Deg2Rad;
        float fore=Mathf.Lerp(17+31*delayed,70+46*delayed,run)*Mathf.Deg2Rad;
        float flare=1-delayed*delayed;
        var upperAxis=(-up*Mathf.Cos(angle)+forward*Mathf.Sin(angle)+
            side*Mathf.Lerp(.289f+.098f*flare,.292f-.034f*swing,run)).normalized;
        var lowerAxis=(-up*Mathf.Cos(fore)+forward*Mathf.Sin(fore)+
            side*Mathf.Lerp(.278f+.186f*flare-.059f*delayed,.105f-.194f*delayed,run)).normalized;
        var finger=Vector3.Lerp(lowerAxis,-up+side*.14f+forward*(.15f+.42f*delayed),.65f*(1-run));
        var along=(finger+forward*(.056f*turn)).normalized;
        var normal=Vector3.ProjectOnPlane(-side+Mathf.Lerp(-.42f,.09f,run)*forward+up*.085f,along);
        var goal=shoulder+upper*upperAxis+lower*lowerAxis;
        var hips=_targetHips.position;
        float scale=_visual.lossyScale.x;
        float z=Vector3.Dot(goal-hips,forward)/scale;
        float width=Mathf.Lerp(.325f-.82f*z*z+.014f*flare+.031f*ClearanceBlend(-.055f,-.17f,z),.292f-.162f*ClearanceBlend(.045f,.328f,z),run);
        float h=Vector3.Dot(goal-hips,up)/scale;
        float lift=Mathf.Lerp(.040f+.019f*flare,(.054f+.022f*swing)*ClearanceBlend(.29f,.145f,h),run);
        lift+=.023f*4*run*(1-run)*ClearanceBlend(.04f,.155f,z);
        goal+=side*(width*scale-Vector3.Dot(goal-hips,side))+up*lift*scale;
        var pole=side*.115f-forward-up*.31f;
        float grip=Mathf.Clamp01(.032f+.926f*run+.031f*turn);
        for(int i=0;i<_swingBends.Length;i++)
            _swingBends[i]=Mathf.Lerp(WalkBends[i],RunBends[i],grip);
        PoseHand(arm.Right,goal,w,normal,along,elbow:pole,bends:_swingBends);
        var palm=_palms[arm.Right?1:0];
        if(palm!=null)
        {
            var frame=arm.End.rotation*Quaternion.Inverse(palm.Offset);
            GatherFingers(palm,frame,sign*w,KnuckleSpread,KnuckleTwist);
            // Rest the thumb outside the curled index finger, clear of the knuckle.
            var proximal=Vector3.Lerp(new Vector3(-sign*.26f,.883f,.372f),new Vector3(-sign*.32f,.59f,.78f),grip);
            var distal=Vector3.Lerp(new Vector3(-sign*.139f,.827f,.534f),new Vector3(sign*.17f,.67f,.67f),grip);
            OpposeThumb(palm,frame*proximal,frame*distal,w);
        }
        if(w<1)
        {
            // The shortest path from a back swing to the resting wrist
            // cuts through the pleats. Round that path during starts/stops.
            float arc=4*w*(1-w)*ClearanceBlend(.18f,.065f,Vector3.Dot(arm.End.position-hips,up)/scale);
            if(arc>0)SolveLimb(arm,arm.End.position+scale*arc*(side*.033f+up*.019f),pole);
        }
        arm.Free=Mathf.Lerp(arm.Free,1,w);
        arm.RestWrist=arm.End.position-_targetHips.position;
        arm.RestPalm=arm.End.rotation;
    }
}
