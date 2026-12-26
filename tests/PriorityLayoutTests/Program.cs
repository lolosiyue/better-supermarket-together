using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

// Offline test against the locally installed game and Harmony. Do not start
// Unity, install process hooks or write to a shop or preset file.
internal static class Program
{
    static int Main()
    {
        try { Run(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    static void Require(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }

    static void CheckSkillPanels(Assembly mod)
    {
        var patch=mod.GetType("BetterSupermarketTogether.CompanionSkillPanels",true);
        var targets=((IEnumerable<MethodBase>)AccessTools.Method(patch,"TargetMethods").Invoke(null,null)).ToArray();
        Require(targets.Length==3,"all employee skill views found");
        foreach(var target in targets)
        {
            var original=PatchProcessor.GetOriginalInstructions(target).ToList();
            var before=original.Select(c=>(c.opcode,c.operand)).ToArray();
            var code=((IEnumerable<CodeInstruction>)AccessTools.Method(patch,"Transpiler")
                .Invoke(null,new object[]{original})).ToArray();
            int index=Enumerable.Range(0,code.Length).Single(i=>code[i].opcode!=before[i].opcode ||
                !Equals(code[i].operand,before[i].operand));
            var method=(MethodInfo)code[index].operand;
            Require(code.Length==before.Length && before[index].opcode==OpCodes.Ldelem_Ref &&
                Equals(before[index-2].operand,AccessTools.Field(typeof(NPC_Manager),"hiredEmployeesData")) &&
                code[index].opcode==OpCodes.Call && method.Name=="Read" && method.ReturnType==typeof(string) &&
                method.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(string[]),typeof(int)}),
                target.Name+" only replaces the employee record read");
        }
        var save=PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(NPC_Manager),"EndDaySaveEmployeesValues"));
        var fields=save.Where(c=>c.opcode==OpCodes.Ldfld && ((FieldInfo)c.operand).DeclaringType==typeof(NPC_Info))
            .Select(c=>((FieldInfo)c.operand).Name).ToArray();
        var jobs=new[]{"cashier","restocker","storage","security","technician","ordering","manufacturing"};
        Require(fields.Where(x=>x.EndsWith("Value")).SequenceEqual(jobs.Select(x=>x+"Value")) &&
            fields.Where(x=>x.EndsWith("Experience")).SequenceEqual(jobs.Select(x=>x+"Experience")),
            "native save writes the seven stars and XP in order");
        var levels=PatchProcessor.GetOriginalInstructions(AccessTools.Method(typeof(NPC_Manager),"SetEmployeesLevels")).ToArray();
        Require(levels.Count(x=>x.opcode==OpCodes.Ldc_I4 && (int)x.operand==5000)==1 &&
            levels.Count(x=>x.opcode==OpCodes.Ldc_I4 && (int)x.operand==1000)==6 &&
            levels.Count(x=>x.opcode==OpCodes.Ldc_I4_S && Convert.ToInt32(x.operand)==100)==7,
            "installed thresholds use 5000 for checkout, 1000 elsewhere, level cap 100");
    }
    static void CheckManagerAssist(Assembly mod)
    {
        foreach(var name in new[]{"CompanionFirstDisplay","CompanionCraftDisplay","PartnerLogistics","PartnerStats",
            "PartnerShopping","PartnerProduction","PartnerBuilding","PartnerCheckout","PartnerDemolition"})
        {
            var patch=mod.GetType("BetterSupermarketTogether."+name,true);
            var attr=patch.GetCustomAttributes(typeof(HarmonyPatch),false).Cast<HarmonyPatch>().Single().info;
            var method=AccessTools.Method(attr.declaringType,attr.methodName);
            Require(method!=null && method.GetMethodBody()!=null && method.ReturnType==typeof(void),
                "installed game hook "+name+" -> "+attr.declaringType.Name+"."+attr.methodName);
            if(attr.methodName!="AddItemToRow")continue;
            var args=method.GetParameters();
            var code=PatchProcessor.GetOriginalInstructions(method).ToArray();
            var count=Array.FindIndex(code,x=>x.opcode==OpCodes.Stfld && (x.operand as FieldInfo)?.Name=="extraParameter2");
            var write=Array.FindIndex(code,x=>(x.operand as MethodInfo)?.Name=="CmdUpdateArrayValues");
            Require(args.Length>=2 && args[0].ParameterType==typeof(int) && args[1].ParameterType==typeof(int) &&
                count>0 && write>count && code.Take(write).Skip(count).Any(x=>x.opcode==OpCodes.Stelem_I4),
                name+" player stock decreases before native row commit");
        }
    }

    static void CheckDispatch(Assembly mod)
    {
        var patch=mod.GetType("BetterSupermarketTogether.CompanionDispatchSave",true);
        var targets=((IEnumerable<MethodBase>)AccessTools.Method(patch,"TargetMethods").Invoke(null,null)).ToArray();
        Require(targets.Length==2,"found autosave and native preset save");
        Require(AccessTools.Method(typeof(NPC_Manager),"UserCode_CmdLoadPrioritiesLayout__Int32[]")!=null,"native load preset hook");
        foreach(var target in targets)
        {
            var original=PatchProcessor.GetOriginalInstructions(target).ToList();
            var before=original.Select(c=>(c.opcode,c.operand)).ToArray();
            var patched=((IEnumerable<CodeInstruction>)AccessTools.Method(patch,"Transpiler")
                .Invoke(null,new object[]{original})).ToArray();
            int pos=Enumerable.Range(0,patched.Length).Single(i=>patched[i].opcode!=before[i].opcode ||
                !Equals(patched[i].operand,before[i].operand));
            var call=(MethodInfo)patched[pos].operand;
            Require(patched.Length==before.Length && before[pos].opcode==OpCodes.Ldfld &&
                Equals(before[pos].operand,AccessTools.Field(typeof(NPC_Manager),"priorityArray")) &&
                patched[pos].opcode==OpCodes.Call && call.Name=="ReadRoles" && call.DeclaringType==patch &&
                call.IsStatic && call.ReturnType==typeof(int[]) && call.GetParameters().Single().ParameterType==typeof(NPC_Manager),
                target.Name+" only redirects the role snapshot");
        }
    }

    static void Run()
    {
        var game = typeof(EmployeesDataGeneration);
        var target = AccessTools.Method(game, "SetSaveAndLoadPriorityButtons");
        Console.WriteLine("Game assembly " + game.Module.ModuleVersionId);
        var mod = Assembly.Load("BetterSupermarketTogether");
        CheckDispatch(mod);
        CheckManagerAssist(mod);
        CheckSkillPanels(mod);
        var removal=AccessTools.Method(typeof(DemolishableManager),"UserCode_CmdDemolishItem__Int32__Int32");
        var cleanup=AccessTools.Method(typeof(DemolishDebrisControl),"UserCode_CmdRemoveDebris__Int32");
        Require(removal!=null && cleanup!=null && removal.GetParameters().Length==2 &&
            cleanup.GetParameters().Length==1,"installed game exposes demolition and debris handlers");
        var calls=PatchProcessor.GetOriginalInstructions(removal).Select(i=>(i.operand as MemberInfo)?.Name).ToList();
        Require(calls.Contains("AlterFundsFromEmployee") && calls.IndexOf("get_Chars")>calls.IndexOf("AlterFundsFromEmployee") &&
            calls.Contains("AssembleValue"),"native debit precedes duplicate check");
        var dust=PatchProcessor.GetOriginalInstructions(cleanup).Select(i=>(i.operand as MemberInfo)?.Name).ToList();
        Require(dust.Contains("RpcDustCreate") && dust.Contains("AssembleDebrisState") && dust.Contains("TimedDestroy"),
            "native cleanup updates replicated debris before despawn");
        var patch = mod.GetType("BetterSupermarketTogether.PriorityLayoutPreview", true);
        var transpiler = AccessTools.Method(patch, "Transpiler");
        var original = PatchProcessor.GetOriginalInstructions(target).ToList();
        var before = original.Select(c => (c.opcode,c.operand)).ToArray();
        var patched = ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[]{original})).ToArray();
        Require(patched.Length == before.Length, "preserved native instruction count");
        int pos = Enumerable.Range(0,patched.Length).Single(i =>
            patched[i].opcode != before[i].opcode || !Equals(patched[i].operand,before[i].operand));
        var call = (MethodInfo)patched[pos].operand;
        Require(before[pos].opcode==OpCodes.Ldelem_Ref && call.DeclaringType==patch &&
            patched[pos].opcode==OpCodes.Call && call.Name=="ReadEmployee" &&
            ((FieldInfo)patched[pos-2].operand).Name=="hiredEmployeesData",
            "only the actual employee array access changed");
        var get = (Func<string[],int,string>)Delegate.CreateDelegate(typeof(Func<string[],int,string>),call);
        var roster = Enumerable.Repeat("",18).ToArray();
        roster[0]="employee"; roster[17]="employee";
        var roles = Enumerable.Range(0,28).Select(i=>i%8).ToArray();
        var saved = roles.ToArray();
        bool reproduced=false;
        try { Count(roles,roster,(r,i)=>r[i]); }
        catch(IndexOutOfRangeException) { reproduced=true; }
        Require(reproduced,"original 28 vs 18 exception reproduced");
        var counts=Count(roles,roster,get);
        Require(counts.Sum()==2 && counts[0]==1 && counts[1]==1,"long preset counts hired slots including last valid slot");
        Require(Count(roles.Take(18).ToArray(),roster,get).SequenceEqual(counts),"same length preview");
        Require(Count(roles.Take(4).ToArray(),roster,get).Sum()==1,"short preset");
        Require(Count(roles,Array.Empty<string>(),get).Sum()==0 && Count(roles,null,get).Sum()==0 &&
            get(roster,-1)=="" && get(new string[1],0)=="","vacant, negative, absent and initializing slots");
        Require(roles.SequenceEqual(saved) && roster.Length==18 && roster.Count(x=>x=="employee")==2,
            "source preset and roster unchanged");
        Require(get(roster,int.MinValue)=="" && get(roster,int.MaxValue)=="" &&
            get(roster,18)=="" && get(roster,17)=="employee","signed extremes and end-exclusive employee index");
        int[] lengths={0,1,17,18,19,27,28,29,99,100,118,119,256};
        int cases=0;
        foreach(int staff in lengths)
        foreach(int entries in lengths)
        {
            var team=Enumerable.Range(0,staff).Select(i=>i%3==0?"hired":i%3==1?"":null).ToArray();
            var job=Enumerable.Range(0,entries).Select(i=>i%10-1).ToArray();
            var expected=new int[8];
            for(int i=0;i<Math.Min(staff,entries);i++)
                if(!string.IsNullOrEmpty(team[i]) && job[i]>=0 && job[i]<8)expected[job[i]]++;
            if(!Count(job,team,get).SequenceEqual(expected))throw new Exception("preset mismatch "+staff+"/"+entries);
            cases++;
        }
        Require(cases==169,"169 roster/preset length pairs, including vacant and invalid roles");
        var large=Enumerable.Repeat("employee",28).ToArray();
        Require(Count(roles,large,get).Sum()==28,"all saved roles remain available at a larger store");
    }

    static int[] Count(int[] roles,string[] roster,Func<string[],int,string> get)
    {
        var result=new int[8];
        for(int i=0;i<roles.Length;i++)
            if(get(roster,i)!="" && roles[i]>=0 && roles[i]<result.Length)result[roles[i]]++;
        return result;
    }
}
