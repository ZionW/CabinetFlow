using Rhino;
using Rhino.Geometry;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Commands;
namespace CabinetFlow;

public sealed class PlanCommand : Command
{
    public override string EnglishName=>"CabinetFlowPlan";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        var s=DocumentModel.Select(doc);
        if(s==null)return;
        DocumentModel.VerifySavedGeometry(doc,s);
        if(RhinoGet.GetPoint("指定平面圖櫃身左前角",false,out var pt)==Result.Success)
            Draw(doc,s,pt);
    });

    internal static bool IsOverhead(CabinetSpec spec) => spec.Kind=="廚房吊櫃";

    internal static void ApplyOverheadStyle(RhinoDoc doc,ObjectAttributes attributes)
    {
        const string name="CFStudio - Overhead";
        var existing=doc.Linetypes.FindName(name);
        if(existing==null || existing.Name!=name){
            double units=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
            using var style=new Linetype{Name=name};
            style.AppendSegment(48*units,true);
            style.AppendSegment(28*units,false);
            int index=doc.Linetypes.Add(style);
            if(index<0)throw new InvalidOperationException("無法建立吊櫃虛線線型");
            attributes.LinetypeIndex=index;
        }else attributes.LinetypeIndex=existing.Index;
        attributes.LinetypeSource=ObjectLinetypeSource.LinetypeFromObject;
    }

    public static void Draw(RhinoDoc doc,CabinetSpec s,Point3d origin)
        =>DrawPlan(doc,s,origin,false);

    internal static List<Guid> DrawPlan(RhinoDoc doc,CabinetSpec s,Point3d origin,bool generated,bool aligned=false)
    {
        double k=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        double angle=aligned?s.Angle*Math.PI/180:0;
        var axisX=new Vector3d(Math.Cos(angle),Math.Sin(angle),0);
        var axisY=new Vector3d(-Math.Sin(angle),Math.Cos(angle),0);
        var placement=DocumentModel.Placement(s,doc);
        Point3d P(double x,double y){
            if(!generated)return origin+axisX*(k*x)+axisY*(k*y);
            var point=new Point3d(x,y,0);
            point.Transform(placement);
            return point;
        }
        var ids=new List<Guid>();
        var a=new ObjectAttributes{Name="2D 平面圖"};
        if(generated)a.LayerIndex=CabinetLayers.Get(doc,"2D",true,true);
        a.SetUserString("CabinetFlow.DrawingSource",s.Id);
        void Save(Guid id){
            if(id==Guid.Empty)throw new Exception("平面圖建立失敗");
            ids.Add(id);
        }
        void Rect(double x,double y,double w,double d)=>Save(doc.Objects.AddPolyline(
            new[]{P(x,y),P(x+w,y),P(x+w,y+d),P(x,y+d),P(x,y)},a));
        void LabelInside(string text,double x,double y,double width,double height){
            double size=Math.Min(28,Math.Min(height/6,width/(text.Length+2)));
            var center=P(x+width/2,y+height/2);
            var plane=new Plane(center,axisX,axisY);
            Save(doc.Objects.AddText(text,plane,size*k,"Arial",false,false,TextJustification.MiddleCenter,a));
        }
        var parts=Planner.Build(s);
        try{
            a.SetUserString("CF.Anchor","1");
            a.SetUserString("CF.Plan","1");

            if(generated)a.SetUserString("CF.AutoPlan","1");
            bool overhead=IsOverhead(s);
            if(overhead)ApplyOverheadStyle(doc,a);
            Rect(0,0,s.Width,s.Depth);
            if(overhead)a.LinetypeSource=ObjectLinetypeSource.LinetypeFromLayer;
            a.SetUserString("CF.Anchor",null);
            var fronts=new HashSet<(double,double,double,double)>();
            foreach(var p in overhead?Enumerable.Empty<Part>():parts){
                if(p.Role is "Filler" or "Partition" or "Back" or "Blind" or "DrawerFront" ||
                    p.Role=="Carcass"&&p.Name.EndsWith("側板")){
                    if(fronts.Add((p.X,p.Y,p.Dx,p.Dy)))Rect(p.X,p.Y,p.Dx,p.Dy);
                }
                if(p.Role=="Counter"&&s.Kitchen is "水槽" or "爐具"){
                    if(p.X>0&&p.Y<0)Rect(p.X,p.Y+p.Dy,p.Dx,s.Depth-2*(p.Y+p.Dy));
                }
                if(p.Role!="Door")continue;
                double w=DoorDrawing.Width(p,parts);
                Rect(p.X,p.Y,w,p.Dy);
                if(s.Cell(p.Cell).Style is "推拉" or "上掀")continue;
                bool right=p.Name.StartsWith("右");
                double hinge=right?p.X+w:p.X,end=right?p.X:p.X+w;
                Save(doc.Objects.AddLine(P(hinge,p.Y),P(hinge,p.Y-w),a));
                Save(doc.Objects.AddArc(new Arc(P(end,p.Y),P(hinge+(end-hinge)/Math.Sqrt(2),p.Y-w/Math.Sqrt(2)),P(hinge,p.Y-w)),a));
            }
            var trays=(overhead?Enumerable.Empty<Part>():parts).Where(p=>p.Role=="Tray"||p.Name=="抽盤前板").GroupBy(p=>p.Cell);
            foreach(var tray in trays){
                double swing=parts.Where(p=>p.Role=="Door").Select(p=>DoorDrawing.Width(p,parts)).DefaultIfEmpty().Max();
                double offset=-s.Depth-swing-180;
                a.Name=$"第 {tray.Key+1} 格抽盤";
                foreach(var p in tray)Rect(p.X,p.Y+offset,p.Dx,p.Dy);
                var floor=tray.Single(p=>p.Name=="抽盤底板");
                LabelInside($"抽盤 {s.Cell(tray.Key).TrayColumns} × {s.Cell(tray.Key).TrayRows}",
                    floor.X,offset+floor.Y,floor.Dx,floor.Dy);
            }
            a.Name="2D 平面圖";
            var widths=s.Widths();
            int widest=Array.IndexOf(widths,widths.Max());
            double left=s.Thickness*(widest+1)+widths.Take(widest).Sum();
            LabelInside($"{s.Kind}  {s.Id[..8]}  W{s.Width:0.#} D{s.Depth:0.#}",left,0,widths[widest],s.Depth);
            if(doc.Groups.Add(ids)<0)throw new Exception("平面圖群組建立失敗");
        }catch{foreach(var id in ids)doc.Objects.Delete(id,true);throw;}
        doc.Views.Redraw();
        return ids;
    }
}
