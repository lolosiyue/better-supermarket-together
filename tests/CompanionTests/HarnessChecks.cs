using System.Diagnostics;
using System.Runtime.CompilerServices;
using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

internal static class HarnessChecks
{
    private static string ThisFile([CallerFilePath] string file = "") => file;

    internal static void Run(Action<bool, string> check)
    {
        check(CompanionHarnessClient.TryEndpoint("http://127.0.0.1:8791", out var a) && a.ToString() == "http://127.0.0.1:8791/"
            && CompanionHarnessClient.TryEndpoint("http://localhost:9000/", out _), "loopback http bridge URLs are accepted");
        check(!CompanionHarnessClient.TryEndpoint("https://127.0.0.1:8791", out _) && !CompanionHarnessClient.TryEndpoint("http://192.168.1.5:8791", out _)
            && !CompanionHarnessClient.TryEndpoint("http://user:pw@127.0.0.1:8791", out _) && !CompanionHarnessClient.TryEndpoint("nonsense", out _),
            "the bridge never leaves this machine");

        string dir = Path.Combine(Path.GetTempPath(), "bst-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string tokenFile = Path.Combine(dir, "token");
            check(CompanionHarnessClient.ReadToken(tokenFile) == null, "missing token file is reported as no token");
            File.WriteAllText(tokenFile, " short ");
            check(CompanionHarnessClient.ReadToken(tokenFile) == null, "too-short tokens are rejected");
            File.WriteAllText(tokenFile, new string('a', 48) + "\n");
            check(CompanionHarnessClient.ReadToken(tokenFile) == new string('a', 48), "token file is trimmed");
        }
        finally { Directory.Delete(dir, true); }

        var tools = CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools());
        var names = tools.Select(x => (string)x["name"]!).ToList();
        check(!names.Contains("set_autonomy") && names.Contains("assign_staff") && names.Contains("assistant_task") && names.All(x => System.Text.RegularExpressions.Regex.IsMatch(x, "^[a-z_]{1,48}$")),
            "harness gets the game tools except built-in autonomy, with bridge-safe names");
        check(!names.Contains("remember") && !names.Contains("forget_memory") && names.Contains("set_behavior") && names.Contains("reset_behavior")
            && tools.All(x => x["parameters"] is JObject), "only body settings live in the game and every tool keeps its schema");
        check(!CompanionHarnessProtocol.Offered("set_autonomy") && CompanionHarnessProtocol.Offered("inspect_shop") && !CompanionHarnessProtocol.Offered(""), "offered tool filter");

        var call = CompanionHarnessProtocol.Call("abc", "inspect_shop", new JObject { ["query"] = "milk", ["offset"] = 0 });
        check(CompanionProtocol.ValidateCall(call, out string tool, out JObject args) && tool == "inspect_shop" && (string)args["query"]! == "milk",
            "harness tool calls pass game-side validation");
        check(!CompanionProtocol.ValidateCall(CompanionHarnessProtocol.Call("x", "inspect_shop", new JObject { ["query"] = 5 }), out _, out _)
            && new CompanionToolBudget().AcceptHarness(new JArray(call)), "malformed harness arguments are rejected; valid ones fit the budget");

        double i;
        check(CompanionHarnessProtocol.MoodEmotion(85, out i) == "happy" && i > .4 && CompanionHarnessProtocol.MoodEmotion(70, out i) == "happy" && i < .3
            && CompanionHarnessProtocol.MoodEmotion(50, out i) == null && CompanionHarnessProtocol.MoodEmotion(30, out i) == "sad"
            && CompanionHarnessProtocol.MoodEmotion(10, out i) == "sad" && i > .3 && CompanionHarnessProtocol.MoodEmotion(double.NaN, out _) == null,
            "soul mood bands map to resting faces");

        EndToEnd(check);
    }

    // C# client against the real Node bridge core: hello, chat, long poll, tool round-trip, auth.
    private static void EndToEnd(Action<bool, string> check)
    {
        string script = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "harness-bridge", "test", "e2e-server.mjs"));
        if (!File.Exists(script) && !File.Exists(Path.Combine(Path.GetDirectoryName(script)!, "..", "package.json")))
        {
            Console.WriteLine("SKIP harness end-to-end: run git submodule update --init -- harness-bridge to install the bridge");
            return;
        }
        string token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        Process node;
        try
        {
            node = Process.Start(new ProcessStartInfo("node", $"\"{script}\" {token}") { RedirectStandardOutput = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true })!;
        }
        catch (Exception) { Console.WriteLine("SKIP harness end-to-end: node is not available"); return; }
        using (node)
        using (var client = new CompanionHarnessClient())
        {
            try
            {
                string line = node.StandardOutput.ReadLine() ?? "";
                check(line.StartsWith("PORT "), "node bridge started");
                string url = "http://127.0.0.1:" + line.Substring(5).Trim();

                check(client.Configure(url, "wrong-token-" + new string('x', 30)), "client accepts the configuration");
                var refused = client.Post("hello", new JObject { ["tools"] = new JArray() }).GetAwaiter().GetResult();
                check(refused == null && !client.Online && client.LastError == "HTTP 403", "a wrong token is refused and leaves the client offline");

                check(client.Configure(url, token), "client reconfigures with the right token");
                var hello = client.Post("hello", new JObject { ["tools"] = CompanionHarnessProtocol.ToolList(CompanionProtocol.Tools()) }).GetAwaiter().GetResult();
                check(hello != null && (bool)hello["ok"]! && client.Bound && client.Online, "hello reaches the bridge and reports the bound session");
                var unbound = client.Post("event", new JObject { ["text"] = "打烊了" }).GetAwaiter().GetResult();
                check((string)unbound!["reason"]! == "unbound", "bridge refusals come back with a reason");

                client.EnsurePolling();
                check(client.Polling, "long poll running");
                check(CompanionChatPolicy.TryParse("牛奶", CompanionChatPolicy.DefaultAliases, Array.Empty<string>(), out var prompt),
                    "native chat without a mention is a Harness message");
                var chat = client.Post("chat", new JObject { ["text"] = prompt, ["player"] = "test" }).GetAwaiter().GetResult();
                check(chat != null && (bool)chat["ok"]!, "chat accepted");

                var seen = new List<JObject>();
                var deadline = DateTime.UtcNow.AddSeconds(10);
                JObject? toolEvent = null;
                while (DateTime.UtcNow < deadline && !seen.Any(x => ((string?)x["text"])?.StartsWith("tool:") == true))
                {
                    while (client.TryDequeue(out var item))
                    {
                        seen.Add(item);
                        if ((string?)item["type"] == "tool")
                        {
                            toolEvent = item;
                            // The game answers the tool call the same way TickHarness does.
                            client.Post("tool-result", new JObject { ["id"] = item["id"], ["ok"] = true, ["result"] = "牛奶 2 瓶" }).GetAwaiter().GetResult();
                        }
                    }
                    Thread.Sleep(50);
                }
                check(seen.Any(x => (string?)x["type"] == "reply" && (string?)x["text"] == "[happy] 收到：牛奶"), "her reply arrives through the long poll");
                check(seen.Any(x => (string?)x["type"] == "mood" && (double?)x["mood"] == 83), "mood updates arrive");
                check(toolEvent != null && (string?)toolEvent["name"] == "inspect_shop" && (string?)toolEvent["args"]?["query"] == "牛奶", "tool calls carry name and arguments");
                check(seen.Any(x => (string?)x["text"] == "tool:ok:牛奶 2 瓶"), "the game's tool result returns to the harness");
                client.Stop();
                check(!client.Polling && !client.Online && client.Pending == 0 && !client.Bound, "stop clears the connection state");
                client.EnsurePolling();
                check(!client.Polling && client.Post("chat", new JObject()).GetAwaiter().GetResult() == null, "stopped bridge cannot use stale credentials");
                check(client.Configure(url, token) && client.Post("hello", new JObject()).GetAwaiter().GetResult() != null, "reconnecting with unchanged bridge settings works");
                client.EnsurePolling();
                var second = client.Post("chat", new JObject { ["text"] = "雞蛋" }).GetAwaiter().GetResult();
                check(second != null && (bool?)second["ok"] == true && client.Bound, "chat can be delivered before the next bound-state refresh");
                check(SpinWait.SpinUntil(() => client.Pending > 0, 5000) && client.TryDequeue(out var first)
                    && (string)first["text"] == "[happy] 收到：雞蛋", "reopening the same bridge does not replay old replies or commands");
                client.Stop();

                // A new game process has no previous cursor. Leave the Node process running
                // with previous replies, mood changes and tools still in its queue.
                using var fresh = new CompanionHarnessClient();
                check(fresh.Configure(url, token), "fresh game connects to the existing bridge");
                fresh.EnsurePolling();
                var sent = fresh.Post("chat", new JObject { ["text"] = "麵包" }).GetAwaiter().GetResult();
                check((bool?)sent?["ok"] == true, "first chat during startup is delivered");
                check(SpinWait.SpinUntil(() => fresh.Pending >= 3, 5000), "first live reply, mood and tool arrive");
                var current = new List<JObject>();
                while (fresh.TryDequeue(out var next)) current.Add(next);
                check(current.Count == 3 && (string?)current[0]["text"] == "[happy] 收到：麵包"
                    && (string?)current[1]["type"] == "mood" && (string?)current[2]["args"]?["query"] == "麵包",
                    "a fresh game skips all previous replies and jobs without losing the first new turn");
            }
            finally
            {
                try { node.StandardInput.Close(); if (!node.WaitForExit(3000)) node.Kill(); } catch (Exception) { }
            }
        }
    }
}
