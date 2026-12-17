using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BetterSupermarketTogether;

internal static partial class SettingsPanelUI
{
    private static GameObject _marketPage;
    private static MarketPlan _market;
    private static MarketPlan.Filter _marketFilter;
    private static string _zoneCode="F";
    private static int _marketIndex;

    private static void ShowMarket(bool show)
    {
        if (_marketPage!=null) _marketPage.SetActive(show);
        if (!show) { _market=null; return; }
        if (_marketPage==null) _marketPage=NewStretch(_panel.transform,"Market");
        _marketIndex=0;
        RefreshMarket();
    }

    private static void RefreshMarket()
    {
        _market=(Companion?.WorkWorld ?? new CompanionWorkWorld()).ReadMarket();
        DrawMarket();
    }

    private static void DrawMarket()
    {
        var root=_marketPage.transform;
        foreach (Transform child in root)
        {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
        bool en=ModText.English;
        var teal=new Color(.08f,.43f,.39f);
        var slate=new Color(.16f,.25f,.34f);
        var mint=new Color(.49f,.95f,.82f);
        var amber=new Color(1f,.77f,.45f);
        var muted=new Color(.69f,.78f,.87f);
        void Label(string value,float left,float y,float width,int size,Color color)
        {
            var text=NewText(root,"",size,new Vector2(left+width/2,y),new Vector2(width,28),TextAnchor.MiddleLeft);
            text.supportRichText=false;
            text.text=value;
            text.color=color;
            text.raycastTarget=false;
        }
        Button Tab(string title,float x,float y,float width,bool active,Action onClick)
        {
            var button=AddButton(root,"",new Vector2(x,y),new Vector2(width,31),active ? teal : slate,onClick);
            var text=NewText(button.transform,"",14,Vector2.zero,new Vector2(width-6,29),TextAnchor.MiddleCenter);
            text.text=title;
            return button;
        }

        Label(en?"Store departments":"賣場分區",-478,291,230,21,Color.white);
        Tab(en?"Planner":"賣場規劃師",-128,291,155,true,()=>ShowPage(7));
        Tab(en?"Floor plan":"地形圖與調整",53,291,174,true,()=>ShowPage(6));
        Tab(en?"Refresh":"重新掃描",220,291,115,false,RefreshMarket);
        Tab(en?"Back":"返回",360,291,115,false,()=>ShowPage(1));
        string[] filters=en ? new[]{"All products","Unlocked","Need labels","Review"} : new[]{"全部商品","已解鎖","待上架","混區或錯架"};
        for (int i=0;i<filters.Length;i++)
        {
            var mode=(MarketPlan.Filter)i;
            Tab(filters[i],-416+i*134,244,127,_marketFilter==mode,()=>{
                _marketFilter=mode;
                _marketIndex=0;
                DrawMarket();
            });
        }
        var all=_market.Select(_marketFilter).ToList();
        Label((en?"Sales items  ":"銷售品項  ")+all.Count(i=>i.Zone.Sales)+"   /   "+
            (en?"Labelled  ":"已有標籤  ")+all.Count(i=>i.Zone.Sales && i.Labels.Count>0),78,244,405,15,mint);
        var zones=MarketCatalog.Zones.Where(z=>z.Code!="?" || _market.Items.Any(i=>i.Zone==z)).ToList();
        var selected=zones.FirstOrDefault(z=>z.Code==_zoneCode) ?? zones.First();
        _zoneCode=selected.Code;
        for (int i=0;i<zones.Count;i++)
        {
            var z=zones[i];
            int count=all.Count(p=>p.Zone==z);
            Tab(z.Code+"  "+z.Title(en)+"  "+count,-414+(i%2)*135,190-39*(i/2),130,z==selected,()=>{
                _zoneCode=z.Code;
                _marketIndex=0;
                DrawMarket();
            });
        }
        var rows=all.Where(p=>p.Zone==selected).ToList();
        Label(selected.Code+"  "+selected.Title(en),-195,201,180,18,mint);
        Label(en?selected.TipEnglish:selected.Tip,-7,201,488,14,Color.white);
        string fixtures=string.Join("    ",rows.GroupBy(p=>p.Fixture(en)).Select(g=>g.Key+" × "+g.Count()));
        Label((selected.Sales ? (en?"One row per SKU   ":"每款一列   ") : "")+fixtures,-195,170,675,14,muted);
        Label(en?"Section":"小分類",-195,135,105,14,muted);
        Label(en?"Product":"商品",-85,135,210,14,muted);
        Label(en?"Fixture":"架型",135,135,105,14,muted);
        Label(en?"Shelf.row / suggestion":"貨架.列  /  建議",245,135,235,14,muted);
        const int pageSize=10;
        int pages=Math.Max(1,(rows.Count+pageSize-1)/pageSize);
        _marketIndex=Math.Max(0,Math.Min(_marketIndex,pages-1));
        int n=0;
        foreach (var item in rows.Skip(_marketIndex*pageSize).Take(pageSize))
        {
            float y=102-33*n++;
            if (n%2==1) NewRect(root,"Stripe",new Vector2(682,32),new Vector2(141,y),new Color(1,1,1,.045f));
            Label(item.Section.Title(en),-195,y,105,14,Color.white);
            Label("#"+item.Key+"  "+item.Name,-85,y,212,15,item.Unlocked==true?Color.white:muted);
            Label(item.Fixture(en),135,y,105,14,muted);
            string status;
            if (item.Labels.Count>0)
            {
                status=(item.Mismatch?(en?"Type! ":"錯架 "):"")+(item.Mixed?(en?"Mix! ":"混區 "):"")+
                    string.Join(", ",item.Labels.Take(2))+(item.Labels.Count>2?" +"+(item.Labels.Count-2):"");
            }
            else if (!selected.Sales) status=selected.Code=="X"?(en?"Supply":"耗材"):"?";
            else if (item.Unlocked==null || !(item.Crafted?_market.CraftedReady:_market.RetailReady)) status=en?"Pending data":"等待資料";
            else if (item.Unlocked==false) status=en?"Locked":"尚未解鎖";
            else status=item.Suggestion==null ? (en?"Reserve space":"需預留位置") : (en?"Try ":"建議 ")+item.Suggestion;
            Label(status,245,y,235,14,item.Review?amber:item.Labels.Count>0?mint:muted);
        }
        if (rows.Count==0) Label(en?"No matches in this department":"這個分區目前沒有符合條件的商品",-195,80,665,16,muted);
        Label(en?"S = retail, P = crafted. F6 identifies shelves. Edit via Floor plan.":"S 一般架，P 自製架。按 F6 核對一般架，點「地形圖與調整」可預覽換位或改標。",-478,-283,665,14,muted);
        SetButtonEnabled(Tab(en?"Prev":"上一頁",250,-283,86,false,()=>{ _marketIndex--; DrawMarket(); }),_marketIndex>0);
        Label((_marketIndex+1)+" / "+pages,322,-283,58,14,Color.white);
        SetButtonEnabled(Tab(en?"Next":"下一頁",433,-283,86,false,()=>{ _marketIndex++; DrawMarket(); }),_marketIndex+1<pages);
    }
}
