using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

// The game exposes no writable flag here. A regression that tries to change it
// instead of waiting for the native transition also fails at compile time.
internal sealed class GameData
{
    internal static GameData Instance;
    internal bool isServer = true;
    internal int gameDay = 136;
    internal float gameFunds;
    internal bool rejectDebit;
    private void UserCode_CmdAlterFundsWithoutExperience__Single(float change)
    {
        if (!rejectDebit) gameFunds+=change;
    }
    internal float timeOfDay { get; private set; } = 8f;
    internal bool isSupermarketOpen { get; private set; }
    internal int OpenRequests, DayRequests;
    internal float Factor { get; private set; } = 50f;
    internal void CmdOpenSupermarket() => OpenRequests++;
    internal void CmdEndDayFromButton() => DayRequests++;
    internal void SetBoundaryClock(float value) => timeOfDay=value;
    internal void AcceptOpen() { isSupermarketOpen = true; Factor = 1; }

    // Relevant FixedUpdate and WorkingDayControl branches from the installed game.
    internal void Tick(float hours)
    {
        if (Factor < 10f) timeOfDay += hours;
        if (timeOfDay > 22.5f && isSupermarketOpen) { isSupermarketOpen = false; Factor = 50f; }
        if (timeOfDay > 24f) timeOfDay = 0f;
    }
}

internal static class StoreClockChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var game = GameData.Instance = new GameData();
        bool saved = Mirror.NetworkServer.active;
        try
        {
            Mirror.NetworkServer.active = true;
            var tool = CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools())
                .Single(t => (string)t["name"] == "store_control");
            check(tool["parameters"]["properties"]["action"]["enum"].Values<string>()
                .SequenceEqual(new[] { "status", "open", "next_day" }), "Harness publishes exactly three store operations");
            JObject Call(string action) => CompanionHarnessProtocol.Call("store", "store_control", new JObject { ["action"] = action });
            check(new[]{"status","open","next_day"}.All(a=>CompanionProtocol.ValidateCall(Call(a),out _,out _)), "supported store actions validate");
            check(!CompanionProtocol.ValidateCall(Call("close"),out _,out _) &&
                !new CompanionToolBudget().AcceptHarness(new JArray(Call("close"))), "old early-close calls fail validation and dispatch");
            check(CompanionStoreControl.Run("open").Contains("已送出") && game.OpenRequests == 1, "asynchronous opening waits for status confirmation");
            game.AcceptOpen();
            game.Tick(1.27f);
            CompanionStoreControl.Run("close");
            check(game.isSupermarketOpen && game.Factor == 1 && CompanionStoreControl.Run("status").Contains("09:16"),
                "day 136 replay: obsolete command at 09:16 leaves store open");
            game.Tick(13f);
            CompanionStoreControl.Run("next_day");
            check(game.DayRequests == 0 && game.isSupermarketOpen,"no day transition during evening trading");
            game.Tick(.2302f);
            float stoppedAt = game.timeOfDay;
            game.Tick(2f);
            check(game.timeOfDay == stoppedAt && game.Factor == 50 && !game.isSupermarketOpen &&
                CompanionStoreControl.Run("status").Contains("22:30"), "native closure freezes display at 22:30 without rollover");
            CompanionStoreControl.Run("open");
            check(game.OpenRequests == 1, "Harness cannot reopen after 22:30");
            CompanionStoreControl.Run("next_day");
            check(game.DayRequests == 1, "native settlement remains available after closing");
            Mirror.NetworkServer.active = false;
            CompanionStoreControl.Run("next_day");
            check(game.DayRequests == 1,"client cannot settle host store");
        }
        finally { Mirror.NetworkServer.active = saved; GameData.Instance = null; }
    }
}
