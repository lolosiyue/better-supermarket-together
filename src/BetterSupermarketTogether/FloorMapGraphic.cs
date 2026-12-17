using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

// Project the actual navigation mesh at the shelf floor. Dark gaps are not a
// wall survey: obstacles, areas without a bake and the outside can all be gaps.
internal sealed class FloorMapGraphic : MaskableGraphic
{
    internal NavMeshTriangulation Mesh;
    internal Vector2 Center;
    internal float Scale, Height;

    internal Vector2 Project(Vector3 v) => (new Vector2(v.x,v.z)-Center)*Scale;
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(Mesh.indices==null || Scale<=0) return;
        var rect=rectTransform.rect;
        var tint=(Color32)color;
        for(int i=0;i+2<Mesh.indices.Length;i+=3)
        {
            Vector3 a=Mesh.vertices[Mesh.indices[i]],b=Mesh.vertices[Mesh.indices[i+1]],c=Mesh.vertices[Mesh.indices[i+2]];
            if(Mathf.Abs((a.y+b.y+c.y)/3-Height)>1.25f) continue;
            var p=Project(a); var q=Project(b); var r=Project(c);
            if(Mathf.Max(p.x,Mathf.Max(q.x,r.x))<rect.xMin || Mathf.Min(p.x,Mathf.Min(q.x,r.x))>rect.xMax ||
                Mathf.Max(p.y,Mathf.Max(q.y,r.y))<rect.yMin || Mathf.Min(p.y,Mathf.Min(q.y,r.y))>rect.yMax) continue;
            int n=vh.currentVertCount;
            if(n>=64000) break;
            vh.AddVert(p,tint,Vector2.zero);
            vh.AddVert(q,tint,Vector2.zero);
            vh.AddVert(r,tint,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2);
        }
    }
}
