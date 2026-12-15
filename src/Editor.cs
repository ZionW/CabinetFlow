using Eto.Forms;
using Eto.Drawing;
namespace CabinetFlow;

public sealed partial class Editor : Dialog<bool>
{
    readonly CabinetSpec spec;
    readonly UiLocale locale = new();
    static readonly string[] Materials = {"淺木紋","深木紋","白色","灰色"};
    static readonly string[] Doors = {"無","左開","右開","雙開"};
    readonly Dictionary<string, NumericStepper> numbers = new();
    readonly CheckBox plinth = new() { Text="生成踢腳板" }, counter=new(){Text="生成檯面"};
    readonly DropDown material=new(){DataStore=Materials};
    readonly DropDown cells=new();
    readonly DropDown doors=new(){DataStore=Doors};
    readonly CheckBox overlay=new(){Text="外蓋式門片／抽屜前板"}, rod=new(){Text="生成吊衣桿（簡化五金）"}, tray=new(){Text="生成格狀抽盤"}, gapAbove=new(){Text="指縫在抽屜上方"};
    readonly Dictionary<string,NumericStepper> accessory=new();
    readonly Label status=new(){Wrap=WrapMode.Word};
    static readonly string[] handles={"無","圓鈕","橫式拉把","直式拉把"};
    readonly DropDown handle=new(){DataStore=handles};
    readonly CheckBox socket=new(){Text="在本格背板放置插座面板（120 × 70 mm）"};
    int current=-1; bool loading;
    NumericStepper Number(Dictionary<string,NumericStepper> table,string key,double value,double min=0,double max=10000,int decimals=1)
    {
        var n=new NumericStepper{Value=value,MinValue=min,MaxValue=max,DecimalPlaces=decimals,Width=104};table[key]=n; return n;
    }
    public bool StartRun {get;private set;}
    public Editor(CabinetSpec s):this(s,false){}
    public Editor(CabinetSpec s,bool allowRun)
    {
        spec=s;Title="CabinetFlow｜系統櫃生成器 0.15";ClientSize=new Size(1100,660);Resizable=true;Padding=10;
        var basic=new DynamicLayout{Spacing=new Size(6,5),Padding=8};
        basic.AddRow(new Label{Text="所有尺寸以 mm 輸入；建立時自動換算 Rhino 文件單位。",Wrap=WrapMode.Word});
        foreach(var item in new[]{("寬度",s.Width),("高度（含底座）",s.Height),("深度",s.Depth),("離地高度",s.Elevation),("旋轉角度（°）",s.Angle)}) basic.AddRow(new Label{Text=item.Item1},Number(numbers,item.Item1,item.Item2,item.Item1.StartsWith("旋轉")?-360:0));
        var shell=new DynamicLayout{Spacing=new Size(6,5),Padding=8};
        foreach(var item in new[]{("板厚",s.Thickness),("背板厚",s.BackThickness),("底座高度",s.BaseHeight),("門縫",s.DoorGap),("櫃內前縮",s.FrontInset),("檯面厚",s.CounterThickness)}) shell.AddRow(new Label{Text=item.Item1},Number(numbers,item.Item1,item.Item2));
        var splitBack=new CheckBox{Text="背板寬逾 1220 mm 時依直隔板分片",Checked=s.SplitBack};
        splitBack.CheckedChanged+=(_,_)=>s.SplitBack=splitBack.Checked==true;
        shell.AddRow(splitBack);
        plinth.Checked=s.Plinth;counter.Checked=s.Counter;shell.AddRow(plinth);shell.AddRow(counter);
        shell.AddRow(new Label{Text="側板落地；頂底板夾於側板間。櫃體朝向局部 -Y。",Wrap=WrapMode.Word});
        var split=new DynamicLayout{Spacing=new Size(6,5),Padding=8};
        split.AddRow(new Label{Text="直向分格",Wrap=WrapMode.Word},Number(numbers,"分格數",s.Columns,1,20,0));
        split.AddRow(new Label{Text="每格可設定獨立配件。分格數改變後，新增格使用空格設定；縮減時移除超出範圍的格。可在右側預覽拖曳層板。",Wrap=WrapMode.Word});
        var acc=new DynamicLayout{Spacing=new Size(6,4),Padding=8};
        acc.AddRow(new Label{Text="作用櫃格（由左至右）"},cells);
        acc.AddRow(new Label{Text="層板數"},Number(accessory,"shelves",0,0,30,0));
        acc.AddRow(new Label{Text="格寬比例"},weight);acc.AddRow(new Label{Text="門片樣式"},style);acc.AddRow(new Label{Text="門片"},doors);acc.AddRow(overlay);
        acc.AddRow(new Label{Text="門片／抽屜把手"},handle);
        acc.AddRow(socket);
        acc.AddRow(new Label{Text="插座左側距本格內側"},Number(accessory,"socketX",100));
        acc.AddRow(new Label{Text="插座底邊距櫃底"},Number(accessory,"socketZ",300));
        acc.AddRow(new Label{Text="抽屜數（從底部向上）"},Number(accessory,"drawers",0,0,20,0));
        acc.AddRow(new Label{Text="每抽高度"},Number(accessory,"height",200,20));
        acc.AddRow(new Label{Text="抽屜指縫"},Number(accessory,"gap",20));acc.AddRow(gapAbove);acc.AddRow(rod);acc.AddRow(tray);
        acc.AddRow(new Label{Text="抽盤格數：橫 × 深"},Number(accessory,"cols",3,1,20,0),Number(accessory,"rows",3,1,20,0));
        acc.AddRow(new Label{Text="抽盤側板高度"},Number(accessory,"trayHeight",60,20));
        var mat=new DynamicLayout{Spacing=new Size(6,5),Padding=8};
        material.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{"淺木紋","深木紋","白色","灰色"},s.Material));
        mat.AddRow(new Label{Text="櫃體表面顏色"},material);mat.AddRow(new Label{Text="此版提供材質色與板件長邊方向資料，尚未產生木紋貼圖 UV。檯面與五金使用獨立顏色。",Wrap=WrapMode.Word});
        var check=new DynamicLayout{Spacing=new Size(6,5),Padding=8};
        var validate=new Button{Text="檢查尺寸與板件碰撞"};validate.Click+=(_,_)=>{try{Read();var parts=Planner.Build(spec);var hits=Planner.Collisions(parts);status.Text=$"板件／五金 {parts.Count} 件，板材面積 {parts.Where(p=>p.Role!="Hardware").Sum(p=>p.Area):F3} m²，實體相交 {hits.Count} 對。\n"+string.Join("\n",hits.Take(6).Select(h=>$"{h.A.Name} ↔ {h.B.Name}"));}catch(Exception ex){status.Text=ex.Message;}};
        check.AddRow(validate);check.AddRow(status);check.AddRow(new Label{Text="平立面 CabinetFlowSheet ／ 全案統計 CabinetFlowSchedule。估價 CabinetFlowQuote ／ 裁切 CabinetFlowCut ／ 拆單 CabinetFlowBOM；門片開合及抽屜拉出請執行 CabinetFlowMotion。",Wrap=WrapMode.Word});
        grain.SelectedIndex=Array.IndexOf(grains,s.Grain);
        mat.AddRow(new Label{Text="原板長向對應"},grain);
        var kindNames=Templates.Names.Concat(Kitchen.Types.Skip(1)).ToArray();
        int selected=Array.IndexOf(kindNames,s.Kitchen=="一般"?s.Kind:s.Kitchen);
        var choice=new DropDown{DataStore=kindNames,SelectedIndex=selected};
        basic.AddRow(new Label{Text="櫃體類型"},choice);
        basic.AddRow(new Label{Text="更換類型會立即載入該類型的尺寸和配件。",Wrap=WrapMode.Word});
        choice.SelectedIndexChanged+=(_,_)=>{
            int index=choice.SelectedIndex;
            if(index<0||locale.Updating)return;
            var t=index<Templates.Names.Length?Templates.Create(index):Kitchen.Make(index-Templates.Names.Length+1);
            applyingTemplate=true;
            s.Kitchen=t.Kitchen;splitBack.Checked=t.SplitBack;
            s.Kind=t.Kind;
            numbers["寬度"].Value=t.Width;numbers["高度（含底座）"].Value=t.Height;
            numbers["深度"].Value=t.Depth;numbers["離地高度"].Value=t.Elevation;
            numbers["底座高度"].Value=t.BaseHeight;counter.Checked=t.Counter;plinth.Checked=t.Plinth;
            current=-1;s.Cells=t.Cells;numbers["分格數"].Value=t.Columns;RefreshCells();
            applyingTemplate=false;
            refreshPreview?.Invoke();
            status.Text="";
        };
        basic.AddRow(new Label{Text="設備預留依範本建立，請核對原廠圖。冰箱、洗碗機預留區不生成配件。",Wrap=WrapMode.Word});
        basic.AddRow(null);shell.AddRow(null);split.AddRow(null);acc.AddRow(null);mat.AddRow(null);check.AddRow(null);
        var tabs=new TabControl{Pages={new TabPage{Text="1 尺寸",Content=new Scrollable{Content=basic}},new TabPage{Text="2 櫃體",Content=new Scrollable{Content=shell}},new TabPage{Text="3 配件",Content=new Scrollable{Content=acc}},new TabPage{Text="4 分格",Content=split},new TabPage{Text="5 材質",Content=mat},new TabPage{Text="6 檢查",Content=check}}};
        var preview=Preview(tabs);
        var ok=new Button{Text="確認／生成"};ok.Click+=(_,_)=>{try{Read();Planner.Build(spec);Close(true);}catch(Exception ex){MessageBox.Show(this,ex.Message,UiLocale.Text("參數檢查"));}};
        var cancel=new Button{Text="取消"};cancel.Click+=(_,_)=>Close(false);DefaultButton=ok;AbortButton=cancel;
        var layout=new DynamicLayout{Spacing=new Size(6,7)};layout.Add(new Splitter{Orientation=Orientation.Horizontal,Position=440,Panel1=tabs,Panel2=preview},true,true);var run=new Button{Text="並排／L 型配置",Visible=allowRun};
        run.Click+=(_,_)=>{
            try{Read();Planner.Build(spec);StartRun=true;Close(true);}
            catch(Exception ex){MessageBox.Show(this,ex.Message);}
        };
        layout.AddSeparateRow(run,null,cancel,ok);
        locale.Track(layout);
        var outer = new DynamicLayout { Spacing = new Size(6, 5) };
        outer.AddRow(locale.Toolbar(this, "系統櫃生成器", RefreshCells));
        outer.Add(layout, true, true);
        Content = outer;
        cells.SelectedIndexChanged+=(_,_)=>{if(!loading&&!locale.Updating&&cells.SelectedIndex>=0){SaveCell();current=cells.SelectedIndex;loading=true;LoadCell();loading=false;refreshPreview?.Invoke();}};
        numbers["分格數"].ValueChanged+=(_,_)=>RefreshCells();RefreshCells();
        refreshPreview?.Invoke();
    }
    void RefreshCells()
    {
        SaveCell();loading=true;int count=(int)numbers["分格數"].Value;cells.DataStore=Enumerable.Range(1,count).Select(i=>string.Format(UiLocale.Text("第 {0} 格"),i)).ToArray();current=Math.Clamp(current,0,count-1);cells.SelectedIndex=current;LoadCell();loading=false;refreshPreview?.Invoke();
    }
    void SaveCell()
    {
        if(current<0||loading)return;var c=spec.Cell(current);
        c.Handle=handles[Math.Max(0,handle.SelectedIndex)];c.Socket=socket.Checked==true;c.SocketX=accessory["socketX"].Value;c.SocketZ=accessory["socketZ"].Value;c.Weight=weight.Value;c.Style=styles[Math.Max(0,style.SelectedIndex)];
        if(c.Shelves!=(int)accessory["shelves"].Value)c.Levels.Clear();
        c.Shelves=(int)accessory["shelves"].Value;c.Doors=Doors[Math.Max(0,doors.SelectedIndex)];c.Overlay=overlay.Checked==true;c.Drawers=(int)accessory["drawers"].Value;c.DrawerHeight=accessory["height"].Value;c.DrawerGap=accessory["gap"].Value;c.GapAbove=gapAbove.Checked==true;c.Rod=rod.Checked==true;c.Tray=tray.Checked==true;c.TrayColumns=(int)accessory["cols"].Value;c.TrayRows=(int)accessory["rows"].Value;c.TrayHeight=accessory["trayHeight"].Value;
    }
    void LoadCell()
    {
        var c=spec.Cell(current);handle.SelectedIndex=Math.Max(0,Array.IndexOf(handles,c.Handle));socket.Checked=c.Socket;accessory["socketX"].Value=c.SocketX;accessory["socketZ"].Value=c.SocketZ;weight.Value=c.Weight;style.SelectedIndex=Array.IndexOf(styles,c.Style);accessory["shelves"].Value=c.Shelves;doors.SelectedIndex=Array.IndexOf(new[]{"無","左開","右開","雙開"},c.Doors);overlay.Checked=c.Overlay;accessory["drawers"].Value=c.Drawers;accessory["height"].Value=c.DrawerHeight;accessory["gap"].Value=c.DrawerGap;gapAbove.Checked=c.GapAbove;rod.Checked=c.Rod;tray.Checked=c.Tray;accessory["cols"].Value=c.TrayColumns;accessory["rows"].Value=c.TrayRows;accessory["trayHeight"].Value=c.TrayHeight;
    }
    void Read()
    {
        SaveCell();spec.Grain=grains[Math.Max(0,grain.SelectedIndex)];spec.Width=numbers["寬度"].Value;spec.Height=numbers["高度（含底座）"].Value;spec.Depth=numbers["深度"].Value;spec.Elevation=numbers["離地高度"].Value;spec.Angle=numbers["旋轉角度（°）"].Value;spec.Thickness=numbers["板厚"].Value;spec.BackThickness=numbers["背板厚"].Value;spec.BaseHeight=numbers["底座高度"].Value;spec.DoorGap=numbers["門縫"].Value;spec.FrontInset=numbers["櫃內前縮"].Value;spec.CounterThickness=numbers["檯面厚"].Value;spec.Columns=(int)numbers["分格數"].Value;spec.Plinth=plinth.Checked==true;spec.Counter=counter.Checked==true;spec.Material=Materials[Math.Max(0,material.SelectedIndex)];
        foreach(int k in spec.Cells.Keys.Where(k=>k>=spec.Columns).ToArray())spec.Cells.Remove(k);
    }
}
