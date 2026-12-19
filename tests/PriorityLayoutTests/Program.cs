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

    static void Run()
    {
        var game = typeof(EmployeesDataGeneration);
        var target = AccessTools.Method(game, "SetSaveAndLoadPriorityButtons");
        Console.WriteLine("Game assembly " + game.Module.ModuleVersionId);
        var mod = Assembly.Load("BetterSupermarketTogether");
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
