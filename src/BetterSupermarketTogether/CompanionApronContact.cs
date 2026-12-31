using System;
using System.Collections.Generic;
using UnityEngine;

namespace BetterSupermarketTogether;

// The lace hangs over a separately animated skirt. In the smoothing gesture
// both palms follow the visible panel after the spring and shape-key pass.
// Retain only a sparse sample of the original skin, never a second Mesh.
internal sealed class CompanionApronContact
{
    private const float Cell=.011f;
    private const int Size=96;
    private struct Point
    {
        internal Vector3 Bind, Left, Right, Hem, Fold;
        internal BoneWeight Skin;
    }
    private readonly int[] _cells=new int[Size*Size];
    private readonly List<Point> _cloth=new List<Point>();
    private readonly List<Point>[] _hands={new List<Point>(),new List<Point>()};
    private readonly List<int> _used=new List<int>();
    private readonly Transform[] _bones;
    private readonly Matrix4x4[] _bind, _pose;
    private readonly bool[] _active;
    private Vector3[] _surface;
    private int[] _next;
    private float _left, _right;

    internal CompanionApronContact(Transform[] bones,Matrix4x4[] bind)
    {
        _bones=bones;_bind=bind;
        _active=new bool[bones.Length];
        _pose=new Matrix4x4[bones.Length];
    }

    private void Include(int bone)
    {
        if(_active[bone])return;
        _active[bone]=true;
        _used.Add(bone);
    }

    // Input is the verified Tide Star bind space. Both primitives share one skin.
    internal void Sample(bool panel,Vector3[] vertices,BoneWeight[] skin,Vector3[][] keys)
    {
        if(panel && (keys==null || keys.Length!=4 || Array.Exists(keys,x=>x==null)))return;
        var seen=new HashSet<long>();
        float voxel=panel ? .005f : .003f;
        for(int i=0;i<vertices.Length;i++)
        {
            var p=vertices[i];
            if(panel ? (p.y<.61f || p.y>1.07f || p.z>-.075f) : (Mathf.Abs(p.x)<.574f || p.y<1.265f))continue;
            long cell=((long)Math.Round(p.x/voxel)+1024)<<24 |
                ((long)Math.Round(p.y/voxel)+1024)<<12 | ((long)Math.Round(p.z/voxel)+1024);
            if(!seen.Add(cell))continue;
            var w=skin[i];
            Include(w.boneIndex0);
            if(w.weight1>0)Include(w.boneIndex1);
            if(w.weight2>0)Include(w.boneIndex2);
            if(w.weight3>0)Include(w.boneIndex3);
            var point=new Point{Bind=p,Skin=w};
            if(panel)
            {
                point.Left=keys[0][i];point.Right=keys[1][i];
                point.Hem=keys[2][i];point.Fold=keys[3][i];
                _cloth.Add(point);
            }
            else _hands[p.x<0?1:0].Add(point);
        }
        if(panel)
        {
            _surface=new Vector3[_cloth.Count];
            _next=new int[_cloth.Count];
        }
    }

    private Vector3 Skin(Vector3 p,BoneWeight w)
    {
        var q=_pose[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0;
        if(w.weight1>0)q+=_pose[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1;
        if(w.weight2>0)q+=_pose[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2;
        if(w.weight3>0)q+=_pose[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;
        return q;
    }

    // Orthographic front of the cloth in the employee's own coordinate frame.
    // A small rounded contact patch lets the skin slide across adjacent samples.
    private static int Bin(Vector3 v)
    {
        int x=(int)(v.x/Cell+Size/2),y=(int)(v.y/Cell+Size/2);
        return x<1 || x>=Size-1 || y<1 || y>=Size-1 ? -1 : y*Size+x;
    }

    private float Gap(List<Point> hand,float weight,float previous,Vector3 centre)
    {
        float dz=-1;
        for(int j=0;j<hand.Count;j++)
        {
            var point=hand[j];
            var palm=Skin(point.Bind,point.Skin);
            int cell=Bin(palm-centre);
            if(cell<0)continue;
            for(int row=cell-Size;row<=cell+Size;row+=Size)
                for(int col=row-1;col<=row+1;col++)
                    for(int k=_cells[col]-1;k>=0;k=_next[k]-1)
                    {
                        var v=_surface[k]-palm;
                        float r2=v.x*v.x+v.y*v.y;
                        if(r2<Cell*Cell)dz=Mathf.Max(dz,v.z+.0047f-51*r2);
                    }
        }
        if(dz<-.095f)return Mathf.MoveTowards(previous,0,Time.deltaTime*.26f);
        // Release towards the authored wrist path. Never filter through a rising fold.
        float target=Mathf.Clamp(dz<0?dz*weight:dz,-.076f,.092f);
        return Mathf.Max(target,Mathf.MoveTowards(previous,target,Time.deltaTime*.31f));
    }

    internal void Apply(CompanionPoseBridge bridge,Transform root,Transform hips)
    {
        var m=bridge.Motion;
        if(m.ApronContact<=0 || _surface==null || _cloth.Count==0)
        { _left=_right=0;return; }
        var frame=root.worldToLocalMatrix;
        var centre=frame.MultiplyPoint3x4(hips.position);
        foreach(int i in _used)
        {
            if(_bones[i]==null)return;
            _pose[i]=frame*_bones[i].localToWorldMatrix*_bind[i];
        }
        Array.Clear(_cells,0,_cells.Length);
        for(int i=0;i<_cloth.Count;i++)
        {
            var a=_cloth[i];
            var local=a.Bind+a.Left*m.ApronLeft+a.Right*m.ApronRight+a.Hem*m.ApronHem+a.Fold*m.ApronFold;
            var point=_surface[i]=Skin(local,a.Skin);
            int slot=Bin(point-centre);
            if(slot<0)continue;
            _next[i]=_cells[slot];_cells[slot]=i+1;
        }
        _left=Gap(_hands[0],m.ApronContact,_left,centre);
        bridge.TouchCloth(false,root.TransformVector(Vector3.forward*_left));
        // During a sweep the right hand follows the brush, even as it crosses the apron.
        if(m.Crouch>0){_right=0;return;}
        _right=Gap(_hands[1],m.ApronContact,_right,centre);
        bridge.TouchCloth(true,root.TransformVector(Vector3.forward*_right));
    }
}
