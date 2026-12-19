using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BetterSupermarketTogether;

// clayouts.es3 is shared between stores. The native preview walks the saved
// length, even if the current store's roster has fewer slots. Treat out-of-range
// slots just like vacant ones without resizing the roster or changing the preset.
[HarmonyPatch(typeof(EmployeesDataGeneration), "SetSaveAndLoadPriorityButtons")]
internal static class PriorityLayoutPreview
{
    internal static string ReadEmployee(string[] roster, int index) =>
        roster != null && (uint)index < (uint)roster.Length ? roster[index] ?? "" : "";

    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var roster = AccessTools.Field(typeof(NPC_Manager), nameof(NPC_Manager.hiredEmployeesData));
        int read = -1;
        for (int i = 2; i + 1 < code.Count; i++)
        {
            // Match only the roster[index] == "" check, never hexaColors or the role counters.
            if (code[i].opcode != OpCodes.Ldelem_Ref ||
                code[i-2].opcode != OpCodes.Ldfld || !Equals(code[i-2].operand, roster) ||
                code[i+1].opcode != OpCodes.Ldstr || !Equals(code[i+1].operand, "")) continue;
            if (read >= 0) return Unmatched(code);
            read = i;
        }
        if (read < 0) return Unmatched(code);

        // Same input stack (string[], int) and output (string). Keep labels and blocks.
        code[read].opcode = OpCodes.Call;
        code[read].operand = AccessTools.Method(typeof(PriorityLayoutPreview), nameof(ReadEmployee));
        return code;
    }

    private static IEnumerable<CodeInstruction> Unmatched(List<CodeInstruction> code)
    {
        BetterSupermarketPlugin.Log?.LogWarning("Employee priority preview changed. Roster bounds patch not applied.");
        return code;
    }
}
