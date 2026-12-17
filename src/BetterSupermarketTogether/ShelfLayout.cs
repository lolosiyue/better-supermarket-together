using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

internal static class ShelfLayout
{
    internal sealed class Rack
    {
        internal string Id;
        internal int Model, Type;
        internal float X, Y, Z;
        internal int[] Pairs;
        internal bool Available;
        internal bool Valid => Available && Pairs!=null && Pairs.Length>0 && Pairs.Length%2==0 &&
            Enumerable.Range(0,Pairs.Length/2).All(i=>Pairs[2*i]>=-1 && Pairs[2*i+1]>=0 &&
                (Pairs[2*i]>=0 || Pairs[2*i+1]==0));
        internal Dictionary<string,double> Mix()
        {
            var counts=new Dictionary<string,double>();
            for (int p=0;p+1<Pairs.Length;p+=2)
            {
                var zone=MarketCatalog.Find(Pairs[p].ToString()).Zone;
                if (zone.Sales) counts[zone.Code]=(counts.TryGetValue(zone.Code,out var n)?n:0)+1;
            }
            double total=counts.Values.Sum();
            return counts.ToDictionary(k=>k.Key,k=>k.Value/total);
        }
    }

    internal static bool CanSwap(Rack a,Rack b) =>
        a!=null && b!=null && a.Id!=b.Id && a.Valid && b.Valid && a.Model==b.Model &&
        a.Type==b.Type && a.Pairs.Length==b.Pairs.Length && Math.Abs(a.Y-b.Y)<.1 &&
        Distance(a,b)>.1;

    internal static bool CanLabel(int[] pairs,int row,int expected,int next,bool compatible)
    {
        if (pairs==null || pairs.Length%2!=0 || row<0 || row>=pairs.Length/2 ||
            expected < -1 || next < -1 || next==expected || pairs[row*2]!=expected || pairs[row*2+1]!=0) return false;
        return next==-1 || compatible;
    }

    private static double Distance(Rack a,Rack b) =>
        Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z));

    // Each rack's weight is split among departments by number of labels, including sold-out rows.
    // Precompute the distance to each department at each position. When swapping two
    // racks their mutual distance stays constant, so exclude both from the estimated gain.
    internal static (Rack first,Rack second) Suggest(IReadOnlyList<Rack> racks)
    {
        var mix=racks.Select(r=>r.Mix()).ToArray();
        var costs=new Dictionary<string,double>[racks.Count];
        for(int i=0;i<racks.Count;i++)
        {
            var c=costs[i]=new Dictionary<string,double>();
            for(int j=0;j<racks.Count;j++)
            {
                double d=Distance(racks[i],racks[j]);
                foreach(var kv in mix[j])
                    c[kv.Key]=(c.TryGetValue(kv.Key,out double sum)?sum:0)+kv.Value*d;
            }
        }
        Rack a=null,b=null;
        double best=.01;
        for(int i=0;i<racks.Count;i++)
        for(int j=i+1;j<racks.Count;j++)
        {
            if (!CanSwap(racks[i],racks[j])) continue;
            double d=Distance(racks[i],racks[j]);
            double Gain(int from,int to)
            {
                double value=0;
                foreach(var kv in mix[from])
                {
                    mix[to].TryGetValue(kv.Key,out var other);
                    value+=kv.Value*(costs[from][kv.Key]-costs[to][kv.Key]+d*(kv.Value-other));
                }
                return value;
            }
            double gain=Gain(i,j)+Gain(j,i);
            if (gain<=best) continue;
            best=gain;
            a=racks[i]; b=racks[j];
        }
        return (a,b);
    }

    internal enum Result { Applied, Rejected, Restored, CheckStore }

    // Invoke on the host thread. A handler may throw after updating its server state.
    internal static Result Apply(Func<bool> validate,Action write,Func<bool> changed,Action restore,Func<bool> original)
    {
        try { if (!validate() || !original()) return Result.Rejected; }
        catch { return Result.Rejected; }
        try
        {
            write();
            if (changed()) return Result.Applied;
        }
        catch { }
        try { restore(); }
        catch { return Result.CheckStore; }
        try { return original() ? Result.Restored : Result.CheckStore; }
        catch { return Result.CheckStore; }
    }
}
