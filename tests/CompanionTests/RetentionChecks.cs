using BetterSupermarketTogether;
using System.Runtime.CompilerServices;

internal static class RetentionChecks
{
    // Identical object hashes simulate a recycled native instance identifier.
    private sealed class Shelf
    {
        internal bool Destroyed;
        internal int Native;
        public override bool Equals(object other)=>other is Shelf s && Native==s.Native;
        public override int GetHashCode()=>Native;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Seed(ShelfRegistry<Shelf> ids)
    {
        var obj=new Shelf{Native=7,Destroyed=true};
        ids.Id(obj);
        return new WeakReference(obj);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void BuildRemoved(ShelfRegistry<Shelf> ids,Dictionary<Shelf,string> baseline,int generation)
    {
        for(int i=0;i<100;i++)
        {
            var obj=new Shelf{Native=100+100*generation+i,Destroyed=true};
            ids.Id(obj);
            baseline.Add(obj,"S"+(baseline.Count+1));
        }
    }

    private static string Previous(string record)
    {
        string[] data=(record??"").Split('|');
        return data.Length<=9 || string.IsNullOrWhiteSpace(data[0])?null:data[0];
    }

    internal static void Run(Action<bool,string> check)
    {
        var ids=new ShelfRegistry<Shelf>();
        var old=Seed(ids);
        var live=new Shelf{Native=7};
        var id=ids.Id(live);
        check(id=="S2" && ids.Id(live)==id,"replacement shelf cannot inherit a retired shelf's session ID");
        check(ids.Prune(s=>s.Destroyed)==1 && ids.Find("S1")==null && ids.Find(id)==live,"prune dead rows only");
        // Force collection in the standalone test only, never inside Unity.
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        check(!old.IsAlive,"pruned registry no longer roots removed shelf");
        var baseline=new Dictionary<Shelf,string>();
        for(int i=0;i<500;i++)
        {
            BuildRemoved(ids,baseline,i);
            if(ids.Prune(s=>s.Destroyed)!=100 || ids.Count!=1 || ids.Id(live)!=id)throw new Exception("retention cycle "+i);
        }
        check(baseline.Count==50000 && ids.Count==1 && ids.Find(id)==live,"500 cycles: previous map retains 50000 retired keys, new registry retains one live shelf");
        check(ids.Id(new Shelf{Native=8})=="S50003","never reuse IDs after pruning");
        ids.Reset();
        check(ids.Count==0 && ids.Id(live)=="S1","shop reset releases shelf session");
        var cache=new EmployeeRecordCache();
        string sample="worker01|abc|1|work|7|8|9|0|1|end";
        foreach(string s in new[]{null,""," |1|2|3|4|5|6|7|8|9","x||||||||","x|||||||||",sample,sample,"y||||||||||",null,sample})
            if(cache.Prefab(s)!=Previous(s))throw new Exception("record semantics changed");
        check(cache.Prefab(sample)=="worker01","same employee record validation after caching");
        string value=cache.Prefab(sample);
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<100000;i++)if(Previous(sample)==null)throw new Exception();
        long oldBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<100000;i++)if(!ReferenceEquals(cache.Prefab(sample),value))throw new Exception();
        long newBytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Console.WriteLine($"Employee parsing benchmark (100000 unchanged records): {oldBytes} -> {newBytes} allocated bytes");
        check(newBytes<oldBytes/100,"unchanged records avoid repeated splits");
        cache.Reset();
        check(cache.Prefab(null)==null && cache.Prefab("new|||||||||")=="new","record cache reset and replacement");
    }
}
