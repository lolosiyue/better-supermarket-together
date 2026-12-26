// Only game objects, host commands, time-dependent state and presentation are simulated.
using UnityEngine;
namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type type,string name){} }
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo Method(Type t,string n)=>t.GetMethod(n);
        public static System.Reflection.FieldInfo Field(Type t,string n)=>t.GetField(n);
    }
}
namespace Mirror { public class NetworkManager { public static NetworkManager singleton; } }
namespace UnityEngine
{
    public enum FindObjectsSortMode { None }
    public static class Object
    {
        public static ManufacturingProduction[] Tables;
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>Tables.Cast<T>().ToArray();
    }
    public class Transform : List<Transform>
    {
        public object component;
        public Transform Find(string n)=>null;
        public int childCount=>Count;
        public Transform GetChild(int i)=>this[i];
        public T GetComponent<T>() where T:class=>component as T;
    }
    public class GameObject
    {
        public Transform transform=new();
        public T GetComponent<T>() where T:class=>transform.GetComponent<T>();
    }
}
public class ManagerBlackboard {}
public class CustomNetworkManager : Mirror.NetworkManager { public List<GameObject> GamePlayers=new(); }
public class NPC_Info {public int equippedItem,boxProductID,boxNumberOfProducts;public string mBoxCombinableData;}
public class PlayerNetwork {public int equippedItem,extraParameter1,extraParameter2;public string extraParameter3;}
public class LocalizationManager {public static LocalizationManager instance; public string GetLocalizationString(string key)=>key;}
public class ManufacturingBoxData {public int manufacturedProductIndex,numberOfProducts;public string combinablesData;}
public class ManufacturingContainer {public int[] productInfoArray;public string[] combinableInfoArray;}
public class Data_Container
{
    public Transform transform=new();
    public int[] productInfoArray;
    public void EmployeeUpdateArrayValuesStorage(int slot,int product,int count)
    {productInfoArray[slot]=product;productInfoArray[slot+1]=count;}
}
public class NPC_Manager
{
    public GameObject manufacturingShelvesOBJ=new(),manufacturingStorageShelvesOBJ=new(),manufacturingBoxesOBJ=new(),
        storageOBJ=new(),employeeParentOBJ=new();
    public List<GameObject> manufacturingDesksList=new();
}
public class ManufacturingBase
{
    public static ManufacturingBase Instance;
    public bool isServer=true,hasDistilleryAddon=true,needsDistilling;
    public bool[] unlockedBaseProducts=Enumerable.Repeat(true,64).ToArray();
    public string[] baseRecipes=Enumerable.Repeat("1|2|3|4",64).ToArray();
    public ManufacturingBase[] productsData;
    public string RetrieveBaseRecipe(int i)=>baseRecipes[i];
}
public class ManufacturingProduction
{
    public string name="table";
    public bool isServer=true,assignedToEmployee,busy,refuse;
    public int producing=-1;
    public List<int> productQueue=new(),itemsInTray=new();
    public List<string> combinableQueue=new();
    public void UserCode_CmdAddToProductionQueue__Int32__String(int id,string recipe)
    { if(!refuse){productQueue.Add(id);combinableQueue.Add(recipe);} }
}
public class ManufacturingDesk
{
    public string name="desk";
    public bool isServer=true;
    public List<int> toSendProductsQueue=new();
    public List<string> toSendCombinableQueue=new();
    public void UserCode_CmdAddToQueue__Int32__String(int id,string recipe)
    {toSendProductsQueue.Add(id);toSendCombinableQueue.Add(recipe);}
}
namespace BetterSupermarketTogether
{
    internal static class ModText
    {
        public class Message
        {
            public string Text;
            public Message(string s,params object[] args){Text=string.Format(s,args);}
            public static implicit operator Message(string text)=>new(text);
            public override string ToString()=>Text;
        }
    }
    internal static class BetterSupermarketPlugin
    {
        internal static bool EnablePlugin=true,ProductionQueueEnabled=true,IsHost=true;
        internal static string PendingNotification="";
        internal static class Log
        {
            internal static void LogInfo(string text){}
            internal static void LogWarning(string text){}
        }
    }
    internal static class ProductionLifecycle
    {
        internal static bool HasInFlight(ManufacturingProduction t,int p,string recipe)=>t.producing==p && recipe=="999";
        internal static bool ReadyOrProducing(ManufacturingProduction t)=>t.busy || t.producing>=0;
        internal static bool AutoClaimed(ManufacturingProduction t)=>false;
        internal static string PreparedRecipe(ManufacturingProduction t)=>null;
        internal static void PreservePreparedRecipe(ManufacturingProduction t,string s){}
        internal static bool TryFeed(ManufacturingProduction t,int id){t.itemsInTray.Add(id);return true;}
    }
}
