using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

internal static class LocalizationChecks
{
    private static string ThisFile([CallerFilePath] string file="") => file;
    internal static void Run(Action<bool,string> check)
    {
        bool original=ModText.English;
        try
        {
            var literal=new Regex("\\\"((?:[^\\\"\\\\]|\\\\.)*)\\\"");
            var keyPattern=new Regex("\\[\\\"((?:[^\\\"\\\\]|\\\\.)*)\\\"\\]");
            string source=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile()),"..","..","src","BetterSupermarketTogether"));
            var extracted=keyPattern.Matches(File.ReadAllText(Path.Combine(source,"ModText.Catalog.cs"))).Select(x=>Regex.Unescape(x.Groups[1].Value)).ToArray();
            check(extracted.Length==extracted.Distinct().Count() && extracted.Length==ModText.Catalog.Count,"central catalog has no duplicate or lost translation entries");
            var missing=new List<string>();
            foreach(string file in new[]{"DeepSeekCompanion.cs","CompanionPlanning.cs","CompanionWorkWorld.cs","CompanionStaffCommands.cs","CompanionStaffWorld.cs","CompanionRiceBreak.cs","CompanionPanelUI.cs","CompanionResearch.cs","CompanionCarry.cs","CompanionOrders.cs","CompanionQuickUI.cs","CompanionShift.cs","CompanionDispatch.cs","CompanionCare.cs","CompanionDemolition.cs","CompanionConstruction.cs","CompanionSiteUI.cs","CompanionGrowth.cs","CompanionPartner.cs","CompanionDuty.cs","CompanionInitiative.cs","CompanionDisplay.cs","CompanionTrainingRuntime.cs","CompanionRounds.cs","CompanionHabits.cs","CompanionTogether.cs","CompanionVisit.cs","CompanionVisitUI.cs"})
                foreach(string line in File.ReadLines(Path.Combine(source,file)))
                {
                    if(line.Contains("ModText.Description(") || line.TrimStart().StartsWith("//"))continue;
                    foreach(Match match in literal.Matches(line))
                    {
                        string value=Regex.Unescape(match.Groups[1].Value);
                        if(Regex.IsMatch(value,@"[\u3400-\u9fff]") && !ModText.Catalog.ContainsKey(value))missing.Add(file+": "+value);
                    }
                }
            check(missing.Count==0,"all fixed companion UI/status/error keys are in the central catalog: "+string.Join("; ",missing));

            var placeholders=new Regex(@"\{(\d+)(?:[^{}]*)\}");var invalid=new List<string>();
            foreach(var entry in ModText.Catalog)
            {
                var a=placeholders.Matches(entry.Key).Select(x=>int.Parse(x.Groups[1].Value)).Distinct().Order().ToArray();
                var b=placeholders.Matches(entry.Value).Select(x=>int.Parse(x.Groups[1].Value)).Distinct().Order().ToArray();
                if(!a.SequenceEqual(b))invalid.Add(entry.Key);
                var args=Enumerable.Repeat((object)1234,a.Length==0?0:a.Max()+1).ToArray();
                try { ModText.FormatFor(false,entry.Key,args);ModText.FormatFor(true,entry.Key,args); }
                catch(FormatException) { invalid.Add(entry.Key); }
            }
            check(invalid.Count==0,"all catalog translations preserve usable format placeholders: "+string.Join("; ",invalid));

            const string raw="Storage Repairs restock 待命 {0} / 牛奶";
            var selected=new ModText.Message("已選取貨架 {0} · {1}","S4",raw);
            check(selected.Render(false)=="已選取貨架 S4 · "+raw && selected.Render(true)=="Selected shelf S4 · "+raw,"product names, identifiers and literal braces remain data during translation");
            var fact=new ModText.Message("已記住：{0}",raw);
            check(fact.Render(true)=="Remembered: "+raw && fact.Render(false)=="已記住："+raw,"player facts are not translated as status keywords");
            var target=new CompanionStep{Kind="restock",Product=17,Shelf="S4"};
            check(target.Label.Render(false)=="補貨：商品 #17，貨架 S4" && target.Label.Render(true)=="Restock: product #17, shelf S4","product and shelf plan labels render from structured arguments");
            var follow=new CompanionStep{Kind="follow",Seconds=30};
            check(follow.Label.Render(false)=="跟隨房主 30 秒" && follow.Label.Render(true)=="Follow host for 30 seconds","timed follow uses a shared translated template");
            check(new CompanionStep{Kind="follow"}.Label.Render(true)=="Follow host continuously","continuous follow has a distinct localized label");
            bool roleLabels=true;
            foreach(string role in CompanionProtocol.Roles)
                foreach(string completion in new[]{"continuous","one_cycle","duration"})
                {
                    var step=new CompanionStep{Kind="work",Role=role,Completion=completion,Seconds=60};
                    roleLabels &= !Regex.IsMatch(step.Label.Render(true),@"[\u3400-\u9fff]") && Regex.IsMatch(step.Label.Render(false),@"[\u3400-\u9fff]");
                }
            check(roleLabels,"all native job/completion labels have Chinese and English presentations");

            var world=new LocalWorld();var runner=new CompanionPlanRunner();
            runner.Replace(new List<CompanionStep>{target,new CompanionStep{Kind="work",Role="checkout",Completion="continuous"}},false);
            ModText.English=false;runner.Tick(0,world);world.Progress=CompanionProgress.Complete;runner.Tick(1,world);
            int revision=runner.EventVersion;
            check(runner.Phase==CompanionPlanPhase.Completed && runner.Status.ToString().StartsWith("已完成："),"plan completion has an explicit state and Chinese rendering");
            ModText.English=true;
            check(runner.Phase==CompanionPlanPhase.Completed && runner.Status.ToString().StartsWith("Completed:") && runner.EventVersion==revision,"switching language does not create a new completion event");
            world.Progress=CompanionProgress.Running;runner.Tick(2,world);
            check(world.Starts==2 && runner.Active.Role=="checkout" && runner.Phase==CompanionPlanPhase.Running,"task B starts correctly after language changes between completion and handoff");
            check(runner.Summary(false).Contains("收銀（持續）") && !runner.Summary(false).Contains("Current:") && runner.Summary(true).Contains("Checkout (continuous)"),"entire work summary uses one selected language without substring replacement");
            world=new LocalWorld{Error="指定目標沒有可用倉庫庫存。"};runner=new CompanionPlanRunner();runner.Replace(new List<CompanionStep>{target},false);runner.Tick(0,world);
            check(runner.Phase==CompanionPlanPhase.Failed && runner.Status.Render(true).Contains("No warehouse stock") && runner.Status.Render(false).Contains("沒有可用倉庫庫存"),"nested failure reasons translate without changing task state");
            int failedVersion=runner.EventVersion;runner.Replace(new List<CompanionStep>{target},false);runner.Tick(1,world);
            check(runner.EventVersion>failedVersion,"identical failures in later plans have separate event revisions");

            var failed=new ModText.Message("未能完成：{0}",new ModText.Message("貨架不存在或已移除：{0}","S4"));
            string wire=failed.WireText;
            var tool=new CompanionToolResult(failed);ModText.English=false;
            check(tool.Wire==wire && tool.Notice.ToString().Contains("未能完成："),"tool wire result and localized display notice are separate");

            foreach(var bad in new JToken[]{
                new JObject{["key"]="unknown",["args"]=new JArray()},
                new JObject{["key"]="已記住：{0}",["args"]=new JArray()},
                new JObject{["key"]="已記住：{0}",["args"]=new JArray(new string('x',2001))},
                new JObject{["key"]="待命",["args"]=new JArray(),["extra"]=true},
                new JObject{["key"]="待命",["args"]=new JArray(Enumerable.Repeat("x",17))}})
            {
                check(!ModText.Message.TryNotice(bad,out _),"invalid saved notice is rejected");
            }
            JToken deep=new ModText.Message("待命").ToNotice();for(int i=0;i<10;i++)deep=new JObject{["key"]="已完成：{0}",["args"]=new JArray(deep)};
            check(!ModText.Message.TryNotice(deep,out _),"saved notice nesting is bounded");
        }
        finally { ModText.English=original; }
    }

    private sealed class LocalWorld : ICompanionWorkWorld
    {
        public bool Safe=>true;
        internal int Starts;
        internal ModText.Message Error;
        internal CompanionProgress Progress=CompanionProgress.Running;
        public ModText.Message Start(CompanionStep step){Starts++;return Error;}
        public CompanionProgress Poll(CompanionStep step,double elapsed,out ModText.Message detail){detail=null;return Progress;}
        public void PrepareHandoff(){}
        public void Release(){}
        public void Rest(){}
    }
}
