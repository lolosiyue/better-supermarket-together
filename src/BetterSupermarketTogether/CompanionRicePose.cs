using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BetterSupermarketTogether;

// Local visual overlay: bowl in the left hand, three small spoonfuls, then lower the hands.
internal sealed class CompanionRicePose : IDisposable
{
    private GameObject _props,_bite;
    private Transform _bowl,_spoon;
    private readonly List<UnityEngine.Object> _owned=new List<UnityEngine.Object>();
    private readonly CompanionPoseBridge _bridge;
    private readonly Dictionary<string,Transform> _human;
    private readonly Transform _root;
    private readonly float _height;
    internal CompanionRicePose(CompanionPoseBridge bridge,Dictionary<string,Transform> human,Transform root,int product)
    {
        _bridge=bridge;_human=human;_root=root;
        _height=Vector3.Distance(human["head"].position,(human["leftFoot"].position+human["rightFoot"].position)*.5f);
        try
        {
            _props=new GameObject("DeepSeek rice break");_props.SetActive(false);
            var shader=GraphicsSettings.currentRenderPipeline!=null?Shader.Find("Universal Render Pipeline/Unlit"):Shader.Find("Unlit/Color");
            if(shader==null)throw new InvalidOperationException("No rice prop shader");
            var ceramic=Material(shader,product==33?new Color(.28f,.58f,.72f):product==34?new Color(.66f,.77f,.56f):new Color(.93f,.88f,.77f));
            var rice=Material(shader,new Color(.98f,.97f,.90f));
            var wood=Material(shader,new Color(.48f,.28f,.13f));
            _bowl=new GameObject("Rice bowl").transform;_bowl.SetParent(_props.transform,false);
            var mesh=BowlMesh();_owned.Add(mesh);
            _bowl.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            _bowl.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ceramic;
            Primitive("White rice",PrimitiveType.Sphere,_bowl,new Vector3(0,.018f,0),new Vector3(.164f,.055f,.164f),rice);
            _spoon=new GameObject("Wooden spoon").transform;_spoon.SetParent(_props.transform,false);
            Primitive("Handle",PrimitiveType.Cube,_spoon,new Vector3(0,0,.045f),new Vector3(.009f,.007f,.09f),wood);
            Primitive("Spoon",PrimitiveType.Sphere,_spoon,new Vector3(0,0,.102f),new Vector3(.027f,.008f,.038f),wood);
            _bite=Primitive("Bite",PrimitiveType.Sphere,_spoon,new Vector3(0,.006f,.102f),new Vector3(.021f,.012f,.025f),rice);
            _bowl.localScale=_spoon.localScale=Vector3.one*_height;
            _props.SetActive(true);
        }
        catch { Dispose();throw; }
    }
    internal void Apply(float seconds)
    {
        if(_props==null)return;
        float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(seconds/.7f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((8-seconds)/.7f));
        var motion=CompanionMotionMath.Sample(CompanionMotionMath.Rice,seconds,8,weight);
        _bridge.Body(motion,_human,_root);
        Vector3 up=_root.up,forward=_root.forward,right=_root.right;
        Transform head=_human["head"],chest=_human.TryGetValue("chest",out var torso)?torso:_human["spine"];
        float lift=motion.Lift;
        // The pinned model's lips sit below and in front of its head pivot.
        head.rotation=Quaternion.AngleAxis((8-10*lift)*weight,right)*head.rotation;
        var bowl=chest.position+_height*(.233f*forward-.06f*up-.047f*right);
        var support=_height*(.058f*up+.032f*right+.025f*forward);
        _bridge.PoseHand(false,bowl-support,weight,up,right+.9f*forward,.11f);
        _bowl.position=_human["leftHand"].position+support;
        _bowl.rotation=Quaternion.LookRotation(forward,up);
        var lips=head.position+_height*(.094f*forward-.023f*up);
        var bite=Vector3.Lerp(bowl+_height*(.032f*up+.011f*right),lips,lift);
        var dir=Vector3.Lerp(-.125f*right-.068f*up-.038f*forward,-.101f*right-.012f*up-.109f*forward,lift).normalized;
        var grip=_height*(.064f*up-.022f*right+.015f*forward);
        // Handle starts behind the fingers. Use the solved wrist even when reach is limited.
        _bridge.PoseHand(true,bite-grip-_height*.085f*dir,weight,-right+.2f*forward,up+.28f*forward,1);
        _spoon.position=_human["rightHand"].position+grip-_height*.017f*dir;
        _spoon.rotation=Quaternion.LookRotation(dir,up);
        if(_bite.activeSelf!=motion.HasBite)_bite.SetActive(motion.HasBite);
    }
    private Material Material(Shader shader,Color color)
    {
        var material=new Material(shader);_owned.Add(material);
        if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);
        if(material.HasProperty("_Color"))material.SetColor("_Color",color);
        if(material.HasProperty("_Cull"))material.SetInt("_Cull",(int)CullMode.Off);
        return material;
    }
    private static GameObject Primitive(string name,PrimitiveType type,Transform parent,Vector3 position,Vector3 scale,Material material)
    {
        var obj=GameObject.CreatePrimitive(type);obj.name=name;obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;obj.transform.localScale=scale;
        var collider=obj.GetComponent<Collider>();if(collider!=null) {collider.enabled=false;UnityEngine.Object.Destroy(collider);}
        obj.GetComponent<Renderer>().sharedMaterial=material;
        return obj;
    }
    private static Mesh BowlMesh()
    {
        // Closed profile: foot, outer wall, rounded lip and inner wall.
        var profile=new[] {new Vector2(0,-.05f),new Vector2(.035f,-.05f),new Vector2(.07f,-.025f),new Vector2(.09f,.018f),
            new Vector2(.087f,.025f),new Vector2(.08f,.018f),new Vector2(.055f,-.025f),new Vector2(0,-.035f)};
        const int sides=24;var vertices=new Vector3[profile.Length*sides];var triangles=new int[(profile.Length-1)*sides*6];int t=0;
        for(int r=0;r<profile.Length;r++)for(int s=0;s<sides;s++)
        {
            float angle=s*Mathf.PI*2/sides;vertices[r*sides+s]=new Vector3(Mathf.Cos(angle)*profile[r].x,profile[r].y,Mathf.Sin(angle)*profile[r].x);
            if(r==0)continue;
            int a=(r-1)*sides+s,b=(r-1)*sides+(s+1)%sides,c=r*sides+s,d=r*sides+(s+1)%sides;
            triangles[t++]=a;triangles[t++]=c;triangles[t++]=b;triangles[t++]=b;triangles[t++]=c;triangles[t++]=d;
        }
        var mesh=new Mesh {name="Rice bowl",vertices=vertices,triangles=triangles};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    public void Dispose()
    {
        if(_props!=null) { _props.SetActive(false);UnityEngine.Object.Destroy(_props);_props=null; }
        foreach(var obj in _owned)if(obj!=null)UnityEngine.Object.Destroy(obj);_owned.Clear();
    }
}
