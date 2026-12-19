using UnityEngine;
using System.Collections;

namespace UnityEngine
{
    internal static class Object
    {
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode)=>Array.Empty<T>();
        public static void Destroy(GameObject obj)=>obj.SetActive(false);
    }
    internal sealed class WaitForSecondsRealtime { public WaitForSecondsRealtime(float delay){} }
    internal enum FindObjectsSortMode { None }
    internal record struct Vector3(float x,float y,float z)
    {
        public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
        public float sqrMagnitude=>x*x+y*y+z*z;
    }
    internal record struct Quaternion(float deg)
    {
        public static float Angle(Quaternion a,Quaternion b)=>Math.Abs(a.deg-b.deg);
    }
    internal class GameObject
    {
        public bool activeInHierarchy=true;
        public Transform transform;
        public GameObject(bool init=true){if(init)transform=new Transform(this);}
        public void SetActive(bool on)=>activeInHierarchy=on;
    }
    internal class Transform:List<Transform>
    {
        public int sku=-1;
        public GameObject gameObject;
        public Transform parent,models;
        public Vector3 position,lossyScale=new(1,1,1);
        public Quaternion rotation;
        public Transform(GameObject obj=null){gameObject=obj??new GameObject(false);gameObject.transform=this;}
        public int GetSiblingIndex()=>0;
        public T GetComponent<T>()=>default;
        public Transform Find(string name)=>name=="ProductContainer"?models:null;
        public int childCount=>Count;
        public Transform GetChild(int i)=>this[i];
        public void SetParent(Transform next,bool keep){parent?.Remove(this);parent=next;parent?.Add(this);}
    }
}
namespace Mirror
{
    internal static class NetworkServer { public static readonly List<int> connections=[1]; }
}
internal class NetworkSpawner
{
    public bool isServer=true,isSaving,failOnce;
    private void UserCode_CmdObjectMove__GameObject__Vector3__Quaternion(GameObject g,Vector3 p,Quaternion q)
    {
        g.transform.position=p;g.transform.rotation=q;
        if(failOnce && p.x==10){failOnce=false;throw new Exception("network interruption");}
    }
}
internal class Data_Container
{
    public bool isServer=true,isBroken,isVolumeRestricted;
    public int[] productInfoArray;
    public GameObject gameObject=new();
    public Transform transform=>gameObject.transform;
    public object currentNPC,standSpot=new();
    public int containerID=36,containerClass=0;
    public float productVolumeLimit,shelfLength=2,shelfWidth=1,shelfHeight=2;
    public static int Writes,FailAt;
    public static List<(Data_Container owner,int offset,int units)> Sent=new();
    public Data_Container(){transform.parent=NPC_Manager.Instance.shelvesOBJ.transform;}
    public void BuildModels()
    {
        transform.models=new Transform();
        for(int i=0;i<productInfoArray.Length/2;i++)transform.models.Add(new Transform());
        ItemSpawner();
    }
    public bool ModelsMatch()=>transform.models.Select((row,i)=>row.Count==productInfoArray[2*i+1] &&
        row.All(child=>child.sku==productInfoArray[2*i])).All(x=>x);
    private void ItemSpawner()
    {
        if(transform.models==null)return;
        // Vanilla only compares quantities. Old models must be detached explicitly.
        for(int i=0;i<transform.models.Count;i++)
        {
            var row=transform.models[i];int sku=productInfoArray[2*i];
            if(sku<0)continue;
            while(row.Count<productInfoArray[2*i+1])new Transform{sku=sku}.SetParent(row,false);
        }
    }
    private void RpcUpdateObjectOnClients(int offset,int id,int n,int old)=>Sent.Add((this,offset,n));
    private void UserCode_CmdUpdateArrayValues__Int32__Int32__Int32(int offset,int id,int n)
    {
        productInfoArray[offset]=id;productInfoArray[offset+1]=n;
        Writes++;
        if(FailAt==Writes || FailAt==-1)throw new Exception("interrupted update");
        ItemSpawner();
    }
}
internal class Builder_Main { private GameObject currentMovedOBJ=null; public object Unused=>currentMovedOBJ; }
internal class GameData
{
    public static GameData Instance=new();
    public bool isSupermarketOpen,isServer=true;
    public NetworkSpawner spawn=new();
    public T GetComponent<T>()=>(T)(object)spawn;
}
internal class NPC_Manager
{
    public static NPC_Manager Instance=new();
    public GameObject shelvesOBJ=new(),customersnpcParentOBJ=new(),employeeParentOBJ=new();
    public int capacity=10;
    public int GetMaxProductsPerRow(int i,int id)=>capacity;
}
internal class NPC_Info { public int[] productAvailableArray=Array.Empty<int>(); }
internal class ProductListing
{
    public static ProductListing Instance=new();
    public List<int> availableProducts=[1,8,38];
    public Product[] productsData=Enumerable.Range(0,60).Select(_=>new Product()).ToArray();
    public void updateShelvesPrices(){}
}
internal class Product
{
    public int productContainerClass;
    public object productPrefab=new();
    public Vector3 colliderSize=new(1,1,1);
}
internal class CompanionWorkWorld
{
    public string ShelfId(Data_Container s)=>"";
    public void ReserveBox(object a,HashSet<int> b,HashSet<long> c){}
}
internal class BetterSupermarketPlugin
{
    public static bool IsHost=>true;
    public static BetterSupermarketPlugin Instance=new();
    public BetterSupermarketPlugin Companion=>null;
    public CompanionWorkWorld WorkWorld=>null;
    public static BetterSupermarketPlugin Log=>Instance;
    public void LogWarning(string message)=>throw new Exception(message);
    public static IEnumerator Pending;
    public void StartCoroutine(IEnumerator routine){Pending=routine;Pending.MoveNext();}
    public static void Flush(){while(Pending.MoveNext()){}Pending=null;}
}
internal class RestockAssignments { public static bool IsRestocking(NPC_Info i,bool m)=>false; }
