using BetterSupermarketTogether;
using UnityEngine;
using StarterAssets;

internal static class OrderChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var m=NPC_Manager.Instance;
        var worker=new NPC_Info();
        var host=FirstPersonController.Instance.host;
        host.transform.position=new Vector3(10);
        var world=new CompanionWorkWorld(worker);
        host.equippedItem=1;host.extraParameter1=0;host.extraParameter2=4;
        var take=new CompanionOrder{From="player",To="hold",InHand=host.instantiatedOBJ,Product=0,Units=4};
        world.Begin(take);
        check(world.Tick()==CompanionProgress.Running && worker.equippedItem==0 && host.equippedItem==1,"reach player before exchanging goods");
        host.instantiatedOBJ=new();
        check(world.Tick()==CompanionProgress.Failed && host.extraParameter2==4 && worker.equippedItem==0,"changed hand object cannot be taken");
        take.InHand=host.instantiatedOBJ;
        world.Begin(take);
        check(world.Tick()==CompanionProgress.Running && host.equippedItem==0 && worker.equippedItem==1 &&
            worker.boxNumberOfProducts==4 && host.extraParameter2<0,"player to employee transfers one real box");
        world.Redirect("wait",new Vector3(12));world.Tick();world.Tick();
        check(worker.transform.position.x==12 && worker.boxNumberOfProducts==4 && world.Waiting,"waiting preserves held box");
        world.Redirect("give",default);world.Tick();host.equippedItem=3;
        check(world.Tick()==CompanionProgress.Running && host.equippedItem==3 && worker.boxNumberOfProducts==4,"new equipment during return is not overwritten");
        host.equippedItem=0;
        world.Redirect("give",default);
        check(world.Tick()==CompanionProgress.Complete && host.equippedItem==1 && host.extraParameter2==4 &&
            worker.equippedItem==0 && worker.boxNumberOfProducts==0,"employee to player preserves count");
        check(world.Tick()==CompanionProgress.Failed && host.extraParameter2==4,"duplicate frame cannot repeat exchange");

        var debris=new TrashSpawn();debris.gameObject.item=debris;
        debris.transform.position=new Vector3(11);
        UnityEngine.Object.All=[debris];
        var repair=new Data_Container{isBroken=true};var broken=new GameObject{item=repair};
        broken.transform.signed=true;broken.transform.position=new Vector3(11);m.brokenFurnitureList.Add(broken);
        check(world.Services(new Vector3(80)).Count==0,"patrol never targets another area");
        var service=world.Services(new Vector3(10));
        check(service.Count==2 && ((CompanionOrder)service[0].Order).To=="fix","patrol selects broken equipment and unclaimed litter");
        var poses=new List<bool>();world.ServiceStarted=clean=>poses.Add(clean);
        world.Begin((CompanionOrder)service[0].Order);
        world.Tick();world.Tick();
        check(repair.fixes==0 && poses.SequenceEqual([false]),"one repair gesture after reaching equipment, no instant fix");
        for(int i=0;i<12 && world.Tick()==CompanionProgress.Running;i++){}
        check(repair.fixes==1 && !repair.isBroken,"one repair after arrival and native service delay");
        world.Begin((CompanionOrder)service[1].Order);world.Tick();debris.cleanerIsAfterIt=true;
        check(world.Tick()==CompanionProgress.Complete && debris.clears==0 && world.Services(new Vector3(10)).Count==0,"yield to cleaner even during a service stop");
        debris.cleanerIsAfterIt=false;
        world.Begin((CompanionOrder)world.Services(new Vector3(10))[0].Order);
        for(int i=0;i<7;i++)world.Tick();
        check(debris.clears==1,"no duplicate cleanup while waiting for server response");
        check(poses.SequenceEqual([false,true,true]),"one work gesture per service attempt");
        var ground=new BoxData{productID=1,numberOfProducts=5};
        ground.transform.parent=m.boxesOBJ.transform;ground.transform.position=new Vector3(15);
        var pick=new CompanionOrder{From="ground",To="hold",Product=1,Units=5,Box=ground};
        world.Begin(pick);world.Tick();ground.numberOfProducts=2;
        check(world.Tick()==CompanionProgress.Failed && !ground.gameObject.destroyed && worker.equippedItem==0,"changed ground box not destroyed");
        ground.numberOfProducts=5;
        world.Begin(pick);
        check(world.Reserved(ground.gameObject) && world.Tick()==CompanionProgress.Running && ground.gameObject.destroyed &&
            worker.boxNumberOfProducts==5 && !world.Reserved(ground.gameObject),"claim and collect a loose box once");
        world.Redirect("drop",new Vector3(20));world.Tick();Physics.Blocked=true;
        check(world.Tick()==CompanionProgress.Running && worker.boxNumberOfProducts==5 && ManagerBlackboard.Spawned==0,"blocked spot preserves cargo");
        Physics.Blocked=false;
        world.Redirect("drop",new Vector3(20));
        check(world.Tick()==CompanionProgress.Complete && ManagerBlackboard.Spawned==5 && worker.equippedItem==0,"drop produces one box on reachable floor");
        var source=new Data_Container{productInfoArray=[0,4,1,2,0,3]};
        var dest=new Data_Container{productInfoArray=[0,2,2,0]};
        foreach(var shelf in new[]{source,dest})
        {
            shelf.transform.parent=m.shelvesOBJ.transform;m.shelvesOBJ.transform.Add(shelf.transform);
            shelf.transform.rack=shelf;
        }
        source.standSpot.position=new Vector3(27);dest.standSpot.position=new Vector3(33);
        check(world.ShelfTrips(source,source,true,out _)!=null,"refuse self move");
        var savedRows=source.productInfoArray;
        source.productInfoArray=[0,5,0,5];
        check(world.ShelfTrips(source,null,false,out var fullRows)==null && fullRows.Count==2 &&
            ((CompanionOrder)fullRows[0].Order).Units==8 && ((CompanionOrder)fullRows[1].Order).Units==2,
            "full rows combine, preserving last partial box");
        // Stop on the small case before trying the extreme value in a regressed build.
        foreach(int quantity in new[]{6,10000,int.MaxValue})
        {
            source.productInfoArray=[1,1,0,quantity];
            check(world.ShelfTrips(source,null,false,out var rejected)!=null && rejected.Count==0 &&
                source.productInfoArray.SequenceEqual([1,1,0,quantity]),"reject over-capacity row before building trips "+quantity);
        }
        source.productInfoArray=[0,1,int.MaxValue,1];
        check(world.ShelfTrips(source,null,false,out var invalid)!=null && invalid.Count==0,"invalid last product cancels all trips");
        source.productInfoArray=savedRows;
        dest.isBroken=true;
        check(world.ShelfTrips(source,dest,true,out var damaged)!=null && damaged.Count==0,"no trips to damaged destination");
        dest.isBroken=false;
        check(world.ShelfTrips(source,dest,true,out var steps)==null && steps.Count==1,"only matching products selected");
        world.Begin((CompanionOrder)steps[0].Order);
        world.Tick();dest.productInfoArray[0]=3;
        check(world.Tick()==CompanionProgress.Failed && source.productInfoArray[5]==3,"destination relabeled before pickup, no debit");
        dest.productInfoArray[0]=0;
        world.Begin((CompanionOrder)steps[0].Order);world.Tick();
        check(worker.boxNumberOfProducts==3 && source.productInfoArray.SequenceEqual([0,4,1,2,0,0]),"remove exact deficit, retain original shelf labels");
        CompanionProgress done=CompanionProgress.Running;
        for(int i=0;i<9 && done==CompanionProgress.Running;i++)done=world.Tick();
        check(done==CompanionProgress.Complete && dest.productInfoArray.SequenceEqual([0,5,2,0]) && worker.boxNumberOfProducts==0,"stock target only and finish");
        worker.equippedItem=0;
        check(world.ShelfTrips(source,null,false,out var clear)==null && clear.Count==2,"clear multiple products in separate trips");
        source.breakOnTake=true;
        world.Begin((CompanionOrder)clear[0].Order);world.Tick();
        check(world.Tick()==CompanionProgress.Failed && worker.equippedItem==0 && source.productInfoArray[1]==4,
            "breaking without removing items cannot create a duplicate box");
        source.isBroken=false;source.breakOnTake=false;
        world.Begin((CompanionOrder)clear[0].Order);world.Tick();world.Tick();
        check(world.Tick()==CompanionProgress.Complete && worker.state==5 && worker.boxNumberOfProducts==4,"clearing hands real goods to native return");
    }
}

namespace BetterSupermarketTogether
{
    internal interface ICompanionOrder {ModText.Message Label{get;}}
    internal sealed class CompanionDuty
    {
        internal CompanionDutyPolicy.Job Kind;
        internal int Key,Pair,Product,Before;
        internal Data_Container Rack;
        internal CompanionStep Step;
    }
    internal class CompanionStep {public string Kind,Shelf;public int? RowPair;public bool OneDelivery;public ICompanionOrder Order;public int? Product;}
    internal sealed partial class CompanionWorkWorld(NPC_Info _employee)
    {
        private NPC_Manager Manager=>NPC_Manager.Instance;
        private Transform Shelves=>Manager.shelvesOBJ.transform;
        private CompanionCarry _carry;
        private bool _following=true,_handoff=false;
        private float _nextFollow,_followProgress,_followBlocked;
        internal List<CompanionStep> Services(Vector3 center)=>ServiceStops(center,new EmployeeNavigation(_employee.gameObject)).ToList();
        internal void Deliver(CompanionDuty t)=>_goals.Add((t.Rack,t.Pair,t.Product,new Quota{Delivered=1}));
        private readonly List<(Data_Container Shelf,int Pair,int Product,Quota Quota)> _goals=new();
        private class Quota { internal int Delivered; }
        private int Experience()=>0;
        private int _baseline;
        private bool Accepts(NPC_Info e,Data_Container rack,int i,int id)=>true;
        private bool Carrying=>_carry?.Picked==true;
        private bool Follow()=>_nextFollow+_followProgress+_followBlocked>=0;
        private string Id(Data_Container s)=>"S"+s.transform.GetSiblingIndex();
        private static string Name(int product)=>"P"+product;
        private ModText.Message ShelfReport(string id)=>id;
        internal void Begin(CompanionOrder order){_carry=null;_order=order;_order.Set(order.To,order.Point);}
        internal CompanionProgress Tick(){Time.time+=1;return OrderTick(out _);}
    }
    internal static class WarehouseConsolidator {public static void Run(NPC_Manager m,int count,bool merge){}}
    internal static class CompanionGameChat {public static void Notice(string name,string text){}}
    internal static class GroundBoxHelper {public static bool IsPickingUp(NPC_Info worker,bool manufacturing)=>false;}
}
namespace UnityEngine
{
    public static class Mathf
    {
        public static float Clamp(float x,float min,float max)=>Math.Clamp(x,min,max);
        public const float PI=MathF.PI;
        public static float Cos(float x)=>MathF.Cos(x);
        public static float Sin(float x)=>MathF.Sin(x);
        public static float Abs(float x)=>MathF.Abs(x);
    }
    public enum QueryTriggerInteraction {Ignore}
    public struct Quaternion {public static Quaternion identity=>default;}
    public record struct Hit(Vector3 normal,Vector3 point);
    public enum FindObjectsSortMode {None}
    public static class Object
    {
        public static TrashSpawn[] All=[];
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>All.OfType<T>().ToArray();
    }
    public static class Physics
    {
        public static bool Blocked;
        public static bool Raycast(Vector3 a,Vector3 b,out Hit h,float d,int mask,QueryTriggerInteraction q)
        {h=new Hit(Vector3.up,new Vector3(a.x));return true;}
        public static bool CheckBox(Vector3 a,Vector3 b,Quaternion c,int mask,QueryTriggerInteraction q)=>Blocked;
    }
}
namespace UnityEngine.AI {public class NavMeshAgent {public float stoppingDistance=0;public bool isStopped;public void ResetPath(){}}}
namespace StarterAssets
{
    public class FirstPersonController
    {
        public static FirstPersonController Instance=new();
        public PlayerNetwork host=new();
        public T GetComponent<T>() where T:class=>host as T;
    }
}
public class TrashSpawn
{
    public bool isServer=true,cleanerIsAfterIt;
    public int clears;
    public GameObject gameObject=new();
    public Transform transform=>gameObject.transform;
    public void ClearTrashFromCleanerRobot(){isServer=false;clears++;}
}
public class CardboardBaler {public bool isBroken;public void CmdFixBreakingEvent()=>isBroken=false;}
public class PlayerNetwork
{
    public Transform transform=new();
    public GameObject instantiatedOBJ=new();
    public bool isServer=true,isLocalPlayer=true;
    public int equippedItem,extraParameter1,extraParameter2;
    public int NetworkequippedItem {set=>equippedItem=value;}
}
public class ProductListing
{
    public static ProductListing Instance=new();
    public ProductListing[] productsData=>[this,this,this];
    public int maxItemsPerBox=8;
}
public class BoxData
{
    public bool isServer=true;
    public int productID,numberOfProducts;
    public GameObject gameObject=new();
    public Transform transform=>gameObject.transform;
}
public class NetworkSpawner {public void EmployeeDestroyBox(GameObject box)=>box.destroyed=true;}
public class GameData {public static GameData Instance=new();public T GetComponent<T>() where T:new()=>new();}
public class ManagerBlackboard {public static int Spawned;public void SpawnBoxFromEmployee(Vector3 point,int id,int count)=>Spawned+=count;}
