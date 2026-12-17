using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

internal static class MarketChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var full=new MarketPlan();
        for (int n=0;n<339;n++) full.Add(n,false,"Retail "+n,0,false);
        for (int n=0;n<45;n++) full.Add(n,true,"Crafted "+n,0,false);
        full.Arrange();
        check(full.Items.Count(i=>i.Zone.Sales)==378 && full.Items.Count(i=>i.Zone.Code=="X")==6 &&
              full.Items.Select(i=>i.Section.Order).Distinct().Count()==384,"all 384 game IDs appear once with six separate production supplies");
        check(full.Items.Where(i=>i.Zone.Sales).Select(i=>i.Zone).Distinct().Count()==20,"20 retail departments");
        string Zone(string key)=>MarketCatalog.Find(key).Zone.Code;
        check(new[]{"1","8","13","38","39","54","58","227","230","233","234","M29"}.All(k=>Zone(k)=="F") &&
            Zone("140")=="H" && Zone("20")=="H","drinking water, juice, soda, iced tea and smoothies together, brewing supplies apart");
        check(Zone("137")!=Zone("135") && Zone("89")==Zone("220") && Zone("105")==Zone("241") &&
            Zone("0")!=Zone("M0") && Zone("M45")=="?","pet food, baby care, frozen desserts and future product fallback");
        check(!full.Select(MarketPlan.Filter.Unlocked).Any() && !full.Select(MarketPlan.Filter.Missing).Any(),
            "locked catalogue takes no live space");
        var page=full.Inspect("飲品",20,false);
        check((int)page["total"]==27 && page["rows"].Count()==7 && !(bool)page["has_more"] &&
            (bool)full.Inspect("drinks",0,true)["has_more"],"bilingual paged zone query includes all 27 drinks");
        check((int)full.Inspect("飲料",0,false)["total"]==27 && (int)full.Inspect("瓶裝水",0,false)["total"]==3,
            "common alternative drink terms find the whole department and water bay");
        var notReady=new MarketPlan();
        notReady.Add(1,false,"Water",0,true);
        check(!notReady.Items.Single().Missing,"missing world data is not treated as a missing shelf");
        var live=new MarketPlan { RetailReady=true, CraftedReady=true };
        live.Add(1,false,"Water",0,true);
        live.Add(38,false,"Premium water",0,true);
        live.Add(39,false,"Spring",0,true);
        live.Add(8,false,"Juice",0,true);
        live.Add(58,false,"Cola",1,true);
        live.Add(230,false,"Tea",1,false);
        live.Add(233,false,"Coffee",1,null);
        live.Add(0,false,"Pasta",0,true);
        live.Add(123,false,"Honey",0,true);
        live.Add(6,false,"Spread",1,true);
        live.Add(333,false,"Bag",0,true);
        live.Add(29,true,"Smoothie",1,true);
        var untouched=new[]{1,0,-1,0};
        live.ReadShelf("S1",false,0,untouched,0,0);
        live.ReadShelf("S2",false,1,new[]{-1,0},11,0);
        live.ReadShelf("S3",false,1,new[]{-1,0},2,0);
        live.ReadShelf("P1",true,1,new[]{-1,0},0,0);
        live.ReadShelf("S4",false,0,new[]{0,2,123,0,-1,0},0,0);
        live.ReadShelf("S5",false,0,new[]{6,1,-1,0},0,0);
        live.ReadShelf("S6",false,0,new[]{800,2,-1,0},0,0);
        live.ReadShelf("S7",false,0,new[]{-1,0},3,0);
        live.ReadShelf("S8",false,0,new[]{-1,0,-1,-1,1},1,0);
        live.Arrange();
        MarketPlan.Item Item(string key)=>live.Items.Single(i=>i.Key==key);
        check(Item("1").Labels.Single()=="S1.1" && !Item("1").Missing && untouched.SequenceEqual(new[]{1,0,-1,0}),
            "sold-out labels are retained and raw inventory is untouched");
        check(Item("38").Suggestion=="S1.2" && Item("39").Suggestion=="S7.1" && Item("8").Suggestion==null,
            "fill same-zone rows first and never overwrite unknown, malformed, mixed or occupied slots");
        check(Item("58").Suggestion=="S3.1" && Item("M29").Suggestion=="P1.1","nearest compatible chiller and manufactured fixture are distinct");
        check(Item("123").Mixed && Item("0").Mixed && Item("6").Mismatch && live.Select(MarketPlan.Filter.Review).Count()==3,
            "report mixed and wrong-type shelves");
        check(!Item("333").Missing && !Item("230").Missing && !Item("233").Missing && live.Select(MarketPlan.Filter.Missing).Count()==5,
            "supplies, locked and unknown items never trigger missing labels");
        check((int)live.Inspect("S4",0,true)["total"]==2 && (int)live.Inspect("#M29",0,true)["total"]==1,
            "shelf and manufactured ID search");
        check(CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools()).Count(t=>(string)t["name"]=="inspect_zones")==1 &&
            !CompanionToolPolicy.ChangesWork("inspect_zones",new JObject()),"read-only department tool published once");
        var args=new JObject{["query"]="飲品",["offset"]=0};
        bool Valid()=>CompanionProtocol.ValidateCall(CompanionHarnessProtocol.Call("z","inspect_zones",args),out _,out _);
        check(Valid(),"department lookup accepted");
        args["offset"]=-1;
        check(!Valid(),"invalid offset rejected");
        args["offset"]=0; args["apply"]=true;
        check(!Valid(),"department tool rejects inventory actions");
    }
}
