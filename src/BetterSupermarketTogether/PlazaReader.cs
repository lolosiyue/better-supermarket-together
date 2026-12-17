using System;
using UnityEngine;
using K=BetterSupermarketTogether.PlazaLayout.Kind;

namespace BetterSupermarketTogether;

// Read on demand. Inactive expansion blockers still carry their original mesh
// bounds. Transform local bounds instead of enabling a collider to query it.
internal static class PlazaReader
{
    internal static bool Available => LayoutReferences.Instance!=null &&
        (LayoutReferences.Instance.layoutIndex==3 || LayoutReferences.Instance.gameObject.scene.name=="Layout_3_Plaza");

    private static Bounds World(Transform t,Vector3 center,Vector3 extents)
    {
        var matrix=t.localToWorldMatrix;
        Vector3 Abs(Vector3 a)=>new Vector3(Mathf.Abs(a.x),Mathf.Abs(a.y),Mathf.Abs(a.z));
        var half=Abs(matrix.MultiplyVector(Vector3.right*extents.x))+
                 Abs(matrix.MultiplyVector(Vector3.up*extents.y))+
                 Abs(matrix.MultiplyVector(Vector3.forward*extents.z));
        return new Bounds(t.TransformPoint(center),half*2);
    }

    internal static PlazaLayout Read()
    {
        if(!Available) return null;
        var layout=LayoutReferences.Instance;
        var root=layout.expansionsParentOBJ?.transform;
        var tiles=layout.paintablesRootOBJ?.transform;
        var game=GameData.Instance;
        var upgrades=game?.GetComponent<UpgradesManager>();
        if(root==null || tiles==null || game==null || upgrades==null ||
           layout.entryDoorsParent==null || layout.doorSettersParent==null) return null;
        var plan=new PlazaLayout();
        void Tile(BoxCollider c,K kind)
        {
            if(c==null) return;
            var b=World(c.transform,c.center,c.size*.5f);
            bool floor=kind==K.Floor || kind==K.Exterior;
            if(floor ? Mathf.Abs(b.max.y)>.22f : b.min.y>=1 || b.max.y<=1) return;
            float left=b.min.x, right=b.max.x, bottom=b.min.z, top=b.max.z;
            if(kind==K.Exterior)
            {
                // Exclude remote scenery beyond the plaza's perimeter colliders.
                left=Mathf.Max(left,-31.24f); right=Mathf.Min(right,33);
                bottom=Mathf.Max(bottom,-19.57f); top=Mathf.Min(top,65.14f);
                if(bottom>=51 && left>=9) return;
            }
            plan.Add(kind,(left+right)/2,(bottom+top)/2,right-left,top-bottom);
        }
        foreach(Transform section in tiles)
        {
            string name=section.name;
            if(name.IndexOf("Floor",StringComparison.Ordinal)<0) continue;
            var kind=name.EndsWith("_FloorExterior",StringComparison.Ordinal)?K.Exterior:K.Floor;
            foreach(var c in section.GetComponentsInChildren<BoxCollider>(true)) Tile(c,kind);
        }
        void ReadAreas(string group,K kind,bool[] unlocked)
        {
            var parent=root.Find(group);
            if(parent==null) return;
            for(int i=0;i<parent.childCount;i++)
            {
                var t=parent.GetChild(i);
                bool locked=unlocked!=null && i<unlocked.Length ? !unlocked[i] : t.gameObject.activeSelf;
                if(kind==K.Department && i<2)
                {
                    plan.Expansion(kind,i,0,0,0,0,locked);
                    continue;
                }
                if(kind==K.Department && i>=4) continue;
                var c=t.GetComponentInChildren<MeshCollider>(true);
                if(c==null || c.sharedMesh==null) continue;
                var local=c.sharedMesh.bounds;
                var b=World(c.transform,local.center,local.extents);
                plan.Expansion(kind,i,b.center.x,b.center.z,b.size.x,b.size.z,locked);
            }
        }
        ReadAreas("Space",K.Store,upgrades.storeSpaceUpgrades);
        ReadAreas("Private",K.Warehouse,upgrades.storageSpaceUpgrades);
        ReadAreas("Addons",K.Department,upgrades.addonsBought);
        foreach(Transform section in tiles)
        {
            if(!section.name.EndsWith("_StoreWalls",StringComparison.Ordinal) &&
               !section.name.EndsWith("_DLCRoom",StringComparison.Ordinal)) continue;
            foreach(var c in section.GetComponentsInChildren<BoxCollider>(true)) Tile(c,K.Wall);
        }
        var building=layout.entryDoorsParent.parent;
        if(building!=null)
        {
            var architecture=building.Find("InteriorArchitecture/Base");
            if(architecture!=null)
                foreach(var c in architecture.GetComponentsInChildren<BoxCollider>(true)) Tile(c,K.Wall);
            var passages=building.Find("Doors");
            if(passages!=null)
                foreach(Transform t in passages)
                {
                    // Door leaves rotate. Use the frame's fixed axis instead.
                    bool alongX=Mathf.Abs(t.right.x)>.5f;
                    Vector3 p=t.position+t.forward*.31f;
                    plan.Add(K.Passage,p.x,p.z,alongX?1.5f:.28f,alongX ? .28f : 1.5f);
                }
        }
        foreach(var obj in layout.gameObject.scene.GetRootGameObjects())
            if(obj.name=="TheCoolRoom")
                Tile(obj.transform.Find("BarGeometry/windows wall")?.GetComponent<BoxCollider>(),K.Wall);
        var pillars=layout.demolishableParentRoot?.transform.Find("0_Demo_Pillars");
        if(pillars!=null)
            foreach(Transform t in pillars)
                if(t.gameObject.activeInHierarchy) Tile(t.GetComponent<BoxCollider>(),K.Pillar);
        var npc=NPC_Manager.Instance;
        void Mark(GameObject group,K type)
        {
            if(group==null) return;
            foreach(Transform child in group.transform)
                if(child.gameObject.activeInHierarchy)
                    plan.Add(type,child.position.x,child.position.z,1.1f,.74f);
        }
        Mark(npc?.shelvesOBJ,K.Shelf);
        Mark(npc?.storageOBJ,K.Stock);
        Mark(npc?.checkoutOBJ,K.Till);
        Mark(npc?.selfCheckoutOBJ,K.Till);
        Mark(npc?.manufacturingShelvesOBJ,K.Crafted);
        var modes=game.GetComponent<OtherPropsBehaviour>()?.doorsState;
        foreach(Transform gate in layout.doorSettersParent)
        {
            int i=gate.GetSiblingIndex();
            int mode=modes!=null && i<modes.Length ? modes[i] : -1;
            var panels=gate.Find("Panels");
            if(mode<0 && panels!=null)
                foreach(Transform panel in panels)
                    if(panel.gameObject.activeSelf) mode=panel.GetSiblingIndex();
            plan.Add(K.Gate,gate.position.x,gate.position.z,4.7f,.48f,"G"+(i+1),false,mode);
        }
        plan.Blocks.Sort((a,b)=>((int)a.Type).CompareTo((int)b.Type));
        return plan.Complete ? plan : null;
    }
}
