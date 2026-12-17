using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

internal static class PlannerChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var racks=PlannerMap.Racks;
        var home=PlannerMap.Home;
        var plots=new bool[11];
        var addon=new bool[4];
        bool Open(string id)=>PlannerMap.Open(racks.Single(r=>r.Code==id),plots,addon);
        check(racks.Count==66 && racks.Select(r=>r.Code).Distinct().Count()==66 &&
            racks.All(r=>r.Products.Length<=10 && (r.Face=="N" || r.Face=="S")),"66 unique ten-slot positions, pickup faces defined");
        check(racks.Count(r=>r.Fixed)==47 && racks.Count(r=>!r.Fixed)==19 &&
            racks.Count(r=>r.Crafted)==8,"fixed and flexible warehouse split, including crafted storage");
        check(racks.GroupBy(r=>r.Stage).OrderBy(g=>g.Key).Select(g=>g.Count()).SequenceEqual(new[]{4,42,6,6,8}),
            "current, retail, online, ingredients, crafted phases");
        check(home.Count==378 && home.Values.Distinct().Count()==378 &&
            Enumerable.Range(0,333).All(n=>home.ContainsKey(n.ToString())) &&
            Enumerable.Range(0,45).All(n=>home["M"+n].StartsWith("M")),"333 ordinary and 45 crafted base homes");
        check(PlannerMap.Areas.Count==25 && home.Keys.All(k=>PlannerMap.Areas.ContainsKey(
            MarketCatalog.Find(k).Zone.Code+(k.StartsWith("M")?"*":""))),"every planned SKU resolves to its sales area");
        check(home["1"]=="C01.1" && racks.Single(r=>r.Code=="I05").Products.SequenceEqual(
            Enumerable.Range(333,6).Select(n=>n.ToString())),"water at C01 and six production bags separate");
        check(Open("U01") && Open("C01") && !Open("W01") && !Open("Z01") && !Open("I01") && !Open("M01"),
            "base area has starter racks and a future water rack");
        plots[10]=plots[5]=true;
        check(Open("W01") && !Open("Z01"),"western rack W01 needs plot W11, W06 alone cannot open order phase");
        addon[0]=true;
        check(Open("Z01") && !Open("I01"),"packing independent of factory");
        addon[1]=true;
        check(!Open("I01") && !Open("M01"),"production needs planned plots");
        plots[1]=true;addon[3]=true;
        check(Open("I01") && Open("M01"),"ingredients and crafted areas open");
        var market=new MarketPlan{RetailReady=true};
        market.Add(1,false,"Water",0,true);
        market.Add(38,false,"Spring",0,true);
        market.Add(0,false,"Pasta",0,true);
        market.ReadShelf("S1",false,0,new[]{0,1,-1,0},29,10);
        market.ReadShelf("S2",false,0,new[]{-1,0},9,10);
        market.ReadShelf("S3",false,0,new[]{-1,0},28,10);
        string Claim(int n)=>market.ClaimZoneRow(market.Items[n],s=>s!="S2");
        check(Claim(0)=="S3.1" && Claim(1)==null,"avoid foreign departments and out-of-zone rows, assign vacancy only once");
        var d=new PlannerDemand();
        d.Order("42|ABC|0|1_1_23",new[]{1});
        d.Order("42|ABC|0|1_1_23",pending:true);
        check(d.OpenOrders==1 && d.PendingOrders==0 && d.Required(1)==1 && d.Required(23)==1,"partial tray and duplicate ticket");
        d.Order("43|DEF|0|1_7",remaining:new[]{7,7});
        d.Order("44|Shop|1|1_23",pending:true);
        check(d.Required(7)==2 && d.Required(1)==2 && d.PendingOrders==1,"assigned list includes remaining items once");
        var stock=new Dictionary<int,int>{{1,3},{38,2},{7,1}};
        d.Recipe("1-38|7|23","999",new[]{23},stock);
        check(d.Required(38)==1 && d.Required(1)==2 && d.Required(23)==2 && d.Short(7,1)==2,
            "orders take priority when selecting substitutes, tray ingredients deducted");
        d.Recipe("1-38|12","1-48",null,stock);
        check(d.Jobs==2 && d.Required(1)==3 && d.Required(38)==1 && d.Required(12)==1 && d.Required(48)==1,
            "extra requirements overlap alternative groups without double counting");
        check(!d.CanSupply(1) && d.CanSupply(9) && stock[1]==3,"hold affected SKUs only and leave stock unchanged");
        d.Order("broken");
        check(!d.Valid && !d.CanSupply(9),"unresolved orders pause deliveries");
        var invalid=new PlannerDemand();
        invalid.Recipe("12|bad","999",null,stock);
        check(!invalid.CanSupply(1),"malformed production queue blocks planner transfers");
        var watch=new PlannerWatch();
        var a=new[]{"1"};var b=new[]{"1","8"};
        check(watch.Sample(a,3,0,2,1,0)==null && watch.Sample(a,3,0,2,1,5)==null,"on load stay silent");
        check(watch.Sample(b,3,0,2,1,10)=="unlock" && watch.LastUnlocks.SequenceEqual(new[]{"8"}),"suggest only the new SKU");
        check(watch.Sample(b,4,0,2,1,15)==null && watch.Sample(b,4,0,2,1,70)=="space","coalesce expansion during cooldown");
        check(watch.Sample(b,4,1,2,1,130)=="space" && watch.Sample(b,4,1,3,1,190)=="orders" &&
            watch.Sample(b,4,1,3,2,250)=="production","department openings, online orders and production trigger reminders");
        check(watch.Sample(b,4,1,4,2,255)==null && watch.Sample(b,4,1,0,0,330)==null,"no stale work reminder after queue clears");
        var args=new JObject{["query"]="C01",["offset"]=0};
        bool Valid()=>CompanionProtocol.ValidateCall(CompanionHarnessProtocol.Call("p","inspect_planner",args),out _,out _);
        check(Valid() && !CompanionToolPolicy.ChangesWork("inspect_planner",args) &&
            CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools()).Count(t=>(string)t["name"]=="inspect_planner")==1,
            "planner available as a read-only Harness tool");
        args["offset"]=-1;
        check(!Valid(),"invalid planner paging rejected");
        args["offset"]=0;args["apply"]=true;
        check(!Valid(),"planner tool rejects remote execution");
    }
}
