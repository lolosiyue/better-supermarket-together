using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterSupermarketTogether;

// A local-only brush. No inventory item, network object or persistent collider.
internal sealed class CompanionSweepBrush : IDisposable
{
    private readonly GameObject _root;
    private readonly Transform _handle, _shoe;
    private readonly Material _blue, _brass, _fibre;

    internal CompanionSweepBrush()
    {
        try
        {
            _root=new GameObject("Tide Star cleaning brush");
            _root.SetActive(false);
            Shader shader=GraphicsSettings.currentRenderPipeline!=null
                ? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if(shader==null)throw new InvalidOperationException("No brush shader");
            Material Paint(Color tint)
            {
                var m=new Material(shader);
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",tint);
                else m.color=tint;
                return m;
            }
            _blue=Paint(new Color(.20f,.32f,.54f));
            _brass=Paint(new Color(.88f,.68f,.34f));
            _fibre=Paint(new Color(.77f,.68f,.53f));
            _handle=Part("Shaft",PrimitiveType.Cylinder,_root.transform,Vector3.zero,Vector3.one,_blue);
            Part("Cap",PrimitiveType.Cylinder,_handle,Vector3.up*.96f,new Vector3(1.18f,.04f,1.18f),_brass);
            _shoe=Part("Head",PrimitiveType.Cube,_root.transform,Vector3.zero,Vector3.one,_blue);
            Part("Ferrule",PrimitiveType.Cube,_shoe,Vector3.up*.36f,new Vector3(.19f,.7f,1.04f),_brass);
            Part("Bristles",PrimitiveType.Cube,_shoe,-Vector3.up*1.22f,new Vector3(.98f,1.48f,.94f),_fibre);
        }
        catch {Dispose();throw;}
    }

    private static Transform Part(string name,PrimitiveType type,Transform parent,Vector3 at,Vector3 size,Material paint)
    {
        var obj=GameObject.CreatePrimitive(type);
        obj.transform.SetParent(parent,false);
        obj.name=name;
        var collider=obj.GetComponent<Collider>();
        if(collider!=null){collider.enabled=false;UnityEngine.Object.Destroy(collider);}
        obj.transform.localPosition=at;
        obj.transform.localScale=size;
        obj.GetComponent<Renderer>().sharedMaterial=paint;
        return obj.transform;
    }

    internal void Hide()
    {
        if(_root!=null && _root.activeSelf)_root.SetActive(false);
    }

    // Use the same shaft frame for the hand and for the prop. A short
    // iteration accounts for the offset from the wrist to the centre of the grip.
    internal static void Frame(Vector3 feet,Vector3 forward,Vector3 up,Vector3 wrist,float height,float distance,
        CompanionMotionMath.Pose pose,out Vector3 grip,out Vector3 contact,out Vector3 normal,out Vector3 along)
    {
        var side=Vector3.Cross(up,forward);
        // Keep the return stroke outside the flared hem. The visual brush
        // does not move the worker or change which piece of debris is selected.
        float reach=Mathf.Clamp(distance/Mathf.Max(height,.1f),.392f,.62f);
        float phase=pose.Sweep-.5f;
        var floor=feet+height*(forward*(reach-.015f*phase+.102f*phase*phase)-side*(.29f*phase)-up*.0206f);
        var lifted=height*(forward*.105f-up*.46f+side*.148f);
        grip=wrist;
        normal=-side;
        along=forward;
        for(int i=0;i<3;i++)
        {
            var shaft=Vector3.Lerp(-lifted,grip-floor,pose.Crouch).normalized;
            normal=Vector3.ProjectOnPlane(-side,shaft).normalized;
            // Incline the knuckles so the little finger clears the handle.
            along=(Vector3.Cross(shaft,normal)+.257f*shaft).normalized;
            grip=wrist+height*(.01654f*normal+.03710f*along);
        }
        contact=Vector3.Lerp(grip+lifted,floor,pose.Crouch);
    }

    internal void Place(Vector3 feet,Vector3 forward,Vector3 up,Vector3 wrist,float height,float distance,CompanionMotionMath.Pose pose)
    {
        float show=CompanionMotionMath.BrushPropScale(pose.Weight);
        if(show<.005f || height<.1f){Hide();return;}
        var side=Vector3.Cross(up,forward);
        float phase=pose.Sweep-.5f;
        Frame(feet,forward,up,wrist,height,distance,pose,out var grip,out var contact,out _,out _);
        var shoe=Vector3.Lerp(grip,contact,show);
        var axis=grip-shoe;
        var length=axis.magnitude;
        if(length<.001f){Hide();return;}
        var top=grip+axis.normalized*(.095f*height*show);
        _handle.position=(top+shoe)*.5f;
        _handle.rotation=Quaternion.FromToRotation(Vector3.up,axis);
        _handle.localScale=new Vector3(.018f*height*show,Vector3.Distance(top,shoe)*.5f,.018f*height*show);
        _shoe.position=shoe;
        _shoe.rotation=Quaternion.LookRotation(forward+side*(.16f*phase),up);
        _shoe.localScale=new Vector3(.185f,.017f,.049f)*(height*show);
        if(!_root.activeSelf)_root.SetActive(true);
    }

    public void Dispose()
    {
        Hide();
        if(_root!=null)UnityEngine.Object.Destroy(_root);
        foreach(var m in new[]{_blue,_brass,_fibre})if(m!=null)UnityEngine.Object.Destroy(m);
    }
}
