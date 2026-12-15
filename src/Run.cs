using Eto.Forms;
using Eto.Drawing;
using Rhino;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Commands;
using System.Text.Json;
namespace CabinetFlow;

public sealed class RunEditor : Dialog<bool>
{
    readonly List<CabinetSpec> units=new();
    readonly ListBox list=new(){Height=200};
    readonly DropDown turn=new(){DataStore=new[]{"直排","L 型向上（+90°）","L 型向下（−90°）"},SelectedIndex=0};
    readonly NumericStepper after=new(){MinValue=1,MaxValue=100,Value=1};
    readonly NumericStepper allowance=new(){MinValue=0,MaxValue=1500,Value=65};
    readonly NumericStepper gap=new(){MinValue=0,MaxValue=2000,Value=0};
    readonly Drawable canvas=new(){Width=470,Height=400};
    readonly Label status=new(){Wrap=WrapMode.Word};
    public List<RunPosition> Positions {get;private set;}=new();

    public RunEditor(CabinetSpec? first=null){
        Title="CFStudio 0.15 ｜ 並排與 L 型配置";
        ClientSize=new Size(870,550);
        Padding=10;
        var type=new DropDown{DataStore=Templates.Names.Concat(Kitchen.Types.Skip(1)).ToArray(),SelectedIndex=0};
        var append=new Button{Text="加入櫃體"};
        var duplicate=new Button{Text="複製"};
        var earlier=new Button{Text="上移"};
        var later=new Button{Text="下移"};
        var remove=new Button{Text="移除"};
        var edit=new Button{Text="編輯尺寸與配件"};
        var kitchen=new Button{Text="水槽＋收納＋洗碗機"};
        var wardrobe=new Button{Text="三座衣櫃"};
        var ok=new Button{Text="生成整排"};
        var cancel=new Button{Text="取消"};
        var left=new DynamicLayout{Spacing=new Size(6,5)};
        left.AddSeparateRow(type,append);
        left.AddSeparateRow(kitchen,wardrobe);
        left.Add(list,true,true);
        left.AddSeparateRow(edit,duplicate,remove);
        left.AddSeparateRow(earlier,later,null);
        left.AddRow(turn);
        left.AddRow(new Label{Text="第幾座後轉彎"},after);
        left.AddRow(new Label{Text="櫃間距 mm"},gap);
        left.AddRow(new Label{Text="內轉角收口 mm"},allowance);
        var right=new DynamicLayout{Spacing=new Size(6,5)};
        right.Add(canvas,true,true);
        right.AddRow(status);
        var layout=new DynamicLayout{Spacing=new Size(10,7)};
        layout.AddRow(left,right);
        layout.AddSeparateRow(null,cancel,ok);
        var locale = new UiLocale();
        locale.Track(layout);
        var outer = new DynamicLayout { Spacing = new Size(6,5) };
        outer.AddRow(locale.Toolbar(this, "並排與 L 型配置", () => Refresh(list.SelectedIndex)));
        outer.Add(layout, true, true);
        Content=outer;
        void Refresh(int index){
            after.MaxValue=Math.Max(1,units.Count-1);
            turn.Enabled=units.Count>=2;
            if(!turn.Enabled)turn.SelectedIndex=0;
            ok.Enabled=units.Count>0;
            list.DataStore=units.Select((s,i)=>$"{i+1}  {UiLocale.Text(s.Kind)}   {s.Width:g} × {s.Depth:g} × {s.Height:g}").ToArray();
            list.SelectedIndex=Math.Min(index,units.Count-1);
            UpdatePlan();
        }
        void Append(CabinetSpec s){units.Add(s);Refresh(units.Count-1);}
        append.Click+=(_,_)=>{
            int i=type.SelectedIndex;
            Append(i<Templates.Names.Length?Templates.Create(i):Kitchen.Make(i-Templates.Names.Length+1));
        };
        kitchen.Click+=(_,_)=>{
            units.AddRange(new[]{Kitchen.Make(1),Templates.Create(3),Kitchen.Make(3)});
            Refresh(units.Count-3);
        };
        wardrobe.Click+=(_,_)=>{
            for(int i=0;i<3;i++)units.Add(Templates.Create(0));
            Refresh(units.Count-3);
        };
        duplicate.Click+=(_,_)=>{
            if(list.SelectedIndex<0)return;
            var copy=Clone(units[list.SelectedIndex]);
            copy.Id=Guid.NewGuid().ToString("N");
            Append(copy);
        };
        void Move(int offset){
            int i=list.SelectedIndex,j=i+offset;
            if(i<0||j<0||j>=units.Count)return;
            (units[i],units[j])=(units[j],units[i]);
            Refresh(j);
        }
        earlier.Click+=(_,_)=>Move(-1);
        later.Click+=(_,_)=>Move(1);
        remove.Click+=(_,_)=>{
            int i=list.SelectedIndex;
            if(i<0)return;
            units.RemoveAt(i);Refresh(i);
        };
        edit.Click+=(_,_)=>{
            int i=list.SelectedIndex;
            if(i<0)return;
            var s=Clone(units[i]);
            using var editor=new Editor(s,false);
            if(editor.ShowModal(this)){units[i]=s;Refresh(i);}
        };
        list.SelectedIndexChanged+=(_,_)=>{
            int i=list.SelectedIndex;
            earlier.Enabled=i>0;
            later.Enabled=i>=0&&i<units.Count-1;
            edit.Enabled=remove.Enabled=duplicate.Enabled=i>=0;
            canvas.Invalidate();
        };
        after.ValueChanged+=(_,_)=>UpdatePlan();
        allowance.ValueChanged+=(_,_)=>UpdatePlan();
        gap.ValueChanged+=(_,_)=>UpdatePlan();
        turn.SelectedIndexChanged+=(_,_)=>UpdatePlan();
        canvas.MouseDown+=(_,args)=>{
            int i=regions.FindIndex(r=>r.Contains(args.Location));
            if(i>=0&&i<units.Count)list.SelectedIndex=i;
        };
        canvas.Paint+=(_,e)=>Draw(e.Graphics);
        ok.Click+=(_,_)=>{UpdatePlan();if(Positions.Count>0)Close(true);};
        cancel.Click+=(_,_)=>Close(false);
        AbortButton=cancel;
        if(first!=null)Append(first);
        else Refresh(-1);
    }

    static CabinetSpec Clone(CabinetSpec s)=>JsonSerializer.Deserialize<CabinetSpec>(JsonSerializer.Serialize(s))!;
    void UpdatePlan(){
        try{
            int angle=turn.SelectedIndex switch{1=>90,2=>-90,_=>0};
            Positions=CabinetRun.Arrange(units,(int)after.Value,angle,gap.Value,allowance.Value);
            after.Enabled=angle!=0;
            allowance.Enabled=angle<0;
            status.Text=$"{units.Count} 座　櫃寬合計 {units.Sum(s=>s.Width):0.#} mm　深色線為正面。點圖選櫃。";
            var warning=CornerCheck.Check(Positions);
            if(warning.Length>0)status.Text=warning;
        }catch(ArgumentException ex){Positions.Clear();status.Text=units.Count==0?"加入櫃體或選擇快速組合":ex.Message;}
        canvas.Invalidate();
    }
    readonly List<RectangleF> regions=new();
    void Draw(Graphics g){
        regions.Clear();
        if(Positions.Count==0)return;
        var boxes=Positions.Select(p=>{
            double w=p.Spec.Width,d=p.Spec.Depth;
            return p.Angle switch{
                90=>new RectangleF((float)(p.X-d),(float)p.Y,(float)d,(float)w),
                -90=>new RectangleF((float)p.X,(float)(p.Y-w),(float)d,(float)w),
                _=>new RectangleF((float)p.X,(float)p.Y,(float)w,(float)d)
            };
        }).ToArray();
        float low=boxes.Min(b=>b.Left),top=boxes.Max(b=>b.Bottom);
        float scale=Math.Min((canvas.Width-40)/(boxes.Max(b=>b.Right)-low),(canvas.Height-40)/(top-boxes.Min(b=>b.Top)));
        using var pen=new Pen(Colors.DarkSlateGray,3);
        using var overheadPen=new Pen(Colors.SlateGray,1.5f){DashStyle=DashStyles.Dash};
        using var font=new Font(SystemFont.Default,13);
        for(int i=0;i<boxes.Length;i++){
            var b=boxes[i];
            var r=new RectangleF(20+(b.X-low)*scale,20+(top-b.Bottom)*scale,b.Width*scale,b.Height*scale);
            regions.Add(r);
            g.FillRectangle(i==list.SelectedIndex?Colors.LightBlue:Colors.Bisque,r);
            if(PlanCommand.IsOverhead(Positions[i].Spec))g.DrawRectangle(overheadPen,r);
            else if(Positions[i].Angle==0){
                g.DrawRectangle(Colors.SlateGray,r);
                g.DrawLine(pen,r.Left,r.Bottom,r.Right,r.Bottom);
            }
            else{
                g.DrawRectangle(Colors.SlateGray,r);
                float x=Positions[i].Angle==90?r.Right:r.Left;
                g.DrawLine(pen,x,r.Top,x,r.Bottom);
            }
            var spec=Positions[i].Spec;
            string caption=$"{i+1} {spec.Kind}";
            if(g.MeasureString(font,caption).Width>r.Width-6)caption=(i+1).ToString();
            var label=g.MeasureString(font,caption);
            g.DrawText(font,Colors.DarkSlateGray,r.X+(r.Width-label.Width)/2,r.Y+(r.Height-label.Height)/2,caption);
        }
    }
}

public sealed class RunCommandSet : Rhino.Commands.Command
{
    public override string EnglishName=>"CabinetFlowRun";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>Start(doc,null);
    public static Result Start(RhinoDoc doc,CabinetSpec? first){
        using var dialog=new RunEditor(first);
        if(!dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow))return Result.Cancel;
        var result=RhinoGet.GetPoint("指定第一座櫃體左前角",false,out var pt);
        if(result!=Result.Success)return result;
        return DocumentModel.Guard(()=>Generate(doc,dialog.Positions,pt));
    }
    public static void Generate(RhinoDoc doc,List<RunPosition> positions,Point3d pt){
        double k=RhinoMath.UnitScale(UnitSystem.Millimeters,doc.ModelUnitSystem);
        var ids=positions.Select(p=>p.Spec.Id).ToHashSet();
        if(ids.Count!=positions.Count||doc.Objects.Any(o=>ids.Contains(o.Attributes.GetUserString("CabinetFlow.Id")??"")))
            throw new ArgumentException("櫃號重複");
        string runId=Guid.NewGuid().ToString("N");
        CornerCheck.Check(positions);
        try{
            int index=0;
            foreach(var p in positions){
                p.Spec.RunId=runId;
                p.Spec.RunIndex=index++;
                p.Spec.RunCount=positions.Count;
                var s=p.Spec;
                s.Angle=p.Angle;
                s.OriginX=pt.X+p.X*k;s.OriginY=pt.Y+p.Y*k;s.OriginZ=pt.Z;
                DocumentModel.GenerateFromEditor(doc,s);
            }
        }catch{
            foreach(var o in doc.Objects.Where(o=>new[]{"CabinetFlow.Id","CF.DoorMark","CabinetFlow.DrawingSource"}
                .Any(key=>ids.Contains(o.Attributes.GetUserString(key)??""))).ToArray())doc.Objects.Delete(o,true);
            throw;
        }
        doc.Views.Redraw();
    }
}
