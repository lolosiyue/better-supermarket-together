using BetterSupermarketTogether;
using Rack=BetterSupermarketTogether.ShelfLayout.Rack;
using Result=BetterSupermarketTogether.ShelfLayout.Result;

internal static class ShelfLayoutChecks
{
    internal static void Run(Action<bool,string> check)
    {
        Rack Make(string id,int product,float x,int model=34) => new Rack {
            Id=id, Model=model, Type=0, Available=true, X=x, Pairs=new[]{product,0}
        };
        var a=Make("S1",1,0,19);
        var b=Make("S2",0,1);
        var c=Make("S3",8,12);
        var d=Make("S4",16,13,36);
        var racks=new[]{a,b,c,d};
        var best=ShelfLayout.Suggest(racks);
        check(best.first==b && best.second==c && b.X==1 && c.X==12 && b.Pairs[0]==0,
            "preview groups bottled water and juice by moving the matching pair without editing the store");
        (b.X,c.X)=(c.X,b.X);
        check(ShelfLayout.Suggest(racks).first==null,"already grouped shelves do not churn");
        (b.X,c.X)=(c.X,b.X);
        check(!ShelfLayout.CanSwap(a,b) && !ShelfLayout.CanSwap(b,b),"skip mismatched models and same shelf");
        c.Available=false;
        check(ShelfLayout.Suggest(racks).first==null,"busy racks remain in place");
        c.Available=true; c.Y=3;
        check(!ShelfLayout.CanSwap(b,c),"avoid other storeys");
        c.Y=0; c.Type=1;
        check(!ShelfLayout.CanSwap(b,c),"display cases and ordinary shelves cannot swap");
        c.Type=0; c.Pairs=new[]{1,0,2,0};
        check(!ShelfLayout.CanSwap(b,c),"different fixture layouts cannot swap");
        c.Pairs=new[]{-1,1};
        check(!ShelfLayout.CanSwap(b,c),"reject malformed label state");
        c.Pairs=new[]{-1,0};
        check(ShelfLayout.CanSwap(b,c),"manual same-model exchange can include a vacant rack");
        int[] labels={8,12,-1,0,38,0};
        check(ShelfLayout.CanLabel(labels,1,-1,1,true) && ShelfLayout.CanLabel(labels,2,38,1,true) &&
            ShelfLayout.CanLabel(labels,2,38,-1,false),"set, replace and remove only empty-row labels");
        check(!ShelfLayout.CanLabel(labels,0,8,-1,true) && !ShelfLayout.CanLabel(labels,2,38,1,false) &&
            !ShelfLayout.CanLabel(labels,2,1,38,true) && !ShelfLayout.CanLabel(labels,1,-1,-1,true),
            "in-stock, incompatible, stale and no-op label edits refused");
        check(!ShelfLayout.CanLabel(labels,-1,1,8,true) && !ShelfLayout.CanLabel(labels,3,38,1,true) &&
            !ShelfLayout.CanLabel(new[]{38,0,0},0,38,1,true),"row bounds and malformed pairs fail closed");
        bool edit=false;
        int writes=0;
        Result Execute(bool valid,bool undo)=>ShelfLayout.Apply(()=>valid,()=>{writes++;edit=!undo;},
            ()=>edit!=undo,()=>edit=undo,()=>edit==undo);
        check(Execute(false,false)==Result.Rejected && writes==0,"no handler called for an invalid preview");
        check(Execute(true,false)==Result.Applied && edit && writes==1,"one confirmation applies a change");
        check(Execute(true,false)==Result.Rejected && writes==1,"stale confirmation cannot repeat an edit");
        check(Execute(true,true)==Result.Applied && !edit && writes==2,"verified inverse restores the previous state");
        check(ShelfLayout.Apply(()=>true,()=>{edit=true;throw new Exception();},()=>false,()=>edit=false,()=>!edit)==Result.Restored && !edit,
            "an error after the first rack move restores both positions");
        check(ShelfLayout.Apply(()=>true,()=>edit=true,()=>false,()=>{},()=>!edit)==Result.CheckStore,
            "failed rollback reports an incomplete operation");
    }
}
