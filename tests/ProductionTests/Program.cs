using BetterSupermarketTogether;
using UnityEngine;
using static BetterSupermarketTogether.ProductionAutomation;
using static UnityEngine.Object;

try
{
    int checks=0;
    LoadVariants=()=>new Dictionary<string,string>();
    PersistVariants=_=>{};
    void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        Console.WriteLine("PASS "+label);checks++;
    }
    NPC_Manager npc=null;
    ManufacturingDesk desk=null;
    void Rows(GameObject root,int id,int count,string variant="999") =>
        root.transform.Add(new Transform{component=new ManufacturingContainer{productInfoArray=[id,count],combinableInfoArray=[variant]}});
    void Setup(int n,bool withDesk=true,int slots=6)
    {
        Reset();QueueThreshold=10;OnlyShelfRecipes=true;
        npc=new NPC_Manager();
        ManufacturingBase.Instance=new();
        ManufacturingBase.Instance.productsData=Enumerable.Repeat(ManufacturingBase.Instance,64).ToArray();
        Tables=Enumerable.Range(0,slots).Select(i=>new ManufacturingProduction()).ToArray();
        desk=new ManufacturingDesk();
        if(withDesk)npc.manufacturingDesksList.Add(new GameObject{transform=new Transform{component=desk}});
        for(int i=0;i<n;i++)Rows(npc.manufacturingShelvesOBJ,i,0);
    }
    void Scan(int batch=BatchLimit,int tray=TrayPerTable)=>Run(npc,null,batch,tray,false);
    int[] Jobs()=>Tables.SelectMany(t=>t.productQueue).Concat(desk.toSendProductsQueue).ToArray();
    if(args.Length>0)
    {
        void LoadSnapshot()
        {
            Setup(0);
            foreach(var line in File.ReadLines(args[0]))
            {
                var f=line.Split('|');int p=int.Parse(f[0]),reserve=int.Parse(f[3]);
                Rows(npc.manufacturingShelvesOBJ,p,int.Parse(f[2]),f[1]);
                if(reserve>0)Rows(npc.manufacturingStorageShelvesOBJ,p,reserve,f[1]);
                if(f[4]=="pending: producing")Tables[0].producing=p;
                if(f[4]=="pending: workbench")Tables[p==15?0:1].UserCode_CmdAddToProductionQueue__Int32__String(p,f[1]);
            }
            Tables[0].assignedToEmployee=Tables[1].assignedToEmployee=true;
        }
        LoadSnapshot();
        Scan(2,0);
        Check(Jobs().Length==4 && Tables.Count(t=>t.productQueue.Count==0)==2,"day 50 with legacy two-order limit leaves two tables without a job");
        LoadSnapshot();
        Scan();
        Check(Tables.All(t=>t.productQueue.Count==1) && desk.toSendProductsQueue.Count==18,"day 50 all six queues populated, 18 waiting at desk");
        Check(Jobs().Distinct().Count()==24 && !Jobs().Contains(12),"day 50 preserves in-flight cake and all other recipes");
        for(int i=0;i<100;i++)Scan();
        Check(Jobs().Length==24,"day 50 no duplicates over 100 additional scans");
    }
    Setup(25);
    Check(ScanSeconds==3f && TrayPerTable==3 && BatchLimit==50,"independent production cadence and bounds");
    Scan();
    Check(Tables.All(t=>t.productQueue.Count==1),"six empty tables all receive work on first scan");
    Check(desk.toSendProductsQueue.Count==19,"surplus goes to the desk");
    Check(Jobs().Distinct().Count()==25,"all 25 recipes scheduled once");
    Scan();
    Check(Jobs().Length==25,"pending workbench and desk jobs suppress duplicates");
    Setup(1);Tables[0].producing=10;
    Scan();Check(Tables[1].productQueue.Count==1 && Tables[0].productQueue.Count==0,"prefer idle to producing table with empty queue");
    Setup(6);
    var store=new Data_Container{productInfoArray=[1,6,2,6,3,6,4,6]};
    npc.storageOBJ.transform.Add(new Transform{component=store});
    Scan();
    Check(Tables.All(t=>t.itemsInTray.SequenceEqual([1,2,3])),"per-table budget feeds all six trays");
    Check(store.productInfoArray.SequenceEqual([-1,-1,-1,-1,-1,-1,4,6]),"18 accepted units deducted exactly once");
    Tables[0].assignedToEmployee=true;Tables[1].busy=true;
    Scan();Scan();
    Check(store.productInfoArray[7]==2 && Tables[0].itemsInTray.Count==3 && Tables[1].itemsInTray.Count==3,"worker and active production retain ownership");
    Setup(25,false);Scan();
    Check(Tables.All(t=>t.productQueue.Count==3) && Jobs().Length==18,"no desk respects native three-job capacity");
    Tables[3].productQueue.RemoveAt(0);Tables[3].combinableQueue.RemoveAt(0);Scan();
    Check(Tables[3].productQueue.Count==3 && Jobs().Distinct().Count()==18,"no desk replenishes a freed slot");
    Setup(4);Rows(npc.manufacturingStorageShelvesOBJ,0,11);Rows(npc.manufacturingStorageShelvesOBJ,1,10);
    ManufacturingBase.Instance.unlockedBaseProducts[2]=false;
    Tables[1].producing=3;
    Scan();Check(Jobs().SequenceEqual([1]),"threshold inclusive, skip locked, in-flight and sufficient reserves");
    Setup(0);Rows(npc.manufacturingShelvesOBJ,2,0,"8-7");Rows(npc.manufacturingShelvesOBJ,2,0,"7-8");
    Rows(npc.manufacturingShelvesOBJ,2,0,"9");Scan();
    Check(Jobs().Length==2,"normalized equivalent variants collapse, distinct variants remain");
    Setup(4);ManufacturingBase.Instance.isServer=false;Scan();
    Check(Jobs().Length==0,"client cannot schedule");
    Setup(4);Scan(0);Check(Jobs().Length==0,"auto queue disabled");
    Setup(4,false,0);Scan();Check(Jobs().Length==0,"no tables");
    Setup(1,false,2);Tables[0].refuse=true;Scan();
    Check(Tables[1].productQueue.Count==1,"refused order moves to next idle table");
    Setup(54);Scan();Check(Jobs().Length==50,"bounded batch of 50");Scan();
    Check(Jobs().Distinct().Count()==54 && Jobs().Length==54,"next scan completes remaining work");
    Console.WriteLine($"{checks} production checks passed (simulated Unity and server commands).");
    return 0;
}
catch(Exception e){Console.Error.WriteLine("FAIL "+e);return 1;}
