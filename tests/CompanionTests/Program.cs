using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

try
{
int checks = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
void Reject(Action action, string name) { try { action(); } catch { checks++; Console.WriteLine("PASS " + name); return; } throw new Exception(name); }
JObject Call(string name, string args) => new JObject { ["id"]="call_1",["type"]="function",["function"]=new JObject { ["name"]=name,["arguments"]=args } };
PlanningChecks.Run(Check);
ResearchChecks.Run(Check);
TrayChecks.Run(Check);
StoreClockChecks.Run(Check);
LocalizationChecks.Run(Check);
MotionChecks.Run(Check);
StaffCommandChecks.Run(Check);
DeepSeekCompanion.DispatchChecks(Check);
GrowthChecks.Run(Check);
DeepSeekCompanion.TrainingChecks(Check);
PartnerChecks.Run(Check);
RiceChecks.Run(Check);
LifeChecks.Run(Check);
BehaviorPreferenceChecks.Run(Check);
SocialChecks.Run(Check);
AssistantChecks.Run(Check);
ChatChecks.Run(Check);
PresenceChecks.Run(Check);
FaceChecks.Run(Check);
HarnessChecks.Run(Check);
var rigs=JArray.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"employee-bone-names.json")));
Check(rigs.Count==7,"all seven native employee models covered");
foreach(var rig in rigs) {
    var names=((JArray)rig["bones"]).Values<string>().ToArray();
    Check((bool)rig["generic"] && CompanionRigPolicy.Required.All(role=>CompanionRigPolicy.Find(role,names,false)!=null),"generic native rig maps required body bones: "+(string)rig["model"]);
    Check(CompanionRigPolicy.Find("chest",names,false)=="Bip01 Spine2","native upper torso selected when VRM has no upperChest: "+(string)rig["model"]);
}
Check(CompanionRigPolicy.Find("leftHand",new[]{"LeftHandTarget","Bip01 L Finger0","Bip01 L Hand"},false)=="Bip01 L Hand","IK target is never mistaken for the hand bone");
Check(CompanionRigPolicy.Find("leftUpperArm",new[]{"mixamorig:LeftArm"},false)=="mixamorig:LeftArm","namespaced bone alias supported");
Check(CompanionRigPolicy.Find("leftHand",new[]{"LeftHandTarget"},false)==null,"unsupported rig stays explicit rather than guessing");
var retry=new CompanionAvatarRetry();
Check(retry.Due(0),"new binding starts a load attempt"); retry.Failed(0);
Check(!retry.Due(.5f) && retry.Due(1),"missing model retries without rebinding employee"); retry.Failed(1);
Check(!retry.Due(2) && retry.Due(3),"repeated not-ready attempts back off"); retry.Succeeded();
Check(!retry.Due(100),"loaded model is not reloaded every tick"); retry.Reset();
Check(retry.Due(100),"scene or source replacement restarts loading"); retry.Failed(100,30);
Check(!retry.Due(110) && retry.Due(130),"heavy load failures use a longer retry interval");
var sourceBind=System.Numerics.Quaternion.CreateFromYawPitchRoll(.4f,.2f,-.1f);
var targetBind=System.Numerics.Quaternion.CreateFromYawPitchRoll(-.3f,.5f,.2f);
var alignment=System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY,MathF.PI);
var unchanged=CompanionRigPolicy.Rotation(sourceBind,sourceBind,alignment,targetBind);
Check(MathF.Abs(System.Numerics.Quaternion.Dot(unchanged,targetBind))>.99999f,"bind pose remains stable across different bone axes");
var delta=System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitX,.8f);
var animated=CompanionRigPolicy.Rotation(delta*sourceBind,sourceBind,alignment,targetBind);
var reconstructed=alignment*animated*System.Numerics.Quaternion.Inverse(targetBind)*System.Numerics.Quaternion.Inverse(alignment);
Check(MathF.Abs(System.Numerics.Quaternion.Dot(reconstructed,delta))>.99999f,"posed source motion transfers across opposite rig frames");
var savedEmployees=Enumerable.Range(0,28).Select(i=>"employee"+i).ToArray();
var loadingEmployeeManager=new NPC_Manager { hiredEmployeesData=new string[18],priorityArray=new int[18],employeesArray=new UnityEngine.GameObject[18] };
Mirror.NetworkServer.active=false; Mirror.NetworkClient.active=false;
EmployeeSaveCapacityPatch.Prefix(new SaveBehaviour { NPCManager=new UnityEngine.GameObject(loadingEmployeeManager) },savedEmployees);
for(int i=0;i<savedEmployees.Length;i++) loadingEmployeeManager.hiredEmployeesData[i]=savedEmployees[i];
Check(loadingEmployeeManager.hiredEmployeesData[27]=="employee27" && loadingEmployeeManager.priorityArray.Length==28,"local 28-person save loads before host network starts");
Mirror.NetworkClient.active=true;
Mirror.NetworkClient.isConnected=false;
var startingHostManager=new NPC_Manager { hiredEmployeesData=new string[18],priorityArray=new int[18],employeesArray=new UnityEngine.GameObject[18] };
EmployeeSaveCapacityPatch.Prefix(new SaveBehaviour { NPCManager=new UnityEngine.GameObject(startingHostManager) },savedEmployees);
for(int i=0;i<savedEmployees.Length;i++) startingHostManager.hiredEmployeesData[i]=savedEmployees[i];
Check(startingHostManager.hiredEmployeesData.SequenceEqual(savedEmployees) && startingHostManager.employeesArray.Length==28,"active but unconnected host startup loads all 28 employees");
Mirror.NetworkClient.isConnected=true;
var joiningEmployeeManager=new NPC_Manager { hiredEmployeesData=new string[18],priorityArray=new int[18],employeesArray=new UnityEngine.GameObject[18] };
EmployeeSaveCapacityPatch.Prefix(new SaveBehaviour { NPCManager=new UnityEngine.GameObject(joiningEmployeeManager) },savedEmployees);
Check(joiningEmployeeManager.hiredEmployeesData.Length==18,"joining client cannot expand staff arrays");
Mirror.NetworkServer.active=true;
EmployeeSaveCapacityPatch.Prefix(new SaveBehaviour { NPCManager=new UnityEngine.GameObject(joiningEmployeeManager) },savedEmployees);
Check(joiningEmployeeManager.hiredEmployeesData.Length==28,"active host retains staff load expansion");
StaffSlotChecks.Run(Check);
MarketChecks.Run(Check);
ShelfLayoutChecks.Run(Check);
RowGroupingChecks.Run(Check);
RetentionChecks.Run(Check);
PlazaChecks.Run(Check);
PlannerChecks.Run(Check);
BoundaryChecks.Run(Check);
if (args.Contains("--staff-only")) { Console.WriteLine($"Staff load regression passed ({checks} checks). No game save was modified."); return 0; }
foreach (string role in CompanionProtocol.Roles) Check(CompanionProtocol.ValidateCall(Call("assign_work","{\"role\":\""+role+"\"}"),out _,out _),"native job " + role);
foreach (var bad in new[] { Call("execute_code","{}"), Call("assign_work","{\"role\":\"delete_save\"}"), Call("assign_work","{\"role\":2}"), Call("assign_work","{\"role\":\"restock\",\"employee\":2}"), Call("assign_work","{"), Call("remember","{\"fact\":\"\"}"), Call("forget_memory","{\"number\":0}"), Call("forget_memory","{\"number\":1.5}"), Call("remember","{\"fact\":\""+new string('a',201)+"\"}") })
    Check(!CompanionProtocol.ValidateCall(bad,out _,out _),"reject unsupported or malformed tool");
Check(!CompanionProtocol.ValidateCall(Call("remember","{fact:'我叫阿明'}"),out _,out _),"game cannot store personal facts");
Check(!CompanionProtocol.ValidateCall(Call("set_behavior","{fact:'我叫阿明'}"),out _,out _),"personal notes cannot masquerade as behavior");
Check(CompanionProtocol.ValidateCall(Call("set_behavior","{fact:'行為偏好｜看著我：關'}"),out _,out _),"explicit behavior change");
Check(CompanionProtocol.ValidateCall(Call("reset_behavior","{key:'看著我'}"),out _,out _) && !CompanionProtocol.ValidateCall(Call("reset_behavior","{key:'玩家姓名'}"),out _,out _),"only behavior keys can be removed from game settings");
Check(!CompanionProtocol.ValidateCall(Call("forget_memory","{\"number\":"+new string('9',100)+"}"),out _,out _),"oversized integer cannot crash dispatcher");
Check(!CompanionProtocol.ValidateCall(new JObject{["type"]="function",["id"]="1",["function"]="invalid"},out _,out _),"malformed function object cannot crash dispatcher");
Check(!CompanionProtocol.ValidateCall(Call("assign_work","{\"role\":\"restock\",\"role\":\"rest\"}"),out _,out _),"duplicate JSON properties rejected");
Check(!CompanionProtocol.ValidateCall(Call("assign_work","{\"role\":\"restock\"} {}"),out _,out _),"trailing JSON object rejected");
string dir=Path.Combine(Path.GetTempPath(),"bst-companion-test-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
try {
    string path=Path.Combine(dir,"memory.json");
    var memory=new CompanionMemory { EmployeeIndex=3,EmployeePrefab="17",EmployeeName="小魚" };
    memory.Facts.Add("玩家叫阿明");
    Check(memory.AutoDispatch,"automatic relief defaults on per shop");
    memory.Partner.Start(4);memory.Partner.Requested(7,13);memory.PartnerEnabled=false;
    memory.AutoDispatch=false;
    memory.Save(path); var loaded=CompanionMemory.Load(path);
    Check(!loaded.PartnerEnabled && loaded.Partner.Days(7)==1 && new CompanionMemory().PartnerEnabled,
        "partner toggle and role observation survive disk reload per shop");
    var malformed=JObject.Parse(File.ReadAllText(path));
    malformed["Partner"]["History"][0]["Hours"]=JArray.Parse("[1]");
    string damagedPath=Path.Combine(dir,"broken-partner.json");
    File.WriteAllText(damagedPath,malformed.ToString());
    var recovered=CompanionMemory.Load(damagedPath);
    Check(recovered.Partner.History.Count==0 && recovered.EmployeeIndex==3 && !recovered.PartnerEnabled,
        "corrupt habit counters reset independently of employee and opt-out");
    Check(!loaded.AutoDispatch && new CompanionMemory().AutoDispatch,"staffing preference survives reload without changing new shops");
    Check(loaded.EmployeeIndex==3 && loaded.EmployeeName=="小魚" && loaded.Facts.Single()=="玩家叫阿明","shop binding and settings survive restart");
    var legacy = JObject.Parse(File.ReadAllText(path));
    Check(legacy["History"] == null && legacy["Diary"] == null, "new shop settings do not create chat history or diary");
    legacy["History"] = JArray.Parse("[{role:'user',text:'舊訊息'}]");
    legacy["Diary"] = JObject.Parse("{Notes:['舊記事']}");
    File.WriteAllText(path,legacy.ToString());
    memory=CompanionMemory.Load(path);
    memory.Save(path);
    Check(JToken.DeepEquals(legacy,JObject.Parse(File.ReadAllText(path))),"legacy conversation and diary survive a settings update");
    memory.Save(path); Check(File.Exists(path+".bak"),"atomic save retains prior version");
    Check(CompanionProtocol.SaveKey("shop1.es3")!=CompanionProtocol.SaveKey("shop2.es3"),"separate shop memory");
    Check(CompanionProtocol.SaveKey("../../bad.es3").Length==24 && !CompanionProtocol.SaveKey("../../bad.es3").Contains('/'),"save filename cannot escape directory");
    File.WriteAllText(path,"{broken"); Reject(()=>CompanionMemory.Load(path),"corrupt memory is rejected");
    Check(File.ReadAllText(path)=="{broken","corrupt memory is not overwritten by load");
} finally { Directory.Delete(dir,true); }

Console.WriteLine($"Completed {checks} checks.");
return 0;
}
catch(Exception error)
{
    // A failed check must return a failing exit code, not open a Windows crash dialog.
    Console.Error.WriteLine("FAIL: "+error);
    return 1;
}
