using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace BetterSupermarketTogether;

// Only ordinary sales racks from this loaded shop are eligible. Never persist object
// references, rack IDs, preview commands or undo records across shop sessions.
internal sealed partial class ShelfEdit
{
    private const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    private static readonly MethodInfo Move=typeof(NetworkSpawner).GetMethod(
        "UserCode_CmdObjectMove__GameObject__Vector3__Quaternion",Private,null,
        new[]{typeof(GameObject),typeof(Vector3),typeof(Quaternion)},null);
    private static readonly MethodInfo UpdateLabel=typeof(Data_Container).GetMethod(
        "UserCode_CmdUpdateArrayValues__Int32__Int32__Int32",Private,null,
        new[]{typeof(int),typeof(int),typeof(int)},null);
    private static readonly FieldInfo Moving=typeof(Builder_Main).GetField("currentMovedOBJ",Private);

    internal sealed class Slot
    {
        internal readonly Data_Container Shelf;
        internal readonly ShelfLayout.Rack Rack;
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal readonly Vector3 Scale;
        internal Slot(Data_Container shelf,string id,bool available)
        {
            Shelf=shelf;
            Position=shelf.transform.position;
            Rotation=shelf.transform.rotation;
            Scale=shelf.transform.lossyScale;
            Rack=new ShelfLayout.Rack {Id=id,Model=shelf.containerID,Type=shelf.containerClass,
                Pairs=(int[])shelf.productInfoArray.Clone(),Available=available,
                X=Position.x,Y=Position.y,Z=Position.z};
        }

        internal bool At(Slot destination) => Shelf!=null &&
            (Shelf.transform.position-destination.Position).sqrMagnitude<.000001f &&
            Quaternion.Angle(Shelf.transform.rotation,destination.Rotation)<.1f &&
            (Shelf.transform.lossyScale-Scale).sqrMagnitude<.000001f;
        internal bool Safe(NPC_Manager npc,HashSet<int> busy) =>
            Shelf!=null && Shelf.isServer && Shelf.gameObject.activeInHierarchy &&
            Shelf.transform.parent==npc.shelvesOBJ.transform && Shelf.standSpot!=null &&
            Shelf.containerID==Rack.Model && Shelf.containerClass==Rack.Type &&
            !Shelf.isBroken && Shelf.currentNPC==null && !busy.Contains(Shelf.transform.GetSiblingIndex());
    }

    internal static List<Slot> Scan(CompanionWorkWorld world)
    {
        var result=new List<Slot>();
        var npc=NPC_Manager.Instance;
        if(npc?.shelvesOBJ==null || world==null) return result;
        var busy=Reserved(npc);
        foreach(Transform child in npc.shelvesOBJ.transform)
        {
            var shelf=child.GetComponent<Data_Container>();
            string id=world.ShelfId(shelf);
            if(id==null || !child.gameObject.activeInHierarchy) continue;
            result.Add(new Slot(shelf,id,!shelf.isBroken && shelf.currentNPC==null && !busy.Contains(child.GetSiblingIndex())));
        }
        return result;
    }

    // Read tasks directly. The restock resolver can rewrite task indices and must not
    // run just because someone opened the floor plan.
    private static HashSet<int> Reserved(NPC_Manager npc)
    {
        var busy=new HashSet<int>();
        BetterSupermarketPlugin.Instance?.Companion?.WorkWorld.ReserveBox(null,busy,new HashSet<long>());
        if(npc.employeeParentOBJ!=null)
            foreach(Transform child in npc.employeeParentOBJ.transform)
            {
                var employee=child.GetComponent<NPC_Info>();
                if(RestockAssignments.IsRestocking(employee,false) && employee.productAvailableArray?.Length>0)
                    busy.Add(employee.productAvailableArray[0]);
            }
        return busy;
    }

    internal static bool Fits(Data_Container shelf,int id)
    {
        var pl=ProductListing.Instance;
        if(shelf==null || id<0 || pl?.productsData==null || id>=pl.productsData.Length ||
            pl.availableProducts==null || !pl.availableProducts.Contains(id) ||
            !MarketCatalog.Find(id.ToString()).Zone.Sales) return false;
        var product=pl.productsData[id];
        if(product==null || product.productContainerClass!=shelf.containerClass) return false;
        var size=product.colliderSize;
        if(size.x<=0 || size.y<=0 || size.z<=0 ||
            (shelf.isVolumeRestricted && size.x*size.y*size.z<shelf.productVolumeLimit)) return false;
        var npc=NPC_Manager.Instance;
        return npc?.shelvesOBJ!=null && shelf.transform.parent==npc.shelvesOBJ.transform &&
            npc.GetMaxProductsPerRow(shelf.transform.GetSiblingIndex(),id)>0;
    }

    internal static bool SameModel(Slot a,Slot b) => a!=null && b!=null &&
        ShelfLayout.CanSwap(a.Rack,b.Rack) && (a.Scale-b.Scale).sqrMagnitude<.000001f &&
        a.Shelf!=null && b.Shelf!=null && a.Shelf.shelfWidth==b.Shelf.shelfWidth &&
        a.Shelf.shelfLength==b.Shelf.shelfLength && a.Shelf.shelfHeight==b.Shelf.shelfHeight;

    internal readonly Slot A,B;
    internal readonly int Row,Before,After;
    private readonly GameData _game=GameData.Instance;
    private readonly NPC_Manager _npc=NPC_Manager.Instance;
    private readonly NetworkSpawner _spawner=GameData.Instance?.GetComponent<NetworkSpawner>();
    private bool _applied;
    internal ShelfEdit(Slot a,Slot b) { A=a; B=b; }
    internal ShelfEdit(Slot a,int row,int id) { A=a; Row=row; Before=a.Rack.Pairs[row*2]; After=id; }

    internal static bool Closed()
    {
        var game=GameData.Instance;
        var npc=NPC_Manager.Instance;
        if(!BetterSupermarketPlugin.IsHost || game==null || !game.isServer || game.isSupermarketOpen ||
            npc?.shelvesOBJ==null || npc.customersnpcParentOBJ==null) return false;
        foreach(Transform t in npc.customersnpcParentOBJ.transform)
            if(t.gameObject.activeInHierarchy) return false;
        return true;
    }

    private bool Ready(bool undo)
    {
        if(_applied!=undo || !Closed() || _game!=GameData.Instance || _npc!=NPC_Manager.Instance ||
            _spawner==null || !_spawner.isServer || _spawner.isSaving || Moving==null) return false;
        foreach(var builder in UnityEngine.Object.FindObjectsByType<Builder_Main>(FindObjectsSortMode.None))
            if(Moving.GetValue(builder) is GameObject moving && moving!=null) return false;
        var busy=Reserved(_npc);
        if(Group!=null)return CanGroup(busy);
        if(!A.Safe(_npc,busy)) return false;
        if(B!=null) return Move!=null && B.Safe(_npc,busy) && SameModel(A,B);
        if(!A.Rack.Valid) return false;
        int next=undo?Before:After;
        return UpdateLabel!=null && ShelfLayout.CanLabel(A.Shelf.productInfoArray,Row,undo?After:Before,next,
            next>=0 && Fits(A.Shelf,next));
    }

    private bool Matches(bool applied)
    {
        if(Group!=null)return GroupMatches(applied);
        if(B!=null)
            return A.At(applied?B:A) && B.At(applied?A:B) &&
                A.Rack.Pairs.SequenceEqual(A.Shelf.productInfoArray) && B.Rack.Pairs.SequenceEqual(B.Shelf.productInfoArray);
        var pairs=A.Shelf.productInfoArray;
        return A.At(A) && pairs!=null && pairs.Length==A.Rack.Pairs.Length &&
            pairs[2*Row]==(applied?After:Before) && pairs[2*Row+1]==0;
    }

    private void Place(Slot rack,Slot target)
    {
        Move.Invoke(_spawner,new object[]{rack.Shelf.gameObject,target.Position,target.Rotation});
    }

    private void Write(bool applied)
    {
        if(Group!=null){WriteGroup(applied);return;}
        // The game's server handlers also broadcast their normal RPCs. Both moves
        // run synchronously in this frame, before AI, physics or saving can tick.
        if(B!=null)
        {
            try { Place(A,applied?B:A); }
            finally { Place(B,applied?A:B); }
        }
        else
        {
            var pairs=A.Shelf.productInfoArray;
            if(pairs[2*Row+1]!=0 || (pairs[2*Row]!=Before && pairs[2*Row]!=After))
                throw new InvalidOperationException("Shelf contents changed");
            UpdateLabel.Invoke(A.Shelf,new object[]{2*Row,applied?After:Before,0});
        }
    }

    internal ShelfLayout.Result Execute(bool undo)
    {
        var result=ShelfLayout.Apply(()=>Ready(undo),()=>Write(!undo),()=>Matches(!undo),()=>Write(undo),()=>Matches(undo));
        if(result==ShelfLayout.Result.Applied) _applied=!undo;
        return result;
    }
}
