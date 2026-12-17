using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionWorkWorld
{
    // A planner survey assigns virtual rows inside its own Plaza zones.
    internal MarketPlan ReadMarket(bool arrange=true)
    {
        var plan=new MarketPlan();
        var listing=ProductListing.Instance;
        var factory=ManufacturingBase.Instance;
        var available=listing?.availableProducts == null ? null : new HashSet<int>(listing.availableProducts);
        var retail=listing?.productsData;
        var made=factory?.productsData;
        var recipes=factory?.unlockedBaseProducts;
        var sales=Shelves;
        var counter=Manager?.manufacturingShelvesOBJ;
        plan.RetailReady=sales!=null && retail!=null && available!=null;
        plan.CraftedReady=counter!=null && made!=null && recipes!=null;
        if (retail!=null)
        {
            for (int id=0; id<retail.Length; id++)
                if (retail[id]!=null)
                    plan.Add(id,false,ProductName(id),retail[id].productContainerClass,available?.Contains(id));
        }
        if (made!=null)
        {
            for (int id=0; id<made.Length; id++)
                if (made[id]!=null)
                    plan.Add(id,true,ProductionAutomation.ManufacturingName(id),made[id].productContainerClass,
                        recipes!=null && id<recipes.Length ? recipes[id] : (bool?)null);
        }
        if (sales!=null)
        {
            foreach (Transform child in sales)
            {
                var shelf=child.GetComponent<Data_Container>();
                if (shelf==null || !child.gameObject.activeInHierarchy) continue;
                plan.ReadShelf(Id(shelf),false,shelf.containerClass,shelf.productInfoArray,child.position.x,child.position.z);
            }
        }
        if (counter!=null)
        {
            foreach (Transform child in counter.transform)
            {
                var shelf=child.GetComponent<ManufacturingContainer>();
                if (shelf==null || !child.gameObject.activeInHierarchy) continue;
                plan.ReadShelf("P"+(child.GetSiblingIndex()+1),true,shelf.containerClass,shelf.productInfoArray,child.position.x,child.position.z);
            }
        }
        if(arrange)plan.Arrange();
        return plan;
    }

    internal static string ShelfZones(Data_Container shelf)
    {
        int[] pairs=shelf?.productInfoArray;
        if (pairs==null) return "";
        var zones=new List<string>();
        bool en=ModText.English;
        for (int i=0; i+1<pairs.Length; i+=2)
        {
            if (pairs[i]<0 || pairs[i+1]<0) continue;
            var z=MarketCatalog.Find(pairs[i].ToString()).Zone;
            string title=z.Code+" "+z.Title(en);
            if (!zones.Contains(title)) zones.Add(title);
        }
        return zones.Count==0 ? "" : "   /   "+(zones.Count>1 ? (en ? "Mixed: " : "混區 ") : "")+string.Join(" · ",zones.Take(3));
    }
}
