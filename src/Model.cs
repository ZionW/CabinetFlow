namespace CabinetFlow;

public sealed class CellOptions
{
    public string Handle {get;set;}="無";
    public bool Socket {get;set;}
    public double SocketX {get;set;}=100;
    public double SocketZ {get;set;}=300;
    public double Weight {get;set;}=1;
    public Dictionary<int,double> Levels {get;set;}=new();
    public string Style {get;set;}="平板";
    public int Shelves { get; set; }
    public string Doors { get; set; } = "無";
    public bool Overlay { get; set; } = true;
    public int Drawers { get; set; }
    public double DrawerHeight { get; set; } = 200;
    public double DrawerGap { get; set; } = 20;
    public bool GapAbove { get; set; } = true;
    public bool Rod { get; set; }
    public bool Tray { get; set; }
    public int TrayColumns { get; set; } = 3;
    public int TrayRows { get; set; } = 3;
    public double TrayHeight { get; set; } = 60;
}
public sealed class CabinetSpec
{
    public bool ShowDoorSwing {get;set;}=true;
    public bool SplitBack {get;set;}
    public string Kitchen {get;set;}="一般";
    public string Grain {get;set;}="長邊";
    public double[] Widths(){
        var weights=Enumerable.Range(0,Columns).Select(i=>Cell(i).Weight).ToArray();
        if(weights.Any(v=>!double.IsFinite(v)||v<=0))throw new ArgumentException("格寬比例必須大於零");
        return weights.Select(v=>(Width-(Columns+1)*Thickness)*v/weights.Sum()).ToArray();
    }
    public string RunId {get;set;}="";
    public int RunIndex {get;set;}
    public int RunCount {get;set;}
    public int BendAfter {get;set;}
    public int Turn {get;set;}
    public double Gap {get;set;}
    public double CornerAllowance {get;set;}=65;
    public int SheetScale {get;set;}=20;
    public string Kind {get;set;} = "自訂";
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public double Width { get; set; } = 900;
    public double Height { get; set; } = 2400;
    public double Depth { get; set; } = 600;
    public double Thickness { get; set; } = 18;
    public double BackThickness { get; set; } = 8;
    public double BaseHeight { get; set; } = 100;
    public double Elevation { get; set; }
    public bool Plinth { get; set; } = true;
    public bool Counter { get; set; }
    public double CounterThickness { get; set; } = 30;
    public double DoorGap { get; set; } = 3;
    public double FrontInset { get; set; } = 20;
    public int Columns { get; set; } = 1;
    public string Material { get; set; } = "淺木紋";
    public double OriginX { get; set; }
    public double OriginY { get; set; }
    public double OriginZ { get; set; }
    public double Angle { get; set; }
    public Dictionary<int, CellOptions> Cells { get; set; } = new();
    public CellOptions Cell(int column)
    {
        if (!Cells.TryGetValue(column, out var cell)) Cells[column] = cell = new CellOptions();
        return cell;
    }
}
public record Part(string Name, string Role, int Cell, double X, double Y, double Z,
    double Dx, double Dy, double Dz, string Grain = "長邊")
{
    public double[] SortedDimensions => new[] { Dx, Dy, Dz }.OrderByDescending(x => x).ToArray();
    public double Area => SortedDimensions[0] * SortedDimensions[1] / 1e6;
    public double Volume => Dx * Dy * Dz / 1e9;
}
public static class Planner
{
    public static List<Part> Build(CabinetSpec s)
    {
        var values = new[] { s.Width, s.Height, s.Depth, s.Thickness, s.BackThickness, s.BaseHeight, s.Elevation, s.DoorGap, s.CounterThickness, s.FrontInset, s.Angle, s.OriginX, s.OriginY, s.OriginZ };
        if (values.Any(x => !double.IsFinite(x))) throw new ArgumentException("尺寸必須是有限數值。");
        if (s.Thickness < 1 || s.BackThickness < 1 || s.BaseHeight < 0 || s.Elevation < 0 || s.DoorGap < 0 || s.FrontInset < 0 || s.CounterThickness < 1 || s.Columns < 1 || s.Columns > 20) throw new ArgumentException("板厚、底座、門縫或分格數不合理。");
        double t = s.Thickness, b = s.BackThickness, bottom = s.BaseHeight, iw = (s.Width - (s.Columns + 1) * t) / s.Columns;
        double iz = bottom + t, ih = s.Height - bottom - 2 * t, depth = s.Depth - b - s.FrontInset;
        if (iw < 100 || ih < 100 || depth < 100) throw new ArgumentException("櫃內淨寬、淨高、淨深至少需 100 mm。");
        var widths=s.Widths();
        var p = new List<Part>();
        void Add(string name, string role, int c, double x, double y, double z, double dx, double dy, double dz)
        {
            if (new[] { dx, dy, dz }.Any(v => !double.IsFinite(v) || v <= 0)) throw new ArgumentException(name + " 無有效尺寸，請調整配件參數。");
            p.Add(new Part(name, role, c, x, y, z + s.Elevation, dx, dy, dz,s.Grain));
        }
        void AddHandle(string name,string kind,int cell,double center,double face,double z,double width,double height){
            double size=kind=="橫式拉把"?128:kind=="圓鈕"?28:16;
            double tall=kind=="直式拉把"?128:kind=="圓鈕"?28:16;
            if(size>width-10||tall>height-10)throw new ArgumentException("把手尺寸超過門片或抽屜前板");
            Add(name+"把手","Hardware",cell,center-size/2,face-24,z-tall/2,size,24,tall);
        }
        Add("左側板", "Carcass", -1, 0, 0, 0, t, s.Depth, s.Height);
        Add("右側板", "Carcass", -1, s.Width-t, 0, 0, t, s.Depth, s.Height);
        Add("頂板", "Carcass", -1, t, 0, s.Height-t, s.Width-2*t, s.Depth, t);
        Add("底板", "Carcass", -1, t, 0, bottom, s.Width-2*t, s.Depth, t);
        if(s.SplitBack&&s.Width-2*t>1220&&s.Columns>1){
            double cursor=t;
            for(int j=0;j<s.Columns;j++){
                double end=j==s.Columns-1?s.Width-t:cursor+widths[j]+(j==0?t/2:t);
                Add("背板","Back",-1,cursor,s.Depth-b,bottom+t,end-cursor,b,ih);
                cursor=end;
            }
        }else Add("背板", "Back", -1, t, s.Depth-b, bottom+t, s.Width-2*t, b, ih);
        if (s.Plinth && bottom > 0) Add("踢腳板", "Plinth", -1, t, 50, 0, s.Width-2*t, t, bottom);
        if (s.Counter) Add("檯面", "Counter", -1, 0, -20, s.Height, s.Width, s.Depth+20, s.CounterThickness);
        for (int c = 0; c < s.Columns; c++)
        {
            var o = s.Cell(c);
            if (o.Shelves < 0 || o.Shelves > 30 || o.Drawers < 0 || o.Drawers > 20 || !new[] { o.DrawerHeight, o.DrawerGap, o.TrayHeight }.All(double.IsFinite) || o.DrawerGap < 0 || o.DrawerHeight < 20 || o.TrayHeight < 20 || o.TrayColumns < 1 || o.TrayColumns > 20 || o.TrayRows < 1 || o.TrayRows > 20) throw new ArgumentException($"第 {c+1} 格配件數量或尺寸不合理。");
            if (!new[] { "無", "左開", "右開", "雙開" }.Contains(o.Doors)) throw new ArgumentException("門片型式不支援。");
            if (o.Drawers > 0 && o.Doors != "無") throw new ArgumentException($"第 {c+1} 格請選門片或抽屜，避免正面互相重疊。");
            if (o.Tray && o.Drawers > 0) throw new ArgumentException("格狀抽盤與抽屜請放在不同格。");
            iw=widths[c];
            if(iw<100)throw new ArgumentException("每格淨寬至少 100 mm");
            double x=t+c*t+widths.Take(c).Sum();
            if (c > 0) Add("直隔板", "Partition", c, x-t, 0, iz, t, s.Depth-b, ih);
            double stack = o.Drawers * o.DrawerHeight;
            if (o.Drawers > 0 && (stack > ih || o.DrawerHeight <= o.DrawerGap + 3*t || depth < 150)) throw new ArgumentException($"第 {c+1} 格抽屜高度或淨深不足。");
            double freeBottom = iz + stack, freeHeight = ih-stack;
            if (o.Drawers > 0 && (o.Shelves > 0 || o.Rod)) { Add("抽屜上蓋板", "Shelf", c, x, s.FrontInset, freeBottom, iw, depth, t); freeBottom += t; freeHeight -= t; }
            if (o.Shelves > 0 && freeHeight < (o.Shelves+1)*30+o.Shelves*t) throw new ArgumentException("層板間距不足。");
            for (int i = 1; i <= o.Shelves; i++)
            {
                double z=o.Levels.GetValueOrDefault(i,freeBottom+i*(freeHeight+t)/(o.Shelves+1)-t);
                double prior=i==1?freeBottom:p.Last().Z-s.Elevation+t;
                if(!double.IsFinite(z)||z<prior+30-1e-6||z+t>freeBottom+freeHeight-30+1e-6)throw new ArgumentException("層板需依序排列，淨距至少 30 mm");
                Add("層板","Shelf",c,x,s.FrontInset,z,iw,depth,t);
            }
            double fx = o.Overlay ? x-t/2+s.DoorGap/2 : x+s.DoorGap;
            double fw = o.Overlay ? iw+t-s.DoorGap : iw-2*s.DoorGap;
            double fy = o.Overlay ? -t : 0;
            double fz = o.Overlay ? iz-t/2+s.DoorGap/2 : iz+s.DoorGap;
            double fh = o.Overlay ? ih+t-s.DoorGap : ih-2*s.DoorGap;
            if (o.Doors != "無")
            {
                bool slide=o.Style=="推拉";
                if(slide&&!o.Overlay)throw new ArgumentException("推拉門請使用外蓋");
                int n=slide||o.Doors=="雙開"?2:1;
                double dw=slide?(fw+20)/2:(fw-(n-1)*s.DoorGap)/n;
                for(int j=0;j<n;j++){
                    double u=fx+j*(dw+(slide?-20:s.DoorGap)),v=fy-(slide?j*(t+4):0);
                    string side=n==2?(j==0?"左":"右"):o.Doors;
                    string name=side+(o.Style=="平板"?"":o.Style)+"門片";
                    if(o.Style is "框玻璃" or "格柵"){
                        const double f=45;
                        if(dw<120||fh<120)throw new ArgumentException("門框尺寸不足");
                        Add(name,"Door",c,u,v,fz,f,t,fh);
                        Add(side+"框右","Frame",c,u+dw-f,v,fz,f,t,fh);
                        foreach(double z in new[]{fz,fz+fh-f})Add(side+"框橫","Frame",c,u+f,v,z,dw-2*f,t,f);
                        if(o.Style=="框玻璃")Add(side+"玻璃","Glass",c,u+f,v+t/2-2.5,fz+f,dw-2*f,5,fh-2*f);
                        else{
                            int count=Math.Max(1,(int)((dw-2*f)/38));
                            double pitch=(dw-2*f)/count;
                            for(int l=0;l<count;l++)Add(side+"格柵條","Frame",c,u+f+(l+.5)*pitch-10,v,fz+f,20,t,fh-2*f);
                        }
                    }else Add(name,"Door",c,u,v,fz,dw,t,fh);
                    if(o.Handle!="無"&&o.Style!="無把手"){
                        double center=o.Style is "推拉" or "上掀"?u+dw/2:side.StartsWith("右")?u+50:u+dw-50;
                        AddHandle(side+"門片",o.Handle,c,center,v,fz+fh/2,dw,fh);
                    }
                    if(o.Style=="無把手")Add(side+"按壓器","Hardware",c,u+dw/2-10,v+t,fz+70,20,Math.Min(12,s.FrontInset),20);
                }
            }
            for (int i = 0; i < o.Drawers; i++)
            {
                double z = iz + i*o.DrawerHeight;
                double faceZ = o.GapAbove ? z : z+o.DrawerGap;
                // Only internal drawer interfaces reserve a finger gap; outer ends retain the normal door gap.
                double fingerGap = (o.GapAbove ? i < o.Drawers-1 : i > 0) ? o.DrawerGap : 0;
                if (fingerGap == 0) faceZ = z;
                Add("抽屜前板", "DrawerFront", c, fx, fy, faceZ+s.DoorGap/2, fw, t, o.DrawerHeight-fingerGap-s.DoorGap);
                if(o.Handle!="無")AddHandle("抽屜",o.Handle,c,fx+fw/2,fy,faceZ+s.DoorGap/2+(o.DrawerHeight-fingerGap-s.DoorGap)/2,fw,o.DrawerHeight-fingerGap-s.DoorGap);
                double bx = x+12, bw = iw-24, by = s.FrontInset+t, bd = depth-t-15, bz = z+15, bh = o.DrawerHeight-o.DrawerGap-25;
                Add("抽屜底板", "Drawer", c, bx, by, bz, bw, bd, t);
                Add("抽屜左側", "Drawer", c, bx, by, bz+t, t, bd, bh-t);
                Add("抽屜右側", "Drawer", c, bx+bw-t, by, bz+t, t, bd, bh-t);
                Add("抽屜內前板", "Drawer", c, bx+t, by, bz+t, bw-2*t, t, bh-t);
                Add("抽屜後板", "Drawer", c, bx+t, by+bd-t, bz+t, bw-2*t, t, bh-t);
            }
            if (o.Rod)
            {
                if (o.Shelves > 0 || freeHeight < 150) throw new ArgumentException("吊衣桿需至少 150 mm 淨高，且同格不可同時放等距層板。");
                Add("吊衣桿（簡化30×15）", "Hardware", c, x+5, s.Depth/2-7.5, s.Height-t-75, iw-10, 15, 30);
                Add("左吊桿座（簡化）", "Hardware", c, x, s.Depth/2-20, s.Height-t-90, 5, 40, 50);
                Add("右吊桿座（簡化）", "Hardware", c, x+iw-5, s.Depth/2-20, s.Height-t-90, 5, 40, 50);
            }
            if (o.Tray)
            {
                if (o.Shelves > 0 || o.Rod) throw new ArgumentException("格狀抽盤請使用獨立空格。");
                double tx=x+12, tw=iw-24, ty=s.FrontInset+t, td=depth-t-15, tz=iz+15, ht=o.TrayHeight;
                double clearW=tw-2*t, clearD=td-2*t;
                if (ht+t > ih || clearW <= (o.TrayColumns-1)*t+o.TrayColumns*20 || clearD <= (o.TrayRows-1)*t+o.TrayRows*20) throw new ArgumentException("格狀抽盤的格數或高度超過可用空間。");
                Add("抽盤底板", "Tray", c, tx, ty, tz, tw, td, t);
                Add("抽盤左側", "Tray", c, tx, ty, tz+t, t, td, ht);
                Add("抽盤右側", "Tray", c, tx+tw-t, ty, tz+t, t, td, ht);
                Add("抽盤前板", "DrawerFront", c, tx+t, ty, tz+t, clearW, t, ht);
                Add("抽盤後板", "Tray", c, tx+t, ty+td-t, tz+t, clearW, t, ht);
                double cw=(clearW-(o.TrayColumns-1)*t)/o.TrayColumns, cd=(clearD-(o.TrayRows-1)*t)/o.TrayRows;
                for(int col=1;col<o.TrayColumns;col++) Add("抽盤縱隔", "Tray", c, tx+t+col*cw+(col-1)*t, ty+t, tz+t, t, clearD, ht);
                // Cross dividers are segmented at longitudinal dividers, so solids never overlap.
                for(int row=1;row<o.TrayRows;row++) for(int col=0;col<o.TrayColumns;col++) Add("抽盤橫隔", "Tray", c, tx+t+col*(cw+t), ty+t+row*cd+(row-1)*t, tz+t, cw, t, ht);
            }
        }
        if(s.Kitchen is not ("冰箱" or "洗碗機")){
            double start=t;
            for(int c=0;c<s.Columns;c++){
                var cell=s.Cell(c);
                if(cell.Socket){
                    double x=cell.SocketX,z=cell.SocketZ;
                    if(!double.IsFinite(x)||!double.IsFinite(z)||x<0||x+120>widths[c]||z<iz||z+70>s.Height-t)
                        throw new ArgumentException($"第 {c+1} 格插座超出淨空，請調整位置");
                    Add("插座面板","Hardware",c,start+x,s.Depth-b-8,z,120,8,70);
                    var socket=p.Last();
                    if(p.Take(p.Count-1).Any(q=>Math.Min(q.X+q.Dx,socket.X+socket.Dx)-Math.Max(q.X,socket.X)>.01&&
                        Math.Min(q.Y+q.Dy,socket.Y+socket.Dy)-Math.Max(q.Y,socket.Y)>.01&&
                        Math.Min(q.Z+q.Dz,socket.Z+socket.Dz)-Math.Max(q.Z,socket.Z)>.01))
                        throw new ArgumentException($"第 {c+1} 格插座與板件重疊，請調整位置");
                }
                start+=widths[c]+t;
            }
        }
        if(s.Kitchen is "水槽" or "爐具"){
            if(!s.Counter||s.Width<680||s.Depth<510||s.Columns!=1)throw new ArgumentException("水槽或爐具需單格含檯面，至少寬 680 深 510");
            double w=s.Kitchen=="水槽"?560:600,d=s.Kitchen=="水槽"?420:400;
            double margin=(s.Width-w)/2,front=(s.Depth-d)/2;
            foreach(var panel in p.Where(q=>q.Name is "檯面" or "頂板").ToArray()){
                p.Remove(panel);
                void Strip(double a,double b0,double l,double r)=>Add(panel.Name,panel.Role,-1,a,b0,panel.Z-s.Elevation,l,r,panel.Dz);
                Strip(panel.X,panel.Y,margin-panel.X,panel.Dy);
                Strip(margin+w,panel.Y,margin-panel.X,panel.Dy);
                Strip(margin,panel.Y,w,front-panel.Y);
                Strip(margin,front+d,w,front);
            }
            double recess=s.Kitchen=="水槽"?220:90;
            if(p.Any(q=>q.Role is "Shelf" or "Drawer" && q.Z+q.Dz>s.Elevation+s.Height-recess))throw new ArgumentException("設備下方淨空不足");
        }
        if(s.Kitchen is "冰箱" or "洗碗機"){
            bool fridge=s.Kitchen=="冰箱";
            if(s.Width-2*t<(fridge?800:600)||s.Height-(fridge?t:0)<(fridge?1850:820)||s.Depth<(fridge?650:560))
                throw new ArgumentException("設備淨空不足，請套用設備預設尺寸");
            p.RemoveAll(q=>!(q.Name is "左側板" or "右側板" or "檯面"||fridge&&q.Name=="頂板"));
        }
        if(s.Kitchen=="轉角盲櫃"){
            if(s.Columns!=2||widths[0]<s.Depth||s.Cell(0).Doors!="無"||s.Cell(0).Drawers>0)throw new ArgumentException("盲櫃需兩格，第一格無門抽且寬度至少等於櫃深");
            Add("轉角封板","Blind",0,t/2,-t,bottom,widths[0]+t-s.DoorGap,t,s.Height-bottom);
        }
        if(s.RunId.Length>0&&s.RunIndex==s.BendAfter-1&&s.Turn!=0){
            double extension=s.Turn<0?s.CornerAllowance+s.Gap:s.Gap;
            if(extension>0){
                Add("轉角正封板","Filler",-1,s.Width,0,bottom,extension,t,s.Height-bottom);
                if(s.Turn<0)Add("轉角側封板","Filler",-1,s.Width+extension,-extension,bottom,t,extension+t,s.Height-bottom);
            }
        }
        return p;
    }
    public static List<(Part A, Part B)> Collisions(List<Part> parts, double tolerance=0.01)
    {
        var result=new List<(Part,Part)>();
        for(int i=0;i<parts.Count;i++) for(int j=i+1;j<parts.Count;j++)
        {
            var a=parts[i];var b=parts[j];
            if(Math.Min(a.X+a.Dx,b.X+b.Dx)-Math.Max(a.X,b.X)>tolerance && Math.Min(a.Y+a.Dy,b.Y+b.Dy)-Math.Max(a.Y,b.Y)>tolerance && Math.Min(a.Z+a.Dz,b.Z+b.Dz)-Math.Max(a.Z,b.Z)>tolerance) result.Add((a,b));
        }
        return result;
    }
}

public static class Templates
{
    public static readonly string[] Names={"衣櫃","書櫃","餐邊櫥櫃","廚房地櫃","廚房吊櫃","鞋櫃"};
    public static CabinetSpec Create(int i)
    {
        var (w,h,d,n)=i switch {
            0=>(1800,2400,600,3),1=>(1200,2100,320,2),
            2=>(1500,900,450,3),3=>(800,820,560,1),
            4=>(800,700,330,1),5=>(1200,1100,350,3),
            _=>throw new ArgumentOutOfRangeException(nameof(i))};
        var s=new CabinetSpec{SplitBack=true,Kind=Names[i],Width=w,Height=h,Depth=d,Columns=n,
            Counter=i==3,Plinth=i!=4,BaseHeight=i==4?0:100,Elevation=i==4?1500:0};
        for(int j=0;j<n;j++)
        {
            var c=s.Cell(j);
            c.Doors=i switch {1=>"無",3 or 4=>"雙開",_=>j%2==0?"左開":"右開"};
            c.Shelves=i switch {0=>j==2?4:0,1=>5,2 or 4=>2,3=>1,_=>5};
            c.Rod=i==0&&j<2;
            if(i==2&&j==1){c.Doors="無";c.Shelves=0;c.Drawers=3;c.DrawerHeight=250;}
        }
        return s;
    }
}

public static class Kitchen
{
    public static string[] Types={"一般","水槽","爐具","洗碗機","冰箱","轉角盲櫃"};
    public static CabinetSpec Make(int i){
        var s=Templates.Create(3);s.Kitchen=Types[i];s.Kind=i==5?Types[i]:Types[i]+"櫃";
        if(i==3||i==4){
            s.Cells.Clear();s.Width=i==3?646:936;s.Depth=i==3?600:720;
            s.Height=i==3?830:2050;s.Counter=i==3;s.BaseHeight=0;s.Plinth=false;
        }
        if(i==5){s.Width=1300;s.Columns=2;s.Cell(0).Doors="無";s.Cell(1).Doors="右開";s.Cell(1).Shelves=1;}
        return s;
    }
}
public record Cut(int Sheet,string Material,string Name,double X,double Y,double L,double W,double T,double Edge);
public static class Estimate
{
    public static List<Cut> Nest(CabinetSpec s,double length,double width,double kerf){
        var result=new List<Cut>();
        int sheet=0;
        foreach(var group in Planner.Build(s).Where(p=>p.Role is not ("Hardware" or "Glass" or "Counter"))
          .GroupBy(p=>p.SortedDimensions[2])){
            var bins=new List<(int id,double x,double y,double height)>();
            foreach(var p in group.OrderByDescending(p=>p.SortedDimensions[1]).ThenByDescending(p=>p.Area)){
                var dims=p.SortedDimensions;double l=dims[0],w=dims[1];
                if(s.Grain=="短邊"||s.Grain=="無方向"&&l>length&&l<=width&&w<=length)(l,w)=(w,l);
                if(l>length||w>width)throw new ArgumentException(p.Name+" 超過原板尺寸，請調整紋向或原板");
                int j=0;
                for(;j<bins.Count;j++){
                    var b=bins[j];
                    if(b.x+l<=length&&b.y+Math.Max(b.height,w)<=width)break;
                    if(s.Grain=="無方向"&&b.x+w<=length&&b.y+Math.Max(b.height,l)<=width){(l,w)=(w,l);break;}
                    if(b.y+b.height+kerf+w<=width){bins[j]=(b.id,0,b.y+b.height+kerf,0);break;}
                }
                if(j==bins.Count)bins.Add((++sheet,0,0,0));
                var r=bins[j];
                double edge=p.Role is "Door" or "DrawerFront" or "Frame" or "Blind"?2*(l+w):
                    p.Role is "Back" or "Drawer" or "Tray"?0:p.Role=="Partition"||p.Name.EndsWith("側板")?p.Dz:p.Dx;
                result.Add(new Cut(r.id,s.Material,p.Name,r.x,r.y,l,w,group.Key,edge));
                bins[j]=(r.id,r.x+l+kerf,r.y,Math.Max(r.height,w));
            }
        }
        return result;
    }
    public static string[] Quote(CabinetSpec s,double[] prices,int unit){
        var parts=Planner.Build(s);
        double feet=s.Width/303.03,area=parts.Where(p=>p.Role is not ("Counter" or "Hardware" or "Glass")).Sum(p=>p.Area);
        double[] qty={unit==0?feet:unit==1?area/.0918271809:feet,
            parts.Count(p=>p.Role=="Door"),parts.Count(p=>p.Name=="抽屜前板"),parts.Count(p=>p.Name.StartsWith("吊衣桿")),1};
        string[] names={"櫃體"+new[]{"台尺","才","延尺"}[unit],"門五金組","抽屜滑軌組","吊桿組","施工費"};
        var rows=new List<string>{"項目,數量,單價NTD,小計NTD"};
        double total=0;
        for(int i=0;i<qty.Length;i++){
            double cost=Math.Round(qty[i]*prices[i],2);total+=cost;
            rows.Add(FormattableString.Invariant($"{names[i]},{qty[i]:F4},{prices[i]},{cost:F2}"));
        }
        rows.Add(FormattableString.Invariant($"未稅合計,,,{total:F2}"));
        return rows.ToArray();
    }
}

public record RunPosition(CabinetSpec Spec,double X,double Y,int Angle);

public static class CabinetRun
{
    public static List<RunPosition> Arrange(IReadOnlyList<CabinetSpec> units,int after,int turn,double gap,double allowance=65)
    {
        if(units.Count==0||!double.IsFinite(gap)||gap<0||turn is not (0 or 90 or -90))
            throw new ArgumentException("請檢查櫃體數量、轉角與間距");
        if(turn!=0&&(after<1||after>=units.Count))
            throw new ArgumentException("轉角後至少需要一座櫃體");
        if(!double.IsFinite(allowance)||allowance<0)throw new ArgumentException("轉角收口寬度無效");
        foreach(var unit in units)Planner.Build(unit);
        var result=new List<RunPosition>();
        double x=0,y=0;
        int angle=0;
        for(int i=0;i<units.Count;i++){
            if(i==after&&turn!=0){
                angle=turn;
                if(turn>0)x+=units.Skip(i).Max(s=>s.Depth);
                else{
                    x+=allowance;
                    y=-allowance-gap;
                }
            }
            result.Add(new RunPosition(units[i],x,y,angle));
            if(angle==0)x+=units[i].Width+gap;
            else y+=Math.Sign(angle)*(units[i].Width+gap);
        }
        foreach(var item in result){
            item.Spec.BendAfter=after;
            item.Spec.Turn=turn;
            item.Spec.Gap=gap;
            item.Spec.CornerAllowance=allowance;
        }
        return result;
    }
}

public static class CornerCheck
{
    // Project each front onto the two axes at the inside corner.
    record Envelope(double X0,double X1,double Y0,double Y1,double Z0,double Z1,string Name,bool Moving);
    static IEnumerable<Envelope> Fronts(RunPosition p,bool second)
    {
        var parts=Planner.Build(p.Spec);
        foreach(var part in parts){
            if(part.Role is "Frame" or "Glass" or "Filler")continue;
            double width=part.Role=="Door"?DoorDrawing.Width(part,parts):part.Dx;
            double travel=part.Role switch{
                "Door" when p.Spec.Cell(part.Cell).Style is not ("推拉" or "上掀")=>width,
                "DrawerFront"=>p.Spec.Depth*.7,
                _=>0
            };
            double x=part.X,y=part.Y-travel;
            double u=x+width,v=part.Y+part.Dy;
            if(travel>0)yield return second
                ?new Envelope(p.X+part.Y,p.X+v,p.Y-u,p.Y-x,part.Z,part.Z+part.Dz,part.Name,false)
                :new Envelope(p.X+x,p.X+u,p.Y+part.Y,p.Y+v,part.Z,part.Z+part.Dz,part.Name,false);
            yield return second
                ?new Envelope(p.X+y,p.X+v,p.Y-u,p.Y-x,part.Z,part.Z+part.Dz,part.Name,travel>0)
                :new Envelope(p.X+x,p.X+u,p.Y+y,p.Y+v,part.Z,part.Z+part.Dz,part.Name,travel>0);
        }
    }

    public static string Check(List<RunPosition> positions)
    {
        int bend=positions.FindIndex(p=>p.Angle==-90);
        if(bend<1)return "";
        var first=positions.Take(bend).SelectMany(p=>Fronts(p,false)).ToList();
        var second=positions.Skip(bend).SelectMany(p=>Fronts(p,true)).ToList();
        string warning="";
        foreach(var a in first)
        foreach(var b in second){
            if(Math.Min(a.X1,b.X1)-Math.Max(a.X0,b.X0)<=.01||
               Math.Min(a.Y1,b.Y1)-Math.Max(a.Y0,b.Y0)<=.01||
               Math.Min(a.Z1,b.Z1)-Math.Max(a.Z0,b.Z0)<=.01)continue;
            if(!a.Moving&&!b.Moving)throw new ArgumentException($"轉角實體重疊：{a.Name}／{b.Name}，請加寬收口");
            warning=$"轉角開啟範圍可能重疊：{a.Name}／{b.Name}。請錯開使用或加寬收口。";
        }
        return warning;
    }
}
