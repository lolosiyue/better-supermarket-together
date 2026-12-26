using BetterSupermarketTogether;
using UnityEngine;

try
{
int checks=0;
void Check(bool passed,string label)
{
    if(!passed)throw new Exception(label);
    checks++;
    Console.WriteLine("PASS "+label);
}
string Name(int id)=>id==0?"Milk":"Milk tea";
Check(CompanionCarry.Resolve("Milk",[0,1],Name,out int product)==null && product==0,"exact before partial");
Check(CompanionCarry.Resolve("mi",[0,1],Name,out _)?.WireText.Contains("#1")==true,"no guessing ambiguous product");
Check(CompanionCarry.Resolve("#1",[1],Name,out product)==null && product==1,"numeric ID from warehouse only");
Check(CompanionCarry.Resolve("1",[0],Name,out _)!=null,"out of stock rejected");
Check(CompanionCarry.Resolve("",[0],Name,out _)!=null,"blank rejected");
var m=NPC_Manager.Instance;
var employee=new NPC_Info();
Data_Container Rack(GameObject root,int x,params int[] slots)
{
    var rack=new Data_Container{productInfoArray=slots};
    rack.transform.parent=root.transform;
    rack.transform.rack=rack;
    rack.standSpot.position=new Vector3(x);
    root.transform.Add(rack.transform);
    return rack;
}
var small=Rack(m.storageOBJ,3,0,2);
var full=Rack(m.storageOBJ,5,1,10,0,8);
full.transform.signed=true;
var wrong=Rack(m.shelvesOBJ,8,1,0);
var other=Rack(m.shelvesOBJ,10,0,0);
var target=Rack(m.shelvesOBJ,12,0,4,1,0,0,1);
{
    var aisle=new CompanionWorkWorld(employee);
    var policy=new CompanionDutyPolicy();
    var trading=CompanionDutyPolicy.Period.Trading;
    policy.Begin(1,trading,0);
    var far=Rack(m.shelvesOBJ,50,1,0);
    var task=aisle.InspectAisles(policy,null,trading,3);
    Check(task.Rack==wrong && task.Pair==0,"closest unclaimed empty shelf wins a tie");
    Check(aisle.InspectAisles(policy,null,trading,3,"sku0").Rack==other,"model can select a specific stocked SKU over a nearer empty row");
    RestockAssignments.Claimed.UnionWith([0,1,2]);
    task=aisle.InspectAisles(policy,null,trading,4);
    Check(task.Rack==far && task.Step.OneDelivery && task.Step.Product==1,"no commands: find a stockout 50 metres away");
    Check(!aisle.DutyVerified(task),"assigning a delivery gives no credit");
    far.productInfoArray=[1,1];
    Check(!aisle.DutyVerified(task),"other worker filling the shelf does not count");
    aisle.Deliver(task);Check(aisle.DutyVerified(task),"verified delivery needs native progress and an exact matching shelf");
    far.productInfoArray=[0,1];Check(!aisle.DutyVerified(task),"relabelled shelf cannot verify old work");
    far.productInfoArray=[1,1];
    Check(aisle.InspectAisles(policy,null,trading,5).Kind==CompanionDutyPolicy.Job.Low,"low shelf is topped up before it sells out");
    far.productInfoArray=[1,2];
    Check(aisle.InspectAisles(policy,null,trading,5,"restock").Kind==CompanionDutyPolicy.Job.Low,
        "Harness restock preference advances a real half-depleted row");
    var trash=new TrashSpawn();trash.gameObject.item=trash;trash.transform.position=new Vector3(40);
    UnityEngine.Object.All=[trash];
    far.productInfoArray=[1,0];
    Check(aisle.InspectAisles(policy,null,trading,6,"clean").Kind==CompanionDutyPolicy.Job.Clean &&
        aisle.InspectAisles(policy,null,trading,6).Kind==CompanionDutyPolicy.Job.Empty,
        "Harness cleanup preference really changes the chosen task");
    far.productInfoArray=[1,1];
    var clean=aisle.InspectAisles(policy,null,trading,6);
    Check(clean.Kind==CompanionDutyPolicy.Job.Clean,"remote litter takes precedence over a partial shelf");
    trash.cleanerIsAfterIt=true;
    Check(aisle.InspectAisles(policy,null,trading,7).Kind==CompanionDutyPolicy.Job.Low,"yield to another cleaner");
    UnityEngine.Object.All=[];
    far.productInfoArray=[1,5];
    var patrol=aisle.InspectAisles(policy,null,trading,8);
    Check(patrol.Kind==CompanionDutyPolicy.Job.Patrol && ((CompanionOrder)patrol.Step.Order).Quiet,"quiet visit when the store has no urgent work");
    policy.Started(patrol.Kind,8);
    Check(aisle.InspectAisles(policy,null,trading,9)==null,"no walking in circles after a quiet check");
    far.productInfoArray=[1,0];policy.Skip(far.GetInstanceID(),10);
    Check(aisle.InspectAisles(policy,null,trading,11)==null,"cool down an unreachable target");
    Check(aisle.InspectAisles(policy,null,trading,71).Rack==far,"failed target becomes eligible for recheck");
    RestockAssignments.Claimed.Clear();m.shelvesOBJ.transform.Remove(far.transform);
}
int visits=0;
CompanionProgress Tick(CompanionCarry job)
{
    Time.time+=1;
    return job.Poll(employee,()=>{visits++;return true;},out _);
}
CompanionCarry Start()
{
    if(CompanionCarry.Select(employee,0,out var trip)!=null)throw new Exception("no box");
    return trip;
}
m.isServer=false;
Check(CompanionCarry.Select(employee,0,out _)!=null,"client cannot take a box");
m.isServer=true;
var blocked=Rack(m.storageOBJ,-1,0,12);
var job=Start();
var occupied=new HashSet<int>();var reserved=new HashSet<long>();
job.Reserve(occupied,reserved);
Check(reserved.SetEquals([SmarterRestockerTaskPatch.SlotKey(1,2)]),"largest reachable box reserved");
job.Place(employee,target,"S3");
Check(job.ShelfId==null && Tick(job)==CompanionProgress.Running && full.productInfoArray[3]==8 && employee.transform.position.x==5,"walk before pickup, no early debit or target");
Check(Tick(job)==CompanionProgress.Running && full.productInfoArray.SequenceEqual([1,10,0,-1]) &&
    small.productInfoArray[1]==2 && employee.equippedItem==1 && employee.boxNumberOfProducts==8 && employee.state==5,"one labeled slot becomes held box with native return state");
for(int i=0;i<200;i++)Tick(job);
Check(visits==200 && other.productInfoArray[1]==0 && employee.boxNumberOfProducts==8,"follow without automatic placement");
job.Place(employee,wrong,"S1");
Check(job.ShelfId==null,"reject wrong product");
RestockAssignments.Claimed.Add(2);
job.Place(employee,target,"S3");
Check(job.ShelfId==null,"reject another worker's destination");
RestockAssignments.Claimed.Clear();
job.Place(employee,other,"S2");
Tick(job);
other.productInfoArray[0]=1;
Check(Tick(job)==CompanionProgress.Running && job.ShelfId==null && visits==201 && employee.boxNumberOfProducts==8,"changed label returns to follow with same box");
other.productInfoArray[0]=0;
job.Place(employee,target,"S3");
job.Place(employee,other,"S2");
occupied.Clear();reserved.Clear();job.Reserve(occupied,reserved);
Check(occupied.SetEquals([2]) && reserved.Count==0 && job.ShelfId=="S3","destination locked and source released");
Tick(job);
Check(employee.transform.position.x==12 && target.productInfoArray[1]==4,"walk before placing");
Check(Tick(job)==CompanionProgress.Running && target.productInfoArray[1]==5 && employee.boxNumberOfProducts==7,"first row respects capacity");
Check(Tick(job)==CompanionProgress.Running && target.productInfoArray[5]==3 && employee.boxNumberOfProducts==5,"placement rate limited to skill");
Check(Tick(job)==CompanionProgress.Complete && target.productInfoArray.SequenceEqual([0,5,1,0,0,5]) &&
    other.productInfoArray[1]==0 && employee.boxNumberOfProducts==3 && employee.state==5,"only target stocked, five placed and three returned to native control");
employee=new NPC_Info();
job=Start();
Tick(job);
small.productInfoArray[0]=1;
Check(Tick(job)==CompanionProgress.Failed && employee.equippedItem==0 && small.productInfoArray[1]==2,"source changed in transit");
small.productInfoArray[0]=0;
job=Start();
RestockAssignments.Busy.Add(0);
Check(Tick(job)==CompanionProgress.Failed && small.productInfoArray[1]==2,"recheck late reservation");
Check(CompanionCarry.Select(employee,0,out _)!=null,"no remaining source");
RestockAssignments.Busy.Clear();
employee.refuse=true;
Check(Tick(Start())==CompanionProgress.Failed && small.productInfoArray.SequenceEqual([0,2]) && employee.boxNumberOfProducts==0,"restore slot if equip rejected");
employee.refuse=false;
job=Start();Tick(job);
Check(small.productInfoArray.SequenceEqual([-1,-1]),"unlabeled rack cleared");
job.Place(employee,target,"S3");
Check(job.ShelfId==null,"full shelf rejected");
job.Place(employee,other,"S2");
Tick(job);
other.transform.parent=null;
Check(Tick(job)==CompanionProgress.Running && job.ShelfId==null && employee.boxNumberOfProducts==2,"shelf removed without retargeting");
other.transform.parent=m.shelvesOBJ.transform;
job.Place(employee,other,"S2");
Check(Tick(job)==CompanionProgress.Complete && other.productInfoArray[1]==2 && employee.boxNumberOfProducts==0,"empty box ready for recycling");
Check(Tick(job)==CompanionProgress.Failed && other.productInfoArray[1]==2,"repeat poll cannot add goods");
Check(blocked.productInfoArray[1]==12,"unreachable larger box never taken");
employee=new NPC_Info();
small.productInfoArray=[0,4];
job=Start();
Time.time+=181;
Check(Tick(job)==CompanionProgress.Failed && small.productInfoArray[1]==4,"pickup timeout has no cost");
job=Start();Tick(job);Tick(job);
job.Place(employee,other,"S2");
Time.time+=181;
Check(Tick(job)==CompanionProgress.Running && job.ShelfId==null && employee.boxNumberOfProducts==4,"delivery timeout resumes following");
job.Place(employee,other,"S2");
employee.boxProductID=1;
Check(Tick(job)==CompanionProgress.Failed && other.productInfoArray[1]==2,"never place a substituted box");
OrderChecks.Run(Check);
var failures=new List<string>();
void Edge(bool ok,string label)
{
    if(ok)Check(true,label);
    else {failures.Add(label);Console.WriteLine("BOUNDARY FAIL "+label);}
}
employee=new NPC_Info{equippedItem=1,boxProductID=0,boxNumberOfProducts=4};
var special=Rack(m.shelvesOBJ,3,0,1);
employee.transform.position=special.standSpot.position;
job=CompanionCarry.Held(0);
special.isBroken=true;
job.Place(employee,special,"S4");
Edge(job.ShelfId==null,"broken rack cannot be selected");
special.isBroken=false;
job=CompanionCarry.Held(0);
job.Place(employee,special,"S4");
special.isBroken=true;
var state=Tick(job);
Edge(state==CompanionProgress.Running && job.ShelfId==null && special.productInfoArray[1]==1 &&
    employee.boxNumberOfProducts==4,"rack breaks after confirmation and no goods move");
special.isBroken=false;
special.productInfoArray=[0,1];
employee=new NPC_Info{equippedItem=1,boxProductID=0,boxNumberOfProducts=4};
employee.transform.position=special.standSpot.position;
job=CompanionCarry.Held(0);
job.Place(employee,special,"S4");
special.refuseAdd=true;
for(int i=0;i<185;i++)Tick(job);
Edge(employee.restockerExperience==0,"native refusal never grants experience");
Edge(job.ShelfId==null && special.productInfoArray[1]==1 && employee.boxNumberOfProducts==4,
    "refused placement cannot renew the timeout forever");
special.refuseAdd=false;
employee=new NPC_Info();
small.productInfoArray=[0,4];
job=Start();
Tick(job);
small.productInfoArray=[0,0,1];
Edge(Tick(job)==CompanionProgress.Failed && employee.equippedItem==0,"changed warehouse slot shape");
small.productInfoArray=[0,4];
employee=new NPC_Info();
job=Start();
Edge(Tick(job)==CompanionProgress.Running && employee.equippedItem==0 && small.productInfoArray[1]==4,
    "still travelling before source breaks");
small.isBroken=true;
Edge(Tick(job)==CompanionProgress.Failed && employee.equippedItem==0 && small.productInfoArray[1]==4,
    "source breaks during pickup");
small.isBroken=false;
small.productInfoArray=[0,4];
employee=new NPC_Info();
job=Start();Tick(job);
employee.employeeDismissed=true;
Edge(Tick(job)==CompanionProgress.Failed && employee.equippedItem==0 && small.productInfoArray[1]==4,
    "dismissal in transit does not take stock");
small.productInfoArray=[0,4];
employee=new NPC_Info();
job=Start();Tick(job);Tick(job);
special.productInfoArray=[0,4];
job.Place(employee,special,"S4");
Tick(job);
Edge(employee.boxNumberOfProducts==3 && special.productInfoArray[1]==5 && employee.restockerExperience==1,
    "one space accepts exactly one unit");
employee=new NPC_Info();
small.productInfoArray=[0,4];
small.isBroken=true;
Edge(CompanionCarry.Select(employee,0,out _ )!=null,"skip broken warehouse fixture during selection");
small.isBroken=false;
small.productInfoArray=[0,4,1];
Edge(CompanionCarry.Select(employee,0,out _ )!=null,"skip incomplete warehouse pairs at selection");
special.productInfoArray=[0,1,0];
job=CompanionCarry.Held(0);
job.Place(employee,special,"S4");
Edge(job.ShelfId==null,"skip incomplete retail pairs");
special.productInfoArray=[0,1];
employee=new NPC_Info{equippedItem=1,boxProductID=0,boxNumberOfProducts=6};
employee.transform.position=special.standSpot.position;
job=CompanionCarry.Held(0);job.Place(employee,special,"S4");
Tick(job);
special.isBroken=true;
Edge(Tick(job)==CompanionProgress.Complete && special.productInfoArray[1]==3 && employee.boxNumberOfProducts==4,
    "partial delivery preserves exact balance if fixture breaks");
special.isBroken=false;
special.productInfoArray=[0,0,0,1];
job=CompanionCarry.Held(0);job.RequiredPair=2;job.Place(employee,special,"S4");
Tick(job);
Edge(special.productInfoArray[1]==0 && special.productInfoArray[3]==3 && employee.boxNumberOfProducts==2,
    "prepared delivery keeps exact row even with another matching label");
job=CompanionCarry.Held(0);job.RequiredPair=2;job.Place(employee,special,"S4");
special.productInfoArray[2]=1;
Edge(Tick(job)==CompanionProgress.Failed && special.productInfoArray[1]==0 && employee.boxNumberOfProducts==2,
    "relabel during trip cannot redirect goods to another row");
if(failures.Count!=0)throw new Exception(string.Join(", ",failures));
Console.WriteLine($"{checks} carry checks passed (simulated navigation and game objects).");
}
catch (Exception error)
{
    Console.Error.WriteLine("FAIL: "+error);
    return 1;
}
return 0;

namespace UnityEngine
{
    public record struct Vector3(float x,float y=0,float z=0)
    {
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x);
        public static Vector3 zero=>default;
        public static Vector3 up=>new(0,1);
        public static Vector3 down=>new(0,-1);
        public float sqrMagnitude=>x*x+y*y+z*z;
        public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator *(Vector3 a,float f)=>new(a.x*f,a.y*f,a.z*f);
        public static float SqrMagnitude(Vector3 v)=>v.x*v.x;
    }
    public class Transform:List<Transform>
    {
        public GameObject gameObject=>new();
        public int childCount=>Count;
        public Transform GetChild(int i)=>this[i];
        public Transform parent;
        public Vector3 position;
        public Data_Container rack;
        public bool signed;
        public Transform Find(string key)=>signed?this:null;
        public int GetSiblingIndex()=>parent.IndexOf(this);
        public T GetComponent<T>() where T:class=>rack as T;
    }
    public class GameObject
    {
        public bool activeInHierarchy=true;
        public int GetInstanceID()=>GetHashCode();
        public Transform transform=new();public bool destroyed;public object item;
        public T GetComponent<T>() where T:class=>item as T;
    }
    public static class Time {public static float time;}
}
namespace BetterSupermarketTogether
{
    internal enum CompanionProgress { Running, Complete, Failed }
    internal class EmployeeNavigation(GameObject employee)
    {
        public bool Ready=>true;
        public bool IsNear(Vector3 v,float distance)=>Math.Abs(employee.transform.position.x-v.x)<=distance;
        public bool CanTravel(Vector3 a,Vector3 b)=>CanReach(a) && CanReach(b);
        public bool IsAt(Vector3 v)=>employee.transform.position==v;
        public bool CanReach(Vector3 v)=>v.x>=0;
        public bool MoveTo(Vector3 v){employee.transform.position=v;return true;}
    }
    internal static class SmarterRestockerTaskPatch
    {
        internal static long SlotKey(int index,int pair)=>((long)index<<32)+pair;
    }
    internal static class RestockAssignments
    {
        internal static HashSet<int> Claimed=new();
        internal static HashSet<long> Busy=new();
        internal static void Collect(NPC_Manager m,GameObject employee,bool manufacturing,out HashSet<int> shelves,out HashSet<long> sources)
        {shelves=Claimed;sources=Busy;}
    }
}
public class Data_Container
{
    public int GetInstanceID()=>GetHashCode();
    public bool isServer=true;
    public Transform transform=new(),standSpot=new();
    public int[] productInfoArray;
    public int fixes;
    public bool isBroken;
    public void CmdFixBreakingEvent(){isBroken=false;fixes++;}
    public void EmployeeUpdateArrayValuesStorage(int i,int id,int n){productInfoArray[i]=id;productInfoArray[i+1]=n;}
    public bool breakOnTake;
    public void NPCGetsItemFromRow(int product)
    {
        if(breakOnTake){isBroken=true;return;}
        for(int i=productInfoArray.Length-2;i>=0;i-=2)
            if(productInfoArray[i]==product && productInfoArray[i+1]>0){productInfoArray[i+1]--;break;}
    }
    public bool refuseAdd;
    public void EmployeeAddsItemToRow(int row,int count){if(!refuseAdd)productInfoArray[row+1]+=count;}
}
public class NPC_Manager
{
    public bool isServer=true;
    public static NPC_Manager Instance=new();
    public GameObject storageOBJ=new(),shelvesOBJ=new(),boxesOBJ=new(),employeeParentOBJ=new();
    public List<GameObject> brokenFurnitureList=new();
    public float employeeItemPlaceWait=.2f;
    public int GetMaxProductsPerRow(int shelf,int product)=>5;
}
public class NPC_Info
{
    public GameObject gameObject=new();
    public Transform transform=>gameObject.transform;
    public int boxProductID,boxNumberOfProducts,equippedItem,state,restockerLevel=2,restockerExperience,restockerValue=1;
    public int NetworkboxNumberOfProducts {set=>boxNumberOfProducts=value;}
    public int NetworkboxProductID {set=>boxProductID=value;}
    public bool refuse,employeeDismissed;
    public int taskPriority=2,technicianLevel=10;
    public bool playingCoroutine;
    public GameObject currentFurnitureToFix;
    public string NPCName="Companion";
    public GameObject randomBox;
    public T GetComponent<T>() where T:new()=>new();
    public void EquipNPCItem(int index){if(!refuse)equippedItem=index;}
}
