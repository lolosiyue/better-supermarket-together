using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

// Loopback client for the dsh-supermarket-bridge harness plugin. No Unity types: network work runs
// on background tasks and every inbound event is queued for the main thread to drain.
internal sealed class CompanionHarnessClient : IDisposable
{
    private readonly HttpClient _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };
    private readonly ConcurrentQueue<JObject> _inbox = new ConcurrentQueue<JObject>();
    private CancellationTokenSource _poll;
    private Uri _base;
    private string _token;
    private Uri _cursorEndpoint;
    private long _after;
    private long _lastOkTicks;
    internal const int PollTimeoutSeconds = 35, PostTimeoutSeconds = 15;
    internal static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(45);
    internal volatile bool Bound;
    internal volatile string LastError;

    internal bool Online => DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastOkTicks) < OnlineWindow.Ticks;
    internal bool Polling => _poll != null && !_poll.IsCancellationRequested;
    internal int Pending => _inbox.Count;

    // Only plain-http loopback addresses are accepted; the bridge never leaves this machine.
    internal static bool TryEndpoint(string url, out Uri endpoint)
    {
        endpoint = null;
        if (!Uri.TryCreate((url ?? "").Trim().TrimEnd('/') + "/", UriKind.Absolute, out var parsed)) return false;
        if (parsed.Scheme != Uri.UriSchemeHttp || !parsed.IsLoopback || !string.IsNullOrEmpty(parsed.UserInfo)) return false;
        endpoint = parsed; return true;
    }

    internal static string DefaultTokenPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dsh", "plugin-data", "dsh-supermarket-bridge", "token");

    internal static string ReadToken(string path)
    {
        try
        {
            var info = new FileInfo(string.IsNullOrWhiteSpace(path) ? DefaultTokenPath() : path);
            if (!info.Exists || info.Length > 512) return null;
            string token = File.ReadAllText(info.FullName).Trim();
            return token.Length >= 16 ? token : null;
        }
        catch (Exception) { return null; }
    }

    // Returns false when the endpoint or token is unusable; a change restarts polling.
    internal bool Configure(string url, string token)
    {
        if (!TryEndpoint(url, out var endpoint) || string.IsNullOrEmpty(token)) { Stop(); LastError = "config"; return false; }
        if (_base == endpoint && _token == token) return true;
        Stop();
        // The bridge retains events across shop reloads. Keep the cursor on reconnect.
        if (_cursorEndpoint != endpoint) { _cursorEndpoint = endpoint; _after = 0; }
        _base = endpoint;
        _token = token;
        return true;
    }

    internal void EnsurePolling()
    {
        if (_base == null || Polling) return;
        _poll = new CancellationTokenSource();
        var token = _poll.Token;
        Task.Run(() => PollLoop(token));
    }

    private async Task PollLoop(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var response = await Request(HttpMethod.Get, "poll?after=" + _after, null, PollTimeoutSeconds, stop).ConfigureAwait(false);
                if (stop.IsCancellationRequested) return;
                if (response == null) { await Task.Delay(3000, stop).ConfigureAwait(false); continue; }
                foreach (var item in response["events"] as JArray ?? new JArray())
                    if (item is JObject value && _inbox.Count < 256) _inbox.Enqueue(value);
                long next = (long?)response["next"] ?? _after;
                _after = next < 0 ? 0 : next;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception error) { LastError = error.GetType().Name; try { await Task.Delay(3000, stop).ConfigureAwait(false); } catch (OperationCanceledException) { return; } }
        }
    }

    internal bool TryDequeue(out JObject value) => _inbox.TryDequeue(out value);

    internal Task<JObject> Post(string route, JObject body) =>
        _base == null ? Task.FromResult<JObject>(null) : Request(HttpMethod.Post, route, body, PostTimeoutSeconds, CancellationToken.None);

    private async Task<JObject> Request(HttpMethod method, string route, JObject body, int seconds, CancellationToken stop)
    {
        Uri root = _base; string token = _token;
        if (root == null) return null;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop))
        using (var request = new HttpRequestMessage(method, new Uri(root, route)))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
            request.Headers.Add("x-bridge-token", token);
            if (body != null) request.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
            try
            {
                using (var response = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) { LastError = "HTTP " + (int)response.StatusCode; return null; }
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (text.Length > 512 * 1024) { LastError = "too-large"; return null; }
                    if (stop.IsCancellationRequested || root != _base || token != _token) return null;
                    var parsed = JObject.Parse(text);
                    Interlocked.Exchange(ref _lastOkTicks, DateTime.UtcNow.Ticks);
                    if (route == "chat") Bound = (bool?)parsed["ok"] == true;
                    if (parsed["bound"]?.Type == JTokenType.Boolean) Bound = (bool)parsed["bound"];
                    return parsed;
                }
            }
            catch (OperationCanceledException) when (!stop.IsCancellationRequested) { LastError = "timeout"; return null; }
            catch (HttpRequestException) { Interlocked.Exchange(ref _lastOkTicks, 0); LastError = "offline"; return null; }
            catch (JsonException) { LastError = "bad-json"; return null; }
        }
    }

    internal void Stop()
    {
        try { _poll?.Cancel(); } catch (ObjectDisposedException) { }
        _poll = null;
        _base = null;
        _token = null;
        Bound = false;
        Interlocked.Exchange(ref _lastOkTicks, 0);
        while (_inbox.TryDequeue(out _)) { }
    }

    public void Dispose() { Stop(); _http.Dispose(); }
}

// Pure mapping rules shared by the bridge glue and tests.
internal static class CompanionHarnessProtocol
{
    // Her own memory lives in the harness; only body settings and game actions are offered.
    private static readonly HashSet<string> Hidden = new HashSet<string>(StringComparer.Ordinal) { "set_autonomy" };
    internal static bool Offered(string name) => !string.IsNullOrEmpty(name) && !Hidden.Contains(name);

    internal static JArray ToolList(JArray definitions)
    {
        var result = new JArray();
        foreach (var token in definitions ?? new JArray())
        {
            if (!(token?["function"] is JObject function)) continue;
            string name = (string)function["name"];
            if (string.IsNullOrEmpty(name) || Hidden.Contains(name)) continue;
            string description = (string)function["description"] ?? "";
            result.Add(new JObject { ["name"] = name, ["description"] = description, ["parameters"] = function["parameters"]?.DeepClone() ?? new JObject { ["type"] = "object" } });
        }
        return result;
    }

    // Same bands as dsh-agent-soul's moodFace (great/good/ok/worry/sad).
    internal static string MoodEmotion(double mood, out double intensity)
    {
        intensity = 0;
        if (double.IsNaN(mood) || double.IsInfinity(mood)) return null;
        if (mood >= 80) { intensity = .45; return "happy"; }
        if (mood >= 62) { intensity = .2; return "happy"; }
        if (mood >= 42) return null;
        if (mood >= 25) { intensity = .2; return "sad"; }
        intensity = .4; return "sad";
    }

    // Normalize a bridge tool call for validation and the action budget.
    internal static JObject Call(string id, string name, JToken args) => new JObject
    {
        ["id"] = "harness_" + (id ?? Guid.NewGuid().ToString("N")),
        ["type"] = "function",
        ["function"] = new JObject { ["name"] = name ?? "", ["arguments"] = (args as JObject ?? new JObject()).ToString(Formatting.None) },
    };
}
