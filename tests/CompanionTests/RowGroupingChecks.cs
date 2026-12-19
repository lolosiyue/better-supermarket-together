using BetterSupermarketTogether;
using Rack=BetterSupermarketTogether.ShelfLayout.Rack;

internal static class RowGroupingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        Rack Make(string id,params int[] rows)=>new Rack{
            Id=id,Type=0,Available=true,Pairs=rows
        };
        int Capacity(Rack r,int sku)=>50;
        var a=Make("S1",1,12,0,15);
        var b=Make("S2",8,12,3,9);
        b.Model=34;
        var copy=(int[])a.Pairs.Clone();
        var plan=RowGrouping.Plan(new[]{a,b},Capacity);
        check(plan.MixedBefore==2 && plan.MixedAfter==0 && plan.Rows==2 &&
            a.Pairs.SequenceEqual(copy) && plan.ConservesRows(),"exchange stocked rows across different models without moving racks");
        check(plan.Changes.All(c=>c.After.Where((id,i)=>i%2==0).Select(id=>MarketCatalog.Find(id.ToString()).Zone.Code).Distinct().Count()==1),
            "each rack ends with one retail department");
        plan.Changes[0].After[1]++;
        check(!plan.ConservesRows(),"preflight rejects even a one-unit discrepancy");
        var sold=Make("S3",8,0,3,0);
        check(RowGrouping.Plan(new[]{a,sold},Capacity).MixedAfter==0,"sold-out rows retain their intended products");
        var same=Make("S4",1,10,0,10);
        var twin=Make("S5",8,10,3,10);
        var equal=RowGrouping.Plan(new[]{same,twin},Capacity);
        check(equal.Rows==2 && equal.ConservesRows() && equal.MixedAfter==0,"same counts, different product models");
        var blocked=RowGrouping.Plan(new[]{a,b},(r,id)=>r==a && (id==8 || id==3)?6:50);
        check(blocked.MixedAfter==2 && blocked.Changes.All(c=>c.Rack==a || c.Rack==b) &&
            blocked.Changes.All(c=>c.Rack!=a || !c.After.Contains(8) && !c.After.Contains(3)),
            "do not exchange into undersized rows");
        var sorted=Make("S6",1,3,0,6,8,9,3,12);
        var residual=RowGrouping.Plan(new[]{sorted},Capacity);
        check(residual.MixedAfter==1 && residual.ConservesRows() &&
            residual.Changes.Single().After.Where((v,i)=>i%2==0).Select(id=>MarketCatalog.Find(id.ToString()).Zone.Code)
                .SequenceEqual(new[]{"F","F","I","I"}),
            "when space is limited, same category occupies contiguous rows");
        var blank=Make("S7",-1,0,-1,0);
        var split=RowGrouping.Plan(new[]{sorted,blank},Capacity);
        check(split.MixedAfter==0 && split.ConservesRows() && split.Changes.Count==2,"split a two-row group into a spare rack");
        var pure=Make("S8",8,9,1,2);
        check(RowGrouping.Plan(new[]{pure,blank},Capacity).Rows==0,"do not churn a single-category shelf");
        blank.Type=1;
        check(RowGrouping.Plan(new[]{sorted,blank},Capacity).MixedAfter==1,"respect chiller and ordinary fixture boundaries");
        blank.Type=0;blank.Y=3;
        check(RowGrouping.Plan(new[]{sorted,blank},Capacity).MixedAfter==1,"respect floors");
        blank.Y=0;blank.Available=false;
        check(RowGrouping.Plan(new[]{sorted,blank,Make("err",1,3,0),Make("supply",333,8),Make("bad",-1,4)},Capacity).Skipped==4,
            "skip busy, malformed and non-retail racks");
        var rng=new Random(2048);
        int[] products={0,3,1,8,11,20,2,7,23,21,31,-1};
        for(int run=0;run<150;run++)
        {
            var racks=Enumerable.Range(0,12).Select(i=>{
                var r=Make("S"+i,new int[2*rng.Next(2,11)]);
                for(int p=0;p<r.Pairs.Length;p+=2){
                    int sku=r.Pairs[p]=products[rng.Next(products.Length)];
                    r.Pairs[p+1]=sku==-1?0:rng.Next(21);
                }
                return r;
            }).ToList();
            var result=RowGrouping.Plan(racks,Capacity);
            if(!result.ConservesRows() || result.MixedAfter>result.MixedBefore)throw new Exception("unbalanced grouping "+run);
            foreach(var c in result.Changes)c.Rack.Pairs=c.After;
            if(RowGrouping.Plan(racks,Capacity).Rows!=0)throw new Exception("repeated grouping "+run);
        }
        check(true,"150 layouts preserve every SKU, row count and unit count and are stable on repeat");
    }
}
