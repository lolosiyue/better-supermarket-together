using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class ShelfEdit
{
    private static readonly MethodInfo RefreshModels=typeof(Data_Container).GetMethod("ItemSpawner",Private,null,Type.EmptyTypes,null);
    private static readonly MethodInfo SyncRow=typeof(Data_Container).GetMethod("RpcUpdateObjectOnClients",Private,null,
        new[]{typeof(int),typeof(int),typeof(int),typeof(int)},null);
    internal readonly RowGrouping Group;
    private readonly Dictionary<ShelfLayout.Rack,Slot> _members;

    private static int Limit(Data_Container shelf,int id)
    {
        if(!Fits(shelf,id) || ProductListing.Instance.productsData[id].productPrefab==null)return 0;
        return NPC_Manager.Instance.GetMaxProductsPerRow(shelf.transform.GetSiblingIndex(),id);
    }
    internal ShelfEdit(List<Slot> slots)
    {
        _members=slots.ToDictionary(s=>s.Rack);
        Group=RowGrouping.Plan(slots.Select(s=>s.Rack),(rack,id)=>Limit(_members[rack].Shelf,id));
        if(Group.Changes.Count>0)A=_members[Group.Changes[0].Rack];
    }

    private bool CanGroup(HashSet<int> busy)
    {
        if(RefreshModels==null || SyncRow==null || UpdateLabel==null || Group.Rows==0 || !Group.ConservesRows())return false;
        foreach(var change in Group.Changes)
        {
            var slot=_members[change.Rack];
            if(!slot.Safe(_npc,busy) || !slot.At(slot))return false;
            var shelf=slot.Shelf;
            var rows=shelf.transform.Find("ProductContainer");
            if(rows==null || rows.childCount*2!=change.After.Length || shelf.productInfoArray?.Length!=change.After.Length)return false;
            // Both directions must fit, so an undo never depends on spilling a box.
            foreach(int p in change.ChangedPairs)
            {
                if(rows.GetChild(p/2).childCount!=shelf.productInfoArray[p+1])return false;
                foreach(var pairs in new[]{change.Rack.Pairs,change.After})
                    if(pairs[p]>=0 && Limit(shelf,pairs[p])<Math.Max(pairs[p+1],1))return false;
            }
        }
        return true;
    }

    private bool GroupMatches(bool applied)
    {
        foreach(var c in Group.Changes)
        {
            var s=_members[c.Rack];
            if(!s.At(s) || s.Shelf.productInfoArray==null ||
                !s.Shelf.productInfoArray.SequenceEqual(applied?c.After:c.Rack.Pairs))return false;
            var root=s.Shelf.transform.Find("ProductContainer");
            if(root==null || root.childCount*2!=c.After.Length)return false;
            foreach(int p in c.ChangedPairs)
                if(root.GetChild(p/2).childCount!=s.Shelf.productInfoArray[p+1])return false;
        }
        return true;
    }

    // Vanilla ItemSpawner compares counts, not product IDs. A same-count swap
    // must retire the old display models before the normal handler repopulates it.
    private static void ClearModels(Transform row)
    {
        for(int i=row.childCount-1;i>=0;i--)
        {
            var child=row.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null,false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    private void WriteGroup(bool applied)
    {
        bool guests=Mirror.NetworkServer.connections.Count>1;
        try
        {
            foreach(var c in Group.Changes)
            {
                var shelf=_members[c.Rack].Shelf;
                var root=shelf.transform.Find("ProductContainer");
                var dest=applied?c.After:c.Rack.Pairs;
                foreach(int p in c.ChangedPairs)
                {
                    int old=shelf.productInfoArray[p];
                    // A client only removes models while the old product is still
                    // labelled. This RPC does not debit authoritative stock.
                    if(guests && old>=0 && shelf.productInfoArray[p+1]>0)
                        SyncRow.Invoke(shelf,new object[]{p,old,0,old});
                    ClearModels(root.GetChild(p/2));
                    UpdateLabel.Invoke(shelf,new object[]{p,dest[p],dest[p+1]});
                }
                RefreshModels.Invoke(shelf,null);
            }
            ProductListing.Instance.updateShelvesPrices();
        }
        catch
        {
            // Keep the complete authoritative snapshot even if a visual refresh
            // or a network handler fails halfway through the inverse operation.
            if(applied==_applied)foreach(var c in Group.Changes)
            {
                var rack=_members[c.Rack].Shelf;
                if(rack!=null && rack.productInfoArray?.Length==c.After.Length)
                    Array.Copy(_applied?c.After:c.Rack.Pairs,rack.productInfoArray,c.After.Length);
            }
            throw;
        }
        finally
        {
            // Unity defers Destroy to the end of the frame on vanilla clients.
            // Resend the live value (never replay the plan) after that frame.
            if(guests)BetterSupermarketPlugin.Instance.StartCoroutine(RefreshGuests());
        }
    }

    private IEnumerator RefreshGuests()
    {
        yield return new WaitForSecondsRealtime(.5f);
        if(_game==null || _game!=GameData.Instance || _npc==null || _npc!=NPC_Manager.Instance)yield break;
        foreach(var c in Group.Changes)
        {
            var shelf=_members[c.Rack].Shelf;
            if(shelf==null || !shelf.isServer || shelf.productInfoArray?.Length!=c.After.Length)continue;
            foreach(int p in c.ChangedPairs)
            {
                var live=shelf.productInfoArray;
                try { SyncRow.Invoke(shelf,new object[]{p,live[p],live[p+1],live[p]}); }
                catch(Exception ex) { BetterSupermarketPlugin.Log.LogWarning("Display refresh: "+ex.Message); }
            }
        }
    }
}
