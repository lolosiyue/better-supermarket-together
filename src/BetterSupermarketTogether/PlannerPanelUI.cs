using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

internal static partial class SettingsPanelUI
{
    private static PlannerPanel _plannerPanel;
    internal static void ClosePlanner()
    {
        _plannerPanel?.Close();
        _plannerPanel=null;
    }
    private static void ShowPlanner(bool open)
    {
        ClosePlanner();
        if(!open || Companion==null)return;
        _plannerPanel=new PlannerPanel();
        _plannerPanel.Scan();
    }

    private sealed class PlannerPanel
    {
        private readonly GameObject _page=NewStretch(_panel.transform,"Merchandising");
        private readonly Color _teal=new Color(.075f,.41f,.37f),_blue=new Color(.16f,.26f,.35f),
            _gold=new Color(.53f,.32f,.13f);
        private readonly bool _en=ModText.English;
        private PlannerSurvey _scan;
        private int _tab,_index;
        private string _status="";
        private PlannerSurvey.Proposal _pending;
        private bool _delegate;
        private const int Size=8;
        private string T(string zh,string en)=>_en?en:zh;
        internal void Close()
        {
            if(_page==null)return;
            _page.SetActive(false);UnityEngine.Object.Destroy(_page);
        }
        internal void Scan(string status="")
        {
            _pending=null; _status=status;
            _scan=new PlannerSurvey(Companion.WorkWorld);
            Draw();
        }
        private void Label(string value,float x,float y,float width,int font=15,float h=29,bool accent=false)
        {
            var t=NewText(_page.transform,"",font,new Vector2(x,y),new Vector2(width,h),TextAnchor.MiddleLeft);
            t.supportRichText=false;t.raycastTarget=false;t.text=value;
            if(accent)t.color=new Color(.53f,.95f,.84f);
        }
        private void Button(string label,float x,float y,float width,Color tint,Action call)
        {
            var b=AddButton(_page.transform,"",new Vector2(x,y),new Vector2(width,31),tint,()=>{
                if(_plannerPanel==this && _page!=null && _page.activeInHierarchy && Companion!=null)call();
            });
            var t=NewText(b.transform,"",14,Vector2.zero,new Vector2(width-5,30),TextAnchor.MiddleCenter);
            t.supportRichText=false;t.text=label;
        }
        private void Draw()
        {
            foreach(Transform obj in _page.transform){obj.gameObject.SetActive(false);UnityEngine.Object.Destroy(obj.gameObject);}
            Label(Companion.SpeakerName+"  /  "+T("賣場規劃師","Store planner"),-312,290,333,19,34,true);
            Button(T("重新掃描","Refresh"),65,290,125,_blue,()=>Scan());
            Button(T("整理混架","Group rows"),-70,290,125,_teal,()=>{ShowPage(6);_floor?.GroupRows();});
            Button(T("地形圖","Floor plan"),205,290,125,_blue,()=>ShowPage(6));
            Button(T("返回分區","Departments"),353,290,142,_blue,()=>ShowPage(5));
            if(_pending!=null)
            {
                Label(T("派工前確認","Review assignment"),0,185,735,23,42,true);
                Label(_pending.Title,0,117,735,20,40);
                Label(_pending.Detail,0,56,735,18,50);
                Label(_delegate?T("交給一名空閒休息員工，無人可接時不派工。","Use one idle resting employee if available."):
                    Companion.SpeakerName+T(" 執行這一項，完成或停止後安全交接。"," will handle this task and hand back safely."),0,-20,735,17,50);
                Label(T("不購買、不改標籤、不搬動架體。","No purchases, label edits or fixture moves."),0,-80,735);
                Button(T("確認派工","Confirm"),-120,-170,196,_teal,()=>{
                    var p=_pending;if(p==null)return;
                    _pending=null;
                    string result=Companion.ConfirmPlanner(_scan,p,_delegate);
                    Scan(result);
                });
                Button(T("取消","Cancel"),120,-170,196,_blue,()=>{_pending=null;Draw();});
                return;
            }
            string[] labels=_en?new[]{"Suggestions","Tasks","Warehouse","Planned racks","Orders","Production","Product plan"}:
                new[]{"調整建議","可派工作","現有倉庫","倉庫藍圖","網購訂單","生產需求","商品位置"};
            for(int i=0;i<labels.Length;i++)
            {
                int n=i;
                Button(labels[i],-414+i*138,242,130,i==_tab?_teal:_blue,()=>{_tab=n;_index=0;_status="";Draw();});
            }
            var stores=_scan.Storage;
            string orders=_scan.Has(0)?_scan.Demand.OpenOrders.ToString():T("未解鎖","locked");
            string production=_scan.Has(1)?_scan.Demand.Jobs.ToString():T("未解鎖","locked");
            Label(T("一般架／自製架 ","Ordinary / crafted ")+stores.Count(a=>!a.Made)+" / "+stores.Count(a=>a.Made)+
                T("    有標籤／無標籤 ","    Labelled / flexible ")+stores.Count(a=>a.Fixed)+" / "+stores.Count(a=>!a.Fixed)+
                T("    空白格 ","    Free ")+stores.Sum(a=>a.Slots-a.Used-a.Reserved)+
                T("    訂單 ","    Orders ")+orders+T("    生產待料 ","    Recipes ")+production,0,200,950,15,31,true);
            var rows=new List<Action<float>>();
            void Info(string left,string right)=>rows.Add(y=>{Label(left,-320,y,310);Label(right,159,y,629);});
            void Offer(PlannerSurvey.Proposal p)
            {
                rows.Add(y=>{
                    Label(p.Title,-354,y,242,15,36,true);
                    Label(p.Detail,p.Work?-28:124,y,p.Work?403:705,14,36);
                    if(!p.Work)return;
                    Button(T("請她執行","Assign her"),255,y,138,_teal,()=>{_pending=p;_delegate=false;Draw();});
                    if(p.Kind=="restock")Button(T("派給同事","Delegate"),409,y,137,_blue,()=>{_pending=p;_delegate=true;Draw();});
                });
            }
            string hint=T("先查看建議，確認後才派一項工作。搬貨要先有同商品的目標標籤。","Confirm one action at a time. Transfers require matching destination labels.");
            if(_tab==2)
            {
                hint=T("在用／保留／空白。保留格已有標籤；MC 是自製品倉，斜線後為配方。","Used / reserved / free. MC is crafted storage. Slash suffix is the variant.");
                foreach(var a in stores)
                {
                    string title=a.Code+"  "+(a.Fixed?T("有標籤","Labelled"):T("無標籤","Flexible"))+
                        "  "+a.Used+" / "+a.Reserved+" / "+(a.Slots-a.Used-a.Reserved)+"   ("+a.X.ToString("0.0")+", "+a.Z.ToString("0.0")+")";
                    if(a.Contents.Count==0)Info(title,T("尚未放貨","No items"));
                    for(int i=0;i<a.Contents.Count;i+=3) Info(title,string.Join("    ",a.Contents.Skip(i).Take(3)));
                }
            }
            else if(_tab==3)
            {
                hint=T("座標為架中心，箭頭為取貨面。0.55 米內比對現有架型，朝向與格內商品另查。","Match by centre within 0.55 m and type. Check pickup side and stock separately.");
                if(_scan.Plaza)
                    foreach(var a in PlannerMap.Racks.OrderBy(a=>!PlannerMap.Open(a,_scan.Spaces,_scan.Addons)).ThenBy(a=>a.Stage))
                    {
                        string where=a.Code+" · "+(a.Area=="原倉"?T("原倉","Base"):a.Area)+"  "+(a.Fixed?T("有標","Fixed"):T("無標","Flex"))+
                            " ("+a.X.ToString("0.0")+", "+a.Z.ToString("0.0")+") "+(a.Face=="N"?"↑":"↓");
                        string contents=string.Join(" ",a.Products.Select(k=>"#"+k));
                        if(contents=="")contents=a.Code[0]=='Z'?T("急單與反覆缺貨商品","Rush orders and frequent shortages"):
                            a.Code[0]=='I'?T("當批配料","Current ingredients"):a.Crafted?T("配方變體及半箱","Variants and partials"):T("周轉、退箱與溢出","Receiving, returns, overflow");
                        Info(where,_scan.SpotStatus(a)+"  "+contents);
                    }
                else Info(T("其他地圖","Other layout"),T("此座標藍圖只適用於 Plaza。","Coordinates are specific to Plaza."));
            }
            else if(_tab==6)
            {
                hint=T("依 A–T 分區排序。建議倉位用架號.格數表示；WH / MC 為實際倉位。","A–T by zone. Planned rack.slot and actual WH / MC locations are distinct.");
                foreach(var i in _scan.Plan.Items)
                {
                    string area=PlannerSurvey.Zone(i);
                    string title=area+"  #"+i.Key+"  "+i.Name+(i.Unlocked==true?"":T("（未開放）"," (locked)"));
                    string pos=_scan.Plaza && PlannerMap.Areas.TryGetValue(area,out var a)?PlannerSurvey.Center(a):"";
                    string target=_scan.Plaza?PlannerSurvey.Home(i.Key):"—";
                    string actual=_scan.Locations.TryGetValue(i.Key,out var loc)?string.Join(", ",loc.Take(3)):"—";
                    Info(title,i.Section.Title(_en)+" "+pos+T("   建議倉 ","   Plan ")+target+T("   現有 ","   Actual ")+actual);
                }
            }
            else if(_tab==4 || _tab==5)
            {
                bool order=_tab==4;
                var demand=order?_scan.Demand.Orders:_scan.Demand.Production;
                hint=T("缺口只比較倉庫庫存。數字供派工避讓，沒有扣貨或替原版鎖單。","Gaps use warehouse stock only. Estimates do not debit inventory or lock native jobs.");
                if(!_scan.Has(order?0:1))
                    Info(T("未解鎖","Locked"),order?T("預留 W06，Z01–06 靠近包裝門。","Leave W06 by packing for Z01–06."):
                        T("預留 W02 原料及耗材，D04 放成品。","Leave W02 for ingredients and D04 for finished goods."));
                foreach(var p in _scan.Ideas.Where(p=>p.Kind==(order?"orders":"production") || p.Priority==0 ||
                    p.Key!=null && int.TryParse(p.Key,out int id) && demand.ContainsKey(id) && (p.Priority==1 || p.Priority==6)))Offer(p);
            }
            else foreach(var p in _scan.Ideas.Where(p=>_tab==0 || p.Work))Offer(p);
            if(rows.Count==0)Info(T("目前沒有符合項目","Nothing to show"),T("有新需求或庫存變化後再掃描。","Refresh after demand or stock changes."));
            int pages=(rows.Count+Size-1)/Size;
            _index=Math.Max(0,Math.Min(_index,pages-1));
            for(int i=0;i<Size && _index*Size+i<rows.Count;i++)
            {
                float y=157-i*43;
                if(i%2==0)NewRect(_page.transform,"Stripe",new Vector2(962,39),new Vector2(0,y),new Color(1,1,1,.045f));
                rows[_index*Size+i](y);
            }
            Label(hint,0,-188,951,14);
            if(_index>0)Button(T("上一頁","Previous"),-185,-229,126,_blue,()=>{_index--;Draw();});
            Label((_index+1)+" / "+pages+"   ·   "+rows.Count,0,-229,135);
            if(_index+1<pages)Button(T("下一頁","Next"),150,-229,126,_blue,()=>{_index++;Draw();});
            if(_index+5<pages)Button("+5",275,-229,80,_blue,()=>{_index+=5;Draw();});
            if(_index>0)Button(T("首頁","First"),-330,-229,104,_blue,()=>{_index=0;Draw();});
            Label(_status,0,-278,950,15,52,true);
        }
    }
}
