using Rhino;
using System.Text.Json;
namespace CabinetFlow;

public static class Reflow
{
    public static void Edit(RhinoDoc doc,CabinetSpec edited)=>Apply(doc,edited,Rhino.Geometry.Vector3d.Zero);
    public static void Move(RhinoDoc doc,CabinetSpec edited,Rhino.Geometry.Point3d target)
    {
        var offset=target-new Rhino.Geometry.Point3d(edited.OriginX,edited.OriginY,edited.OriginZ);
        Apply(doc,edited,offset);
    }
    static void Apply(RhinoDoc doc,CabinetSpec edited,Rhino.Geometry.Vector3d offset)
    {
        if(string.IsNullOrEmpty(edited.RunId)){
            edited.OriginX+=offset.X;
            edited.OriginY+=offset.Y;
            edited.OriginZ+=offset.Z;
            DocumentModel.GenerateFromEditor(doc,edited);
            return;
        }
        var originals=doc.Objects.Where(o=>o.Attributes.GetUserString(DocumentModel.Key)!=null)
            .GroupBy(o=>o.Attributes.GetUserString("CabinetFlow.Id"))
            .Select(g=>JsonSerializer.Deserialize<CabinetSpec>(g.First().Attributes.GetUserString(DocumentModel.Key)!)!)
            .Where(s=>s.RunId==edited.RunId).OrderBy(s=>s.RunIndex).ToArray();
        if(originals.Length!=edited.RunCount||!originals.Select(o=>o.RunIndex).SequenceEqual(Enumerable.Range(0,originals.Length)))
            throw new ArgumentException("並排櫃成員不完整，請復原缺少的櫃體。");
        foreach(var s in originals)DocumentModel.VerifySavedGeometry(doc,s);
        var units=originals.Select(s=>s.Id==edited.Id?edited:JsonSerializer.Deserialize<CabinetSpec>(JsonSerializer.Serialize(s))!).ToArray();
        var positions=CabinetRun.Arrange(units,edited.BendAfter,edited.Turn,edited.Gap,edited.CornerAllowance);
        var warning=CornerCheck.Check(positions);
        if(warning.Length>0)RhinoApp.WriteLine(warning);
        double k=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        int completed=0;
        try{
            foreach(var p in positions){
                var s=p.Spec;
                s.OriginX=originals[0].OriginX+p.X*k+offset.X;
                s.OriginY=originals[0].OriginY+p.Y*k+offset.Y;
                s.OriginZ=originals[0].OriginZ+offset.Z;
                s.Angle=p.Angle;
                DocumentModel.GenerateFromEditor(doc,s);
                completed++;
            }
        }catch{
            foreach(var previous in originals.Take(completed))DocumentModel.GenerateFromEditor(doc,previous);
            throw;
        }
    }
}
