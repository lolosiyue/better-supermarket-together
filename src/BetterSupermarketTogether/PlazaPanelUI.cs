using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using K=BetterSupermarketTogether.PlazaLayout.Kind;

namespace BetterSupermarketTogether;

internal static partial class SettingsPanelUI
{
    private sealed partial class FloorPanel
    {
        private PlazaLayout _plaza;
        private bool _future;

        private void OpenPlaza()
        {
            ClearChoice();
            try { _plaza=PlazaReader.Read(); }
            catch(Exception ex)
            {
                BetterSupermarketPlugin.Log.LogWarning("Plaza survey unavailable: "+ex.Message);
                _plaza=null;
            }
            if(_plaza==null)
                _status=T("未能讀取完整廣場，請在場景載入後重試。","Plaza layout unavailable. Retry after loading.");
            _future=false;
            Draw();
        }

        private void DrawPlaza()
        {
            bool en=ModText.English;
            Label(Root,T("廣場全圖","Plaza"),-397,290,180,36,21,true);
            Label(Root,T("拖曳移動，滾輪縮放。點選擴建格或大門查看詳情。","Drag to pan, scroll to zoom. Select a zone or gate."),-62,290,480,34,14);
            Button(Root,T("重新掃描","Refresh"),226,290,112,_blue,OpenPlaza);
            Button(Root,T("返回貨架","Shelves"),365,290,135,_blue,()=>{ _plaza=null; Refresh(); });
            var frame=NewRect(Root,"Plaza",new Vector2(674,538),new Vector2(-149,-3),new Color(.045f,.075f,.105f));
            var map=NewStretch(frame.transform,"Overview").AddComponent<PlazaGraphic>();
            map.Plan=_plaza;
            map.Preview=_future;
            map.raycastTarget=true;
            map.SetVerticesDirty();
            var names=_plaza.Zones.Concat(_plaza.Gates).Select(b=>{
                var t=NewText(frame.transform,"",12,Vector2.zero,new Vector2(40,19),TextAnchor.MiddleCenter);
                t.raycastTarget=false;
                t.text=b.Code;
                return (b,t);
            }).ToArray();
            const float mid=343;
            Button(Root,T("現有店面","Shop"),272,232,131,_teal,()=>map.View(14,5,15));
            Button(Root,T("全廣場","Fit plaza"),414,232,131,_blue,()=>map.View(10,23,5.8f));
            Button(Root,T("賣場擴建","Store"),272,193,131,_blue,()=>map.View(21,32,12));
            Button(Root,T("倉庫與部門","Back rooms"),414,193,131,_blue,()=>map.View(34,16.5f,7.4f));
            Button(Root,"−",236,154,55,_blue,()=>map.Zoom(.75f,Vector2.zero));
            Button(Root,"+",450,154,55,_blue,()=>map.Zoom(1.35f,Vector2.zero));
            var mode=AddButton(Root,"",new Vector2(mid,154),new Vector2(144,32),_gold,()=>{
                if(_floor!=this || _plaza==null) return;
                _future=!_future;
                map.Preview=_future;map.SetVerticesDirty();map.Changed?.Invoke();
            });
            var toggle=NewText(mode.transform,"",14,Vector2.zero,new Vector2(140,29),TextAnchor.MiddleCenter);
            toggle.raycastTarget=false;
            void Key(K kind,float x,float y,string name)
            {
                NewRect(Root,"Legend",new Vector2(13,13),new Vector2(x,y),PlazaGraphic.Tint(kind));
                Label(Root,name,x+68,y,112,23,13);
            }
            Key(K.Store,215,105,T("賣場擴建","Store"));
            Key(K.Warehouse,354,105,T("倉庫擴建","Storage"));
            Key(K.Department,215,76,T("部門","Department"));
            Key(K.Floor,354,76,T("原有地面","Floor"));
            Key(K.Wall,215,47,T("牆壁","Walls"));
            Key(K.Pillar,354,47,T("立柱","Pillars"));
            Key(K.Gate,215,18,T("顧客門","Entry doors"));
            Key(K.Passage,354,18,T("側門及內門","Other doors"));
            Label(Root,string.Join("    ",_plaza.Gates.Select(b=>b.Code+" "+PlazaLayout.GateMode(b.State,en))),mid,-23,282,35,14,true);
            var caption=NewText(Root,"",16,new Vector2(mid,-76),new Vector2(284,48),TextAnchor.MiddleCenter);
            var detail=NewText(Root,"",14,new Vector2(mid,-156),new Vector2(282,99),TextAnchor.MiddleCenter);
            var state=NewText(Root,"",14,new Vector2(mid,-237),new Vector2(282,57),TextAnchor.MiddleCenter);
            string Department(string code)=>code switch {
                "D01"=>T("訂單包裝","Order packaging"), "D02"=>T("生產部","Manufacturing"),
                "D03"=>T("生產部增設賣場","Manufactured retail"),
                "D04"=>T("生產部增設倉庫","Manufactured storage"),
                _=>code.StartsWith("W")?T("倉庫擴建","Storage"):T("賣場擴建","Store")
            };
            map.Changed=()=>{
                toggle.text=_future?T("回到現況","Actual layout"):T("全解鎖預覽","Preview all");
                state.text=_future?T("全解鎖預覽 · 不會購買擴建","All zones preview · no purchases"):
                    T("現況 · 深色格上方的短線表示尚未解鎖","Current · dark cells with a bar are locked");
                foreach(var (b,t) in names)
                {
                    var p=map.Point(b);
                    bool gate=b.Type==K.Gate;
                    if(gate) p.y+=b.Z<9?-12:12;
                    bool visible=Mathf.Abs(p.x)<316 && Mathf.Abs(p.y)<256 && (gate || b.Width*map.Scale>=30);
                    t.gameObject.SetActive(visible);
                    if(!visible) continue;
                    t.rectTransform.anchoredPosition=p;
                    t.color=gate?_light:b.Locked && !_future?Color.white:new Color(.06f,.12f,.16f);
                }
                var selected=map.Selected;
                if(selected==null)
                {
                    caption.text=T("未解鎖區域","Locked zones");
                    int Count(K k)=>_plaza.Zones.Count(b=>b.Type==k && b.Locked);
                    detail.text=T("賣場 ","Store ")+Count(K.Store)+" / 42\n"+T("倉庫 ","Storage ")+Count(K.Warehouse)+" / 11\n"+T("部門 ","Departments ")+Count(K.Department)+" / 4";
                }
                else
                {
                    caption.text=selected.Code+"   "+(selected.Expansion?Department(selected.Code):PlazaLayout.GateMode(selected.State,en));
                    detail.text="X "+selected.X.ToString("0.##")+"    Z "+selected.Z.ToString("0.##");
                    if(selected.Expansion)
                        detail.text+="\n"+selected.Width.ToString("0.0")+" × "+selected.Depth.ToString("0.0")+" m\n"+
                            (selected.Locked?T("尚未解鎖","Locked"):T("已開放","Unlocked"));
                }
            };
            map.Changed();
            Label(Root,T("上方 +Z，右方 +X。側門標示門洞位置，通行仍要看門禁與解鎖狀態。","Up +Z, right +X. Door markers show openings. Access depends on locks and upgrades."),0,-295,944,28,14);
        }
    }
}
