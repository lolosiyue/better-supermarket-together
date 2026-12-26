using BetterSupermarketTogether;

internal static class GrowthChecks
{
    public static void Run(Action<bool,string> check)
    {
        var memory=new CompanionMemory();
        var g=memory.Growth;
        void Attend(int day){for(int i=0;i<=30;i+=5)g.Attend(day,i,true);}
        g.Attend(50,0,false);g.Attend(50,999,true);
        check(g.Days==0,"opening an existing day-50 save grants no retroactive training");
        Attend(50);Attend(50);
        check(g.Days==1 && g.Level==1 && g.Valid(),"repeating a shift gives no extra credit");
        var d=new CompanionDispatchPolicy.Demand{FreeTills=1,Customers=5,EmptyRows=3,Parcels=2};
        d.EmptyProducts.Add(17);
        g.Learn(d,10);g.Learn(d,10);g.Carried(4);
        Attend(51);
        g.Learn(d,10);g.Learn(d,10);g.Carried(4);
        check(!g.Peak(1,10),"today is excluded from previous peaks");
        Attend(52);
        check(g.Level==2 && g.Peak(1,10) && g.Peak(2,10) && g.Peak(6,10) && !g.Peak(1,11),"level two recognizes repeated hours per department");
        var low=new CompanionDispatchPolicy.Demand{Customers=3,EmptyRows=2,Parcels=1};
        low.Staff[2]=2;low.Staff[6]=1;
        g.Anticipate(low,10);
        check(!low.Needs(1) && low.Needs(2) && low.Needs(6),"earlier coverage never creates checkout capacity");
        low.FreeTills=1;check(low.Needs(1) && !low.Normal(1),"learned coverage needs a real queue");
        g.Learn(low,10);g.Learn(low,10);
        check(g.Today.CheckoutHours==0 && g.Today.StockHours==0 && g.Today.OrderHours==0,"early relief cannot reinforce its own prediction");
        for(int day=53;day<=56;day++)Attend(day);
        check(g.Level==3 && g.Familiar(17,false) && g.Familiar(4,true) && !g.Familiar(17,true),"separate carried and empty-row histories");
        check(g.RestockPriority(17,0,12)>g.RestockPriority(4,0,12) &&
            g.RestockPriority(4,0,12)>g.RestockPriority(17,1,12) &&
            g.RestockPriority(17,3,12)>g.RestockPriority(4,3,12) &&
            g.RestockPriority(17,4,12)==0 && g.RestockPriority(17,12,12)<0,"empty rows first then familiar low stock, never full rows");
        var tip=new CompanionBoxHint();
        check(!tip.Due(g,4,1,8,0) && !tip.Due(g,4,1,8,5) && tip.Due(g,4,1,8,6),"familiar boxes shorten wait to six seconds");
        tip.Shown();g.Hinted();
        check(!tip.Due(g,4,1,8,25) && !tip.Due(g,4,1,7,26) && !tip.Due(g,4,1,7,30),"same box stays quiet and a quantity change resets timing");
        g.Hinted();g.Welcomed();
        check(!tip.Due(g,4,1,7,40),"two box tips maximum in a day");
        check(!CompanionBoxHint.Better(2,float.NaN,0,0,1) && !CompanionBoxHint.Better(10,3601,0,0,1) &&
            !CompanionBoxHint.Better(0,1,0,0,1),"invalid or out-of-range targets excluded");
        string dir=Path.Combine(Path.GetTempPath(),"bst-shifts-"+Guid.NewGuid().ToString("N"));
        try
        {
            string file=Path.Combine(dir,"store.json");
            memory.CareHints=false;memory.Save(file);
            var loaded=CompanionMemory.Load(file);g=loaded.Growth;
            Attend(56);
            check(!loaded.CareHints && g.Days==7 && g.Today.Welcomed && g.Today.Hints==2 && g.Familiar(4,true),"reload keeps growth and spent reminder limits");
            check(CompanionMemory.Load(Path.Combine(dir,"other.json")).Growth.Days==0,"new shop starts fresh");
            Attend(55);
            check(g.Days==7 && g.Today==null && !g.Peak(1,10),"rewinding a day never reuses future pressure");
            Attend(68);
            check(g.Days==8 && !g.Peak(1,10) && !g.Familiar(4,true),"missing days grant no seniority and stale peaks expire");
            for(int i=69;i<=368;i++){Attend(i);for(int j=0;j<100;j++)g.Carried(j);}
            check(g.Valid() && g.Recent.Count==8 && g.Recent.All(s=>s.Carried.Count==12),"300 shifts keep bounded history");
            File.WriteAllText(file,"{\"EmployeeName\":\"test\",\"Growth\":{\"Days\":-4,\"Recent\":[null]}}");
            var invalid=CompanionMemory.Load(file);
            check(invalid.EmployeeName=="test" && invalid.Growth.Valid() && invalid.Growth.Days==0,"invalid counters leave unrelated settings intact");
            File.WriteAllText(file,"{\"EmployeeName\":\"old\"}");
            var legacy=CompanionMemory.Load(file);
            check(legacy.Growth.Valid() && legacy.CareHints && legacy.EmployeeName=="old","pre-growth shop loads with defaults");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
