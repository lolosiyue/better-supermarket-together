using System.Reflection;
using BetterSupermarketTogether;
using UnityEngine;
namespace HarmonyLib
{
    internal class HarmonyPatch(Type t,string name):Attribute { public string Key=>t.Name+name; }
    internal static class AccessTools
    {
        public static MethodInfo Method(Type t,string name)=>t.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic);
    }
}
namespace UnityEngine.SceneManagement
{
    internal class SceneManager
    {
        public static string Layout="Layout_3_Plaza";
        public static SceneManager GetActiveScene()=>new();
        public string name=>Layout;
    }
}
namespace UnityEngine
{
    internal static class Time { public static float time; public static float unscaledTime=>time; }
    internal enum FindObjectsSortMode { None }
    internal static class Object
    {
        internal static List<DemolishDebrisControl> Heaps=new();
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>Heaps.OfType<T>().ToArray();
    }
    internal struct Vector3(float x,float y,float z)
    {
        public float x=x,y=y,z=z;
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 forward=>new(0,0,1);
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 operator *(Vector3 a,float b)=>new(a.x*b,a.y*b,a.z*b);
    }
    internal struct Quaternion
    {
        public static Quaternion Euler(int x,int y,int z)=>default;
        public static Vector3 operator *(Quaternion q,Vector3 v)=>v;
    }
    internal class Collider { public bool enabled=>true; public Collider bounds=>this; public Vector3 center=>default; }
    internal class GameObject
    {
        public readonly Transform transform;
        public bool activeSelf=true,Visible=true;
        public bool activeInHierarchy=>activeSelf && Visible;
        public GameObject(){transform=new Transform(this);}
    }
    internal class Transform(GameObject owner):List<Transform>
    {
        public Transform parent;
        public GameObject gameObject=>owner;
        public Vector3 position;
        public object Marker;
        public int childCount=>Count;
        public Transform GetChild(int i)=>this[i];
        public int GetInstanceID()=>GetHashCode();
        public int GetSiblingIndex()=>parent.IndexOf(this);
        public T GetComponent<T>() where T:class=>Marker as T;
        public Transform Child(float x=0,float y=0)
        {
            var child=new GameObject().transform;
            child.position=new(x,y,0);child.parent=this;Add(child);return child;
        }
    }
}
namespace BetterSupermarketTogether
{
    internal class NPC_Info
    {
        public GameObject gameObject=new();
        public Transform transform=>gameObject.transform;
        public int equippedItem=0;
        public bool employeeDismissed=false;
    }
    internal class PlayerPermissions
    {
        public bool Allowed=true;
        public bool isLocalPlayer=true,isServer=true;
        public bool RequestMP()=>Allowed;
        public T GetComponent<T>() where T:class=>this as T;
    }
    internal class GameData
    {
        public static GameData Instance=new();
        public bool isServer=true;
        public int gameDay=10;
        public float gameFunds=1000;
        public DemolishableManager Manager=new();
        public T GetComponent<T>() where T:class=>Manager as T;
    }
    internal class AchievementsManager
    {
        public static AchievementsManager Instance=new();
        public int layoutNumberOfPillars=1,layoutNumberOfBeams=1;
    }
    internal class Demolishable {}
    internal class DemolishDebrisControl
    {
        public GameObject debrisParentOBJ=new();
        public bool isServer=true;
        internal static DemolishDebrisControl Spawn(float x)
        {
            var h=new DemolishDebrisControl();
            for(int i=0;i<3;i++)h.debrisParentOBJ.transform.Child(x);
            UnityEngine.Object.Heaps.Add(h);return h;
        }
        protected void UserCode_CmdRemoveDebris__Int32(int i)
        {
            var piece=debrisParentOBJ.transform[i].gameObject;
            if(!piece.activeSelf)throw new Exception("Duplicate debris request");
            piece.activeSelf=false;DemolishableManager.Calls.Add("clear");
        }
    }
    internal class DemolishableManager
    {
        public static List<string> Calls=new();
        public bool isServer=true;
        public string[] demolishableValues=["",""];
        public float[] demolishingCosts=[100,50];
        public GameObject demolishableParentRootOBJ=new();
        public Action Finish;
        protected void UserCode_CmdDemolishItem__Int32__Int32(int group,int index)
        {
            Calls.Add("strike");
            GameData.Instance.gameFunds-=demolishingCosts[group];
            var children=demolishableParentRootOBJ.transform[group];
            string bits=demolishableValues[group];
            if(bits=="")bits=new string('0',children.Count);
            if(bits[index]!='0')return;
            demolishableValues[group]=bits.Remove(index,1).Insert(index,"1");
            Finish=()=>{
                var t=children[index];t.gameObject.activeSelf=false;
                DemolishDebrisControl.Spawn(t.position.x);Finish=null;
            };
        }
    }
    internal static class ModText
    {
        public static string Get(string s)=>s;
        internal class Message(string s,params object[] args)
        {
            public static implicit operator Message(string s)=>new(s);
            public override string ToString()=>string.Format(s,args);
        }
    }
    internal class BetterSupermarketPlugin
    {
        public static bool EnablePlugin=true,IsHost=true;
        public static BetterSupermarketPlugin Instance=new();
        public DeepSeekCompanion Companion;
        public static BetterSupermarketPlugin Log=>Instance;
        public void LogWarning(string error)=>throw new Exception(error);
    }
    internal interface ICompanionOrder { ModText.Message Label{get;} }
    internal class CompanionStep { public string Kind;public ICompanionOrder Order; }
    internal enum CompanionProgress { Running,Failed,Complete }
    internal class EmployeeNavigation(GameObject employee)
    {
        public bool Ready=>employee!=null;
        public bool TrySample(Vector3 p,out Vector3 result){result=p;return p.x<100;}
        public bool CanReach(Vector3 point)=>true;
    }
    internal sealed partial class CompanionWorkWorld
    {
        internal static PlayerPermissions Player=new();
        internal NPC_Info _employee=new();
        internal bool Safe=>true;
        internal class Order
        {
            public float Due,NextMove,Deadline;
            public bool Arrived;
            public Vector3 Point;
        }
        internal Order _order=new();
        internal Action<bool> ServiceStarted=null;
        private bool Reach(Vector3 p,out bool blocked,bool close,float range=1.85f)
        {blocked=false;_employee.transform.position=p;return true;}
        public CompanionProgress Tick(DemolitionJob job)=>BuildTick(job,out _);
    }
    internal static class SettingsPanelUI {public static bool PanelOpen=false,QuickOpen=false,Typing=false;}
    internal sealed partial class DeepSeekCompanion
    {
        internal class Runner
        {
            internal CompanionStep Active;
            internal CompanionStep Requested=>Active;
            internal bool Authorized=true,Automatic=true;
            internal bool Owns=>Active!=null;
            internal void Cancel()=>Active=null;
        }
        internal Runner _plan=new(),StaffWorld=new();
        internal bool BoxPending=false,AreaActive=false,AutoResearch=false,_assistantMode=false;
        internal class State {internal bool Active=false,ReactingToVisit=false;}
        internal State _avatar=new(),_riceBreak=new();
        internal object _memory=new object();
        internal float _nextHarnessState;
        internal CompanionWorkWorld WorkWorld=new();
        internal NPC_Info _bound=>WorkWorld._employee;
        internal ModText.Message _status;
        internal string Status{set=>_status=value;}
        private bool ReadyToHelp(NPC_Info worker)=>worker.equippedItem==0;
        internal class Result { internal ModText.Message Notice="queued"; }
        internal Result QueuePlan(List<CompanionStep> steps,bool automatic=false)
        { _plan.Active=steps.Single();return new Result(); }
        internal void Sweep()=>TickSweep();
        internal void Stop(){ResetBuilding();_plan.Cancel();}
        internal DemolitionJob Job=>Building;
    }
}
