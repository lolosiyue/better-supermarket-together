using UnityEngine;
using BetterSupermarketTogether;
using Result=BetterSupermarketTogether.ShelfLayout.Result;

// Run the real edit and undo paths against isolated Unity and network boundaries.
try
{
var npc=NPC_Manager.Instance;
var game=GameData.Instance;
var first=new Data_Container{productInfoArray=new[]{1,7,-1,0}};
var second=new Data_Container{productInfoArray=new[]{8,2,38,0}};
first.transform.position=new Vector3(10,0,2);second.transform.position=new Vector3(7,0,5);
first.transform.rotation=new Quaternion(90);second.transform.rotation=new Quaternion(0);
var a=new ShelfEdit.Slot(first,"S1",true);
var b=new ShelfEdit.Slot(second,"S2",true);
int count=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
var swap=new ShelfEdit(a,b);
game.isSupermarketOpen=true;
Check(swap.Execute(false)==Result.Rejected && first.transform.position.x==10,"refuse while open");
game.isSupermarketOpen=false;
npc.customersnpcParentOBJ.transform.Add(new Transform());
Check(swap.Execute(false)==Result.Rejected,"wait for final customer");
npc.customersnpcParentOBJ.transform.Clear();
game.spawn.isSaving=true;
Check(swap.Execute(false)==Result.Rejected,"refuse while saving");
game.spawn.isSaving=false;
first.productInfoArray[1]=8;
Check(swap.Execute(false)==Result.Rejected,"reject changed stock");
first.productInfoArray[1]=7;
Check(swap.Execute(false)==Result.Applied && a.At(b) && b.At(a) && first.productInfoArray[1]==7 && second.productInfoArray[0]==8,"exchange positions and rotations, preserving stock and SKU");
Check(swap.Execute(false)==Result.Rejected,"reject replay");
Check(swap.Execute(true)==Result.Applied && a.At(a) && b.At(b),"undo both positions");
game.spawn.failOnce=true;
Check(new ShelfEdit(a,b).Execute(false)==Result.Restored && a.At(a) && b.At(b),"rollback after second server move throws");
Check(new ShelfEdit(a,0,8).Execute(false)==Result.Rejected,"in-stock label refused");
var label=new ShelfEdit(a,1,8);
Check(label.Execute(false)==Result.Applied && first.productInfoArray.SequenceEqual(new[]{1,7,8,0}),"label changes one empty row");
first.productInfoArray[3]=5;
Check(label.Execute(true)==Result.Rejected && first.productInfoArray[3]==5,"cannot undo over new stock");
first.productInfoArray[3]=0;
Check(label.Execute(true)==Result.Applied && first.productInfoArray[2]==-1,"restore unlabelled row");
var remove=new ShelfEdit(b,1,-1);
Check(remove.Execute(false)==Result.Applied && second.productInfoArray[2]==-1 && remove.Execute(true)==Result.Applied && second.productInfoArray[2]==38,"remove and restore sold-out label");
Check(new ShelfEdit(a,1,58).Execute(false)==Result.Rejected,"locked product refused");
ProductListing.Instance.availableProducts.Add(58);ProductListing.Instance.productsData[58].productContainerClass=1;
Check(new ShelfEdit(a,1,58).Execute(false)==Result.Rejected,"wrong cabinet refused");
first.isVolumeRestricted=true;first.productVolumeLimit=2;
Check(new ShelfEdit(a,1,8).Execute(false)==Result.Rejected,"native volume restriction");
first.isVolumeRestricted=false;
var oldShop=new ShelfEdit(a,b);
GameData.Instance=new GameData();
Check(oldShop.Execute(false)==Result.Rejected && a.At(a) && b.At(b),"session safety");
GameData.Instance=game;
ProductListing.Instance.availableProducts.AddRange([0,3]);
var emptyPlan=new ShelfEdit(new List<ShelfEdit.Slot>());
Check(emptyPlan.Execute(false)==Result.Rejected,"no matching shelves");
ShelfEdit Preview()=>new ShelfEdit(new List<ShelfEdit.Slot>{new(first,"S1",true),new(second,"S2",true)});
void ResetRows()
{
    first.productInfoArray=[1,5,0,5];second.productInfoArray=[8,5,3,5];
    first.BuildModels();second.BuildModels();
    Data_Container.Writes=0;
}
bool Original()=>first.productInfoArray.SequenceEqual([1,5,0,5]) && second.productInfoArray.SequenceEqual([8,5,3,5]);
ResetRows();
var group=Preview();
Check(group.Group.Rows==2 && group.Group.MixedAfter==0 && Original() && Data_Container.Writes==0,"preview makes no writes");
second.isBroken=true;
Check(group.Execute(false)==Result.Rejected && Original(),"broken after preview");
second.isBroken=false;
second.currentNPC=new object();
Check(group.Execute(false)==Result.Rejected && Original(),"worker arrived during preview");
second.currentNPC=null;
npc.capacity=4;
Check(group.Execute(false)==Result.Rejected && Original(),"capacity decreased below five");
npc.capacity=5;
first.productInfoArray[1]--;
Check(group.Execute(false)==Result.Rejected && Data_Container.Writes==0,"inventory changed after preview");
first.productInfoArray[1]++;
foreach(var row in first.transform.models)row.Clear();
Check(group.Execute(false)==Result.Rejected && Data_Container.Writes==0,"display still synchronizing");
ResetRows();
game.spawn.isSaving=true;
Check(group.Execute(false)==Result.Rejected && Original(),"no mixed edit during save");
game.spawn.isSaving=false;
game.isServer=false;
Check(group.Execute(false)==Result.Rejected && Original(),"no client write");
game.isServer=true;
Check(group.Execute(false)==Result.Applied && Data_Container.Writes==2 && !Original(),"same-count rows with exact capacity");
Check(first.ModelsMatch() && second.ModelsMatch(),"models change even when item counts match");
Check(group.Execute(false)==Result.Rejected && Data_Container.Writes==2,"no double confirmation");
second.productInfoArray[1]--;
Check(group.Execute(true)==Result.Rejected && Data_Container.Writes==2,"sale blocks stale undo");
second.productInfoArray[1]++;
Check(group.Execute(true)==Result.Applied && Original() && first.ModelsMatch() && second.ModelsMatch(),"undo restores models, labels and units");
foreach(int write in new[]{1,2})
{
    ResetRows();var preview=Preview();
    Data_Container.FailAt=write;
    Check(preview.Execute(false)==Result.Restored && Original() && first.ModelsMatch() && second.ModelsMatch(),
        "rollback after post-mutation failure on write "+write);
}
ResetRows();var multi=Preview();
Data_Container.FailAt=-1;
Check(multi.Execute(false)==Result.CheckStore && Original(),"authoritative rows survive a failed rollback");
Data_Container.FailAt=0;
ResetRows();var undoTest=Preview();
Check(undoTest.Execute(false)==Result.Applied,"prepare undo rollback");
var applied=first.productInfoArray.Concat(second.productInfoArray).ToArray();
Data_Container.FailAt=Data_Container.Writes+1;
Check(undoTest.Execute(true)==Result.Restored && applied.SequenceEqual(first.productInfoArray.Concat(second.productInfoArray)),
    "interrupted undo returns to applied inventory");
Check(undoTest.Execute(true)==Result.Applied && Original(),"undo can retry after successful restoration");

ResetRows();
Mirror.NetworkServer.connections.Add(2);
var guests=Preview();
Check(guests.Execute(false)==Result.Applied && BetterSupermarketPlugin.Pending!=null,"guest refresh scheduled");
var changed=guests.Group.Changes[0];
var dest=changed.Rack.Id=="S1"?first:second;
int offset=changed.ChangedPairs.First();
dest.productInfoArray[offset+1]--;
Data_Container.Sent.Clear();
BetterSupermarketPlugin.Flush();
Check(Data_Container.Sent.Any(x=>x.owner==dest && x.offset==offset && x.units==4),
    "guest refresh reads current stock instead of stale preview");
ResetRows();
var delayed=Preview();
Check(delayed.Execute(false)==Result.Applied,"prepare shop switch");
GameData.Instance=new GameData();
Data_Container.Sent.Clear();
BetterSupermarketPlugin.Flush();
Check(Data_Container.Sent.Count==0,"no guest refresh into another shop");
Console.WriteLine(count+" shelf transaction checks passed (simulated Unity and network boundaries).");
}
catch(Exception e){Console.Error.WriteLine("FAIL: "+e);return 1;}
return 0;
