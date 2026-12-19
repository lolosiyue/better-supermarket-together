using System;
using System.Globalization;
using UnityEngine.Profiling;

namespace BetterSupermarketTogether;

// Counters only. No heap snapshots, forced collections, object scans or sample history.
internal sealed class StoreMemoryLog
{
    private float _next=-1;
    internal void Reset()=>_next=-1;
    private static string MiB(long bytes)=>bytes>0
        ? (bytes/1048576d).ToString("0.0",CultureInfo.InvariantCulture) : "n/a";

    internal void Sample(float now,GameData game,DeepSeekCompanion companion,bool manual=false)
    {
        if(_next<0)_next=now+30;
        if(!manual && now<_next)return;
        if(!manual)_next=now+300;
        try
        {
            long bytes=0;
            try { using(var proc=System.Diagnostics.Process.GetCurrentProcess())bytes=proc.PrivateMemorySize64; }
            catch(Exception) { /* Some Mono players lack process counters. */ }
            string engine;
            try
            {
                engine="managedHeap="+MiB(Profiler.GetMonoHeapSizeLong())+
                    " unityUsed="+MiB(Profiler.GetTotalAllocatedMemoryLong())+
                    " unityReserved="+MiB(Profiler.GetTotalReservedMemoryLong());
            }
            catch(Exception){engine="unityCounters=n/a";}
            var npc=NPC_Manager.Instance;
            int shelves=npc==null || npc.shelvesOBJ==null ? -1 : npc.shelvesOBJ.transform.childCount;
            BetterSupermarketPlugin.Log.LogInfo("MemoryMiB utc="+DateTime.UtcNow.ToString("s",CultureInfo.InvariantCulture)+
                "Z elapsed="+(int)now+" day="+game.gameDay+" open="+game.isSupermarketOpen+
                " private="+MiB(bytes)+" managed="+MiB(GC.GetTotalMemory(false))+" "+engine+
                " gc0="+GC.CollectionCount(0)+" racks="+shelves+" "+companion?.MemoryCounters);
        }
        catch(Exception ex)
        {
            BetterSupermarketPlugin.Log.LogWarning("Memory counters unavailable: "+ex.GetType().Name);
        }
    }
}
