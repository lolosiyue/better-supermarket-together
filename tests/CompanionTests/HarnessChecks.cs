using System.Diagnostics;
using System.Runtime.CompilerServices;
using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

internal static class HarnessChecks
{
    private static string ThisFile([CallerFilePath] string file = "") => file;

    private static void CheckMeshData(Action<bool, string> check)
    {
        static bool Invalid(Action read)
        {
            try { read(); return false; }
            catch (IOException) { return true; }
        }
        var u8 = new CompanionMeshAccessor(new byte[]{8,0,1,2,9},1,0,3,0,0,3,5121,1,false);
        check(u8.Triangles(3).SequenceEqual(new[]{2,1,0}), "8-bit triangle winding");
        var u16 = new CompanionMeshAccessor(new byte[]{5,9,0,0,3,1,9,9,7,0,9,9,0,0},1,1,12,2,4,3,5123,1,false);
        check(u16.Triangles(260).SequenceEqual(new[]{0,7,259}), "16-bit indices preserve offsets and stride");
        var packed = new uint[]{0,256,34612,65537,192,16777217}.SelectMany(x=>BitConverter.GetBytes(x)).ToArray();
        var u32 = new CompanionMeshAccessor(packed,0,0,24,0,0,6,5125,1,false);
        check(u32.Triangles(16777218).SequenceEqual(new[]{34612,256,0,16777217,192,65537}),
              "Tide Star 32-bit triangle indices keep all bits and reverse each face once");
        check(CompanionMeshAccessor.UsesOutlineCulling(false) && !CompanionMeshAccessor.UsesOutlineCulling(true),
              "Tide Star culls its reverse shell");
        check(!CompanionMeshAccessor.NeedsBackfaces(false,false) && !CompanionMeshAccessor.NeedsBackfaces(false,true)
              && !CompanionMeshAccessor.NeedsBackfaces(true,true) && CompanionMeshAccessor.NeedsBackfaces(true,false),
              "only two-sided materials on fixed culling shaders need reverse triangles");
        check(u8.Triangles(3,true).SequenceEqual(new[]{2,1,0,0,1,2}), "8-bit backfaces share the original vertices");
        check(u16.Triangles(260,true).SequenceEqual(new[]{0,7,259,259,7,0}), "backfaces honour 16-bit offsets and stride");
        check(u32.Triangles(16777218,true).SequenceEqual(new[]{34612,256,0,16777217,192,65537,0,256,34612,65537,192,16777217}),
              "fallback reverses each face independently without truncating indices");
        check(Invalid(()=>u32.Triangles(16777217,true)), "fallback rejects indices outside the mesh");
        check(Invalid(()=>u32.Triangles(16777217)), "index equal to vertex count rejected");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,23,0,0,6,5125,1,false)), "truncated index view rejected");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,24,0,2,6,5125,1,false)), "overlapping index stride rejected");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,24,0,int.MaxValue-3,int.MaxValue,5125,1,false)),
              "accessor size overflow cannot wrap around");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,24,0,0,5,5125,1,false).Triangles(10)),
              "incomplete triangle rejected");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,24,0,0,6,5126,1,false).Triangles(10)),
              "floating point indices rejected");
        check(Invalid(()=>new CompanionMeshAccessor(packed,0,0,24,0,0,6,5123,1,true).Triangles(10)),
              "normalized triangle indices rejected");
        var weights = new CompanionMeshAccessor(new byte[]{0,255,64,0,0,0,255,255},0,0,8,0,0,2,5121,4,true);
        var colors = new CompanionMeshAccessor(new byte[]{0,0,0xff,0xff,0,0x80,0,0},0,0,8,0,0,1,5123,4,true);
        check(weights.Read(0,1)==1 && weights.Read(0,2)==64f/255 && colors.Read(0,2)==32768f/65535,
              "integer normalization for skin and attribute data");
        check(Invalid(()=>weights.Read(-1,0)) && Invalid(()=>weights.Read(2,0)) && Invalid(()=>weights.Read(0,4)),
              "invalid component or row rejected");
    }

    internal static void Run(Action<bool, string> check)
    {
        CheckMeshData(check);
        FaceAtlasChecks.Run(check);
        check(CompanionHarnessClient.TryEndpoint("http://127.0.0.1:8791", out var a) && a.ToString() == "http://127.0.0.1:8791/"
            && CompanionHarnessClient.TryEndpoint("http://localhost:9000/", out _), "loopback http bridge URLs are accepted");
        check(!CompanionHarnessClient.TryEndpoint("https://127.0.0.1:8791", out _) && !CompanionHarnessClient.TryEndpoint("http://192.168.1.5:8791", out _)
            && !CompanionHarnessClient.TryEndpoint("http://user:pw@127.0.0.1:8791", out _) && !CompanionHarnessClient.TryEndpoint("nonsense", out _),
            "the bridge never leaves this machine");

        string dir = Path.Combine(Path.GetTempPath(), "bst-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "shop.json");
            var shop = CompanionMemory.Load(path);
            var consent = new HarnessConsent();
            check(!shop.HarnessEnabled && !shop.HarnessInitiative, "fresh store stays local");
            File.WriteAllText(path, "{\"HarnessInitiative\":true,\"EmployeeName\":\"A\",\"OldData\":42}");
            shop = CompanionMemory.Load(path);
            check(!shop.HarnessEnabled && !shop.HarnessInitiative && shop.EmployeeName == "A", "legacy initiative is not consent");
            check(!consent.Toggle(shop, 1) && !shop.HarnessEnabled && consent.Confirming(15.9f), "first click only explains sharing");
            check(!consent.Toggle(shop, 1.2f) && !shop.HarnessEnabled, "double-click is not informed consent");
            check(!consent.Toggle(shop, 16) && !shop.HarnessEnabled, "confirmation expires at 15 seconds");
            consent.Cancel();
            check(!consent.Toggle(shop, 17) && !shop.HarnessEnabled, "leaving the panel cancels consent");
            check(consent.Toggle(shop, 18) && shop.HarnessEnabled && !shop.HarnessInitiative, "link alone cannot start initiative");
            shop.HarnessInitiative = true;
            shop.Save(path);
            shop = CompanionMemory.Load(path);
            check(shop.HarnessEnabled && shop.HarnessInitiative && (int)JObject.Parse(File.ReadAllText(path))["OldData"]==42, "per-shop consent and legacy data survive reload");
            check(!CompanionMemory.Load(Path.Combine(dir, "other.json")).HarnessEnabled, "new store does not inherit sharing");
            check(consent.Toggle(shop, 19) && !shop.HarnessEnabled && !shop.HarnessInitiative, "disconnect also revokes initiative");
            shop.Save(path);
            check(!CompanionMemory.Load(path).HarnessEnabled && !consent.Confirming(19), "revocation persists");
            var model = Path.Combine(dir, "DeepSeek-chan.vrm");
            check(!CompanionModelFile.Available(model) && !File.Exists(model), "missing VRM selects the native appearance without downloading");
            File.WriteAllText(model, "git-lfs pointer");
            bool rejected = false;
            try { CompanionModelFile.ReadVerified(model); } catch (IOException) { rejected = true; }
            check(rejected, "incomplete model is rejected before parsing");
            using (var file = File.OpenWrite(model)) file.SetLength(CompanionModelFile.StarBytes);
            rejected = false;
            try { CompanionModelFile.ReadVerified(model); } catch (IOException) { rejected = true; }
            check(rejected, "wrong hash with correct model length is rejected");
            foreach(int length in new[]{ 33616628, 24758532, 40786128, CompanionModelFile.StarBytes-1, CompanionModelFile.StarBytes+1 }) {
                using(var file=File.OpenWrite(model)) file.SetLength(length);
                rejected=false;
                try { CompanionModelFile.ReadVerified(model); } catch(IOException){rejected=true;}
                check(rejected, "unrecognized VRM rejected before loading: "+length);
            }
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
