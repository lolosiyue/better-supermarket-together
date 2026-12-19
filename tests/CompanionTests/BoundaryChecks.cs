using BetterSupermarketTogether;
using Newtonsoft.Json.Linq;

internal static class BoundaryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var errors=new List<string>();
        void Edge(bool ok,string label)
        {
            if(ok)check(true,label);
            else {errors.Add(label);Console.WriteLine("BOUNDARY FAIL "+label);}
        }
        bool Valid(string name,JObject obj)=>CompanionProtocol.ValidateCall(
            CompanionHarnessProtocol.Call("edge",name,obj),out _,out _);

        // Mutating calls must be rejected as a whole, even if the last entry is invalid.
        foreach(int n in new[]{0,1,63,64,65})
        {
            var rows=new JArray(Enumerable.Range(1,n).Select(i=>new JObject{["staff_id"]="E"+i,["role"]="restock"}));
            var args=new JObject{["assignments"]=rows};
            Edge(Valid("assign_staff",args)==(n>=1 && n<=64),"staff batch size "+n);
            if(n==64){
                rows[63]["staff_id"]="E1";
                Edge(!Valid("assign_staff",args) && !CompanionStaffOrder.TryParse(args,out var parsed) && parsed==null,
                    "duplicate last worker discards the entire batch");
            }
        }
        foreach(int n in new[]{0,1,6,7})
        {
            var steps=new JArray(Enumerable.Range(0,n).Select(i=>new JObject{["kind"]="restock",["product_id"]=0}));
            Edge(Valid("set_plan",new JObject{["steps"]=steps})==(n is >=1 and <=6),"step count "+n);
        }
        foreach(int n in new[]{int.MinValue,4,5,1800,1801,int.MaxValue})
        {
            var step=new JObject{["kind"]="follow",["duration_seconds"]=n};
            Edge(Valid("set_plan",new JObject{["steps"]=new JArray(step)})==(n is >=5 and <=1800),"follow seconds "+n);
        }
        foreach(int n in new[]{-1,0,19,20,int.MaxValue})
            Edge(Valid("priority_layouts",new JObject{["action"]="load",["slot"]=n})==(n is >=0 and <20),"preset slot "+n);
        foreach(int n in new[]{-1,0,10000,10001})
            Edge(Valid("inspect_planner",new JObject{["offset"]=n,["query"]=new string('水',80)})==(n is >=0 and <=10000),"planner offset "+n);
        Edge(!Valid("inspect_planner",new JObject{["offset"]=0,["query"]=new string('水',81)}),"reject query over 80");
        Edge(!Valid("inspect_planner",JObject.Parse("{'offset':9999999999999999999999999,'query':''}")),"oversized integer rejected without exception");

        foreach(int n in new[]{0,1,23,24,25,int.MaxValue})
            Edge(CompanionRunPolicy.Parse("Milk×"+n,out var list)==(n is >=1 and <=24) &&
                list.Count==(n is >=1 and <=24?n:0),"box count "+n);
        Edge(!CompanionRunPolicy.Parse("Milk*23,Tea*2",out var invalid) && invalid.Count==0,
            "failed list leaves no dispatchable prefix");
        int[] values={int.MinValue,-1,0,1,7,23,100,int.MaxValue-1,int.MaxValue};
        int mismatch=0;
        foreach(int sold in values)foreach(int cap in values)foreach(int onHand in values)
        foreach(int pending in values)foreach(int size in values)
        {
            long need=Math.Max(0L,(long)Math.Max(cap,sold)-Math.Max(onHand,0)-Math.Max(pending,0));
            long expect=cap>0 && size>0?(need+size-1)/size:0;
            if(CompanionRunPolicy.Recommend(sold,cap,onHand,pending,size)!=expect)mismatch++;
        }
        Console.WriteLine("Procurement matrix 59049 cases, mismatches "+mismatch);
        Edge(mismatch==0,"large stock and inbound counts never wrap to a positive shortage");

        bool ValidText(string s)
        {
            try{new System.Text.UTF8Encoding(false,true).GetByteCount(s);return true;}
            catch(System.Text.EncoderFallbackException){return false;}
        }
        string capped=string.Concat(Enumerable.Repeat("行\n",7))+new string('貨',198)+"📦尾";
        var chunks=CompanionChatPolicy.Chunks(capped);
        Edge(chunks.Count==8 && chunks.Last().EndsWith("…") && chunks.All(s=>s.Length<=200 && ValidText(s)),
            "last chat ellipsis preserves UTF-16");
        Edge(ValidText(CompanionProtocol.Limit(new string('名',79)+"🐉",80)),"employee name truncation preserves UTF-16");
        Edge(CompanionChatPolicy.Chunks(new string('字',199)+"🐉尾").All(ValidText),"emoji across a normal chunk boundary");
        var cache=new EmployeeRecordCache();
        int records=0;
        foreach(int columns in Enumerable.Range(0,26))
        foreach(string head in new[]{"","  ","A","甲","🐉","staff_01"})
        foreach(string body in new[]{"","0","排班"," ","abc||def","🙋"})
        {
            string input=head+string.Concat(Enumerable.Repeat("|"+body,columns));
            var split=input.Split('|');
            var expected=split.Length>9 && !string.IsNullOrWhiteSpace(split[0])?split[0]:null;
            if(cache.Prefab(input)!=expected || cache.Prefab(input)!=expected)
                throw new Exception("record cache mismatch "+records);
            if(++records%17==0)cache.Reset();
        }
        Edge(records==936,"936 malformed, incomplete, repeated and multilingual employee records");
        bool unicode=true;
        foreach(int size in new[]{1,2,60,79,80,199,200,201,999,1000})
        foreach(int pad in Enumerable.Range(0,size+2))
        {
            string text=new string('a',pad)+"🐉✨🥛🐉";
            string shortened=CompanionProtocol.Limit(text,size);
            if(!text.StartsWith(shortened,StringComparison.Ordinal) || shortened.Length>size || !ValidText(shortened))
                unicode=false;
        }
        Edge(unicode,"UTF-16 boundaries for employee, product and chat names");
        foreach(int length in new[]{6143,6144,6145})
        {
            JObject call=CompanionHarnessProtocol.Call("len","cancel_plan",new JObject());
            call["function"]["arguments"]="{}"+new string(' ',length-2);
            Edge(CompanionProtocol.ValidateCall(call,out _,out _)==(length<=6144),"JSON argument boundary "+length);
        }
        Edge(!CompanionRunPolicy.CanVisit(1,0,true,false,false,-1f) &&
            !CompanionRunPolicy.CanVisit(1,0,true,false,false,float.NaN) &&
            CompanionRunPolicy.CanVisit(1,0,true,false,false,MathF.BitDecrement(22.5f)) &&
            !CompanionRunPolicy.CanVisit(1,0,true,false,false,22.5f),"morning patrol respects valid store time");
        var prior=GameData.Instance;
        bool host=Mirror.NetworkServer.active;
        try
        {
            Mirror.NetworkServer.active=true;
            foreach(float time in new[]{float.NaN,float.NegativeInfinity,-1,0,22f,22.01f,MathF.BitDecrement(22.5f),22.5f,MathF.BitIncrement(22.5f),24,float.PositiveInfinity})
            {
                var game=GameData.Instance=new GameData();game.SetBoundaryClock(time);
                bool closing=time>=22.5f && time<24f;
                bool trading=time>=0 && time<22.5f;
                var status=CompanionStoreControl.Run("status");
                CompanionStoreControl.Run("next_day");
                CompanionStoreControl.Run("open");
                Edge(game.OpenRequests==(trading?1:0) && game.DayRequests==(closing?1:0) &&
                    status.Contains("可以下一天。")==closing,"closed-store clock "+time);
            }
            var waiting=GameData.Instance=new GameData(); waiting.AcceptOpen();waiting.SetBoundaryClock(22.5f);
            CompanionStoreControl.Run("next_day");
            Edge(waiting.DayRequests==0 && waiting.isSupermarketOpen,"clock threshold alone cannot force native closure");
        }
        finally {GameData.Instance=prior;Mirror.NetworkServer.active=host;}
        if(errors.Count>0)throw new Exception(errors.Count+" boundary failure(s): "+string.Join(", ",errors));
    }
}
