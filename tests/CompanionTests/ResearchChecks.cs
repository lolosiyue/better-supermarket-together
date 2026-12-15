using BetterSupermarketTogether;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static class ResearchChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var memory = JsonConvert.DeserializeObject<CompanionMemory>("{Version:1,EmployeeIndex:5,EmployeeName:'old'}");
        check(memory.AutoFirst && memory.DesiredIndex == 0, "legacy and new shops target slot one by default");
        check(memory.SyncEmployee("0","DeepSeek 娘") && !memory.SyncEmployee("0","DeepSeek 娘"),"auto binding persists just once");
        check(memory.EmployeeIndex == 0 && memory.SyncEmployee("6","DeepSeek 娘"),"both prefab genders accept the companion name");
        memory.ClearEmployee(true);
        check(memory.DesiredIndex == 0 && memory.EmployeeIndex == -1, "dismissal waits for slot one to be rehired");
        memory.SelectEmployee(3);
        check(!memory.AutoFirst && memory.DesiredIndex == 3,"manual binding is honored");
        memory.ClearEmployee(false);
        check(JsonConvert.DeserializeObject<CompanionMemory>(JsonConvert.SerializeObject(memory)).DesiredIndex == -1,
            "manual unbinding survives reload");
        memory.SelectEmployee(0);
        check(memory.AutoFirst && memory.DesiredIndex == 0,"manual slot one restores auto binding");

        var recipes = new[] { "10-12|14", "12-13|15", "", "15|16", "999", "23" };
        var unlocked = new[] { true, false, false, false, false };
        var first = CompanionResearchPolicy.Candidates(recipes, unlocked);
        check(first.Count == 4 && first[12] == 1 && first[15] == 1 && first[16] == 3,
            "research mirrors the native first locked match and skips missing, invalid and unlocked recipes");
        check(!unlocked[1] && !unlocked[3],"inspection cannot unlock any recipe");
        var stock = new Dictionary<int,int> { [10]=50, [12]=5, [13]=0, [15]=2, [16]=1 };
        int[] Available(int[] running,int? request=null) =>
            CompanionResearchPolicy.Available(first,running,stock,request).ToArray();
        check(Available([]).SequenceEqual(new[]{12,15,16}),"auto picks abundant useful warehouse materials first");
        check(Available([12]).SequenceEqual(new[]{16}),"other stations researching the same recipe exclude all alternatives");
        check(!Available([],13).Any() && !Available([],10).Any(),"missing or exhausted material does not trigger a substitute");
        check(Available([],15).Single()==15,"manual ingredient is respected");
        unlocked[1]=true;
        check(CompanionResearchPolicy.Candidates(recipes,unlocked)[15]==3,"same product can research another recipe next time");

        int units=1, submissions=0;
        bool accepted=false;
        bool Take(Action start) => CompanionResearchPolicy.Submit(()=>units,n=>units=n,start,()=>accepted);
        check(!Take(()=>{}) && units==1,"station refusal restores the exact last unit");
        check(!Take(()=>throw new Exception()) && units==1,"error before station acceptance restores stock");
        check(Take(()=>{submissions++;accepted=true;throw new Exception();}) && units==0,"RPC failure after acceptance consumes exactly one item");
        check(!Take(()=>submissions++) && submissions==1,"empty slot never submits");
        units=4;
        check(!Take(()=>submissions++) && units==4 && submissions==1,"already occupied station consumes nothing");
        accepted=false;
        check(Take(()=>accepted=true) && units==3,"successful research uses one real unit");
        check(!CompanionResearchPolicy.Submit(()=>units,n=>{},()=>submissions++,()=>false) && submissions==1,
            "failed source debit prevents a free research request");

        JObject Call(string action, int? product=null)
        {
            var args = new JObject { ["action"] = action };
            if(product.HasValue)args["product_id"]=product.Value;
            return CompanionHarnessProtocol.Call(Guid.NewGuid().ToString("N"), "research", args);
        }
        check(CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools()).Count(x=>(string)x["name"]=="research")==1,"research tool advertised exactly once to Harness");
        foreach(string action in new[] {"inspect","start","auto","stop"})
            check(CompanionProtocol.ValidateCall(Call(action),out _,out _),"valid research action "+action);
        check(CompanionProtocol.ValidateCall(Call("start",0),out _,out _) &&
            !CompanionProtocol.ValidateCall(Call("auto",1),out _,out _) &&
            !CompanionProtocol.ValidateCall(Call("start",-1),out _,out _) &&
            !CompanionProtocol.ValidateCall(Call("unlock",1),out _,out _),"no invalid or direct unlock commands");
        var budget = new CompanionToolBudget();
        check(budget.AcceptHarness(new JArray(Call("inspect"))) && budget.AcceptHarness(new JArray(Call("start"))) &&
            !budget.AcceptHarness(new JArray(Call("start"))),"inspection leaves the one-change budget intact");
        var runner = new CompanionPlanRunner();
        runner.Replace(new List<CompanionStep> { new() { Kind="research",Product=12 } }, false);
        check(runner.ResearchPending,"a waiting research request can be stopped before a handoff");
        runner.Cancel();
        check(!runner.ResearchPending,"cancel removes the pending research trip");
    }
}
