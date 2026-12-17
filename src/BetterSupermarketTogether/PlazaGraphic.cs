using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using K=BetterSupermarketTogether.PlazaLayout.Kind;

namespace BetterSupermarketTogether;

internal sealed class PlazaGraphic : MaskableGraphic, IDragHandler, IScrollHandler, IPointerClickHandler
{
    internal PlazaLayout Plan;
    internal PlazaLayout.Block Selected;
    internal bool Preview;
    internal Action Changed;
    internal Vector2 Center=new Vector2(10,23);
    internal float Scale=5.8f;
    internal Vector2 Point(PlazaLayout.Block b)=> (new Vector2(b.X,b.Z)-Center)*Scale;

    internal void View(float x,float z,float scale)
    {
        Center=new Vector2(Mathf.Clamp(x,-32,52),Mathf.Clamp(z,-20,66));
        Scale=Mathf.Clamp(scale,5.4f,40);
        SetVerticesDirty();
        Changed?.Invoke();
    }
    internal void Zoom(float factor,Vector2 local)
    {
        float next=Mathf.Clamp(Scale*factor,5.4f,40);
        var c=Center+local*(1/Scale-1/next);
        View(c.x,c.y,next);
    }
    private Vector2 Local(PointerEventData e,Vector2 p)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,p,e.pressEventCamera,out var hit);
        return hit;
    }
    public void OnDrag(PointerEventData e)
    {
        e.eligibleForClick=false;
        Vector2 d=(Local(e,e.position)-Local(e,e.position-e.delta))/Scale;
        View(Center.x-d.x,Center.y-d.y,Scale);
    }
    public void OnScroll(PointerEventData e)=>Zoom(e.scrollDelta.y>0?1.25f:.8f,Local(e,e.position));
    public void OnPointerClick(PointerEventData e)
    {
        if(Plan==null) return;
        var v=Local(e,e.position)/Scale+Center;
        Selected=Plan.Hit(v.x,v.y);
        SetVerticesDirty();
        Changed?.Invoke();
    }

    internal static Color32 Tint(K kind) => kind switch {
        K.Exterior=>new Color32(52,69,75,255),
        K.Floor=>new Color32(43,122,110,255),
        K.Store=>new Color32(78,142,191,255),
        K.Warehouse=>new Color32(210,151,72,255),
        K.Department=>new Color32(149,114,192,255),
        K.Pillar=>new Color32(23,36,44,255),
        K.Wall=>new Color32(218,232,236,255),
        K.Gate=>new Color32(255,113,53,255),
        K.Passage=>new Color32(53,236,249,255),
        K.Till=>new Color32(255,204,67,255),
        K.Stock=>new Color32(255,228,185,255),
        _=>new Color32(197,255,225,255)
    };

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(Plan==null) return;
        Rect r=rectTransform.rect;
        void Quad(float x,float y,float w,float h,Color32 col)
        {
            int n=vh.currentVertCount;
            if(n>=64000) return;
            float left=Mathf.Max(r.xMin,x-w/2),right=Mathf.Min(r.xMax,x+w/2);
            float bottom=Mathf.Max(r.yMin,y-h/2),top=Mathf.Min(r.yMax,y+h/2);
            if(right<=left || top<=bottom) return;
            vh.AddVert(new Vector3(left,bottom),col,Vector2.zero);
            vh.AddVert(new Vector3(left,top),col,Vector2.zero);
            vh.AddVert(new Vector3(right,top),col,Vector2.zero);
            vh.AddVert(new Vector3(right,bottom),col,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n+2,n+3,n);
        }
        foreach(var b in Plan.Blocks)
        {
            var p=Point(b);
            var col=Tint(b.Type);
            if(b.Expansion)
            {
                float w=b.Width*Scale,h=b.Depth*Scale;
                Quad(p.x,p.y,w,h,b==Selected?new Color32(255,246,158,255):new Color32(38,56,70,255));
                if(!Preview && b.Locked) col=Color.Lerp(col,new Color(.04f,.085f,.13f),.52f);
                float pad=b==Selected?5:1;
                Quad(p.x,p.y,w-pad,h-pad,col);
                if(!Preview && b.Locked) Quad(p.x,p.y+h/2-3,Mathf.Min(15,w-5),2,Tint(b.Type));
                continue;
            }
            bool floor=b.Type==K.Floor || b.Type==K.Exterior;
            float min=floor?0:b.Type==K.Passage || b.Type==K.Gate?4:b.Type==K.Wall?2:3;
            if(b.Type==K.Gate && b.State==3) col=new Color32(195,67,75,255);
            Quad(p.x,p.y,Mathf.Max(min,b.Width*Scale),Mathf.Max(min,b.Depth*Scale),col);
        }
    }
}
