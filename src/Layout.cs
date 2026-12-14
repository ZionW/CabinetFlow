using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Geometry;

namespace CabinetFlow;

public sealed class LayoutCommand : Command
{
    public override string EnglishName=>"CabinetFlowLayout";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        var spec=DocumentModel.Select(doc);
        if(spec==null)return;
        var anchor=doc.Objects.LastOrDefault(o=>o.Attributes.GetUserString("CabinetFlow.DrawingSource")==spec.Id&&
            o.Attributes.GetUserString("CF.Anchor")=="1"&&o.Attributes.GetUserString("CF.Scale")!=null);
        if(anchor==null)throw new ArgumentException("先使用 CabinetFlowSheet 產生標註圖。");
        int scale=int.Parse(anchor.Attributes.GetUserString("CF.Scale")!);
        var bounds=BoundingBox.Empty;
        foreach(var obj in doc.Groups.GroupMembers(anchor.Attributes.GetGroupList()[0]))
            bounds.Union(obj.Geometry.GetBoundingBox(true));
        Create(doc,bounds,scale,spec.Id[..8]);
    });

    public static void Create(RhinoDoc doc,BoundingBox bounds,int scale,string title){
        double mm=RhinoMath.UnitScale(doc.ModelUnitSystem,UnitSystem.Millimeters);
        double pageUnit=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.PageUnitSystem);
        double width=bounds.Diagonal.X*mm/scale,height=bounds.Diagonal.Y*mm/scale;
        var paper=new[]{(420,297),(594,420),(841,594),(1189,841)}
            .FirstOrDefault(p=>width<=p.Item1-30&&height<=p.Item2-30);
        if(paper.Item1==0)throw new ArgumentException("圖面超出 A0，請加大比例分母。");
        var page=doc.Views.AddPageView($"CF-{title} 1-{scale}",paper.Item1*pageUnit,paper.Item2*pageUnit);
        if(page==null)throw new Exception("建立配置失敗");
        try{
            double left=(paper.Item1-width-8)/2,bottom=(paper.Item2-height-8)/2;
            var detail=page.AddDetailView(title,new Point2d(left*pageUnit,bottom*pageUnit),
                new Point2d((paper.Item1-left)*pageUnit,(paper.Item2-bottom)*pageUnit),DefinedViewportProjection.Top);
            if(detail==null)throw new Exception("建立圖框失敗");
            doc.Views.ActiveView=page;
            if(!page.SetActiveDetail(detail.Id))throw new Exception("無法啟用配置視圖");
            if(!detail.DetailGeometry.SetScale(scale,UnitSystem.Millimeters,1,UnitSystem.Millimeters))
                throw new Exception("視圖比例設定失敗");
            if(!detail.CommitChanges())throw new Exception("視圖設定儲存失敗");
            var saved=page.GetDetailViews().Single(v=>v.Id==detail.Id);
            var target=bounds.Center;
            var camera=target+Vector3d.ZAxis*Math.Max(bounds.Diagonal.Length,1);
            saved.Viewport.SetCameraLocations(target,camera);
            saved.Viewport.SetCameraDirection(-Vector3d.ZAxis,false);
            if(!saved.CommitViewportChanges())throw new Exception("圖面置中失敗");
            var locked=page.GetDetailViews().Single(v=>v.Id==detail.Id);
            locked.DetailGeometry.IsProjectionLocked=true;
            if(!locked.CommitChanges())throw new Exception("鎖定出圖比例失敗");
            foreach(var layer in doc.Layers){
                if(layer.IsDeleted||!(layer.FullPath=="CabinetFlow::2D"||layer.FullPath.StartsWith("CabinetFlow::3D::")))continue;
                layer.SetPerViewportVisible(locked.Viewport.Id,false);
                doc.Layers.Modify(layer,layer.Index,true);
            }
            page.SetPageAsActive();
            page.Redraw();
        }catch{page.Close();throw;}
    }
}
