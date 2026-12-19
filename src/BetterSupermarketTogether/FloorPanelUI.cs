using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Slot = BetterSupermarketTogether.ShelfEdit.Slot;

namespace BetterSupermarketTogether;

internal static partial class SettingsPanelUI
{
    private static FloorPanel _floor;
    private static ShelfEdit _lastEdit;
    internal static void ResetFloor()
    {
        _lastEdit=null;
        _floor?.Close();
        _floor=null;
    }
    private static void ShowFloor(bool show)
    {
        _floor?.Close();
        _floor=null;
        if(!show) return;
        _floor=new FloorPanel();
        _floor.Refresh();
    }

    private sealed partial class FloorPanel
    {
        private readonly GameObject _page=NewStretch(_panel.transform,"FloorPlan");
        private readonly Color _blue=new Color(.16f,.29f,.42f), _teal=new Color(.06f,.43f,.39f),
            _gold=new Color(.55f,.34f,.12f), _light=new Color(.56f,.95f,.83f);
        private readonly CompanionWorkWorld _world=Companion?.WorkWorld ?? new CompanionWorkWorld();
        private List<Slot> _slots;
        private Slot _selected;
        private ShelfEdit _preview;
        private bool _undo,_pair,_showAfter;
        private int _row=-1,_offset;
        private Vector2 _center;
        private float _scale,_height;
        private string _status="";
        private NavMeshTriangulation _mesh;
        private Transform Root => _page.transform;
        private static string T(string zh,string en) => ModText.English?en:zh;
        private static string Name(int id) => id<0 ? T("無標籤","Unlabelled") : CompanionWorkWorld.ProductName(id);
        internal void Close()
        {
            if(_page==null) return;
            _page.SetActive(false);
            UnityEngine.Object.Destroy(_page);
        }
        private void Label(Transform parent,string text,float x,float y,float w,float h=27,int size=15,bool highlight=false)
        {
            var t=NewText(parent,"",size,new Vector2(x,y),new Vector2(w,h),TextAnchor.MiddleCenter);
            t.supportRichText=false;
            t.text=text;
            t.raycastTarget=false;
            if(highlight) t.color=_light;
        }
        private void Button(Transform parent,string label,float x,float y,float w,Color color,Action click,float h=32)
        {
            var b=AddButton(parent,"",new Vector2(x,y),new Vector2(w,h),color,()=>{
                if(_floor==this && _page!=null && _page.activeInHierarchy) click();
            });
            Label(b.transform,label,0,0,w-3,h-1,14);
        }
        private void ClearChoice()
        {
            _preview=null; _showAfter=false; _undo=false; _pair=false; _row=-1; _offset=0; _status="";
        }
        internal void Refresh(string message="")
        {
            string last=_selected?.Rack.Id;
            ClearChoice();
            _status=message;
            _slots=ShelfEdit.Scan(_world);
            _selected=_slots.FirstOrDefault(s=>s.Rack.Id==last) ?? _slots.FirstOrDefault();
            _mesh=NavMesh.CalculateTriangulation();
            Fit();
            Draw();
        }
        private void Fit()
        {
            var points=_slots.Select(s=>s.Position).ToList();
            var npc=NPC_Manager.Instance;
            foreach(var obj in new[]{npc?.checkoutOBJ,npc?.selfCheckoutOBJ,npc?.storageOBJ,npc?.manufacturingShelvesOBJ})
                if(obj!=null) foreach(Transform t in obj.transform)
                    if(t.gameObject.activeInHierarchy) points.Add(t.position);
            if(points.Count==0) points.Add(Vector3.zero);
            _height=points[0].y;
            float x0=points.Min(p=>p.x),x1=points.Max(p=>p.x),z0=points.Min(p=>p.z),z1=points.Max(p=>p.z);
            _center=new Vector2((x0+x1)/2,(z0+z1)/2);
            _scale=Mathf.Min(600/(x1-x0+4),420/(z1-z0+4));
        }
        private void Focus(Slot s)
        {
            _center=new Vector2(s.Position.x,s.Position.z);
            _height=s.Position.y;
            _scale=Mathf.Max(_scale,48);
        }
        private void Select(Slot s)
        {
            if(_preview!=null) return;
            if(_pair)
            {
                if(!ShelfEdit.SameModel(_selected,s))
                {
                    _status=T("請選另一座同款、同尺寸且可用的貨架","Select another free shelf of the same model and size");
                    Draw();return;
                }
                Preview(new ShelfEdit(_selected,s));
                return;
            }
            ClearChoice();
            _selected=s;
            Draw();
        }
        private void Preview(ShelfEdit edit,bool undo=false)
        {
            ClearChoice();
            _preview=edit;
            _undo=undo;
            if(edit.B!=null)
            {
                _showAfter=true;
                var delta=edit.B.Position-edit.A.Position;
                var mid=(edit.A.Position+edit.B.Position)*.5f;
                _center=new Vector2(mid.x,mid.z);
                _scale=Mathf.Min(65,Mathf.Min(555/(Mathf.Abs(delta.x)+2),375/(Mathf.Abs(delta.z)+2)));
            }
            _selected=_slots.FirstOrDefault(s=>s.Shelf==edit.A.Shelf) ?? _selected;
            Draw();
        }
        private void Confirm()
        {
            if(_preview==null) return;
            var result=_preview.Execute(_undo);
            if(result==ShelfLayout.Result.Applied)
            {
                _lastEdit=_undo?null:_preview;
                Refresh(_undo?T("已撤銷","Undone"):T("已套用，可撤銷上一步","Applied. Undo available."));
            }
            else if(result==ShelfLayout.Result.CheckStore)
            {
                _lastEdit=null;
                Refresh(T("操作未完成，請檢查受影響的貨架及標籤","Incomplete operation. Check affected racks and labels."));
            }
            else Refresh(result==ShelfLayout.Result.Restored?T("執行失敗，已復原","Failed and restored"):
                T("未執行。請確認尚未開店、無顧客、貨架未被使用，重新掃描後再試。","No change. Check store hours, customers, rack availability and refresh."));
        }

        internal void GroupRows()
        {
            _slots=ShelfEdit.Scan(_world);
            _selected=_slots.FirstOrDefault(s=>s.Shelf==_selected?.Shelf)??_slots.FirstOrDefault();
            var edit=new ShelfEdit(_slots);
            if(edit.Group.Rows>0){Preview(edit);return;}
            _status=(edit.Group.MixedAfter==0?T("可用架已分好類。","Eligible racks are grouped."):
                T("同類已盡量排在一起。餘下混架需要更多相容空列。","Remaining mixed racks need compatible space."))+
                T(" 略過 "," Skipped ")+edit.Group.Skipped+T(" 座忙碌或不相容的架子。"," busy or incompatible racks.");
            Draw();
        }

        private void Suggest()
        {
            var pair=ShelfLayout.Suggest(_slots.Select(s=>s.Rack).ToList());
            if(pair.first!=null)
            {
                var a=_slots.First(s=>s.Rack==pair.first);
                var b=_slots.First(s=>s.Rack==pair.second);
                if(ShelfEdit.SameModel(a,b)) { Preview(new ShelfEdit(a,b)); return; }
            }
            _status=T("目前沒有能讓同區商品更集中的同款換位。","No matching swap improves clustering.");
            Draw();
        }

        private void Draw()
        {
            foreach(Transform t in Root)
            {
                t.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(t.gameObject);
            }
            if(_plaza!=null) { DrawPlaza(); return; }
            Label(Root,T("賣場地形圖","Floor plan"),-390,289,178,35,21,true);
            Label(Root,ShelfEdit.Closed()?T("未營業 · 可預覽及確認","Closed · review and apply"):
                T("營業中或仍有顧客 · 僅預覽","Open or customers present · preview only"),-163,289,262);
            if(PlazaReader.Available && _preview==null)
                Button(Root,T("廣場全圖","Plaza"),52,289,124,_teal,OpenPlaza);
            Button(Root,T("重新掃描","Refresh"),190,289,115,_blue,()=>Refresh());
            Button(Root,T("返回分區","Departments"),344,289,154,_blue,()=>ShowPage(5));
            if(_preview?.Group!=null){DrawGroupPreview();return;}
            DrawMap();
            if(_preview!=null) DrawPreview();
            else if(_selected!=null) DrawShelf();
            else Label(Root,T("未找到一般銷售架","No ordinary sales racks"),330,50,300);
            Label(Root,_status,-8,-285,960,40,15,true);
        }

        private void DrawMap()
        {
            var size=new Vector2(640,462);
            var frame=NewRect(Root,"Map",size,new Vector2(-163,19),new Color(.045f,.075f,.105f));
            frame.AddComponent<RectMask2D>();
            var map=NewStretch(frame.transform,"Walkable").AddComponent<FloorMapGraphic>();
            map.raycastTarget=false;
            map.Mesh=_mesh; map.Center=_center; map.Scale=_scale; map.Height=_height;
            map.color=new Color(.20f,.31f,.34f);
            map.SetVerticesDirty();
            var npc=NPC_Manager.Instance;
            void Pins(GameObject group,string key,Color tint)
            {
                if(group==null) return;
                foreach(Transform t in group.transform)
                {
                    var p=map.Project(t.position);
                    if(!t.gameObject.activeInHierarchy || Mathf.Abs(p.x)>315 || Mathf.Abs(p.y)>226) continue;
                    var pin=NewRect(frame.transform,"Pin",new Vector2(19,19),p,tint);
                    Label(pin.transform,key,0,0,18,18,12);
                }
            }
            Pins(npc?.storageOBJ,"W",new Color(.35f,.31f,.45f));
            Pins(npc?.checkoutOBJ,"$",_gold);
            Pins(npc?.selfCheckoutOBJ,"$",_gold);
            Pins(npc?.manufacturingShelvesOBJ,"P",_teal);
            foreach(var slot in _slots.OrderBy(s=>s==_selected))
            {
                Vector3 point=slot.Position;
                if(_showAfter && _preview?.B!=null)
                {
                    if(slot.Shelf==_preview.A.Shelf) point=_undo?_preview.A.Position:_preview.B.Position;
                    if(slot.Shelf==_preview.B.Shelf) point=_undo?_preview.B.Position:_preview.A.Position;
                }
                var p=map.Project(point);
                if(Mathf.Abs(p.x)>317 || Mathf.Abs(p.y)>228) continue;
                bool chosen=_preview!=null ? slot.Shelf==_preview.A.Shelf || slot.Shelf==_preview.B?.Shelf : slot==_selected;
                var color=chosen?_gold:_pair && ShelfEdit.SameModel(_selected,slot)?_teal:_blue;
                float w=Mathf.Clamp(_scale*1.5f,27,50);
                Button(frame.transform,slot.Rack.Id,p.x,p.y,w,color,()=>Select(slot),Mathf.Min(27,w*.74f));
            }
            Label(Root,T("淺色為可行走區域   S 銷售架   W 倉儲   $ 結帳   P 自製架","Light = navigation area   S retail   W storage   $ till   P crafted"),-265,-241,449,26,13);
            Button(Root,"−",-23,-241,36,_blue,()=>{ _scale=Mathf.Max(2,_scale/1.55f);Draw(); });
            Button(Root,"+",20,-241,36,_blue,()=>{ if(_selected!=null && _preview==null) _center=new Vector2(_selected.Position.x,_selected.Position.z); _scale=Mathf.Min(120,_scale*1.55f);Draw(); });
            Button(Root,T("全圖","Fit"),100,-241,95,_blue,()=>{ Fit(); Draw(); });
        }

        private void DrawGroupPreview()
        {
            var plan=_preview.Group;
            int from=_undo?plan.MixedAfter:plan.MixedBefore,to=_undo?plan.MixedBefore:plan.MixedAfter;
            Label(Root,_undo?T("撤銷逐列分類","Undo grouping"):T("同類商品集中 · 保持架體原位","Group by department · keep fixtures in place"),-212,232,556,38,20,true);
            Label(Root,T("混架 ","Mixed ")+from+" → "+to+T(" 座    調整 ","    Change ")+plan.Rows+
                T(" 列    略過 "," rows    Skipped ")+plan.Skipped+T(" 座"," racks"),262,232,431,38,17,true);
            Label(Root,T("架號 · 列","Rack · row"),-418,186,120);
            Label(Root,T("現在","Current"),-190,186,333);
            Label(Root,T("確認後","Proposed"),246,186,417);
            var rows=plan.Changes.SelectMany(c=>c.ChangedPairs.Select(p=>(change:c,pair:p))).ToList();
            string Describe(int[] a,int p)
            {
                int id=a[p];
                if(id<0)return T("空列","Vacant");
                return MarketCatalog.Find(id.ToString()).Zone.Code+"   "+Name(id)+"  #"+id+"  ×"+a[p+1];
            }
            for(int k=_offset;k<Math.Min(rows.Count,_offset+8);k++)
            {
                var c=rows[k].change;int p=rows[k].pair;
                float y=147-36*(k-_offset);
                if(k%2==0)NewRect(Root,"Stripe",new Vector2(952,34),new Vector2(0,y),new Color(1,1,1,.055f));
                Label(Root,c.Rack.Id+"."+(p/2+1),-418,y,127,32,15,true);
                Label(Root,Describe(_undo?c.After:c.Rack.Pairs,p),-190,y,338,34,14);
                Label(Root,"→",18,y,42);
                Label(Root,Describe(_undo?c.Rack.Pairs:c.After,p),246,y,416,34,14,true);
            }
            Pager(rows.Count,-148);
            Label(Root,T("全部頁面一起套用，商品連同標籤、件數逐列移動。","All pages apply together. Each row retains its label and quantity."),-176,-148,624,32,15);
            Label(Root,to>0?T("可用空間有限，仍有混架。同類商品會排在相鄰列。","Some racks stay mixed. Departments use adjacent rows."):
                T("已排除占用中、損壞及不相容的架子。未改動倉庫和自製品。","Busy, damaged, incompatible, warehouse and crafted racks are excluded."),0,-188,959,32,15,true);
            if(ShelfEdit.Closed())Button(Root,_undo?T("確認全部撤銷","Confirm undo"):T("確認逐列整理","Apply all rows"),-150,-243,245,_teal,Confirm,40);
            else Label(Root,T("閉店及顧客離場後才可確認","Close and wait for customers to leave"),-161,-243,301,42,15,true);
            Button(Root,T("取消","Cancel"),157,-243,215,_blue,()=>{ClearChoice();Fit();Draw();},40);
        }

        private void DrawPreview()
        {
            var e=_preview;
            Label(Root,(_undo?T("撤銷預覽","Undo preview"):T("確認前預覽","Review change")),330,222,300,38,20,true);
            if(e.B!=null)
            {
                Label(Root,e.A.Rack.Id+"  ⇄  "+e.B.Rack.Id,330,160,280,46,22);
                string Describe(Slot s) => s.Rack.Id+"  "+CompanionWorkWorld.ShelfZones(s.Shelf).Trim(' ','/');
                Label(Root,Describe(e.A),330,107,288,46);
                Label(Root,Describe(e.B),330,55,288,46);
                Label(Root,T("連同貨物與標籤交換位置及朝向","Exchange positions and rotations with all goods and labels"),330,0,292,49);
                Button(Root,T("換位前","Before"),257,-51,132,_showAfter?_blue:_teal,()=>{_showAfter=false;Draw();});
                Button(Root,T("換位後","After"),404,-51,132,_showAfter?_teal:_blue,()=>{_showAfter=true;Draw();});
            }
            else
            {
                Label(Root,e.A.Rack.Id+"  /  "+T("第 "+(e.Row+1)+" 列","Row "+(e.Row+1)),330,151,280,40,20);
                Label(Root,Name(_undo?e.After:e.Before)+"  →  "+Name(_undo?e.Before:e.After),330,83,292,88,18,true);
                Label(Root,T("只改這一列的標籤，數量維持零","This row only. Quantity stays at zero."),330,-16,285,58);
            }
            if(ShelfEdit.Closed())
                Button(Root,_undo?T("確認撤銷","Confirm undo"):T("確認執行","Confirm"),330,-114,272,_teal,Confirm,43);
            else Label(Root,T("等顧客離店後再確認","Wait until the shop is closed and empty"),330,-114,278,45);
            Button(Root,T("取消","Cancel"),330,-174,272,_blue,()=>{ ClearChoice();Fit();Draw(); },38);
        }

        private void DrawShelf()
        {
            var s=_selected;
            var a=s.Rack.Pairs;
            void Step(int delta)
            {
                var target=_slots[(_slots.IndexOf(s)+delta+_slots.Count)%_slots.Count];
                ClearChoice(); _selected=target; Focus(target); Draw();
            }
            Button(Root,"‹",202,229,44,_blue,()=>Step(-1));
            Button(Root,s.Rack.Id+"   "+MarketCatalog.Fixture(s.Rack.Type,false,ModText.English),330,229,196,_teal,()=>{Focus(s);Draw();});
            Button(Root,"›",458,229,44,_blue,()=>Step(1));
            if(_pair)
            {
                Label(Root,T("點選圖上綠色的同款架子","Select a matching green rack"),330,163,299,50,16,true);
                Button(Root,T("取消選擇","Cancel selection"),330,95,250,_blue,()=>{ ClearChoice(); Draw(); });
                return;
            }
            if(_row>=0) { DrawProducts(); return; }
            string zone=CompanionWorkWorld.ShelfZones(s.Shelf).Trim(' ','/');
            Label(Root,zone==""?T("尚未分區","No department"):zone,330,190,300,31,14,true);
            for(int i=_offset;i<Math.Min(a.Length/2,_offset+8);i++)
            {
                int row=i,id=a[2*i],count=a[2*i+1];
                float y=154-(i-_offset)*31;
                string title=(row+1)+"   "+Name(id)+"   × "+count;
                if(count==0 && id>=-1)
                    Button(Root,title+"   "+T("改標","Edit"),330,y,293,_blue,()=>{_row=row;_offset=0;_status="";Draw();},28);
                else Label(Root,title,330,y,293);
            }
            Pager(a.Length/2,-101);
            Button(Root,T("手動整架換位","Swap fixtures"),254,-191,143,_blue,()=>{_pair=true;_status="";Draw();});
            Button(Root,T("建議整架換位","Suggest swap"),407,-191,145,_blue,Suggest);
            Button(Root,T("自動整理混架 · 逐列分類","Group product rows"),330,-148,292,_teal,GroupRows,36);
            if(_lastEdit!=null) Button(Root,T("撤銷上一步","Undo last change"),330,-234,292,_gold,()=>Preview(_lastEdit,true));
            else Label(Root,T("只有空列可以單獨改標","Only vacant rows can be relabelled"),330,-234,290,28,14);
        }

        private void Pager(int count,float y)
        {
            if(count<=8) return;
            if(_offset>0) Button(Root,"‹",225,y,58,_blue,()=>{ _offset-=8;Draw(); },27);
            Label(Root,(_offset/8+1)+" / "+((count+7)/8),330,y,126);
            if(_offset+8<count) Button(Root,"›",435,y,58,_blue,()=>{ _offset+=8;Draw(); },27);
        }

        private void DrawProducts()
        {
            var s=_selected;
            int old=s.Rack.Pairs[2*_row];
            Label(Root,(_row+1)+"   "+Name(old),330,190,295,32,16,true);
            string key=s.Rack.Id+"."+(_row+1);
            var plan=_world.ReadMarket();
            var options=plan.Items.Where(i=>!i.Crafted && i.Unlocked==true && i.Key!=old.ToString() &&
                ShelfEdit.Fits(s.Shelf,int.Parse(i.Key))).OrderByDescending(i=>i.Suggestion==key)
                .ThenByDescending(i=>i.Missing).ToList();
            for(int i=_offset;i<Math.Min(options.Count,_offset+8);i++)
            {
                var item=options[i];
                bool pick=item.Suggestion==key;
                string title=(pick?T("建議 ","Try "):"")+item.Zone.Code+"   "+item.Name+"  #"+item.Key;
                Button(Root,title,330,154-(i-_offset)*31,293,pick?_teal:_blue,()=>Preview(new ShelfEdit(s,_row,int.Parse(item.Key))),28);
            }
            if(options.Count==0) Label(Root,T("沒有其他相容的已解鎖商品","No other compatible unlocked items"),330,75,290,45);
            Pager(options.Count,-101);
            if(old>=0) Button(Root,T("移除這列標籤","Remove label"),330,-149,282,_gold,()=>Preview(new ShelfEdit(s,_row,-1)));
            Button(Root,T("返回貨架","Back to shelf"),330,-202,282,_blue,()=>{ ClearChoice();Draw(); });
        }
    }
}
