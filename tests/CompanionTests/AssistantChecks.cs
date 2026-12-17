using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;
internal static class AssistantChecks
{
    internal static void Run(Action<bool,string> check)
    {
        JObject Call(string action,string query="selected")=>new JObject{["id"]="assistant_1",["type"]="function",["function"]=new JObject{["name"]="assistant_task",["arguments"]=new JObject{["action"]=action,["query"]=query}.ToString()}};
        foreach(string action in new[]{"follow","return","restock","delegate","guide","inspect","fetch_box","place_box"})
            check(CompanionProtocol.ValidateCall(Call(action),out _,out _),"assistant schema accepts "+action);
        check(!CompanionProtocol.ValidateCall(Call("purchase"),out _,out _),"assistant cannot invent unsupported purchase action");
        check(!CompanionProtocol.ValidateCall(Call("guide",new string('x',81)),out _,out _),"assistant query bounded");
        check(!CompanionToolPolicy.Allowed("assistant_task",true),"autonomous calls cannot enter assistant or delegate");
        var budget=new CompanionToolBudget();
        check(budget.Accept(new JArray(Call("follow")),false),"explicit player can enter assistant mode");
        var second=Call("return");second["id"]="assistant_2";
        check(!budget.Accept(new JArray(second),false),"second mode mutation in one response rejected");
        check(!CompanionStep.TryParse(JObject.Parse("{steps:[{kind:'guide',shelf_id:'S1'}]}"),false,out _),"guide only enters through validated assistant location resolver");
        var label=new CompanionStep{Kind="guide",Shelf="S1"}.Label;
        check(label.WireText.Contains("S1"),"guide label includes resolved shelf identity");
        var readBudget=new CompanionToolBudget();
        var read=Call("inspect");var dispatch=Call("delegate");dispatch["id"]="assistant_dispatch";
        check(readBudget.Accept(new JArray(read),false) && readBudget.Accept(new JArray(dispatch),false),"local diagnosis does not consume dispatch budget");
        var boxes=new CompanionToolBudget();
        check(boxes.AcceptHarness(new JArray(Call("fetch_box","Milk"))),"fetch accepted");
        check(!boxes.AcceptHarness(new JArray(Call("place_box"))),"no control exemption before pickup");
        check(boxes.AcceptHarness(new JArray(Call("place_box")),true),"held box accepts immediate destination");
        check(!boxes.AcceptHarness(new JArray(Call("restock")),true),"carrying does not authorize unrelated work");
        check(!CompanionStep.TryParse(JObject.Parse("{steps:[{kind:'carry',product_id:1}]}"),false,out _),"raw plans cannot bypass product selection");
        var menu=(JArray)CompanionProtocol.Tools().Single(x=>(string)x["function"]["name"]=="assistant_task")["function"]["parameters"]["properties"]["action"]["enum"];
        foreach(string option in menu)check(CompanionProtocol.ValidateCall(Call(option),out _,out _),"advertised command validated: "+option);
        check(!CompanionStep.TryParse(JObject.Parse("{steps:[{kind:'order'}]}"),false,out _),"private orders not deserializable");
        check(CompanionRunPolicy.Parse("Milk*2, Eggs×3",out var cart) && cart.SequenceEqual(new[]{"Milk","Milk","Eggs","Eggs","Eggs"}),"ordered list expansion");
        foreach(string bad in new[]{"0*0",",Milk","Eggs*25","Eggs*-1","Milk*1*2","Milk*24,Tea","  ","Milk*2147483647"})
            check(!CompanionRunPolicy.Parse(bad,out _),"reject invalid cart "+bad);
        check(CompanionRunPolicy.CanTake(1,0,4,0,4,true),"SKU zero is valid");
        check(!CompanionRunPolicy.CanTake(1,0,4,0,4,false) && !CompanionRunPolicy.CanTake(1,0,3,0,4,true),"same identity and stock required");
        check(!CompanionRunPolicy.CanTake(16,1,4,1,4,true),"no manufactured cargo");
        check(!CompanionRunPolicy.CanGive(1,1,0,0,4,8) && !CompanionRunPolicy.CanGive(0,1,0,0,12,8),"do not overwrite or truncate");
        check(CompanionRunPolicy.CanGive(0,1,0,0,8,8),"hand to empty host");
        check(CompanionRunPolicy.Pick(12,8,6,3)==3 && CompanionRunPolicy.Pick(2,5,3,9)==2 && CompanionRunPolicy.Pick(9,5,9,9)==5,"move bounded by source, destination and box");
        check(CompanionRunPolicy.Recommend(36,12,17,8,8)==2 && CompanionRunPolicy.Recommend(0,3,2,1,6)==0,"subtract on-hand and pending purchases");
        check(!CompanionRunPolicy.CanVisit(3,3,true,false,false,8) && !CompanionRunPolicy.CanVisit(3,2,true,false,false,22.5f) &&
            !CompanionRunPolicy.CanVisit(3,2,true,true,false,8) && CompanionRunPolicy.CanVisit(3,2,true,false,false,8),"patrol once per free morning");
        check(CompanionRunPolicy.Merge(3,7,8)==1 && CompanionRunPolicy.Merge(3,4,8)==3 &&
            CompanionRunPolicy.Merge(8,4,8)==0 && CompanionRunPolicy.Merge(3,-1,8)==0,"merge partial boxes without overfill or empty destinations");
        var rest=CompanionMotionMath.CarryPose(4f,1,1,1);
        var walking=CompanionMotionMath.CarryPose(4f,1,1,0);
        check(rest.Roll!=0 && walking.Roll==0 && walking.EarL==0 && walking.Pitch<CompanionMotionMath.CarryPose(4f,0,1,0).Pitch,"waiting and moving box poses");
        check(boxes.AcceptHarness(new JArray(Call("report"))) && !boxes.AcceptHarness(new JArray(Call("give_box"))) &&
            boxes.AcceptHarness(new JArray(Call("give_box")),true),"read-only report and held box handoff");
        var names=CompanionProtocol.Tools().Select(x=>(string)x["function"]["name"]).ToArray();
        check(names.Count(n=>n=="assistant_task")==1,"assistant tool published exactly once");
    }
}
