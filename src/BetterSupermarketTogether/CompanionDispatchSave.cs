using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BetterSupermarketTogether;

// Keep temporary relief out of autosaves and native presets without ever
// swapping the live array, even if serialization fails or spans several frames.
[HarmonyPatch]
internal static class CompanionDispatchSave
{
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        var state=typeof(GameData).GetNestedTypes(BindingFlags.Public|BindingFlags.NonPublic)
            .FirstOrDefault(t=>t.Name.StartsWith("<Autosave>",StringComparison.Ordinal));
        var autosave=state?.GetMethod("MoveNext",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        if(autosave!=null)yield return autosave;
        var preset=AccessTools.Method(typeof(EmployeesDataGeneration),"SaveTaskLayouts");
        if(preset!=null)yield return preset;
    }

    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var field=AccessTools.Field(typeof(NPC_Manager),nameof(NPC_Manager.priorityArray));
        var hits=code.Where(c=>c.opcode==OpCodes.Ldfld && Equals(c.operand,field)).ToArray();
        if(hits.Length==1)
        {
            hits[0].opcode=OpCodes.Call;
            hits[0].operand=AccessTools.Method(typeof(CompanionDispatchSave),nameof(ReadRoles));
        }
        else BetterSupermarketPlugin.Log?.LogWarning("Unrecognized employee save layout. Keeping the native role array.");
        return code;
    }

    internal static int[] ReadRoles(NPC_Manager manager)
    {
        var roles=manager.priorityArray;
        try
        {
            if(manager==NPC_Manager.Instance && BetterSupermarketPlugin.IsHost)
                return BetterSupermarketPlugin.Instance?.Companion?.RolesForSave(manager,roles)??roles;
        }
        catch(Exception ex){BetterSupermarketPlugin.Log?.LogWarning("Employee save snapshot: "+ex.Message);}
        return roles;
    }
}
