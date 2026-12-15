using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

// Session-only mirror of the current day's interactions. The bridge persists them per shop.
internal sealed class CompanionVisitPolicy
{
    private readonly HashSet<string> _today = new HashSet<string>();
    private int _day = -1;
    private bool _reminded;
    private double _next;
    internal bool Ready(double now) => now >= _next;
    internal bool Yesterday { get; private set; }
    internal bool Promised => _today.Contains("promise");
    internal bool Finished => _today.Contains("highfive");
    internal bool Thanked => _today.Contains("thanks");
    internal bool Waved => _today.Contains("wave");

    internal static bool IsEmployeeClick(string sender, string target, string action) =>
        sender == "Interact_behaviour" && target == "Behaviour" && action == "Send_Data";

    internal void Day(int day)
    {
        if (_day == day) return;
        Yesterday = _day == day - 1 && Promised && Finished;
        _day = day;
        _today.Clear();
        _reminded = false;
        _next = 0;
    }

    internal void Merge(int day, JObject saved)
    {
        if (saved == null || _day != day || (int?)saved["day"] != day) return;
        if ((bool?)saved["yesterday"] == true) Yesterday = true;
        if (saved["actions"] is JArray actions)
            foreach (var value in actions)
                if (value.Type == JTokenType.String && Valid((string)value)) _today.Add((string)value);
    }

    internal bool Remind(bool closed)
    {
        if (!closed || !Promised || Finished || _reminded) return false;
        _reminded = true;
        return true;
    }

    private static bool Valid(string action) =>
        action == "wave" || action == "thanks" || action == "promise" || action == "highfive";

    internal bool Choose(string action, bool closed, bool handsFree, double now, out bool first)
    {
        first = false;
        if (!Valid(action) || !Ready(now) || action == "promise" && (closed || Promised) ||
            action == "highfive" && (!closed || !handsFree || Finished)) return false;
        first = _today.Add(action);
        _next = now + 2.5;
        return true;
    }
}
