using BetterSupermarketTogether;
using K=BetterSupermarketTogether.PlazaLayout.Kind;

internal static class PlazaChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var p=new PlazaLayout();
        p.Add(K.Floor,0,0,2,2);
        p.Add(K.Wall,0,0,1,.2f);
        p.Expansion(K.Store,0,26.25f,6,4.44f,5.94f,true);
        p.Expansion(K.Warehouse,0,28.5f,-6,8.94f,6,false);
        p.Expansion(K.Department,0,0,0,0,0,true);
        p.Expansion(K.Department,1,0,0,0,0,true);
        check(p.Hit(26,5)?.Code=="S01" && p.Hit(28,-6)?.Code=="W01" &&
            p.Hit(28,-6)?.Locked==false,"store and warehouse cells have independent identifiers and locks");
        check(p.Hit(46,-12)?.Code=="D01" && p.Hit(37,-12)?.Code=="D02" && p.Hit(39,-18.1f)==null,
            "door-locked packaging and production rooms occupy the rear bays");
        check(p.Hit(0,0)==null && p.Hit(-5,36)==null,"neither exterior nor walls count as purchasable space");
        p.Add(K.Gate,6,15,4.7f,.5f,"G2",false,1);
        check(p.Hit(6,15)?.Code=="G2" && p.Hit(9,15)==null && p.Hit(6,13)==null,"door selection stays within the opening");
        check(Enumerable.Range(0,4).Select(i=>PlazaLayout.GateMode(i,false)).SequenceEqual(new[]{"雙向","只進","只出","關閉"}) &&
            PlazaLayout.GateMode(8,true)=="?","gate labels follow the four Plaza panel indices");
        check(!p.Complete,"partial loads cannot be presented as a complete survey");
        for(int i=1;i<42;i++) p.Expansion(K.Store,i,0,0,4.5f,6,true);
        for(int i=1;i<11;i++) p.Expansion(K.Warehouse,i,0,0,9,6,true);
        for(int i=2;i<4;i++) p.Expansion(K.Department,i,0,0,9,36,true);
        for(int i=0;i<4;i++) if(i!=1) p.Add(K.Gate,0,0,4.7f,.5f,"G"+(i+1));
        check(p.Complete && p.Zones.Select(z=>z.Code).Distinct().Count()==57 && p.Zones.Count(z=>z.Locked)==56,
            "Plaza completeness counts the scene cells, excluding spare save flags");
    }
}
