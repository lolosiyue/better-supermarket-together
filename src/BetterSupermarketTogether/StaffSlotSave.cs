using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BetterSupermarketTogether;

// The game loads a shop through NetworkSpawner, then writes the active ES3 cache
// at settlement or autosave. Keep unsaved purchases in the same session as funds.
internal static class StaffSlotSave
{
    internal const int Maximum = 100;
    // 1.10.1 wrote roster guesses to ExtraSlotsPurchased. That key is not a purchase receipt.
    internal const string Key = "BetterSupermarketTogether.PaidExtraSlots";
    internal static string ImportFile;
    // The public Mirror command is queued even on a local host. Use the same
    // server handler so the debit and the receipt happen in one host tick.
    private static readonly MethodInfo Debit = typeof(GameData).GetMethod(
        "UserCode_CmdAlterFundsWithoutExperience__Single", BindingFlags.Instance | BindingFlags.NonPublic,
        null, new[] {typeof(float)}, null);
    private const string AutoFile = "Autosaves/Autosave001.es3";
    private static GameData _owner;
    private static string _shop;
    private static int? _saved;
    private static bool _ready, _invalid, _autosave, _loaded;
    internal static int Purchased { get; private set; }

    private static string Current => FsmVariables.GlobalVariables.GetFsmString("CurrentFilename")?.Value;
    private static string Full(string name) => Path.GetFullPath(Path.Combine(Application.persistentDataPath, name));
    private static bool Same(string a, string b) => !string.IsNullOrWhiteSpace(a) &&
        !string.IsNullOrWhiteSpace(b) && string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);

    internal static void Close(GameData owner)
    {
        if (!ReferenceEquals(owner, _owner)) return;
        _owner = null;
        _shop = null;
        _saved = null;
        _ready = _invalid = _autosave = _loaded = false;
        Purchased = 0;
    }

    internal static void Open(GameData game)
    {
        Close(_owner);
        if (game == null || !BetterSupermarketPlugin.IsHost) return;
        _owner = game;
        _shop = Current;
        _autosave = FsmVariables.GlobalVariables.GetFsmBool("LoadingFromAutosave")?.Value == true;
        _loaded = ReadCache();
    }

    private static bool ReadCache()
    {
        if (_invalid || string.IsNullOrWhiteSpace(_shop)) return false;
        try
        {
            string path = Application.persistentDataPath + "/" + (_autosave ? AutoFile : _shop);
            if (!ES3File.cachedFiles.TryGetValue(path, out var file)) return false;
            if (_autosave && !Same(file.Load<string>("autosaveOriginalFilename", ""), _shop)) return false;
            if (!file.KeyExists(Key))
            {
                _saved = ImportConfirmedCount(path);
                return true;
            }
            int value = file.Load<int>(Key);
            if (value < 0 || value > Maximum) throw new InvalidDataException("Invalid staff slot count.");
            _saved = value;
            return true;
        }
        catch (Exception error)
        {
            _invalid = true;
            BetterSupermarketPlugin.Log.LogWarning("Staff slot record could not be read. Purchases disabled for this load. " + error.Message);
            return false;
        }
    }

    // Optional local recovery of known old purchases. A filename alone can be reused
    // for a new game. Never apply an import to different save contents.
    private static int? ImportConfirmedCount(string path)
    {
        if (string.IsNullOrEmpty(ImportFile) || !File.Exists(ImportFile)) return null;
        foreach (string line in File.ReadAllLines(ImportFile))
        {
            var fields = line.Split('|');
            if (fields.Length != 3 || !string.Equals(fields[0], Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)
                || fields[1].Length != 64 || !int.TryParse(fields[2], out int count) || count < 0 || count > Maximum) continue;
            using var hash = SHA256.Create();
            using var stream = File.OpenRead(path);
            var digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
            if (string.Equals(fields[1], digest, StringComparison.OrdinalIgnoreCase)) return count;
        }
        return null;
    }

    private static bool Active => _owner != null && _owner == GameData.Instance && _owner.isServer &&
        BetterSupermarketPlugin.IsHost && Same(_shop, Current);

    internal static bool Bind(NPC_Manager npc)
    {
        if (npc == null || !npc.isServer || !npc.initialEmployeesSpawnIsFinished || !BetterSupermarketPlugin.IsHost)
            return false;
        if (_owner == null || _owner != GameData.Instance) Open(GameData.Instance);
        if (string.IsNullOrWhiteSpace(_shop)) _shop = Current;
        if (!Active || _invalid) return false;
        if (_ready) return true;
        if (!_loaded && !ReadCache()) return false;
        // The native hiring cap, current roster and backing array lengths are
        // independent of this shop's paid MOD upgrades.
        Purchased = _saved ?? 0;
        _ready = true;
        BetterSupermarketPlugin.Log.LogInfo($"Staff slots: purchased={Purchased}, source={(_saved.HasValue ? "receipt" : "new")}, autosave={_autosave}.");
        return true;
    }

    internal static int Price(int baseCost) => baseCost * (Purchased + 1);

    internal static bool Buy(int baseCost, out int cost)
    {
        cost = Price(baseCost);
        if (!Active || !_ready || Purchased >= Maximum || cost <= 0 || !(_owner.gameFunds >= cost)) return false;
        if (Debit == null) return false;
        float before = _owner.gameFunds;
        try { Debit.Invoke(_owner, new object[] { -(float)cost }); }
        catch (TargetInvocationException error)
        {
            BetterSupermarketPlugin.Log.LogWarning("Staff debit: " + error.GetBaseException().Message);
        }
        if (!(_owner.gameFunds < before)) return false;
        Purchased++;
        return true;
    }

    internal static void BeforeStore(ES3Settings settings)
    {
        if (!_ready || settings == null || !BetterSupermarketPlugin.IsHost) return;
        try
        {
            if (!Active || !ES3File.cachedFiles.TryGetValue(settings.path, out var file)) return;
            bool automatic = Same(settings.path, AutoFile);
            if (automatic ? !Same(file.Load<string>("autosaveOriginalFilename", ""), _shop) : !Same(settings.path, _shop))
                return;
            // Add one key to the cache the game is about to flush, without a second disk write.
            file.Save(Key, Purchased);
        }
        catch (Exception error)
        {
            BetterSupermarketPlugin.Log.LogWarning("Staff slots could not be included in this save. " + error.Message);
        }
    }
}

[HarmonyPatch(typeof(NetworkSpawner), "OnStartServer")]
internal static class StaffSlotLoadPatch
{
    private static void Postfix(NetworkSpawner __instance)
    {
        if (BetterSupermarketPlugin.IsHost) StaffSlotSave.Open(__instance.GetComponent<GameData>());
    }
}

[HarmonyPatch(typeof(ES3File), "Store")]
internal static class StaffSlotStorePatch
{
    private static void Prefix(ES3Settings __0) => StaffSlotSave.BeforeStore(__0);
}
