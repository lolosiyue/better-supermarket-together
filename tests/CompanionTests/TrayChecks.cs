using BetterSupermarketTogether;

internal static class TrayChecks
{
    internal static void Run(Action<bool,string> check)
    {
        bool Near(bool bound=true,bool working=true,bool assigned=true,bool unloading=false,float metres=1,
                  bool active=false,bool enabled=true) =>
            CompanionTrayPolicy.Eligible(enabled,bound,working,assigned,unloading,metres*metres,active);
        check(Near() && !Near(bound:false) && !Near(working:false) && !Near(assigned:false),
            "tray height requires the companion and her own production job");
        check(!Near(bound:false,unloading:true) && !Near(enabled:false,unloading:true),
            "tray height resets on rebind and disable");
        check(Near(assigned:false,unloading:true) && !Near(assigned:false,unloading:false),
            "tray height remains at the handoff until unloading ends");
        check(!Near(metres:2) && !Near(metres:1.55f) && Near(metres:1.55f,active:true) &&
            !Near(metres:1.8f,active:true),"tray height restores on departure without edge flicker");
        float Y(float x,float y) => CompanionTrayPolicy.SurfaceY(x,y);
        bool Close(float a,float b) => Math.Abs(a-b)<.00001f;
        check(Close(Y(.9f,CompanionTrayPolicy.Pivot),.9f) && Close(Y(.175f,1.24f),Y(1.6f,1.24f)),
            "worktop is level at 90 cm");
        check(Close(Y(.5f,.895f),.895f-CompanionTrayPolicy.Drop) &&
              Close(Y(.5f,1.232f)-Y(.5f,.72f),1.232f-.72f),"worktop keeps display and controls aligned");
        check(Y(.9f,0)==0 && Y(.9f,.35f)==.35f && Y(.9f,1.95f)==1.95f && Y(-1.095f,.2513f)==.2513f &&
            Y(.125f,1.18f)==1.18f && Y(.1656f,1.1582f)==1.1582f,
            "worktop preserves feet, top frame, divider fasteners and box outlet");
        bool ordered=true;
        for(int mm=1;mm<2260;mm++) ordered &= Y(.87f,mm*.001f)>Y(.87f,(mm-1)*.001f);
        check(ordered,"worktop compression never folds vertical geometry");
        var packed = Enumerable.Range(0,5).SelectMany(i=>new[]{.3f+i*.2f,1.24f,.15f,8f,4f,42f}).ToArray();
        var original=(float[])packed.Clone();
        check(CompanionTrayPolicy.Lower(packed,6,0) &&
            packed.Select((x,i)=>i%6==1 ? Close(x,1.24f-CompanionTrayPolicy.Drop) : x==original[i]).All(x=>x),
            "worktop only changes position Y and preserves packed attributes");
        original[25]=float.NaN;
        check(!CompanionTrayPolicy.Lower(original,6,0) && original[1]==1.24f &&
            !CompanionTrayPolicy.Lower(new float[30],6,0) && !CompanionTrayPolicy.Lower(new float[5],6,0),
            "worktop rejects unsupported or corrupt geometry before changing any positions");
    }
}
