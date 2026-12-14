using Rhino;
using Rhino.Commands;
using Eto.Forms;
namespace CabinetFlow;

public sealed class QuoteCommand:Rhino.Commands.Command
{
    public override string EnglishName=>"CabinetFlowQuote";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>Reports.Export(doc,true);
}
public sealed class CutCommand:Rhino.Commands.Command
{
    public override string EnglishName=>"CabinetFlowCut";
    protected override Result RunCommand(RhinoDoc doc,RunMode mode)=>Reports.Export(doc,false);
}
public static class Reports
{
    public static string[] Cuts(CabinetSpec s,double[] v){
        var cuts=Estimate.Nest(s,v[0],v[1],v[2]);
        double loss=1-cuts.Sum(c=>c.L*c.W)/(cuts.Max(c=>c.Sheet)*v[0]*v[1]);
        var rows=new List<string>{"板號,材質,零件,起點X,起點Y,沿原板長,沿原板寬,厚度,封邊mm,紋向"};
        rows.AddRange(cuts.Select(c=>FormattableString.Invariant($"{c.Sheet},{c.Material},{c.Name},{c.X:F3},{c.Y:F3},{c.L:F3},{c.W:F3},{c.T},{c.Edge:F2},{s.Grain}")));
        rows.Add(FormattableString.Invariant($"共{cuts.Max(c=>c.Sheet)}張,餘料含鋸路{loss:P2},,,,,,,{cuts.Sum(c=>c.Edge):F2},"));
        return rows.ToArray();
    }
    public static Result Export(RhinoDoc doc,bool quote)=>DocumentModel.Guard(()=>{
        var s=DocumentModel.Select(doc);if(s==null)return;
        DocumentModel.VerifySavedGeometry(doc,s);
        using var dlg=new Dialog<bool>{Title=quote?"單櫃估價 · NT$":"裁切排版 · mm",Padding=16};
        var layout=new DynamicLayout{Spacing=new Eto.Drawing.Size(12,10)};
        var unit=new DropDown{DataStore=new[]{"台尺（寬）","才（板材面積）","延尺（寬）"},SelectedIndex=0};
        if(quote)layout.AddRow(new Label{Text="櫃體計價"},unit);
        var fields=new List<NumericStepper>();
        var labels=quote?new[]{"櫃體單價","每扇門五金","每抽滑軌","每組吊衣桿","每櫃施工費"}:new[]{"原板長","原板寬","鋸路"};
        foreach(var name in labels){
            var value=new NumericStepper{MinValue=quote||fields.Count==2?0:1,MaxValue=10000000,DecimalPlaces=2,Value=quote?0:new[]{2440,1220,3}[fields.Count],Width=150};
            fields.Add(value);layout.AddRow(new Label{Text=name},value);
        }
        var ok=new Button{Text="另存 CSV"};ok.Click+=(_,_)=>dlg.Close(true);
        var cancel=new Button{Text="取消"};cancel.Click+=(_,_)=>dlg.Close(false);
        layout.AddSeparateRow(null,cancel,ok);dlg.Content=layout;
        if(!dlg.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow))return;
        var v=fields.Select(f=>f.Value).ToArray();
        var rows=quote?Estimate.Quote(s,v,unit.SelectedIndex):Cuts(s,v);
        var file=new SaveFileDialog{FileName=(quote?"Quote-":"Cuts-")+s.Id[..8]+".csv"};
        file.Filters.Add(new FileFilter("CSV",".csv"));
        if(file.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow)==DialogResult.Ok){
            System.IO.File.WriteAllLines(file.FileName,rows,new System.Text.UTF8Encoding(true));
            RhinoApp.WriteLine(rows.Last());
        }
    });
}
