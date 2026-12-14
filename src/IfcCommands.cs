using System.Text.Json;
using Eto.Forms;
using Rhino;
using Rhino.Commands;

namespace CabinetFlow;

public sealed class ExportIfcCommand : Rhino.Commands.Command
{
    public override string EnglishName=>"CabinetFlowExportIFC";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        var cabinets=new List<CabinetSpec>();
        double scale=RhinoMath.UnitScale(doc.ModelUnitSystem,UnitSystem.Millimeters);
        foreach(var group in doc.Objects.Where(o=>o.Attributes.GetUserString(DocumentModel.Key)!=null)
            .GroupBy(o=>o.Attributes.GetUserString("CabinetFlow.Id")))
        {
            var spec=JsonSerializer.Deserialize<CabinetSpec>(group.First().Attributes.GetUserString(DocumentModel.Key)!);
            if(spec==null)continue;
            DocumentModel.VerifySavedGeometry(doc,spec);
            spec.OriginX*=scale;spec.OriginY*=scale;spec.OriginZ*=scale;
            cabinets.Add(spec);
        }
        string step=IfcExchange.Write(cabinets);
        using var dialog=new SaveFileDialog{Title="匯出全案櫃體 IFC4",FileName="CFStudio.ifc"};
        dialog.Filters.Add(new FileFilter("IFC",".ifc"));
        if(dialog.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow)!=DialogResult.Ok)return;
        File.WriteAllText(dialog.FileName,step);
        RhinoApp.WriteLine($"已匯出 {cabinets.Count} 座 IFC 家具。");
    });
}

public sealed class ImportIfcCommand : Rhino.Commands.Command
{
    public override string EnglishName=>"CabinetFlowImportIFC";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        using var dialog=new OpenFileDialog{Title="由 CFStudio IFC 重建櫃體"};
        dialog.Filters.Add(new FileFilter("IFC",".ifc"));
        if(dialog.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow)!=DialogResult.Ok)return;
        var cabinets=IfcExchange.Read(File.ReadAllText(dialog.FileName));
        var existing=doc.Objects.Select(o=>o.Attributes.GetUserString("CabinetFlow.Id")).ToHashSet();
        if(cabinets.Any(s=>existing.Contains(s.Id)))throw new InvalidOperationException("目前文件已有同編號櫃體，請匯入空白文件。");
        double scale=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        var imported=new HashSet<string>();
        try{
            foreach(var spec in cabinets){
                spec.OriginX*=scale;spec.OriginY*=scale;spec.OriginZ*=scale;
                DocumentModel.GenerateFromEditor(doc,spec);
                imported.Add(spec.Id);
            }
        }catch{
            foreach(var obj in doc.Objects.Where(o=>imported.Contains(o.Attributes.GetUserString("CabinetFlow.Id")??o.Attributes.GetUserString("CF.DoorMark")??o.Attributes.GetUserString("CabinetFlow.DrawingSource")??"")).ToArray())
                doc.Objects.Delete(obj,true);
            throw;
        }
        RhinoApp.WriteLine($"已重建 {imported.Count} 座可編輯櫃體。");
    });
}
