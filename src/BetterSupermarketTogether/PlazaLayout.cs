using System;
using System.Collections.Generic;
using System.Linq;

namespace BetterSupermarketTogether;

// World coordinates in metres. All code here works on copied geometry. A preview
// changes colours only, never the scene's active state or a purchase flag.
internal sealed class PlazaLayout
{
    internal enum Kind { Exterior, Floor, Store, Warehouse, Department, Wall, Pillar, Passage, Gate, Shelf, Stock, Till, Crafted }
    internal sealed class Block
    {
        internal Kind Type;
        internal float X,Z,Width,Depth;
        internal string Code;
        internal bool Locked;
        internal int State;
        internal bool Expansion => Type==Kind.Store || Type==Kind.Warehouse || Type==Kind.Department;
        internal bool Contains(float x,float z) => Math.Abs(X-x)<=Width/2 && Math.Abs(Z-z)<=Depth/2;
    }
    internal readonly List<Block> Blocks=new List<Block>();
    internal readonly List<Block> Zones=new List<Block>();
    internal readonly List<Block> Gates=new List<Block>();
    internal bool Complete => Zones.Count(z=>z.Type==Kind.Store)==42 &&
        Zones.Count(z=>z.Type==Kind.Warehouse)==11 && Zones.Count(z=>z.Type==Kind.Department)==4 &&
        Gates.Count==4 && Blocks.Any(b=>b.Type==Kind.Wall) && Blocks.Any(b=>b.Type==Kind.Floor);
    internal void Add(Kind type,float x,float z,float width,float depth,string code=null,bool locked=false,int state=-1)
    {
        if(!(width>0 && depth>0)) return;
        var block=new Block {Type=type,X=x,Z=z,Width=width,Depth=depth,Code=code,Locked=locked,State=state};
        Blocks.Add(block);
        if(block.Expansion) Zones.Add(block);
        if(type==Kind.Gate) Gates.Add(block);
    }

    internal void Expansion(Kind type,int index,float x,float z,float width,float depth,bool locked)
    {
        if(type==Kind.Department && index<2)
        {
            // These two units are locked by a door rather than a room-sized blocker.
            // Their floors lie between the Plaza rear walls at Z -18 and -9.
            width=depth=9;
            z=-13.5f;
            x=index==0 ? 46.5f : 37.5f;
        }
        string prefix=type==Kind.Store?"S":type==Kind.Warehouse?"W":"D";
        Add(type,x,z,width,depth,prefix+(index+1).ToString("00"),locked);
    }

    internal Block Hit(float x,float z)
    {
        foreach(var b in Gates)
            if(Math.Abs(b.X-x)<2.45f && Math.Abs(b.Z-z)<.85f) return b;
        return Zones.FirstOrDefault(b=>b.Contains(x,z));
    }

    internal static string GateMode(int state,bool en) => state switch {
        0 => en?"Both":"雙向", 1 => en?"In":"只進", 2 => en?"Out":"只出",
        3 => en?"Closed":"關閉", _ => "?"
    };
}
