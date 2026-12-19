using BetterSupermarketTogether;
using UnityEngine;

try
{
var station = new ManufacturingResearch();
var sample = new Data_Container();
var employee = new NPC_Info();
var storage = NPC_Manager.Instance.storageOBJ.transform;
sample.transform.parent = storage;
sample.transform.component = sample;
sample.standSpot.transform.position = new Vector3 { x = 10 };
storage.Add(sample.transform);
station.triggerOBJ.transform.position = new Vector3 { x = 20 };
UnityEngine.Object.Stations = [station];
int checks = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    checks++;
    Console.WriteLine("PASS " + label);
}
CompanionResearch TakeTrip()
{
    employee.gameObject.transform.position = default;
    station.assignedProductID = -1;
    sample.productInfoArray = [0, 1];
    ManufacturingBase.Instance.unlockedBaseProducts[0] = false;
    if (CompanionResearch.Select(employee, null, out var trip) != null) throw new Exception("selection failed");
    for (int i=0;i<3;i++)
        if (trip.Poll(employee, i, out _) != CompanionProgress.Running) throw new Exception("trip failed before hand-in");
    return trip;
}
var report = CompanionResearch.Inspect(false);
Check((int)report["eligible_count"]==1 && (bool)report["stations"][0]["idle"],"tool sees idle station and eligible material");
var ok = TakeTrip();
Check(EmployeeNavigation.Visits.SequenceEqual(new float[]{10,20}) && sample.productInfoArray[1]==1,"storage visited before research station, no early debit");
Check(ok.Poll(employee,4,out _) == CompanionProgress.Complete && station.assignedProductID==0 &&
      sample.productInfoArray.SequenceEqual(new[]{-1,-1}) && !ManufacturingBase.Instance.unlockedBaseProducts[0],
      "accepted final unit clears slot and leaves unlock to game");
Check(ok.Poll(employee,5,out _) == CompanionProgress.Failed && station.calls==1,"repeat poll cannot resubmit");
var busy = TakeTrip();
station.assignedProductID = 9;
Check(busy.Poll(employee,4,out _) == CompanionProgress.Failed && sample.productInfoArray[1]==1,"player took station during walk");
var missing = TakeTrip();
sample.productInfoArray = [-1,-1];
Check(missing.Poll(employee,4,out _) == CompanionProgress.Failed && station.calls==1,"source emptied during walk");
var changed = TakeTrip();
ManufacturingBase.Instance.unlockedBaseProducts[0] = true;
Check(changed.Poll(employee,4,out _) == CompanionProgress.Failed && sample.productInfoArray[1]==1,"recipe already unlocked during walk");
var refused = TakeTrip();
station.accept=false;
Check(refused.Poll(employee,4,out _) == CompanionProgress.Failed && sample.productInfoArray.SequenceEqual(new[]{0,1}),"native refusal restores original slot");
var timedOut = TakeTrip();
Check(timedOut.Poll(employee,181,out _) == CompanionProgress.Failed && sample.productInfoArray[1]==1,"timeout costs no stock");
EmployeeNavigation.Reachable=false;
Check(CompanionResearch.Select(employee,0,out _)!=null,"unreachable machine rejected");
EmployeeNavigation.Reachable=true;
BetterSupermarketPlugin.IsHost=false;
Check(CompanionResearch.Select(employee,0,out _)!=null,"client cannot start research");
Console.WriteLine($"{checks} research integration checks passed (simulated Unity and game objects).");
}
catch (Exception error)
{
    Console.Error.WriteLine("FAIL: "+error);
    return 1;
}
return 0;

namespace HarmonyLib
{
    public class HarmonyPatch:Attribute { public HarmonyPatch(Type type,string method){} }
    public static class AccessTools { public static System.Reflection.MethodInfo Method(Type type,string name) => type.GetMethod(name); }
}
namespace UnityEngine
{
    public struct Vector3
    {
        public float x,y;
        public float sqrMagnitude => x*x+y*y;
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new() { x=a.x-b.x,y=a.y-b.y };
    }
    public class Transform:List<Transform>
    {
        public Transform parent;
        public Vector3 position;
        public object component;
        public T GetComponent<T>() where T:class => component as T;
        public Transform Find(string name)=>null;
    }
    public class GameObject { public Transform transform = new(); }
    public enum FindObjectsSortMode { InstanceID }
    public static class Object
    {
        public static ManufacturingResearch[] Stations;
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>Stations.Cast<T>().ToArray();
    }
    public static class Time { public static float time => 10; }
}
namespace BetterSupermarketTogether
{
    internal enum CompanionProgress { Running, Complete, Failed }
    internal class BetterSupermarketPlugin
    {
        internal static bool EnablePlugin=true, IsHost=true;
        internal static BetterSupermarketPlugin Instance => null;
        internal BetterSupermarketPlugin Companion => null;
        internal void RecipeUnlocked(int id) {}
    }
    internal static class ProductionAutomation
    {
        public static string[] BaseRecipes(ManufacturingBase value)=> ["0|1", "0"];
        public static string ManufacturingName(int id)=>"Recipe "+id;
    }
    internal static class CompanionProtocol { public static string Limit(string text,int n)=>text; }
    internal class EmployeeNavigation(GameObject employee)
    {
        public static readonly List<float> Visits = new();
        public static bool Reachable=true;
        public bool Ready => true;
        public bool CanReach(Vector3 v)=>true;
        public bool CanTravel(Vector3 from,Vector3 to)=>Reachable;
        public bool IsAt(Vector3 v)=>v.x==employee.transform.position.x;
        public bool MoveTo(Vector3 v){employee.transform.position=v;Visits.Add(v.x);return true;}
    }
}
public class Data_Container
{
    public bool isServer=true;
    public Transform transform=new();
    public GameObject standSpot=new();
    public int[] productInfoArray=[0,1];
    public void EmployeeUpdateArrayValuesStorage(int pair,int id,int n)
    {productInfoArray[pair]=id;productInfoArray[pair+1]=n;}
}
public class ManufacturingResearch
{
    public bool isServer=true,isActiveAndEnabled=true,accept=true;
    public int assignedProductID=-1,calls=0;
    public float researchTime=600,elapsedResearchTime;
    public Transform transform=new();
    public GameObject triggerOBJ=new();
    public void UserCode_CmdAssignProductForResearching__Int32(int id){calls++;if(accept)assignedProductID=id;}
}
public class NPC_Info { public GameObject gameObject=new(); }
public class NPC_Manager { public static NPC_Manager Instance=new(); public GameObject storageOBJ=new();public bool isServer=true; }
public class GameData { public static GameData Instance=new(); public bool isSupermarketOpen=true; }
public class ManufacturingBase { public static ManufacturingBase Instance=new(); public bool isServer=true; public bool[] unlockedBaseProducts=[false,false]; }
public class ProductListing { public static ProductListing Instance=new(); public Product[] productsData=[new(),new()]; }
public class Product { public GameObject productPrefab=new(); }
public class LocalizationManager { public static LocalizationManager instance=new(); public string GetLocalizationString(string key)=>key; }
