using UnityEngine;

// Native NPCs, UI, and the companion's physical work are simulated. Tests run the real
// shift coordinator, shop counters, staff lookup, assignment queue and companion plan.
namespace UnityEngine
{
    public static class Time { public static float time; public static float unscaledTime=>time; }
    public struct Vector3
    {
        public float x,y,z;
        public static Vector3 zero=>default;
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(){x=a.x-b.x,y=a.y-b.y,z=a.z-b.z};
    }
    public struct Quaternion
    {
        private float yaw;
        public static Quaternion Euler(float x,float y,float z)=>new(){yaw=y*MathF.PI/180};
        public static Quaternion Inverse(Quaternion a)=>new(){yaw=-a.yaw};
        public static Vector3 operator *(Quaternion q,Vector3 p)=>new(){
            x=p.x*MathF.Cos(q.yaw)+p.z*MathF.Sin(q.yaw),z=-p.x*MathF.Sin(q.yaw)+p.z*MathF.Cos(q.yaw)};
    }
    public static class Mathf
    {
        public static float Sqrt(float value)=>MathF.Sqrt(value);
        public static int RoundToInt(float value)=>(int)MathF.Round(value);
    }
    public class Camera { public static Camera main=new(); public Transform transform=new(); }
    public class Transform : List<Transform>
    {
        public Vector3 position,eulerAngles;
        public Transform parent;
        public int Index;
        public int GetSiblingIndex()=>Index;
        public object Item;
        public T GetComponent<T>() where T:class=>Item as T;
    }
    public partial class GameObject { public Transform transform=new(); public int GetInstanceID()=>GetHashCode(); }
    public class MockHost
    {
        public GameObject instantiatedOBJ=new();
        public Transform transform=new();
        public int equippedItem=1,extraParameter1=9,extraParameter2=8;
        public bool isLocalPlayer=true;
    }
}
namespace UnityEngine.AI
{
    public class NavMeshAgent { public float speed; }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo Method(Type type,string name)=>type.GetMethod(name);
    }
}
public partial class NPC_Manager
{
    public static NPC_Manager Instance;
    public int GetMaxProductsPerRow(int index,int product)=>12;
    public bool employeesOnRiot;
    public GameObject employeeParentOBJ=new();
    public float currentHappinessLevel=100,extraEmployeeSpeedFactor=0;
    public GameObject checkoutOBJ=new(),boxesOBJ=new(),storageOBJ=new(),manufacturingBoxesOBJ=new(),shelvesOBJ=new();
    public List<GameObject> manufacturingProducersList=new(),brokenFurnitureList=new();
    public void UserCode_CmdChangeEmployeePriority__Int32__Int32(int index,int role)
    {
        priorityArray[index]=employeesArray[index].GetComponent<NPC_Info>().taskPriority=role;
    }
}
public class NPC_Info
{
    public bool isEmployee=true,employeeDismissed,chasingThief,playingCoroutine,moving;
    public int state,equippedItem,taskPriority;
    public int cashierValue=5,restockerValue=5,storageValue=5,securityValue=5,technicianValue=5,orderingValue=5,manufacturingValue=5;
    public int securityLevel;
    public int cashierLevel,restockerLevel,storageLevel,technicianLevel,orderingLevel,manufacturingLevel;
    public int cashierExperience,restockerExperience,storageExperience,technicianExperience,orderingExperience,manufacturingExperience,securityExperience;
    public GameObject currentChasedThiefOBJ,gameObject;
    public string NPCName="Employee";
    public Transform transform=>gameObject.transform;
    public UnityEngine.AI.NavMeshAgent agent=new();
    public T GetComponent<T>() where T:class=>agent as T;
    public NPC_Info(int role){taskPriority=role;gameObject=new GameObject(this);}
}
public class OrderPackaging
{
    public static OrderPackaging Instance;
    public bool isOrderDepartmentActivated;
    public string[] ordersData;
}
public class ManufacturingProduction
{
    public bool isServer=true,assignedToEmployee,ready,claimed;
    public List<int> productQueue=new();
}
public class Data_Container
{
    public bool isServer=true,isBroken,isCheckoutClosed,isOccupiedByNPCCashier;
    public Transform standSpot=new();
    public int[] productInfoArray;
    public bool[] checkoutQueue;
}
public class BoxData {public bool isServer=true;public int productID,numberOfProducts;}
public class ManufacturingBoxData {public int numberOfProducts;}
namespace BetterSupermarketTogether
{
    internal partial class BetterSupermarketPlugin
    {
        internal static BetterSupermarketPlugin Instance;
        internal DeepSeekCompanion Companion;
    }
    internal static class SettingsPanelUI {internal static bool PanelOpen,QuickOpen,Typing;}
    internal static class CompanionGameChat
    {
        internal static int Notices;
        internal static void Notice(string speaker,string text)=>Notices++;
    }
    internal static class RestockAssignments
    {
        internal static void Collect(NPC_Manager manager,GameObject who,bool all,out HashSet<int> taken,out int ignored)
        {taken=new HashSet<int>{99};ignored=0;}
        internal static bool TryGetWaitTarget(NPC_Info employee,out int wait){wait=0;return employee.playingCoroutine;}
        internal static void ForgetTask(NPC_Info employee){}
    }
    internal static class CompanionLife
    {
        internal static bool Moving(NPC_Info e)=>e.moving;
        internal static bool Idle(NPC_Info e)=>!e.moving && e.state==0 && e.equippedItem==0;
    }
    internal static class ProductionLifecycle
    {
        internal static object AssignedTable(NPC_Info e)=>null;
        internal static bool ReadyOrProducing(ManufacturingProduction t)=>t.ready;
        internal static bool AutoClaimed(ManufacturingProduction t)=>t.claimed;
    }
    internal sealed partial class CompanionWorkWorld : ICompanionWorkWorld
    {
        internal bool Remodel,Verified;
        internal CompanionDuty Next;
        internal CompanionDuty InspectAisles(CompanionDutyPolicy p,CompanionGrowth g,CompanionDutyPolicy.Period stage,float now,string focus=null)=>Next;
        internal bool DutyVerified(CompanionDuty duty)=>Verified;
        internal static string ProductName(int id)=>Name(id);
        private NPC_Manager Manager=>NPC_Manager.Instance;
        private NPC_Info _employee=>Manager.employeesArray[0].GetComponent<NPC_Info>();
        internal static MockHost Player;
        private static string Name(int id)=>"item"+id;
        private Transform Shelves=>Manager.shelvesOBJ.transform;
        internal bool ChangingNativeRole=>false;
        private int? original;
        internal int? SavedOriginal=>original;
        internal int? SupportOriginal=>original;
        public bool Safe=>Manager.employeesArray[0].GetComponent<NPC_Info>().equippedItem==0;
        public ModText.Message Start(CompanionStep step)
        {
            original??=Manager.priorityArray[0];
            Manager.UserCode_CmdChangeEmployeePriority__Int32__Int32(0,Array.IndexOf(CompanionProtocol.Roles,step.Role));
            return null;
        }
        public CompanionProgress Poll(CompanionStep step,double elapsed,out ModText.Message detail)
        {detail=null;return elapsed>=step.Seconds?CompanionProgress.Complete:CompanionProgress.Running;}
        public void Release(){}
        public void PrepareHandoff(){}
        public void Rest(){if(original.HasValue)Manager.UserCode_CmdChangeEmployeePriority__Int32__Int32(0,original.Value);original=null;}
    }
    internal sealed partial class DeepSeekCompanion
    {
        private sealed class Options
        {
            internal bool ChangingRole=>false;
            internal object World(NPC_Info e)=>null;
            internal bool ReactingToVisit,Active,Help=true;
            internal int Energy=90,Value=6;
        }
        private readonly Options _avatar=new(),_riceBreak=new(),Behavior=new(),AssistantStaff=new(),_mood=new(),_remarksPerHour=new();
        private readonly CompanionPlanRunner _plan=new();
        private readonly CompanionWorkWorld WorkWorld=new();
        private readonly CompanionStaffWorld StaffWorld=new();
        private readonly CompanionMemory _memory=new();
        private bool _testDuty,_companyPlan,_displaying;
        private float _craftUntil,_demolitionUntil;
        private bool PartnerActive=>_testDuty && DispatchEnabled && !DispatchPaused && Behavior.Help;
        private bool AfterClosing=>!GameData.Instance.isSupermarketOpen && GameData.Instance.timeOfDay>=22.5f;
        private bool CanAssist()=>!_plan.Owns && WorkWorld.Safe && !SettingsPanelUI.Typing;
        private void Changed(){}
        private string MindFocus{get;set;}
        private bool PartnerBusy=>false;
        private void PartnerQuiet(bool quiet){}
        private bool _assistantMode,AutoResearch,AreaActive;
        private readonly CompanionRemarkGate _remarkGate=new();
        private readonly CompanionPresencePolicy _presence=new();
        private bool GameChatEnabled=>true;
        private string SpeakerName=>"companion";
        private ModText.Message _status;
        private float _nextHarnessState;
        private int BoundIndex=>0;
        private NPC_Info _bound;
        internal NPC_Info BoundEmployee=>_bound;
        private void Persist(){}
        private void QueuePlan(List<CompanionStep> steps,bool automatic)
        { _plan.Replace(steps,automatic);_plan.Tick(Time.time,WorkWorld); }
    }
}
