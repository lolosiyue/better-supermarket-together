using BetterSupermarketTogether;
using HutongGames.PlayMaker;
using UnityEngine;

// Exercise the real slot session against an in-memory game save boundary.
internal static class StaffSlotChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var previous=GameData.Instance;
        var temp=Directory.CreateTempSubdirectory("bst-paid-slots-");
        Application.persistentDataPath=temp.FullName;
        StaffSlotSave.ImportFile=Path.Combine(temp.FullName,"import.txt");
        bool server=Mirror.NetworkServer.active;
        const string a="StoreFile0.es3",b="StoreFile1.es3",auto="Autosaves/Autosave001.es3";
        string PathFor(string name)=>Application.persistentDataPath+"/"+name;
        ES3File FileFor(string name)=>ES3File.cachedFiles[PathFor(name)];
        void Store(string name)=>StaffSlotSave.BeforeStore(new ES3Settings{path=PathFor(name)});
        NPC_Manager Open(string shop,int limit,int hired=0,int length=18,bool automatic=false)
        {
            StaffCapacity.Reset();
            FsmVariables.GlobalVariables.Name.Value=shop;
            FsmVariables.GlobalVariables.Auto.Value=automatic;
            GameData.Instance=new GameData{gameFunds=100000};
            StaffSlotSave.Open(GameData.Instance);
            var npc=new NPC_Manager{maxEmployees=limit,numberOfHiredEmployees=hired,isServer=true,
                hiredEmployeesData=new string[18],priorityArray=new int[18],employeesArray=new GameObject[18]};
            EmployeeSaveCapacityPatch.Prefix(new SaveBehaviour{NPCManager=new GameObject(npc)},new string[length]);
            npc.initialEmployeesSpawnIsFinished=true;
            return npc;
        }
        try
        {
            Mirror.NetworkServer.active=true;
            foreach(string file in new[]{a,b,auto,"clayouts.es3"})ES3File.cachedFiles.Add(PathFor(file),new ES3File());
            const string legacy="BetterSupermarketTogether.ExtraSlotsPurchased";
            FileFor(b).Save(legacy,2);
            var wrong=Open(b,1,3);
            wrong.hiredEmployeesData[2]="preserved";
            check(StaffSlotSave.Bind(wrong) && StaffSlotSave.Purchased==0 && StaffSlotSave.Price(5000)==5000,
                "v1.10.1 roster guess of two for native 1 and hired 3 does not charge for two slots");
            StaffCapacity.Apply(wrong,StaffSlotSave.Purchased);
            check(wrong.maxEmployees==1 && wrong.numberOfHiredEmployees==3 && wrong.hiredEmployeesData[2]=="preserved",
                "native limit and existing employees are untouched without a purchase");
            GameData.Instance.rejectDebit=true;
            check(!StaffSlotSave.Buy(5000,out _) && StaffSlotSave.Purchased==0 && GameData.Instance.gameFunds==100000,
                "a failed host debit cannot increase the expansion count");
            GameData.Instance.rejectDebit=false;
            check(StaffSlotSave.Buy(5000,out var charged) && charged==5000,"first purchase starts from zero despite over-cap roster");
            StaffCapacity.Apply(wrong,StaffSlotSave.Purchased);
            check(wrong.maxEmployees==2 && StaffCapacity.NativeLimit(wrong)==1 && StaffSlotSave.Purchased==1 &&
                StaffSlotSave.Price(5000)==10000,"native one plus one paid gives two and no additional tiers");
            Store(b);
            check(StaffSlotSave.Bind(Open(b,8,3)) && StaffSlotSave.Purchased==1 && StaffSlotSave.Price(5000)==10000,
                "verified paid count survives a native limit change and overrides old guessed value");
            ES3File.cachedFiles[PathFor(b)]=new ES3File();
            File.WriteAllText(PathFor(a),"original shop snapshot");
            string digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(PathFor(a))));
            File.WriteAllText(StaffSlotSave.ImportFile,a+"|"+digest+"|10");
            File.WriteAllText(PathFor(a),"new shop with reused name");
            check(StaffSlotSave.Bind(Open(a,18,28,28)) && StaffSlotSave.Purchased==0,"reused filename and roster cannot claim historical receipts");
            File.WriteAllText(PathFor(a),"original shop snapshot");
            var old=Open(a,18,28,28);
            check(StaffSlotSave.Bind(old) && StaffSlotSave.Purchased==10 && StaffSlotSave.Price(5000)==55000,"matching legacy shop snapshot restores ten confirmed purchases");
            StaffCapacity.Apply(old,StaffSlotSave.Purchased);
            check(old.maxEmployees==28 && StaffSlotSave.Bind(old) && StaffSlotSave.Purchased==10,"reapplying the same session never doubles the expansion");
            Store(a);
            File.Delete(StaffSlotSave.ImportFile);
            var fresh=Open(b,0);
            check(StaffSlotSave.Bind(fresh) && StaffSlotSave.Price(5000)==5000,"new shop starts at 5000 after 55000 shop");
            StaffCapacity.Apply(fresh,StaffSlotSave.Purchased);
            check(fresh.maxEmployees==0,"new shop receives no free expansion from old shop");
            GameData.Instance.gameFunds=4999;
            check(!StaffSlotSave.Buy(5000,out _) && GameData.Instance.gameFunds==4999 && StaffSlotSave.Purchased==0,"insufficient funds preserve both money and tier");
            GameData.Instance.gameFunds=15000;
            check(StaffSlotSave.Buy(5000,out int cost) && cost==5000 && GameData.Instance.gameFunds==10000 &&
                StaffSlotSave.Price(5000)==10000,"first slot costs 5000 and predicts 10000");
            StaffCapacity.Apply(fresh,StaffSlotSave.Purchased);
            fresh.maxEmployees+=2;
            StaffCapacity.Apply(fresh,StaffSlotSave.Purchased);
            check(fresh.maxEmployees==3 && StaffSlotSave.Price(5000)==10000,"native perk does not increase the paid tier");
            FileFor(b).Save("Control","untouched");
            Store(b);Store(a);Store("clayouts.es3");
            check(FileFor(a).Load<int>(StaffSlotSave.Key)==10 && FileFor(b).Load<int>(StaffSlotSave.Key)==1 &&
                FileFor(b).Load<string>("Control")=="untouched" && !FileFor("clayouts.es3").KeyExists(StaffSlotSave.Key),"only the correct store gains a key");
            check(StaffSlotSave.Buy(5000,out cost) && cost==10000 && GameData.Instance.gameFunds==0,"second slot consumes exactly the remaining 10000");
            FileFor(auto).Save("autosaveOriginalFilename",a);Store(auto);
            check(!FileFor(auto).KeyExists(StaffSlotSave.Key),"unrelated autosave left alone");
            FileFor(auto).Save("autosaveOriginalFilename",b);Store(auto);
            check(StaffSlotSave.Bind(Open(b,2,automatic:true)) && StaffSlotSave.Purchased==2,"autosave resumes its own two purchases");
            check(StaffSlotSave.Bind(Open(b,2)) && StaffSlotSave.Purchased==1,"reverting to main save restores the saved price and unused slot");
            check(StaffSlotSave.Bind(Open(a,18)) && StaffSlotSave.Purchased==10,"switching back restores old count without depending on new hires");
            ES3File.cachedFiles[PathFor(b)]=new ES3File();
            check(StaffSlotSave.Bind(Open(b,1)) && StaffSlotSave.Purchased==0,"recreating a store in the same filename starts fresh");
            check(StaffSlotSave.Bind(Open(b,18,12,28)) && StaffSlotSave.Purchased==0,"expanded storage array never implies purchases");
            check(StaffSlotSave.Bind(Open(b,3,5)) && StaffSlotSave.Purchased==0,"legacy hires never imply paid slots");
            var native=Open(b,12,12);
            check(StaffSlotSave.Bind(native) && StaffSlotSave.Price(5000)==5000,"twelve native employees still start at 5000");
            StaffCapacity.Apply(native,0);
            native.maxEmployees+=3;
            StaffCapacity.Apply(native,0);
            check(native.maxEmployees==15 && StaffSlotSave.Price(5000)==5000,"native perks alone never affect the first price");
            FileFor(b).Save(StaffSlotSave.Key,99);
            check(StaffSlotSave.Bind(Open(b,18)) && StaffSlotSave.Purchased==99,"tier 99 loaded");
            GameData.Instance.gameFunds=9999999;
            check(!StaffSlotSave.Buy(100000,out _) && GameData.Instance.gameFunds==9999999 && StaffSlotSave.Purchased==99,
                "one dollar short at maximum configured cost");
            GameData.Instance.gameFunds=10000000;
            check(StaffSlotSave.Buy(100000,out int lastPrice) && lastPrice==10000000 && GameData.Instance.gameFunds==0 &&
                  StaffSlotSave.Purchased==100,"exact final payment reaches 100");
            GameData.Instance.gameFunds=20000000;
            check(!StaffSlotSave.Buy(100000,out _) && GameData.Instance.gameFunds==20000000,"no duplicate debit beyond cap");
            FileFor(b).Save(StaffSlotSave.Key,101);
            check(!StaffSlotSave.Bind(Open(b,4)) && !StaffSlotSave.Buy(100,out _),"invalid 101 receipt never authorizes purchase");
            FileFor(b).Save(StaffSlotSave.Key,100);
            check(StaffSlotSave.Bind(Open(b,4)) && !StaffSlotSave.Buy(5000,out _) && GameData.Instance.gameFunds==100000,"100-slot cap blocks charging");
            FileFor(b).Save(StaffSlotSave.Key,-2);
            check(!StaffSlotSave.Bind(Open(b,4)) && !StaffSlotSave.Buy(5000,out _),"invalid record cannot reset pricing or charge");
            Store(b);
            check(FileFor(b).Load<int>(StaffSlotSave.Key)==-2,"invalid record remains untouched");
            FsmVariables.GlobalVariables.Name.Value=b;
            var loaded=Open(a,18);
            FsmVariables.GlobalVariables.Name.Value=b;
            check(!StaffSlotSave.Bind(loaded) && !StaffSlotSave.Buy(5000,out _),"stale shop during transition cannot charge");
            Mirror.NetworkServer.active=false;
            check(!StaffSlotSave.Bind(Open(a,18)) && !StaffSlotSave.Buy(5000,out _),"non-host cannot buy");
        }
        finally
        {
            StaffSlotSave.Close(GameData.Instance);StaffCapacity.Reset();
            StaffSlotSave.ImportFile=null;File.Delete(PathFor(a));File.Delete(Path.Combine(temp.FullName,"import.txt"));temp.Delete();
            ES3File.cachedFiles.Clear();GameData.Instance=previous;Mirror.NetworkServer.active=server;
        }
    }
}
internal sealed class ES3Settings {internal string path;}
internal sealed class ES3File
{
    internal static readonly Dictionary<string,ES3File> cachedFiles=new();
    private readonly Dictionary<string,object> data=new();
    internal bool KeyExists(string key)=>data.ContainsKey(key);
    internal void Save<T>(string key,T value)=>data[key]=value;
    internal T Load<T>(string key)=>(T)data[key];
    internal T Load<T>(string key,T fallback)=>KeyExists(key)?Load<T>(key):fallback;
}
internal sealed class NetworkSpawner {internal T GetComponent<T>() where T:class=>GameData.Instance as T;}
namespace UnityEngine {internal static class Application { internal static string persistentDataPath; }}
namespace HutongGames.PlayMaker
{
    internal class FsmVariables
    {
        internal static FsmVariables GlobalVariables=new();
        internal class Field<T> {public T Value;}
        internal Field<string> Name=new();
        internal Field<bool> Auto=new();
        internal Field<string> GetFsmString(string name)=>Name;
        internal Field<bool> GetFsmBool(string name)=>Auto;
    }
}
