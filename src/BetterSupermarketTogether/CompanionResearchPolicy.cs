using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

// The game scans locked base recipes in index order, and stops on the first match.
internal static class CompanionResearchPolicy
{
    internal static Dictionary<int,int> Candidates(string[] recipes, bool[] unlocked)
    {
        var first = new Dictionary<int,int>();
        if (recipes == null || unlocked == null) return first;
        for (int i = 0; i < Math.Min(recipes.Length, unlocked.Length); i++)
        {
            if (unlocked[i] || string.IsNullOrWhiteSpace(recipes[i])) continue;
            foreach (string token in recipes[i].Split('|', '-'))
                if (int.TryParse(token, out int id) && id >= 0 && id != 999 && !first.ContainsKey(id))
                    first.Add(id, i);
        }
        return first;
    }

    internal static IEnumerable<int> Available(Dictionary<int,int> first, IEnumerable<int> inProgress,
        Dictionary<int,int> stock, int? requested)
    {
        var busy = new HashSet<int>(inProgress.Where(first.ContainsKey).Select(id => first[id]));
        return first.Keys.Where(id => (!requested.HasValue || requested.Value == id) &&
            !busy.Contains(first[id]) && stock.TryGetValue(id, out int count) && count > 0)
            .OrderByDescending(id => stock[id]).ThenBy(id => id);
    }

    internal static bool Valid(JObject args)
    {
        if (args?["action"]?.Type != JTokenType.String) return false;
        switch ((string)args["action"])
        {
            case "inspect":
            case "auto":
            case "stop": return args.Count == 1;
            case "start":
                return args.Count == 1 || args.Count == 2 && args["product_id"]?.Type == JTokenType.Integer &&
                    int.TryParse(args["product_id"].ToString(), out int id) && id >= 0 && id != 999 && id <= 99999;
            default: return false;
        }
    }

    // Executed synchronously on the host. Server state decides the result even if an RPC throws.
    internal static bool Submit(Func<int> count, Action<int> setCount, Action start, Func<bool> accepted)
    {
        int before = count();
        if (before <= 0 || accepted()) return false;
        try
        {
            setCount(before - 1);
            if (count() != before - 1) return false;
            start();
        }
        catch (Exception) { /* Check the committed server state below. */ }
        finally
        {
            if (!accepted() && count() == before - 1) setCount(before);
        }
        return accepted();
    }
}
