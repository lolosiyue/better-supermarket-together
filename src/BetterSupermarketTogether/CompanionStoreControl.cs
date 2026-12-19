using System;

namespace BetterSupermarketTogether;

// GameData.WorkingDayControl closes the store and stops the clock together.
// Never clear its open flag before that transition.
internal static class CompanionStoreControl
{
    private static GameData Data => GameData.Instance;
    private static string Clock(float t)
    {
        int h = (int)Math.Floor(t) % 24;
        int m = (int)Math.Floor((t - (float)Math.Floor(t)) * 60f);
        return h.ToString("00") + ":" + m.ToString("00");
    }

    private static bool CanEnd(GameData d) => d != null && d.timeOfDay >= 22.5f && d.timeOfDay < 24f && !d.isSupermarketOpen;

    internal static string Run(string action)
    {
        var d = Data;
        if (d == null) return "商店還沒載入。";
        if (!(d.timeOfDay >= 0f && d.timeOfDay < 24f)) return "商店時間尚未同步，請稍後再試。";
        if (action == "status")
        {
            return "第 " + d.gameDay + " 天 " + Clock(d.timeOfDay) + "，" +
                (d.isSupermarketOpen ? "營業中" : "未開店") + "；" +
                (CanEnd(d) ? "可以下一天。" : "請等原版遊戲打烊後再換日。");
        }
        if (!BetterSupermarketPlugin.EnablePlugin || !BetterSupermarketPlugin.IsHost || !d.isServer)
            return "只有房主在主機模式可以控制商店。";
        if (action == "open")
        {
            if (d.isSupermarketOpen) return "店已經開著了。";
            if (d.timeOfDay >= 22.5f) return "今天已到打烊時間，請等下一天再開店。";
            d.CmdOpenSupermarket();
            return d.isSupermarketOpen ? "已開店。" : "已送出開店要求，請稍後查詢營業狀態。";
        }
        if (action == "next_day")
        {
            if (!CanEnd(d)) return "現在 " + Clock(d.timeOfDay) + "，請等原版遊戲於 22:30 自動打烊後再換日。";
            d.CmdEndDayFromButton();
            return "已送出下一天，遊戲正在結算換日。";
        }
        return "未知的商店操作。";
    }
}
