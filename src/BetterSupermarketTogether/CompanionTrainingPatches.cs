using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BetterSupermarketTogether;

// Let the original end-day writer serialize unmodified stars and recalculate
// all base levels. Reapply only to the still-bound worker, even after an error.
[HarmonyPatch(typeof(NPC_Manager),nameof(NPC_Manager.EndDaySaveEmployeesValues))]
internal static class CompanionTrainingSave
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(NPC_Manager __instance,out DeepSeekCompanion __state)
    {
        __state=__instance==NPC_Manager.Instance?BetterSupermarketPlugin.Instance?.Companion:null;
        __state?.BeforeEmployeeSave();
    }
    private static Exception Finalizer(DeepSeekCompanion __state,Exception __exception)
    {
        __state?.AfterEmployeeSave();
        return __exception;
    }
}

[HarmonyPatch]
internal static class CompanionSkillPanels
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        foreach(string name in new[]{"SpawnUIAssignment","SpawnUIDismiss","SetUIDismissDataInPanel"})
        {
            var method=AccessTools.Method(typeof(EmployeesDataGeneration),name);
            if(method!=null)yield return method;
        }
    }
    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var field=AccessTools.Field(typeof(NPC_Manager),nameof(NPC_Manager.hiredEmployeesData));
        var slots=Enumerable.Range(2,Math.Max(0,code.Count-2)).Where(i=>code[i].opcode==OpCodes.Ldelem_Ref &&
            code[i-2].opcode==OpCodes.Ldfld && Equals(code[i-2].operand,field)).ToList();
        if(slots.Count==1)
        {
            var read=code[slots[0]];
            read.opcode=OpCodes.Call;read.operand=AccessTools.Method(typeof(CompanionSkillPanels),nameof(Read));
        }
        return code;
    }
    private static string Read(string[] rows,int index)
    {
        if(rows==null || index<0 || index>=rows.Length)return "";
        return BetterSupermarketPlugin.Instance?.Companion?.ReadTrainingRow(rows,index)??rows[index];
    }
}
