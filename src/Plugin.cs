using System.Runtime.InteropServices;
using System.Text.Json;
using System.Globalization;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Eto.Forms;
using Color = System.Drawing.Color;
using Command = Rhino.Commands.Command;
[assembly: Guid("c03c8e2c-c051-4a43-9459-c96e4b9a8c11")]
[assembly: Rhino.PlugIns.PlugInDescription(Rhino.PlugIns.DescriptionType.Icon, "CFStudio.Icon.ico")]
namespace CabinetFlow;
public sealed class CabinetFlowPlugin : Rhino.PlugIns.PlugIn
{
    internal static CabinetFlowPlugin? Instance { get; private set; }
    public CabinetFlowPlugin() => Instance = this;
}

public static class DocumentModel
{
    public const string Key="CabinetFlow.Spec";
    static bool IsAutomaticPlan(RhinoObject obj)=>
        obj.Attributes.GetUserString("CF.AutoPlan")=="1"||obj.Attributes.GetUserString("CF.RunPlan")=="1";

    public static CabinetSpec? Select(RhinoDoc doc)
    {
        using var get=new GetObject();get.SetCommandPrompt("選取 CabinetFlow 櫃體的任一板件");get.GroupSelect=false;get.Get();
        if(get.CommandResult()!=Result.Success)return null;
        var json=get.Object(0).Object()?.Attributes.GetUserString(Key)??get.Object(0).Object()?.Attributes.GetUserString("CF.MarkSpec");
        if(string.IsNullOrEmpty(json)&&get.Object(0).Object()?.Attributes.GetUserString("CabinetFlow.DrawingSource") is string source){
            json=doc.Objects.FirstOrDefault(o=>o.Attributes.GetUserString("CabinetFlow.Id")==source)?.Attributes.GetUserString(Key);
        }
        if(string.IsNullOrEmpty(json)){RhinoApp.WriteLine("此物件不是 CabinetFlow 板件。");return null;}
        return JsonSerializer.Deserialize<CabinetSpec>(json);
    }
    public static Transform Placement(CabinetSpec s,RhinoDoc doc)
    {
        double scale=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        return Transform.Translation(s.OriginX,s.OriginY,s.OriginZ)*Transform.Rotation(s.Angle*Math.PI/180,Vector3d.ZAxis,Point3d.Origin)*Transform.Scale(Point3d.Origin,scale);
    }
    public static void Generate(RhinoDoc doc,CabinetSpec s)=>GenerateWithMarks(doc,s,true);
    public static void GenerateFromEditor(RhinoDoc doc,CabinetSpec s)=>GenerateWithMarks(doc,s,true,true);
    internal static void GenerateWithMarks(RhinoDoc doc,CabinetSpec s,bool showMarks,bool createPlan=false)
    {
        if(doc.ModelUnitSystem==UnitSystem.None||doc.ModelUnitSystem==UnitSystem.CustomUnits)throw new ArgumentException("請先將 Rhino 文件設為毫米、公分、公尺或英制標準單位。");
        var parts=Planner.Build(s);var transform=Placement(s,doc);var json=JsonSerializer.Serialize(s);
        // Prepare every solid before touching the document.
        var solids=parts.Select(p=>{var b=new Box(Plane.WorldXY,new Interval(p.X,p.X+p.Dx),new Interval(p.Y,p.Y+p.Dy),new Interval(p.Z,p.Z+p.Dz)).ToBrep();b.Transform(transform);if(!b.IsValid||!b.IsSolid)throw new InvalidOperationException("板件實體建立失敗。");return b;}).ToList();
        var old=doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.Id")==s.Id||
            o.Attributes.GetUserString("CF.DoorMark")==s.Id).ToArray();
        if(old.Any(o=>o.IsLocked||doc.Layers[o.Attributes.LayerIndex].IsLocked))throw new InvalidOperationException("櫃體有鎖定板件或圖層，請解除鎖定後再編輯。");
        uint undo=doc.BeginUndoRecord("CabinetFlow 生成櫃體");var added=new List<Guid>();
        var plansAdded=new List<Guid>();
        var plansReplaced=new List<RhinoObject>();
        try
        {
            var needsPlan=createPlan||doc.Objects.Any(o=>o.Attributes.GetUserString("CabinetFlow.DrawingSource")==s.Id&&IsAutomaticPlan(o));
            var layers=new Dictionary<string,int>();
            int ModelLayer(string role){
                if(layers.TryGetValue(role,out int index))return index;
                index=CabinetLayers.Get(doc,role,false,needsPlan);
                layers[role]=index;
                return index;
            }
            for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];
                int li=ModelLayer(p.Role);
                var a=new ObjectAttributes{Name=p.Name,LayerIndex=li,ColorSource=ObjectColorSource.ColorFromObject,ObjectColor=p.Name=="插座面板"?Color.WhiteSmoke:p.Role=="Glass"?Color.LightBlue:p.Role=="Hardware"?Color.Silver:p.Role=="Counter"?Color.LightGray:s.Material switch{"深木紋"=>Color.FromArgb(113,76,47),"白色"=>Color.WhiteSmoke,"灰色"=>Color.Gray,_=>Color.FromArgb(206,174,131)}};
                a.SetUserString(Key,json);a.SetUserString("CabinetFlow.Id",s.Id);a.SetUserString("CabinetFlow.Part",JsonSerializer.Serialize(p));a.SetUserString("CabinetFlow.Role",p.Role);a.SetUserString("CabinetFlow.Cell",p.Cell.ToString());a.SetUserString("CabinetFlow.Grain",p.Grain);
                Guid id=doc.Objects.AddBrep(solids[i],a);if(id==Guid.Empty)throw new InvalidOperationException("Rhino 未能加入板件。");added.Add(id);
            }
            if(showMarks&&s.ShowDoorSwing){
                var marks=new ObjectAttributes{LayerIndex=ModelLayer("Hardware"),Name="開門方向",ColorSource=ObjectColorSource.ColorFromObject,ObjectColor=Color.DarkSlateGray};
                marks.SetUserString("CF.DoorMark",s.Id);
                marks.SetUserString("CF.MarkSpec",json);
                foreach(var door in parts.Where(p=>p.Role=="Door")){
                    Point3d Front(double x,double z){
                        var point=new Point3d(x,door.Y-1,z);
                        point.Transform(transform);
                        return point;
                    }
                    foreach(var (x,z,u,v) in DoorDrawing.Dashes(s,door,parts,70)){
                        var id=doc.Objects.AddLine(Front(x,z),Front(u,v),marks);
                        if(id==Guid.Empty)throw new Exception("門向線建立失敗");
                        added.Add(id);
                    }
                }
            }
            foreach(var socket in parts.Where(p=>p.Name=="插座面板")){
                var face=new ObjectAttributes{LayerIndex=ModelLayer("Hardware"),Name="插座插孔",ColorSource=ObjectColorSource.ColorFromObject,ObjectColor=Color.DarkSlateGray};
                face.SetUserString("CF.DoorMark",s.Id);
                face.SetUserString("CF.MarkSpec",json);
                foreach(var (x,z,w,h) in SocketFace.Slots){
                    var plane=new Plane(new Point3d(socket.X+x,socket.Y-.1,socket.Z+z),Vector3d.XAxis,Vector3d.ZAxis);
                    var surface=new PlaneSurface(plane,new Interval(0,w),new Interval(0,h));
                    using var slot=surface.ToBrep();
                    surface.Dispose();
                    slot.Transform(transform);
                    var id=doc.Objects.AddBrep(slot,face);
                    if(id==Guid.Empty)throw new Exception("插孔外觀建立失敗");
                    added.Add(id);
                }
            }
            var automaticOrigin=new Point3d(s.OriginX,s.OriginY,s.OriginZ);
            var anchors=doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.DrawingSource")==s.Id&&o.Attributes.GetUserString("CF.Anchor")=="1").ToArray();
            bool hadAutomaticPlan=anchors.Any(IsAutomaticPlan);
            foreach(var anchor in anchors){
                var group=anchor.Attributes.GetGroupList()?.FirstOrDefault()??-1;
                if(group<0)continue;
                var prev=doc.Groups.GroupMembers(group);
                if(prev.Any(o=>o.IsLocked||doc.Layers[o.Attributes.LayerIndex].IsLocked))throw new Exception("請先解除圖面鎖定");
                var pos=((Curve)anchor.Geometry).PointAtStart;
                bool isPlan=anchor.Attributes.GetUserString("CF.Plan")=="1";
                bool automatic=IsAutomaticPlan(anchor);
                if(isPlan)plansAdded.AddRange(PlanCommand.DrawPlan(doc,s,automatic?automaticOrigin:pos,automatic,automatic));
                else{
                    int saved=s.SheetScale;
                    if(int.TryParse(anchor.Attributes.GetUserString("CF.Scale"),out var scale))s.SheetScale=scale;
                    try{SheetCommand.Draw(doc,s,pos);}finally{s.SheetScale=saved;}
                }
                foreach(var obj in prev.Where(o=>o.Attributes.GetUserString("CabinetFlow.DrawingSource")==s.Id)){
                    if(!doc.Objects.Delete(obj,true))throw new Exception("無法替換既有圖面");
                    if(isPlan)plansReplaced.Add(obj);
                }
            }
            if(createPlan&&!hadAutomaticPlan){
                plansAdded.AddRange(PlanCommand.DrawPlan(doc,s,automaticOrigin,true,true));
            }
            foreach(var o in old)if(!doc.Objects.Delete(o,true))throw new InvalidOperationException("無法替換舊板件。");
            var groupName="CF_"+s.Id;int gi=doc.Groups.Find(groupName);if(gi<0)gi=doc.Groups.Add(groupName);doc.Groups.AddToGroup(gi,added);
            doc.Objects.UnselectAll();foreach(var id in added)doc.Objects.Select(id);
        }
        catch{foreach(var id in added.Concat(plansAdded))doc.Objects.Delete(id,true);foreach(var o in old.Concat(plansReplaced))if(o.IsDeleted)doc.Objects.Undelete(o);throw;}
        finally{foreach(var b in solids)b.Dispose();doc.EndUndoRecord(undo);doc.Views.Redraw();}
        RhinoApp.WriteLine($"CabinetFlow：{parts.Count} 件已生成；使用 CabinetFlowEdit 編輯、CabinetFlowBOM 匯出板件。");
    }
    public static void VerifySavedGeometry(RhinoDoc doc, CabinetSpec s)
    {
        var objects=doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.Id")==s.Id).ToArray();
        if(objects.Length!=Planner.Build(s).Count)throw new InvalidOperationException("板件數量與參數不一致，請用 CabinetFlowEdit 重新生成後再檢查或拆單。");
        var placement=Placement(s,doc);
        double tolerance=Math.Max(doc.ModelAbsoluteTolerance,0.001);
        foreach(var obj in objects)
        {
            var p=JsonSerializer.Deserialize<Part>(obj.Attributes.GetUserString("CabinetFlow.Part")!);
            if(p==null||obj.Geometry is not Brep b||!b.IsSolid||!b.IsValid)throw new InvalidOperationException("板件已被修改，請先重新生成。");
            var expected=new Box(Plane.WorldXY,new Interval(p.X,p.X+p.Dx),new Interval(p.Y,p.Y+p.Dy),new Interval(p.Z,p.Z+p.Dz)).ToBrep();
            expected.Transform(placement);
            var actualBox=b.GetBoundingBox(true);var expectedBox=expected.GetBoundingBox(true);
            using var actualVolume=VolumeMassProperties.Compute(b);using var expectedVolume=VolumeMassProperties.Compute(expected);
            bool badVolume=actualVolume==null||expectedVolume==null||Math.Abs(actualVolume.Volume-expectedVolume.Volume)>Math.Max(1e-8,expectedVolume.Volume*1e-6);
            bool badBox=obj.Attributes.GetUserString("CabinetFlow.Motion")!="Open" && (actualBox.Min.DistanceTo(expectedBox.Min)>tolerance||actualBox.Max.DistanceTo(expectedBox.Max)>tolerance);
            expected.Dispose();
            if(badVolume||badBox)throw new InvalidOperationException("板件已被 Rhino 原生指令移動或修改；請用 CabinetFlowEdit／CabinetFlowMove 重新生成後再檢查或拆單。");
        }
    }
    public static Result Guard(Action action){try{action();return Result.Success;}catch(Exception ex){RhinoApp.WriteLine("CabinetFlow："+ex.Message);return Result.Failure;}}
}
public sealed class CreateCommand : Command
{
    public override string EnglishName=>"CabinetFlow";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)
    {
        var s=new CabinetSpec{SplitBack=true};var editor=new Editor(s,true);if(!editor.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow))return Result.Cancel;
        if(editor.StartRun)return RunCommandSet.Start(doc,s);
        var result=RhinoGet.GetPoint("指定櫃體左前下方原點（前方為 -Y）",false,out var pt);if(result!=Result.Success)return result;
        s.OriginX=pt.X;s.OriginY=pt.Y;s.OriginZ=pt.Z;
        return DocumentModel.Guard(()=>DocumentModel.GenerateFromEditor(doc,s));
    }
}
public sealed class EditCommand : Command
{
    public override string EnglishName=>"CabinetFlowEdit";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)
    {
        return DocumentModel.Guard(()=>{var s=DocumentModel.Select(doc);if(s==null)return;var editor=new Editor(s);if(editor.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow))Reflow.Edit(doc,s);});
    }
}
public sealed class BomCommand : Command
{
    public override string EnglishName=>"CabinetFlowBOM";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)
    {
        return DocumentModel.Guard(()=>{var s=DocumentModel.Select(doc);if(s==null)return;DocumentModel.VerifySavedGeometry(doc,s);var dlg=new SaveFileDialog{Title="匯出板件清單（mm）",FileName="CabinetFlow-"+s.Id.Substring(0,8)+".csv"};dlg.Filters.Add(new FileFilter("CSV",".csv"));if(dlg.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow)!=DialogResult.Ok)return;
            var parts=Planner.Build(s);string N(double d)=>d.ToString("0.###",CultureInfo.InvariantCulture);string Q(string v)=>"\""+v.Replace("\"","\"\"")+"\"";
            var lines=new List<string>{"櫃體編號,板件,類別,櫃格,長_mm,寬_mm,厚_mm,單面面積_m2,體積_m3,材質,木紋方向"};
            foreach(var p in parts){var dims=p.SortedDimensions;lines.Add(string.Join(",",Q(s.Id),Q(p.Name),Q(p.Role),p.Cell+1,N(dims[0]),N(dims[1]),N(dims[2]),N(p.Area),N(p.Volume),Q(p.Role=="Hardware"?"金屬":p.Role=="Glass"?"玻璃":p.Role=="Counter"?"檯面":s.Material),Q(p.Grain)));}
            System.IO.File.WriteAllLines(dlg.FileName,lines,new System.Text.UTF8Encoding(true));RhinoApp.WriteLine("已匯出 "+dlg.FileName);});
    }
}
public sealed class CheckCommand : Command
{
    public override string EnglishName=>"CabinetFlowCheck";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{var s=DocumentModel.Select(doc);if(s==null)return;DocumentModel.VerifySavedGeometry(doc,s);var p=Planner.Build(s);var hits=Planner.Collisions(p);RhinoApp.WriteLine($"參數模型：{p.Count} 件；相交 {hits.Count} 對（接觸不計）；板材面積 {p.Where(x=>x.Role!="Hardware").Sum(x=>x.Area):F3} m²。");foreach(var h in hits)RhinoApp.WriteLine(h.A.Name+" ↔ "+h.B.Name);});
}
public sealed class MotionCommand : Command
{
    public override string EnglishName=>"CabinetFlowMotion";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>
    {
        var s=DocumentModel.Select(doc);if(s==null)return;string action="開啟";if(RhinoGet.GetString("示意狀態：開啟／關閉",false,ref action)!=Result.Success)return;
        bool open=action=="開啟";if(!open&&action!="關閉")throw new ArgumentException("請輸入 開啟 或 關閉。");
        // Always rebuild from saved parameters: never compound a transform.
        DocumentModel.GenerateWithMarks(doc,s,!open);if(!open)return;
        var placement=DocumentModel.Placement(s,doc);if(!placement.TryGetInverse(out var inverse))return;
        uint undo=doc.BeginUndoRecord("CabinetFlow 開合示意");
        try{foreach(var obj in doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.Id")==s.Id).ToArray())
        {
            var part=JsonSerializer.Deserialize<Part>(obj.Attributes.GetUserString("CabinetFlow.Part")!);if(part==null)continue;
            Transform local;
            if(part.Role is "Door" or "Frame" or "Glass" || part.Name.Contains("門片把手"))
            {
                bool right=part.Name.StartsWith("右");var hinge=new Point3d(right?part.X+part.Dx:part.X,part.Y,part.Z);
                var style=s.Cell(part.Cell).Style;
                var leaf=Planner.Build(s).Where(p=>p.Cell==part.Cell&&p.Name[0]==part.Name[0]&&p.Role is "Door" or "Frame").ToArray();
                hinge=new Point3d(right?leaf.Max(p=>p.X+p.Dx):leaf.Min(p=>p.X),leaf.Min(p=>p.Y),leaf.Max(p=>p.Z+p.Dz));
                local=style=="推拉"?Transform.Translation(right?0:leaf.Max(p=>p.X+p.Dx)-leaf.Min(p=>p.X)-20,0,0):style=="上掀"?Transform.Rotation(-Math.PI/2,Vector3d.XAxis,hinge):Transform.Rotation((right?1:-1)*Math.PI/2,Vector3d.ZAxis,hinge);
            }
            else if(part.Role is "Drawer" or "DrawerFront" or "Tray" || part.Name=="抽屜把手")local=Transform.Translation(0,-(s.Depth-s.BackThickness-s.FrontInset)*0.7,0);
            else continue;
            var moved=doc.Objects.Transform(obj.Id,placement*local*inverse,true);
            if(moved!=Guid.Empty){var attrs=doc.Objects.FindId(moved).Attributes.Duplicate();attrs.SetUserString("CabinetFlow.Motion","Open");doc.Objects.ModifyAttributes(moved,attrs,true);}
        }}finally{doc.EndUndoRecord(undo);doc.Views.Redraw();}
        RhinoApp.WriteLine("開合示意完成；執行 CabinetFlowMotion → 關閉可恢復。這是幾何示意，未模擬滑軌／鉸鏈機構。");
    });
}
public sealed class FromBoxCommand : Command
{
    public override string EnglishName=>"CabinetFlowFromBox";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>
    {
        using var get=new GetObject();get.SetCommandPrompt("選取世界軸向方塊（保留原物件）");get.GeometryFilter=ObjectType.Brep|ObjectType.Extrusion;get.Get();if(get.CommandResult()!=Result.Success)return;
        var geo=get.Object(0).Geometry();var box=geo.GetBoundingBox(true);double k=RhinoMath.UnitScale(doc.ModelUnitSystem,UnitSystem.Millimeters);
        var s=new CabinetSpec{Width=(box.Max.X-box.Min.X)*k,Depth=(box.Max.Y-box.Min.Y)*k,Height=(box.Max.Z-box.Min.Z)*k,OriginX=box.Min.X,OriginY=box.Min.Y,OriginZ=box.Min.Z};
        var editor=new Editor(s);if(editor.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow))DocumentModel.GenerateFromEditor(doc,s);
    });
}
public sealed class DemoCommand : Command
{
    public override string EnglishName=>"CabinetFlowDemo";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>
    {
        var s=new CabinetSpec{Width=1800,Columns=3};s.Cell(0).Rod=true;s.Cell(0).Doors="左開";s.Cell(1).Shelves=4;s.Cell(2).Drawers=4;s.Cell(2).Shelves=2;
        DocumentModel.GenerateFromEditor(doc,s);
        var objs=doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.Id")==s.Id).ToArray();
        if(objs.Any(o=>o.Geometry is not Brep b||!b.IsValid||!b.IsSolid))throw new InvalidOperationException("Demo 實體驗證未通過。");
        doc.Views.ActiveView.ActiveViewport.ZoomExtents();doc.Views.Redraw();
        RhinoApp.WriteLine($"DEMO PASS：{objs.Length} 個有效封閉實體；{Planner.Collisions(Planner.Build(s)).Count} 對碰撞；mm → {doc.ModelUnitSystem}。");
    });
}
public sealed class MoveCommand : Command
{
    public override string EnglishName=>"CabinetFlowMove";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{var s=DocumentModel.Select(doc);if(s==null)return;if(RhinoGet.GetPoint("指定新的櫃體左前下方原點",false,out var pt)!=Result.Success)return;Reflow.Move(doc,s,pt);});
}

public sealed class SheetCommand : Command
{
    public override string EnglishName=>"CabinetFlowSheet";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        var s=DocumentModel.Select(doc);if(s==null)return;
        DocumentModel.VerifySavedGeometry(doc,s);
        if(RhinoGet.GetPoint("指定外立面左下角（世界 XY，平面在上、內立面在右）",false,out var origin)!=Result.Success)return;
        int scale=s.SheetScale;
        var request=RhinoGet.GetInteger("出圖比例分母（例如 20 表示 1 比 20）",true,ref scale,5,200);
        if(request!=Result.Success&&request!=Result.Nothing)return;
        s.SheetScale=scale;
        Draw(doc,s,origin);
    });
    public static void Draw(RhinoDoc doc,CabinetSpec s,Point3d origin)
    {
        double k=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        double w=s.Width,h=s.Height,offset=w+350,top=h+(s.Counter?s.CounterThickness:0);
        var parts=Planner.Build(s);
        double plan=top+Math.Max(350,12*s.SheetScale)+parts.Where(p=>p.Role=="Door").Select(p=>DoorDrawing.Width(p,parts)).DefaultIfEmpty().Max();
        Point3d P(double x,double y)=>origin+new Vector3d(x*k,y*k,0);
        var ids=new List<Guid>();
        var a=new ObjectAttributes();
        a.SetUserString("CF.Scale",s.SheetScale.ToString(CultureInfo.InvariantCulture));
        a.SetUserString("CabinetFlow.DrawingSource",s.Id);
        void Save(Guid id){if(id==Guid.Empty)throw new Exception("圖面建立失敗");ids.Add(id);}
        void Line(double x,double y,double u,double v)=>Save(doc.Objects.AddLine(P(x,y),P(u,v),a));
        void Dashed(double x,double y,double u,double v){
            double length=Math.Sqrt((u-x)*(u-x)+(v-y)*(v-y));
            double period=Math.Clamp(length/8,18,45);
            for(double start=0;start<length;start+=period){
                double a0=start/length,b0=Math.Min(length,start+period*.62)/length;
                Line(x+(u-x)*a0,y+(v-y)*a0,x+(u-x)*b0,y+(v-y)*b0);
            }
        }
        void Box(double x,double y,double b,double d)=>Save(doc.Objects.AddPolyline(new[]{P(x,y),P(x+b,y),P(x+b,y+d),P(x,y+d),P(x,y)},a));
        void Title(double x,double y,string label){
            using var text=new TextEntity{
                Plane=new Plane(P(x,y),Vector3d.ZAxis),
                DimensionStyleId=doc.DimStyles.Current.Id,
                PlainText=label,TextHeight=1.8*k,DimensionScale=s.SheetScale
            };
            Save(doc.Objects.AddText(text,a));
        }
        void Dimension(double x,double y,double length,double shift,bool vertical=false){
            var plane=new Plane(P(x,y),vertical?Vector3d.YAxis:Vector3d.XAxis,vertical?-Vector3d.XAxis:Vector3d.YAxis);
            using var dimension=new LinearDimension(plane,Point2d.Origin,new Point2d(length*k,0),new Point2d(length*k/2,shift*k));
            dimension.DimensionStyleId=doc.DimStyles.Current.Id;
            dimension.TextHeight=2.5*k;
            dimension.DimensionScale=s.SheetScale;
            Save(doc.Objects.AddLinearDimension(dimension,a));
        }
        try{
            a.Name="外立面";
            a.SetUserString("CF.Anchor","1");Box(0,0,w,h);a.SetUserString("CF.Anchor",null);
            Dimension(0,0,w,-9*s.SheetScale);
            Dimension(0,0,top,6*s.SheetScale,true);
            Dimension(0,plan,s.Depth,6*s.SheetScale,true);
            Dimension(0,plan+s.Depth,w,8*s.SheetScale);
            double start=s.Thickness;
            foreach(var width in s.Widths()){
                Dimension(offset+start,0,width,-9*s.SheetScale);start+=width+s.Thickness;
            }
            if(s.BaseHeight>0)Line(0,s.BaseHeight,w,s.BaseHeight);
            Title(0,-4*s.SheetScale,$"{s.Kind}  {s.Id[..8]}   W{w:g} H{top:g}   +{s.Elevation:g}");
            a.Name="內立面";
            Title(offset,-4*s.SheetScale,$"內立面   {parts.Count(p=>p.Name=="層板")} 層板");
            a.Name="平面";
            Title(0,plan+s.Depth+3*s.SheetScale,$"平面   W{w:g} D{s.Depth:g} mm");
            bool overhead=PlanCommand.IsOverhead(s);
            if(overhead)PlanCommand.ApplyOverheadStyle(doc,a);
            Box(0,plan,w,s.Depth);
            if(overhead)a.LinetypeSource=ObjectLinetypeSource.LinetypeFromLayer;
            foreach(var p in parts){
                double x=p.X,y=p.Z-s.Elevation,b=p.Dx,d=p.Dz;
                if(!overhead && p.Role=="Counter" && s.Kitchen is ("水槽" or "爐具")){a.Name="平面";Box(x,plan+p.Y,b,p.Dy);}
                if(p.Role is "Filler" or "Door" or "DrawerFront" or "Counter" or "Frame" or "Glass" or "Blind" ||
                   (p.Role=="Shelf" && s.Cell(p.Cell).Doors=="無") || p.Role=="Partition" || p.Name.EndsWith("把手")){
                    a.Name="外立面";Box(x,y,b,d);
                    if(p.Role=="Door"){
                        bool right=p.Name.StartsWith("右");
                        var style=s.Cell(p.Cell).Style;
                        if(style is "框玻璃" or "格柵")b=parts.Single(q=>q.Cell==p.Cell&&q.Name[0]==p.Name[0]&&q.Name.EndsWith("框右")).X+s.Thickness-x;
                        if(s.ShowDoorSwing)
                            foreach(var (x1,z1,x2,z2) in DoorMarks.Segments(style,right,x,y,b,d))Dashed(x1,z1,x2,z2);
                        if(overhead||style=="上掀")continue;
                        if(style=="推拉"){a.Name="平面";Box(x,plan+p.Y,b,p.Dy);continue;}
                        double hinge=right?x+b:x,end=right?x:x+b;

                        a.Name="平面";double z=plan+p.Y;
                        Box(x,z,b,p.Dy);Line(hinge,z,hinge,z-b);
                        var arc=new Arc(P(end,z),P(hinge+(end-hinge)/Math.Sqrt(2),z-b/Math.Sqrt(2)),P(hinge,z-b));
                        Save(doc.Objects.AddArc(arc,a));
                    }
                }
                if(!overhead && (p.Role is "Filler" or "Partition" or "Back" || p.Name.EndsWith("側板")&&p.Role=="Carcass")){
                    a.Name="平面";Box(x,plan+p.Y,b,p.Dy);
                }
                if(p.Role is "Door" or "Frame" or "Glass" or "Blind" or "Back" or "Drawer" or "Tray")continue;
                if(p.Name.Contains("門片把手"))continue;
                a.Name="內立面";Box(offset+x,y,b,d);
                if(p.Name=="插座面板"){
                    foreach(var (sx,sz,sw,sh) in SocketFace.Slots)Box(offset+x+sx,y+sz,sw,sh);
                    Title(offset+x,y+d+7,"插座");
                }
            }
            if(doc.Groups.Add(ids)<0)throw new Exception("圖面群組建立失敗");
        }catch{foreach(var id in ids)doc.Objects.Delete(id,true);throw;}
        doc.Views.Redraw();
        RhinoApp.WriteLine("圖面已連結，請保留群組並使用 CabinetFlowEdit 更新。");
    }
}

public sealed class ScheduleCommand : Command
{
    public override string EnglishName=>"CabinetFlowSchedule";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>DocumentModel.Guard(()=>{
        var rows=Rows(doc);
        var dlg=new SaveFileDialog{Title="全案櫃體數量表",FileName="CabinetFlow-Schedule.csv"};
        dlg.Filters.Add(new FileFilter("CSV",".csv"));
        if(dlg.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow)==DialogResult.Ok)
            System.IO.File.WriteAllLines(dlg.FileName,rows,new System.Text.UTF8Encoding(true));
    });
    public static List<string> Rows(RhinoDoc doc){
        var rows=new List<string>{"櫃號,類型,材質,櫃寬mm,櫃深mm,含檯面高mm,離地mm,門片,層板,抽屜,吊桿,板件數含檯面,板材面積m²不含檯面,檯面m²"};
        int doors=0,shelves=0,drawers=0,rods=0,boards=0;
        double area=0,counter=0;
        foreach(var group in doc.Objects.Where(o=>o.Attributes.GetUserString("CabinetFlow.Id")!=null)
            .GroupBy(o=>o.Attributes.GetUserString("CabinetFlow.Id")).OrderBy(g=>g.Key)){
            var s=JsonSerializer.Deserialize<CabinetSpec>(group.First().Attributes.GetUserString(DocumentModel.Key)!)!;
            DocumentModel.VerifySavedGeometry(doc,s);
            var parts=Planner.Build(s);
            int d=parts.Count(p=>p.Role=="Door"),l=parts.Count(p=>p.Name=="層板"),
                f=parts.Count(p=>p.Name=="抽屜前板"),r=parts.Count(p=>p.Name.StartsWith("吊衣桿")),
                b=parts.Count(p=>p.Role is not ("Hardware" or "Glass"));
            double m=parts.Where(p=>p.Role is not ("Hardware" or "Counter" or "Glass")).Sum(p=>p.Area),
                c=parts.Where(p=>p.Role=="Counter").Sum(p=>p.Area);
            rows.Add(FormattableString.Invariant($"{s.Id[..8]},{s.Kind},{s.Material},{s.Width},{s.Depth},{s.Height+(s.Counter?s.CounterThickness:0)},{s.Elevation},{d},{l},{f},{r},{b},{m:F4},{c:F4}"));
            doors+=d;shelves+=l;drawers+=f;rods+=r;boards+=b;area+=m;counter+=c;
        }
        if(rows.Count==1)throw new Exception("文件未找到櫃體。");
        rows.Add(FormattableString.Invariant($"共 {rows.Count-1} 櫃,,,,,,,{doors},{shelves},{drawers},{rods},{boards},{area:F4},{counter:F4}"));
        return rows;
    }
}
