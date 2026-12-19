using System;
using System.Collections.Generic;
using System.Linq;
using Rack = BetterSupermarketTogether.ShelfLayout.Rack;

namespace BetterSupermarketTogether;

// A row is indivisible, even if sold out. A move is a permutation of (SKU, units)
// pairs among compatible retail racks. No assumed "department of this rack".
internal sealed class RowGrouping
{
    internal sealed class Change
    {
        internal Rack Rack;
        internal int[] After;
        internal IEnumerable<int> ChangedPairs => Enumerable.Range(0,After.Length/2).Select(i=>i*2)
            .Where(i=>After[i]!=Rack.Pairs[i] || After[i+1]!=Rack.Pairs[i+1]);
    }
    internal readonly List<Change> Changes=new List<Change>();
    internal int MixedBefore, MixedAfter, Skipped;
    internal int Rows=>Changes.Sum(c=>c.ChangedPairs.Count());
    internal bool ConservesRows()
    {
        var counts=new Dictionary<(int id,int units),int>();
        foreach(var c in Changes)
        {
            var original=c.Rack.Pairs;
            if(original.Length!=c.After.Length || original.Length%2!=0)return false;
            for(int p=0;p<original.Length;p+=2)
            {
                var from=(original[p],original[p+1]);
                var to=(c.After[p],c.After[p+1]);
                counts[from]=(counts.TryGetValue(from,out int before)?before:0)+1;
                counts[to]=(counts.TryGetValue(to,out int after)?after:0)-1;
            }
        }
        return counts.Values.All(v=>v==0);
    }
    private sealed class Bin
    {
        internal Rack Rack;
        internal int[] Pairs, Zones;
        internal readonly int[] Counts=new int[21]; // zero denotes an unlabelled slot
        internal readonly Dictionary<int,int> Capacity=new Dictionary<int,int>();
        internal int Kinds;
        internal void Count(int z,int step)
        {
            if(z==0)return;
            if(Counts[z]==0)Kinds++;
            Counts[z]+=step;
            if(Counts[z]==0)Kinds--;
        }
        internal int Cost(int take,int put)
        {
            int kinds=Kinds+(put>0 && Counts[put]==0?1:0)-(take>0 && Counts[take]==1?1:0);
            // Prefer pure racks, then fewer extra departments, then larger contiguous groups.
            int split=(Math.Max(0,Kinds-1)-Math.Max(0,kinds-1));
            int pure=(Kinds>1?1:0)-(kinds>1?1:0);
            return pure*100000+split*1000+(put>0?Counts[put]:0)-(take>0?Counts[take]-1:0);
        }
        internal void Replace(int row,Bin source,int from)
        {
            Count(Zones[row],-1);
            Count(source.Zones[from],1);
            Zones[row]=source.Zones[from];
            Pairs[row*2]=source.Pairs[from*2];
            Pairs[row*2+1]=source.Pairs[from*2+1];
        }
    }
    private sealed class Trade
    {
        internal Bin A,B;
        internal int I,J,Gain;
        internal double Distance;
        internal void Execute()
        {
            int z=A.Zones[I],id=A.Pairs[2*I],n=A.Pairs[2*I+1];
            A.Replace(I,B,J);
            B.Count(B.Zones[J],-1);
            B.Count(z,1);
            B.Zones[J]=z;
            B.Pairs[2*J]=id;
            B.Pairs[2*J+1]=n;
        }
    }
    internal static RowGrouping Plan(IEnumerable<Rack> racks,Func<Rack,int,int> capacity)
    {
        var result=new RowGrouping();
        var bins=new List<Bin>();
        int Max(Bin b,int id)
        {
            if(id<0)return 0;
            if(!b.Capacity.TryGetValue(id,out int max)) b.Capacity[id]=max=capacity(b.Rack,id);
            return max;
        }
        bool Fits(Bin b,int id,int n)=>id<0?n==0:Max(b,id)>=Math.Max(1,n);
        foreach(var rack in racks)
        {
            if(!rack.Valid){result.Skipped++;continue;}
            var b=new Bin{Rack=rack,Pairs=(int[])rack.Pairs.Clone(),Zones=new int[rack.Pairs.Length/2]};
            bool safe=true;
            for(int p=0;p<b.Pairs.Length;p+=2)
            {
                int id=b.Pairs[p];
                if(id<0)continue;
                var zone=MarketCatalog.Find(id.ToString()).Zone;
                if(!zone.Sales || !Fits(b,id,b.Pairs[p+1])){safe=false;break;}
                b.Zones[p/2]=zone.Code[0]-'A'+1;
                b.Count(b.Zones[p/2],1);
            }
            if(safe)bins.Add(b);else result.Skipped++;
        }
        result.MixedBefore=bins.Count(b=>b.Kinds>1);
        // Recompute only edges incident to a changed rack.
        Trade Best(Bin a,Bin b)
        {
            if(a.Rack.Type!=b.Rack.Type || Math.Abs(a.Rack.Y-b.Rack.Y)>=.15f ||
                (a.Kinds<=1 && b.Kinds<=1))return null;
            int gain=0,ii=-1,jj=-1;
            for(int i=0;i<a.Zones.Length;i++)
            for(int j=0;j<b.Zones.Length;j++)
            {
                int x=a.Zones[i],y=b.Zones[j];
                if(x==y)continue;
                int score=a.Cost(x,y)+b.Cost(y,x);
                if(score<=gain || !Fits(a,b.Pairs[2*j],b.Pairs[2*j+1]) ||
                    !Fits(b,a.Pairs[2*i],a.Pairs[2*i+1]))continue;
                gain=score;ii=i;jj=j;
            }
            if(gain<=0)return null;
            double dx=a.Rack.X-b.Rack.X,dz=a.Rack.Z-b.Rack.Z;
            return new Trade{A=a,B=b,I=ii,J=jj,Gain=gain,Distance=dx*dx+dz*dz};
        }
        var edges=new List<Trade>();
        void Add(Bin a,Bin b)
        {
            var best=Best(a,b);
            if(best!=null)edges.Add(best);
        }
        for(int i=0;i<bins.Count;i++)
            for(int j=i+1;j<bins.Count;j++)Add(bins[i],bins[j]);
        // A multi-row minority cannot always move into an empty rack one row at
        // a time without temporarily worsening the score. Move such a group as a unit.
        bool SplitIntoFreeSpace()
        {
            foreach(var a in bins.Where(v=>v.Kinds>1))
            foreach(int zone in a.Zones.Where(z=>z>0).Distinct().OrderBy(z=>a.Counts[z]))
            {
                var rows=Enumerable.Range(0,a.Zones.Length).Where(i=>a.Zones[i]==zone).ToArray();
                var dest=bins.Where(b=>b!=a && b.Rack.Type==a.Rack.Type && Math.Abs(b.Rack.Y-a.Rack.Y)<.15f &&
                        (b.Kinds==0 || b.Kinds==1 && b.Counts[zone]>0) &&
                        b.Zones.Count(z=>z==0)>=rows.Length &&
                        rows.All(i=>Fits(b,a.Pairs[2*i],a.Pairs[2*i+1])))
                    .OrderByDescending(b=>b.Kinds).ThenBy(b=>b.Zones.Length).FirstOrDefault();
                if(dest==null)continue;
                foreach(int row in rows)
                    new Trade{A=a,B=dest,I=row,J=Array.IndexOf(dest.Zones,0)}.Execute();
                return true;
            }
            return false;
        }
        while(true)
        {
            if(edges.Count==0)
            {
                if(!SplitIntoFreeSpace())break;
                for(int i=0;i<bins.Count;i++)
                    for(int j=i+1;j<bins.Count;j++)Add(bins[i],bins[j]);
                continue;
            }
            var pick=edges[0];
            foreach(var e in edges)
                if(e.Gain>pick.Gain || e.Gain==pick.Gain && e.Distance<pick.Distance)pick=e;
            pick.Execute();
            var a=pick.A;var b=pick.B;
            edges.RemoveAll(t=>t.A==a || t.B==a || t.A==b || t.B==b);
            Add(a,b);
            foreach(var other in bins)
                if(other!=a && other!=b){Add(a,other);Add(b,other);}
        }
        result.MixedAfter=bins.Count(b=>b.Kinds>1);
        foreach(var b in bins)
        {
            // When too few fixtures remain, keep each department in contiguous rows.
            if(b.Kinds<2 && b.Pairs.SequenceEqual(b.Rack.Pairs))continue;
            var indices=Enumerable.Range(0,b.Zones.Length).Where(i=>b.Kinds>1 ||
                b.Pairs[2*i]!=b.Rack.Pairs[2*i] || b.Pairs[2*i+1]!=b.Rack.Pairs[2*i+1]).ToArray();
            var incoming=indices.Select(i=>(id:b.Pairs[2*i],n:b.Pairs[2*i+1]))
                .OrderBy(p=>MarketCatalog.Find(p.id.ToString()).Order).ToArray();
            for(int i=0;i<indices.Length;i++){
                b.Pairs[2*indices[i]]=incoming[i].id;
                b.Pairs[2*indices[i]+1]=incoming[i].n;
            }
            if(!b.Pairs.SequenceEqual(b.Rack.Pairs))result.Changes.Add(new Change{Rack=b.Rack,After=b.Pairs});
        }
        return result;
    }
}
