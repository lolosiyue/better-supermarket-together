using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

// The companion visits storage, then the research station. Debit the original slot at
// hand-in only, so cancellation, dismissal and saving in transit never lose a product.
internal sealed class CompanionResearch
{
    private static readonly System.Reflection.MethodInfo SubmitProduct =
        AccessTools.Method(typeof(ManufacturingResearch), "UserCode_CmdAssignProductForResearching__Int32");
    private ManufacturingResearch _machine;
    private Data_Container _source;
    private int _pair, _product, _recipe;
    internal int Product => _product;
    private Vector3 _pickup, _destination;
    private bool _picked;
    private float _retryMove;
    private static NPC_Manager Manager => NPC_Manager.Instance;
    private static bool Idle(ManufacturingResearch machine) => machine != null && machine.isServer &&
        machine.isActiveAndEnabled && machine.assignedProductID < 0;

    private static ManufacturingResearch[] Machines() =>
        UnityEngine.Object.FindObjectsByType<ManufacturingResearch>(FindObjectsSortMode.InstanceID)
            .Where(x => x != null && x.isServer && x.isActiveAndEnabled).ToArray();

    private static Dictionary<int,int> Candidates()
    {
        var m = ManufacturingBase.Instance;
        return m == null || !m.isServer ? new Dictionary<int,int>() :
            CompanionResearchPolicy.Candidates(ProductionAutomation.BaseRecipes(m), m.unlockedBaseProducts);
    }

    private static string ProductName(int id)
    {
        string name = LocalizationManager.instance?.GetLocalizationString("product" + id);
        return string.IsNullOrWhiteSpace(name) || name == "LocError" ? "#" + id : CompanionProtocol.Limit(name, 60);
    }

    private static bool Usable(int id)
    {
        var catalog = ProductListing.Instance?.productsData;
        return id >= 0 && catalog != null && id < catalog.Length && catalog[id]?.productPrefab != null;
    }

    private static IEnumerable<Data_Container> Sources()
    {
        if (Manager?.storageOBJ == null) yield break;
        foreach (Transform child in Manager.storageOBJ.transform)
        {
            var source = child.GetComponent<Data_Container>();
            if (source != null && source.isServer && source.standSpot != null && source.productInfoArray != null) yield return source;
        }
    }

    private static Dictionary<int,int> Stock()
    {
        var stock = new Dictionary<int,int>();
        foreach (var source in Sources())
        {
            var a = source.productInfoArray;
            for (int p = 0; p + 1 < a.Length; p += 2)
                if (a[p] >= 0 && a[p + 1] > 0)
                    stock[a[p]] = (stock.TryGetValue(a[p], out int n) ? n : 0) + a[p + 1];
        }
        return stock;
    }

    internal static JObject Inspect(bool automatic)
    {
        var machines = Machines();
        var first = Candidates();
        var stock = Stock();
        var choices = CompanionResearchPolicy.Available(first, machines.Select(x => x.assignedProductID), stock, null)
            .Where(Usable).ToArray();
        var m = ManufacturingBase.Instance;
        return new JObject {
            ["auto"] = automatic, ["unlocked"] = m?.unlockedBaseProducts?.Count(x => x) ?? 0,
            ["open"] = GameData.Instance != null && GameData.Instance.isSupermarketOpen,
            ["stations"] = new JArray(machines.Select(x => new JObject {
                ["idle"] = Idle(x), ["product_id"] = x.assignedProductID,
                ["product"] = Idle(x) ? "" : ProductName(x.assignedProductID),
                ["seconds_remaining"] = Idle(x) ? 0 : Math.Ceiling(Math.Max(0, x.researchTime - x.elapsedResearchTime))
            })),
            ["eligible_count"] = choices.Length,
            ["materials"] = new JArray(choices.Take(48).Select(id => new JObject {
                ["product_id"] = id, ["product"] = ProductName(id), ["warehouse_units"] = stock[id],
                ["candidate_recipe_id"] = first[id], ["candidate_recipe"] = ProductionAutomation.ManufacturingName(first[id])
            })),
            ["missing_material_examples"] = new JArray(first.Keys.Where(id => !stock.ContainsKey(id) && Usable(id))
                .Take(12).Select(id => new JObject { ["product_id"] = id, ["product"] = ProductName(id) }))
        };
    }

    internal static ModText.Message Select(NPC_Info employee, int? requested, out CompanionResearch job)
    {
        job = null;
        if (employee == null || !BetterSupermarketPlugin.EnablePlugin || !BetterSupermarketPlugin.IsHost ||
            Manager == null || !Manager.isServer || SubmitProduct == null) return "研究機台尚未就緒。";
        var machines = Machines();
        if (machines.Length == 0) return "找不到研究機台。";
        if (!machines.Any(Idle)) return "研究機台正在使用中。";
        var first = Candidates();
        if (first.Count == 0) return "目前沒有可研究的未解鎖配方。";
        if (requested.HasValue && !first.ContainsKey(requested.Value)) return "這件商品沒有可解鎖的配方。";
        var stock = Stock();
        var products = CompanionResearchPolicy.Available(first, machines.Select(x => x.assignedProductID), stock, requested)
            .Where(Usable).ToList();
        if (products.Count == 0) return "倉庫沒有合適的素材，或對應配方已在研究中。";
        var route = new EmployeeNavigation(employee.gameObject);
        if (!route.Ready) return "員工不在可行走區域。";
        var sources = Sources().ToArray();
        foreach (int product in products)
        foreach (var source in sources)
        {
            var items = source.productInfoArray;
            for (int i = 0; i + 1 < items.Length; i += 2)
            {
                if (items[i] != product || items[i + 1] <= 0) continue;
                var from = source.standSpot.transform.position;
                if (!route.CanReach(from)) continue;
                foreach (var machine in machines.Where(Idle))
                {
                    var to = StationPoint(machine);
                    if (!route.CanTravel(from, to)) continue;
                    job = new CompanionResearch { _source = source, _pair = i, _machine = machine, _product = product,
                        _recipe = first[product], _pickup = from, _destination = to };
                    return null;
                }
            }
        }
        return "無法從倉庫走到研究機台。";
    }

    private static Vector3 StationPoint(ManufacturingResearch machine)
    {
        Vector3 point = machine.triggerOBJ != null ? machine.triggerOBJ.transform.position : machine.transform.position;
        point.y = machine.transform.position.y;
        return point;
    }

    private int Count()
    {
        var items = _source.productInfoArray;
        if (items == null || _pair + 1 >= items.Length) return -1;
        if (items[_pair] != _product && !(items[_pair] == -1 && items[_pair + 1] == -1)) return -1;
        return Math.Max(0, items[_pair + 1]);
    }

    private void SetCount(int count)
    {
        bool clear = count == 0 && _source.transform.Find("CanvasSigns") == null;
        _source.EmployeeUpdateArrayValuesStorage(_pair, clear ? -1 : _product, count == 0 ? -1 : count);
    }

    internal CompanionProgress Poll(NPC_Info employee, double elapsed, out ModText.Message detail)
    {
        detail = "素材或機台已變更，未投入商品。";
        if (!Idle(_machine) || _source == null || !_source.isServer || Manager?.storageOBJ == null ||
            _source.transform.parent != Manager.storageOBJ.transform || _source.standSpot == null ||
            (_source.standSpot.transform.position - _pickup).sqrMagnitude > .01f ||
            (StationPoint(_machine) - _destination).sqrMagnitude > .01f || Count() < 1)
            return CompanionProgress.Failed;

        var route = new EmployeeNavigation(employee.gameObject);
        var point = _picked ? _destination : _pickup;
        if (!route.Ready || elapsed > 180)
        { detail = "無法從倉庫走到研究機台。"; return CompanionProgress.Failed; }
        if (!route.IsAt(point))
        {
            if (Time.time >= _retryMove)
            {
                _retryMove = Time.time + 2;
                if (!route.MoveTo(point)) { detail = "無法從倉庫走到研究機台。"; return CompanionProgress.Failed; }
            }
            detail = new ModText.Message(_picked ? "送往研究機台：{0}" : "前往倉庫取樣：{0}", ProductName(_product));
            return CompanionProgress.Running;
        }
        if (!_picked)
        {
            _picked = true; _retryMove = 0;
            detail = new ModText.Message("送往研究機台：{0}", ProductName(_product));
            return CompanionProgress.Running;
        }
        var first = Candidates();
        if (!first.TryGetValue(_product, out int current) || current != _recipe || !Usable(_product) ||
            Machines().Any(x => first.TryGetValue(x.assignedProductID, out int busy) && busy == _recipe))
            return CompanionProgress.Failed;
        string product = ProductName(_product);
        if (!CompanionResearchPolicy.Submit(Count, SetCount,
            () => SubmitProduct.Invoke(_machine, new object[] { _product }),
            () => _machine != null && _machine.assignedProductID == _product))
        { detail = "研究機台未接受素材。"; return CompanionProgress.Failed; }
        detail = new ModText.Message("研究機台已收下 1 件{0}，等待研究結果。", product);
        return CompanionProgress.Complete;
    }
}

// The server sets the unlock flag immediately before notifying clients.
[HarmonyPatch(typeof(ManufacturingBase), "RpcRecipeExists")]
internal static class CompanionResearchResultPatch
{
    private static void Prefix(int __0)
    {
        if (BetterSupermarketPlugin.IsHost && BetterSupermarketPlugin.EnablePlugin)
            BetterSupermarketPlugin.Instance?.Companion?.RecipeUnlocked(__0);
    }
}
