using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BetterSupermarketTogether;

// Kept free of Unity objects: tool validation and persistence can also be exercised outside the game.
internal static class CompanionActions
{
    private static readonly string[] Extra={"come","wait_here","hand_over","give_box","drop_box","pick_box","box_store","box_stock","box_give","clear_shelf","mark_source","move_here","deliver_list","tidy","patrol","report","shortages","monitor_on","monitor_off","area_on","area_off","staff_advice","dispatch_on","dispatch_off","dispatch_status","debris_on","debris_off","debris_status","training_status","partner_status","partner_on","partner_off"};
    internal static bool Quick(string name)=>Array.IndexOf(Extra,name)>=0;
    internal static bool Valid(string name)=>Quick(name) || Array.IndexOf(new[]{"follow","return","restock","delegate","guide","inspect","fetch_box","place_box"},name)>=0;
}

internal static class CompanionProtocol
{
    internal static readonly string[] Roles = { "rest", "checkout", "restock", "storage", "security", "repair", "orders", "production" };
    internal static readonly string[] RoleLabels = { "休息", "收銀", "補貨", "入倉", "保安／拾回掉落商品", "維修", "網購包裝", "生產" };
    internal static string Limit(string value, int length)
    {
        if(string.IsNullOrEmpty(value) || length<=0)return "";
        if(value.Length<=length)return value;
        if(char.IsHighSurrogate(value[length-1]))length--;
        return value.Substring(0,length);
    }

    internal static JArray Tools() => JArray.Parse(@"[
      {'type':'function','function':{'name':'assign_work','description':'Assign the bound employee one native work cycle, then restore their original role after safe handoff. Rest uses a finite 120-second duration. For product/shelf targets or sequences use set_plan.','parameters':{'type':'object','properties':{'role':{'type':'string','enum':['rest','checkout','restock','storage','security','repair','orders','production']}},'required':['role'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'assistant_task','description':'Player only. The companion works independently between commands. Do not invent player requests. partner_status reports autonomous rounds, verified results, store-local command preferences, observed progress, first displays awaiting the owner and the next-day shopping forecast. Reserve new product placement for the owner. Never spend money or change labels on your own. partner_on/off require an explicit request. All three take empty query. training_status reports your seven active work levels, gold stars, progress to the next star, practice XP and observed jobs in this store. Use empty query. debris_on and debris_off enable or disable free automatic cleanup of demolition rubble for this visit. debris_status reads progress. For paid pillar and beam removal direct the host to F7 for a quote and confirmation. No tool may authorize demolition. area_on: repeat nearby upkeep when idle around aimed floor until closing. area_off: stop it. staff_advice: read staffing suggestions. dispatch_status reports automatic relief, days worked, skills and the latest decision. Use it for questions about your progress at this shop. dispatch_on or dispatch_off changes automatic staffing for this store only when explicitly requested by the player. Use empty query. come approaches the host; wait_here goes to aimed floor or waits in place; hand_over takes the host box and follows; give_box gives your held box to the host; drop_box puts your held box on aimed floor. For an aimed loose box use pick_box to carry, box_store to store, box_stock to stock or box_give to deliver. Explicit instructions only: clear_shelf returns goods to warehouse; mark_source then move_here moves matching products to destination, query=selected at chat send or a shelf ID. deliver_list drops a shopping list of warehouse boxes at aimed floor, query e.g. Milk*2,Eggs*3 (max 24). tidy consolidates warehouse. patrol walks and checks nearby shelves. report and shortages read sales and buying suggestions. monitor_on or monitor_off toggles shift alerts. Use empty query for actions above unless specified. fetch_box: query is a stocked product name or numeric ID. Fetch one warehouse box and follow the host holding it until instructed. For a held box use place_box (never restock) with query selected (T or F7 crosshair) or shelf_id. Only matching labels. Wait until box_errand.stage is following. Do not choose a destination without player instruction. follow enters persistent following; return exits and restores original job safely. restock fills specified shelf personally; delegate assigns an idle resting coworker to that exact shelf, who returns to own job. guide leads player to shelf and waits if player falls behind. inspect reports observed shelf stock, warehouse units, path and other worker claim. For restock, delegate, guide or inspect use selected (F7), shelf_id, product ID or name. follow/return use empty query. Errands resume following when assistant_mode is true. ','parameters':{'type':'object','properties':{'action':{'type':'string','enum':['follow','return','restock','delegate','guide','inspect','fetch_box','place_box','come','wait_here','hand_over','give_box','drop_box','pick_box','box_store','box_stock','box_give','clear_shelf','mark_source','move_here','deliver_list','tidy','patrol','report','shortages','monitor_on','monitor_off','area_on','area_off','staff_advice','dispatch_on','dispatch_off','dispatch_status','debris_on','debris_off','debris_status','training_status','partner_status','partner_on','partner_off']},'query':{'type':'string'}},'required':['action','query'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'inspect_staff','description':'List hired employees with current session staff_id, employee_number (1-based UI number), name, role, carry state and pending assignment. Search name, exact staff_id or employee_number; 20 per page. Resolve names here; ask for a number if duplicate names. Customers cannot be assigned.','parameters':{'type':'object','properties':{'query':{'type':'string'},'offset':{'type':'integer','minimum':0,'maximum':10000}},'required':['query','offset'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'assign_staff','description':'Direct OTHER hired employees to native jobs requested by the player. One batch contains 1-64 distinct assignments from the latest roster; excludes the bound companion. Default completion=one_cycle: complete one confirmed cycle then restore the original role at a safe boundary. Rest defaults to duration=120 seconds. Optionally duration with duration_seconds 5-1800, or continuous ONLY for an explicit permanent reassignment (no automatic return). Waits for safe handoff; initial dispatch expires after 180 game seconds. Finite jobs time out after 900 game seconds and safely return. Acceptance is queued, not completed work. No targeted product/shelf plans for other staff. Player turns only; never autonomous ticks.','parameters':{'type':'object','properties':{'assignments':{'type':'array','minItems':1,'maxItems':64,'items':{'type':'object','properties':{'staff_id':{'type':'string'},'role':{'type':'string','enum':['rest','checkout','restock','storage','security','repair','orders','production']},'completion':{'type':'string','enum':['one_cycle','duration','continuous']},'duration_seconds':{'type':'integer','minimum':5,'maximum':1800}},'required':['staff_id','role'],'additionalProperties':false}}},'required':['assignments'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'cancel_staff','description':'Cancel pending staff assignments and safely restore original roles for active finite assignments. Explicit permanent continuous reassignments remain in effect. Player turns only.','parameters':{'type':'object','properties':{},'additionalProperties':false}}},
      {'type':'function','function':{'name':'set_behavior','description':'Only change a physical game behavior requested by the player. Use 行為偏好｜看著我：開 or 行為偏好｜下班陪我：關 etc. Use supermarket_memory for store notes.','parameters':{'type':'object','properties':{'fact':{'type':'string'}},'required':['fact'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'reset_behavior','description':'Reset one physical behavior to its default when requested. Provide its exact key, e.g. 看著我.','parameters':{'type':'object','properties':{'key':{'type':'string'}},'required':['key'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'inspect_shop','description':'Read current ordinary retail shelf rows and warehouse stock. Search product name, exact product ID or shelf ID; 20 rows/page. Use to resolve requested products and targets before planning. Ask the player if a name is ambiguous.','parameters':{'type':'object','properties':{'query':{'type':'string'},'offset':{'type':'integer','minimum':0,'maximum':10000}},'required':['query','offset'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'inspect_zones','description':'Read department plan including locked products, current labels, mixed shelves and suggested empty rows. Search by department (e.g. Drinks or 水與飲品), section, name, SKU, shelf ID or empty query. 20 per page. S = ordinary, P = crafted shelf, dot then row. M SKUs and P shelves cannot be used in restock. Suggestions do not move goods or change labels.','parameters':{'type':'object','properties':{'query':{'type':'string'},'offset':{'type':'integer','minimum':0,'maximum':10000}},'required':['query','offset'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'inspect_planner','description':'Read-only store planner: proposals, warehouse racks WH and MC (fixed vs flexible), planned Plaza homes, actual stock, current orders and recipe shortages. Search by SKU, name, department, WH/MC, planned rack or plot, or empty; 16 per page. Planned codes are not runtime IDs. Never implement these proposals through other tools. Ask the host to confirm in F7 Planner.','parameters':{'type':'object','properties':{'query':{'type':'string'},'offset':{'type':'integer','minimum':0,'maximum':10000}},'required':['query','offset'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'set_plan','description':'Replace the bound employee plan with 1-6 ordered steps. For targeted or finite restocking use kind=restock: it fills the initial deficit of matching ordinary retail rows using warehouse boxes; ONLY fields kind, product_id, shelf_id are allowed, never completion. IDs must come from context or inspect_shop; omitted filters mean all ordinary retail shelves. For other native jobs use kind=work with role and completion. one_cycle waits for confirmed task progress and safe handoff (production means ingredient delivery); duration needs duration_seconds 5-1800; continuous is allowed only last. kind=follow follows the host; omit duration_seconds for continuous follow, or give 5-1800 seconds. Only the final step may be continuous. Autonomous ticks forbid follow and continuous steps. No buying, relabelling or moving shelves.','parameters':{'type':'object','properties':{'steps':{'type':'array','minItems':1,'maxItems':6,'items':{'anyOf':[
        {'type':'object','properties':{'kind':{'type':'string','enum':['restock']},'product_id':{'type':'integer','minimum':0,'maximum':99999},'shelf_id':{'type':'string'}},'required':['kind'],'additionalProperties':false},
        {'type':'object','properties':{'kind':{'type':'string','enum':['work']},'role':{'type':'string','enum':['rest','checkout','restock','storage','security','repair','orders','production']},'completion':{'type':'string','enum':['one_cycle','duration','continuous']},'duration_seconds':{'type':'integer','minimum':5,'maximum':1800}},'required':['kind','role','completion'],'additionalProperties':false},
        {'type':'object','properties':{'kind':{'type':'string','enum':['follow']},'duration_seconds':{'type':'integer','minimum':5,'maximum':1800}},'required':['kind'],'additionalProperties':false}
      ]}}},'required':['steps'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'cancel_plan','description':'Stop the work plan when requested by the player. Finish handling carried goods before restoring original roles.','parameters':{'type':'object','properties':{},'additionalProperties':false}}},
      {'type':'function','function':{'name':'priority_layouts','description':'Inspect or change the game-native employee duty layouts (the saved priority presets in the employee panel). action=list shows every hired employee with their current duty role, plus saved layout slots summarized as role counts (order: rest, checkout, restock, storage, security, repair, orders, production) and roles by employee number. action=load applies a saved layout slot and immediately reassigns all hired employees, cancelling their current tasks. action=save stores the current duties in a slot. action=set_all changes every hired employee to one role. Use list first; load and save need slot 0-19. Player-directed only.','parameters':{'type':'object','properties':{'action':{'type':'string','enum':['list','load','save','set_all']},'slot':{'type':'integer','minimum':0,'maximum':19},'role':{'type':'string','enum':['rest','checkout','restock','storage','security','repair','orders','production']}},'required':['action'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'research','description':'Research station 研究機台 for unlocking new production recipes. inspect lists machines, remaining time and useful stocked materials. start sends the companion to collect and submit ONE warehouse item, optionally product_id from inspect. Omit product_id to choose automatically. auto keeps supplying free research stations with matching materials for this shop session until stop. Only start or auto on player request. stop cancels future trips, not research already accepted. One real item per submission. Submission does not mean recipe unlocked. The game handles timing and unlocking.','parameters':{'type':'object','properties':{'action':{'type':'string','enum':['inspect','start','auto','stop']},'product_id':{'type':'integer','minimum':0,'maximum':99999}},'required':['action'],'additionalProperties':false}}},
      {'type':'function','function':{'name':'store_control','description':'Check the store or request opening and day settlement as host. status reports day, time, open state and eligibility for the next day. open requests native opening before 22:30 with a checkout ready. Confirm with status. The game automatically closes and stops its clock at 22:30. Wait for that transition before using next_day. Only open or advance the day at the player’s request.','parameters':{'type':'object','properties':{'action':{'type':'string','enum':['status','open','next_day']}},'required':['action'],'additionalProperties':false}}}
    ]");

    internal static bool ValidateCall(JObject call, out string name, out JObject args)
    {
        name = null;
        args = null;
        try
        {
            if (call == null || call["function"] is not JObject function || call["type"]?.Type != JTokenType.String ||
                (string)call["type"] != "function" || call["id"]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)call["id"]) ||
                function["name"]?.Type != JTokenType.String || function["arguments"]?.Type != JTokenType.String) return false;
            name = (string)function["name"];
            string raw = (string)function["arguments"];
            if (raw == null || raw.Length > 6144) return false;
            using (var reader = new JsonTextReader(new StringReader(raw)) { MaxDepth = 8 })
            {
                args = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) return false;
            }
            if(name=="assistant_task")return args.Count==2 && args["action"]?.Type==JTokenType.String && CompanionActions.Valid((string)args["action"]) && args["query"]?.Type==JTokenType.String && ((string)args["query"]).Length<=80;
            if (name == "assign_staff") return CompanionStaffOrder.TryParse(args,out _);
            if (name == "set_plan") return CompanionStep.TryParse(args,false,out _);
            if (name == "cancel_plan" || name == "cancel_staff") return args.Count == 0;
            if (name == "inspect_shop" || name == "inspect_staff" || name == "inspect_zones" || name == "inspect_planner") return args.Count == 2 && args["query"]?.Type == JTokenType.String && ((string)args["query"]).Length <= 80 &&
                args["offset"]?.Type == JTokenType.Integer && (long)args["offset"] >= 0 && (long)args["offset"] <= 10000;
            if (name == "research") return CompanionResearchPolicy.Valid(args);
            if (name == "store_control")
            {
                string storeAction = args["action"]?.Type == JTokenType.String ? (string)args["action"] : null;
                return args.Count == 1 && Array.IndexOf(new[] { "status", "open", "next_day" }, storeAction) >= 0;
            }
            if (name == "priority_layouts")
            {
                string layoutAction = args["action"]?.Type == JTokenType.String ? (string)args["action"] : null;
                if (layoutAction == "list") return args.Count == 1;
                if (layoutAction == "load" || layoutAction == "save") return args.Count == 2 && args["slot"]?.Type == JTokenType.Integer && (long)args["slot"] >= 0 && (long)args["slot"] <= 19;
                if (layoutAction == "set_all") return args.Count == 2 && args["role"]?.Type == JTokenType.String && Array.IndexOf(Roles, (string)args["role"]) >= 0;
                return false;
            }
            if (args.Count != 1) return false;
            if (name == "assign_work") return args["role"]?.Type == JTokenType.String && Array.IndexOf(Roles, (string)args["role"]) >= 0;
            if (name == "set_behavior") return args["fact"]?.Type == JTokenType.String && ((string)args["fact"]).Length <= 200 && CompanionBehaviorPreferences.Parse((string)args["fact"],out _,out _);
            if (name == "reset_behavior") return args["key"]?.Type == JTokenType.String && CompanionBehaviorPreferences.IsKey((string)args["key"]);
        }
        catch (Exception ex) when (ex is JsonException || ex is OverflowException || ex is ArgumentException || ex is InvalidCastException || ex is InvalidOperationException) { }
        return false;
    }

    internal static string SaveKey(string saveName)
    {
        using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(saveName))).Replace("-", "").ToLowerInvariant().Substring(0, 24);
    }
}

internal sealed class HarnessConsent
{
    private const float Window = 15, ReadDelay = 1;
    private float _confirmUntil;
    internal bool Confirming(float now) => now < _confirmUntil;
    internal void Cancel() => _confirmUntil = 0;
    internal bool Toggle(CompanionMemory shop, float now)
    {
        if (shop == null) { Cancel(); return false; }
        if (!shop.HarnessEnabled && !Confirming(now))
        {
            _confirmUntil = now + Window;
            return false;
        }
        if (!shop.HarnessEnabled && now < _confirmUntil - (Window - ReadDelay)) return false; // Ignore accidental double-clicks.
        Cancel();
        shop.SetHarness(!shop.HarnessEnabled);
        return true;
    }
}

internal sealed class CompanionMemory
{
    public int Version = 1;
    public bool AutoFirst = true;
    public bool AutoDispatch = true;
    public bool CareHints = true;
    public CompanionGrowth Growth = new();
    public CompanionTraining Training = new();
    public bool PartnerEnabled = true;
    // Consent belongs to this shop. A pre-1.23 initiative flag is not consent.
    public bool HarnessEnabled;
    public bool HarnessInitiative;
    internal void SetHarness(bool enabled)
    {
        HarnessEnabled = enabled;
        HarnessInitiative = false;
    }
    public CompanionPartnerPolicy Partner = new();
    public int EmployeeIndex = -1;
    internal int DesiredIndex => AutoFirst ? 0 : EmployeeIndex;
    internal void ClearEmployee(bool dismissed)
    {
        if (!dismissed) AutoFirst = false;
        EmployeeIndex = -1;
        EmployeePrefab = EmployeeName = "";
    }
    internal bool SyncEmployee(string prefab, string name)
    {
        if (EmployeeIndex == DesiredIndex && EmployeePrefab == prefab && EmployeeName == name) return false;
        EmployeeIndex = DesiredIndex;
        EmployeePrefab = prefab;
        EmployeeName = name;
        return true;
    }
    internal void SelectEmployee(int index)
    {
        AutoFirst = index == 0;
        EmployeeIndex = index;
    }
    public string EmployeePrefab = "";
    public string EmployeeName = "";
    public List<string> Facts = new List<string>();
    public float[] RestCorner;
    // Preserve older saves verbatim at the JSON value level. Only body settings are used here.
    [JsonExtensionData] private IDictionary<string, JToken> Legacy { get; set; }

    internal static CompanionMemory Load(string path)
    {
        if (!File.Exists(path)) return new CompanionMemory();
        if (new FileInfo(path).Length > 400000) throw new IOException("記憶檔過大。");
        var result = JsonConvert.DeserializeObject<CompanionMemory>(File.ReadAllText(path), new JsonSerializerSettings { MaxDepth = 16, TypeNameHandling = TypeNameHandling.None });
        if (result == null || result.Version != 1 || result.Facts == null || result.Facts.Count > 24)
            throw new IOException("記憶檔格式不支援。");
        if (!result.HarnessEnabled) result.HarnessInitiative = false;
        if(result.Partner==null || !result.Partner.Valid())result.Partner=new CompanionPartnerPolicy();
        if(result.Training==null || !result.Training.Valid())result.Training=new CompanionTraining();
        if(result.Growth==null || !result.Growth.Valid())result.Growth=new CompanionGrowth();
        if(result.RestCorner!=null && (result.RestCorner.Length!=3 || Array.Exists(result.RestCorner,x=>float.IsNaN(x) || float.IsInfinity(x) || Math.Abs(x)>100000)))result.RestCorner=null;
        foreach (var fact in result.Facts) if (fact == null || fact.Length > 200) throw new IOException("記憶資料損壞。");
        return result;
    }

    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented), new UTF8Encoding(false));
        if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
        else File.Move(temp, path);
    }
}

internal sealed class CompanionToolResult
{
    internal readonly ModText.Message Notice;
    internal readonly string Wire;
    internal CompanionToolResult(ModText.Message notice,string wire=null) {Notice=notice;Wire=wire??notice.WireText;}
    public static implicit operator CompanionToolResult(ModText.Message notice) => new CompanionToolResult(notice);
    public static implicit operator CompanionToolResult(string source) => new CompanionToolResult(new ModText.Message(source));
}
