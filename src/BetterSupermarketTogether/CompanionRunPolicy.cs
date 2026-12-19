using System;
using System.Collections.Generic;

namespace BetterSupermarketTogether;

internal static class CompanionRunPolicy
{
    internal const int MaxTrips=24;
    internal static bool Parse(string input,out List<string> items)
    {
        items=new List<string>();
        if(string.IsNullOrWhiteSpace(input) || input.Length>160)return false;
        foreach(string part in input.Split(',', '，','、'))
        {
            var fields=part.Split('*','×');
            int count=1;
            if(fields.Length>2 || string.IsNullOrWhiteSpace(fields[0]) ||
                fields.Length==2 && !int.TryParse(fields[1],out count) ||
                count<1 || count>MaxTrips-items.Count)
            {
                items.Clear();
                return false;
            }
            for(int i=0;i<count;i++)items.Add(fields[0].Trim());
        }
        return true;
    }

    internal static bool CanTake(int item,int product,int units,int expected,int count,bool sameObject) =>
        sameObject && item==1 && product>=0 && product==expected && units>0 && units==count;
    internal static bool CanGive(int playerItem,int employeeItem,int product,int expected,int units,int capacity) =>
        playerItem==0 && employeeItem==1 && product>=0 && product==expected && units>0 && units<=capacity;
    internal static int Merge(int source,int destination,int capacity) =>
        source>0 && destination>0 && source<capacity && destination<capacity?Math.Min(source,capacity-destination):0;
    internal static int Pick(int available,int capacity,int remaining,int room) =>
        Math.Max(0,Math.Min(Math.Min(available,capacity),Math.Min(remaining,room)));
    internal static int Recommend(int sold,int capacity,int onHand,int pending,int size)
    {
        if(capacity<=0 || size<=0)return 0;
        long missing=(long)Math.Max(sold,capacity)-Math.Max(0,onHand)-Math.Max(0,pending);
        return missing<=0?0:1+(int)((missing-1)/size);
    }
    internal static bool CanVisit(int day,int last,bool enabled,bool busy,bool open,float hour) =>
        enabled && !busy && !open && hour>=0 && hour<22.5f && day>=0 && day!=last;
}
