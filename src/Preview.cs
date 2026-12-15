using Eto.Drawing;
using Eto.Forms;
namespace CabinetFlow;
public sealed partial class Editor
{
    static readonly string[] styles={"平板","框玻璃","格柵","推拉","上掀","無把手"},grains={"長邊","短邊","無方向"};
    readonly DropDown style=new(){DataStore=styles},grain=new(){DataStore=grains};
    readonly NumericStepper weight=new(){MinValue=.01,MaxValue=1000,DecimalPlaces=2,Value=1};
    Action? refreshPreview;
    bool applyingTemplate;
    Control Preview(TabControl tabs){
        var canvas=new Drawable();
        var view=new DropDown{DataStore=new[]{"立面","2D 平面圖","透視圖"},SelectedIndex=0};
        var dimensions=new CheckBox{Text="顯示尺寸",Checked=true};
        var names=new CheckBox{Text="顯示物件名稱",Checked=false};
        var doorsVisible=new CheckBox{Text="顯示門片",Checked=false};
        doorsVisible.CheckedChanged+=(_,_)=>{refreshPreview?.Invoke();canvas.Invalidate();};
        var swing=new CheckBox{Text="門向虛線",Checked=spec.ShowDoorSwing};
        swing.CheckedChanged+=(_,_)=>{spec.ShowDoorSwing=swing.Checked==true;canvas.Invalidate();};

        var showDetails=new CheckBox{Text="細部標註",Checked=true};
        var note=new Label{Text="點選格子，拖曳層板。雙擊櫃格可調整配件。"};
        var placeSocket=new CheckBox{Text="放置插座"};
        var reset=new Button{Text="本格恢復等距"};
        var edit=new Button{Text="編輯本格配件"};
        var layout=new DynamicLayout{Padding=5,Spacing=new Size(5,5)};
        var expand=new CheckBox{Text="放大預覽"};
        expand.CheckedChanged+=(_,_)=>{
            if(tabs.Parent is Splitter splitter){
                splitter.Position=expand.Checked==true?0:410;
                tabs.Visible=expand.Checked!=true;
            }
            canvas.Invalidate();
        };
        placeSocket.CheckedChanged+=(_,_)=>{
            if(placeSocket.Checked==true){view.SelectedIndex=0;doorsVisible.Checked=false;}
        };
        layout.AddSeparateRow(view,doorsVisible,swing,null);
        layout.AddSeparateRow(dimensions,names,showDetails,null);
        layout.AddSeparateRow(placeSocket,expand,null);
        layout.Add(canvas,true,true);
        layout.AddRow(note);
        var fit=new Button{Text="完整顯示"};
        layout.AddSeparateRow(reset,edit,fit,null);
        float scale=1,left=0,bottom=0;
        List<Part> parts=new();
        float zoom=1,panX=0,panY=0;
        void Fit(){
            zoom=1;panX=panY=0;
            canvas.Invalidate();
        }
        fit.Click+=(_,_)=>Fit();
        view.SelectedIndexChanged+=(_,_)=>Fit();
        canvas.MouseWheel+=(_,e)=>{
            if(view.SelectedIndex==2||e.Delta.Height==0)return;
            float previous=zoom;
            zoom=Math.Clamp(zoom*(e.Delta.Height>0?1.12f:1/1.12f),1f,5f);
            if(zoom==1){Fit();return;}
            float ratio=zoom/previous;
            panX=(e.Location.X-canvas.Width/2f)*(1-ratio)+panX*ratio;
            panY=(e.Location.Y-canvas.Height/2f)*(1-ratio)+panY*ratio;
            canvas.Invalidate();
            e.Handled=true;
        };
        int drag=-1;
        double yaw=.55,pitch=.38;
        PointF? orbit=null;
        RectangleF widthHit=default,heightHit=default;
        List<(double Bottom,double Top)> ShelfGaps()
        {
            var shelves=parts.Where(p=>p.Cell==current&&p.Name=="層板").OrderBy(p=>p.Z).ToArray();
            var gaps=new List<(double,double)>();
            if(shelves.Length==0)return gaps;
            var lower=parts.Where(p=>p.Name=="底板"||p.Cell==current&&p.Name=="抽屜上蓋板").Max(p=>p.Z+p.Dz);
            foreach(var shelf in shelves){
                gaps.Add((lower,shelf.Z));
                lower=shelf.Z+shelf.Dz;
            }
            var ceiling=parts.Where(p=>p.Name=="頂板").Select(p=>p.Z).DefaultIfEmpty(spec.Elevation+spec.Height).Min();
            gaps.Add((lower,ceiling));
            return gaps.Where(g=>g.Item2>g.Item1).ToList();
        }
        showDetails.CheckedChanged+=(_,_)=>canvas.Invalidate();
        dimensions.CheckedChanged+=(_,_)=>canvas.Invalidate();
        names.CheckedChanged+=(_,_)=>canvas.Invalidate();
        void UpdateView(){
            if(loading||applyingTemplate||locale.Updating||current<0)return;
            bool elevation=view.SelectedIndex==0;
            bool interior=elevation&&doorsVisible.Checked!=true;
            swing.Enabled=doorsVisible.Checked==true&&view.SelectedIndex!=1;
            doorsVisible.Enabled=view.SelectedIndex!=1;
            reset.Enabled=interior;
            if(!interior)placeSocket.Checked=false;
            try{Read();parts=Planner.Build(spec);note.Text=view.SelectedIndex==2?UiLocale.Text("按住並拖曳以旋轉櫃體"):string.Format(UiLocale.Text("第 {0} 格"),current+1)+"  "+UiLocale.Text(interior&&spec.Cell(current).Shelves>0?"拖曳綠色層板可調整高度":"雙擊櫃格可調整配件");}
            catch(Exception ex){parts.Clear();note.Text=ex.Message;}

            canvas.Invalidate();
        }
        refreshPreview=UpdateView;
        foreach(var input in numbers.Values.Concat(accessory.Values).Append(weight))
            input.ValueChanged+=(_,_)=>UpdateView();
        foreach(var input in new[]{plinth,counter,overlay,rod,tray,gapAbove,socket})
            input.CheckedChanged+=(_,_)=>UpdateView();
        foreach(var input in new[]{doors,style,material,grain,view,handle})
            input.SelectedIndexChanged+=(_,_)=>UpdateView();
        edit.Click+=(_,_)=>{expand.Checked=false;tabs.SelectedIndex=2;};
        reset.Click+=(_,_)=>{spec.Cell(current).Levels.Clear();UpdateView();};
        canvas.Paint+=(_,e)=>{
            widthHit=heightHit=default;
            if(parts.Count==0)return;
            using var font=new Font(SystemFont.Default,11);
            using var ink=new SolidBrush(Colors.DarkSlateGray);
            using var white=new SolidBrush(Colors.White);
            var labels=new List<RectangleF>();
            void Caption(string value,PointF center){
                var size=e.Graphics.MeasureString(font,value);
                var rect=new RectangleF(center.X-size.Width/2-3,center.Y-size.Height/2-1,size.Width+6,size.Height+2);
                if(rect.Left<0||rect.Right>canvas.Width||rect.Top<0||rect.Bottom>canvas.Height||labels.Any(r=>r.Intersects(rect)))return;
                labels.Add(rect);
                e.Graphics.FillRectangle(white,rect);
                e.Graphics.DrawText(font,ink,rect.X+3,rect.Y+1,value);
            }
            if(view.SelectedIndex==2){
                Perspective(spec,e.Graphics,canvas.Size,parts,doorsVisible.Checked==true,yaw,pitch,names.Checked==true?Caption:null);
                return;
            }
            bool plan=view.SelectedIndex==1;
            double height=plan?spec.Depth:spec.Height+(spec.Counter?spec.CounterThickness:0);
            bool overhead=plan&&PlanCommand.IsOverhead(spec);
            double reach=plan&&!overhead?parts.Where(p=>p.Role=="Door"&&spec.Cell(p.Cell).Style is not ("推拉" or "上掀"))
                .Select(p=>DoorDrawing.Width(p,parts)).DefaultIfEmpty().Max():0;
            double allowance=plan?reach+75:0;
            scale=(float)Math.Min((canvas.Width-100)/spec.Width,(canvas.Height-64)/(height+allowance));
            scale*=zoom;
            left=(float)(canvas.Width-spec.Width*scale)/2+panX;
            bottom=(canvas.Height+(float)(height-reach)*scale)/2+panY;
            var g=e.Graphics;
            if(scale<=0)return;
            float X(double x)=>left+(float)x*scale;
            float Y(double z)=>bottom-(float)z*scale;
            var widths=spec.Widths();
            double x0=spec.Thickness*(current+1)+widths.Take(current).Sum();
            g.FillRectangle(Color.FromArgb(222,238,235),X(x0),Y(height),(float)widths[current]*scale,(float)height*scale);
            void Mark(Part p,double z)=>Caption(p.Name,new PointF(X(p.X+p.Dx/2),Y(z)));
            void Measure(Part p,bool overhead){
                double w=p.Role=="Door"?DoorDrawing.Width(p,parts):p.Dx;
                double h=overhead?p.Dy:p.Dz;
                float x=X(p.X+w/2),y=Y(overhead?p.Y+p.Dy/2+35:p.Z-spec.Elevation+p.Dz/2);
                string size=$"{w:0.#} × {h:0.#}";
                string name=p.Name.Split('（')[0];
                string caption=names.Checked==true||p.Role=="Hardware"?name+" "+size:size;
                if(x<0||x>canvas.Width||y<0||y>canvas.Height)return;
                int before=labels.Count;
                Caption(caption,new PointF(x,y));
                if(labels.Count>before)return;
                foreach(int direction in new[]{1,-1}){
                    for(int i=0;i<9;i++){
                        float yy=Math.Clamp(y+(i%2==0?1:-1)*((i+1)/2)*20,12,canvas.Height-12);
                        float xx=direction>0?canvas.Width-92:92;
                        Caption(caption,new PointF(xx,yy));
                        if(labels.Count==before)continue;
                        var rect=labels.Last();
                        g.DrawLine(Colors.SlateGray,x,y,x<xx?rect.Left:rect.Right,yy);
                        return;
                    }
                }
            }
            if(dimensions.Checked==true){
                using var pen=new Pen(Colors.SlateGray);
                float x1=X(0),x2=X(spec.Width),y1=Y(plan?35:0),y2=Y(plan?height+35:height);
                g.DrawLine(pen,x1,y1+13,x2,y1+13);
                g.DrawLine(pen,x1-13,y1,x1-13,y2);
                foreach(float x in new[]{x1,x2})g.DrawLine(pen,x,y1+9,x,y1+17);
                foreach(float y in new[]{y1,y2})g.DrawLine(pen,x1-17,y,x1-9,y);
                widthHit=new RectangleF((x1+x2)/2-33,y1+3,66,20);
                heightHit=new RectangleF(x1-52,(y1+y2)/2-11,58,22);
                Caption(spec.Width.ToString("0.#"),new PointF((x1+x2)/2,y1+13));
                Caption(height.ToString("0.#"),new PointF(x1-23,(y1+y2)/2));
                if(!plan)Caption($"淨寬 {widths[current]:0.#}",new PointF(X(x0+widths[current]/2),Y(height)-11));
            }
            if(overhead){
                using var outline=new Pen(Colors.SlateGray,1.5f){DashStyle=DashStyles.Dash};
                g.DrawRectangle(outline,X(0),Y(spec.Depth+35),(float)spec.Width*scale,(float)spec.Depth*scale);
                return;
            }
            if(plan){
                foreach(var p in parts.Where(p=>p.Role is "Carcass" or "Partition" or "Back" or "Door" or "Frame" or "Glass" or "DrawerFront" or "Tray")){
                    if(p.Name is "頂板" or "底板")continue;
                    if(p.Name=="抽盤底板")continue;
                    g.DrawRectangle(p.Role=="Tray"?Color.FromArgb(0,137,127):Colors.SlateGray,X(p.X),Y(p.Y+p.Dy+35),(float)p.Dx*scale,(float)p.Dy*scale);
                }
                foreach(var cut in parts.Where(p=>p.Role=="Counter"&&p.X>0&&p.Y<0)){
                    double front=cut.Y+cut.Dy;
                    g.DrawRectangle(Colors.SlateGray,X(cut.X),Y(spec.Depth-front+35),
                        (float)cut.Dx*scale,(float)(spec.Depth-2*front)*scale);
                    Caption(spec.Kitchen,new PointF(X(spec.Width/2),Y(spec.Depth/2+35)));
                }
                foreach(var door in parts.Where(p=>p.Role=="Door"&&spec.Cell(p.Cell).Style is not ("推拉" or "上掀"))){
                    double w=DoorDrawing.Width(door,parts);
                    int sign=door.Name.StartsWith("右")?-1:1;
                    double hinge=door.X+(sign<0?w:0),front=door.Y+35;
                    g.DrawLine(Colors.SlateGray,X(hinge),Y(front),X(hinge),Y(front-w));
                    PointF ArcPoint(double t)=>new PointF(X(hinge+sign*w*Math.Cos(t)),Y(front-w*Math.Sin(t)));
                    for(int j=0;j<32;j++)g.DrawLine(Colors.SlateGray,ArcPoint(j*Math.PI/64),ArcPoint((j+1)*Math.PI/64));
                }
                if(showDetails.Checked==true&&dimensions.Checked==true)
                    foreach(var p in parts.Where(p=>p.Cell==current&&(p.Name=="抽盤底板"||p.Role is "Door" or "Hardware" or "DrawerFront")))Measure(p,true);
                if(names.Checked==true)
                    foreach(var p in parts.Where(p=>p.Role is "Door" or "DrawerFront" or "Partition" or "Back"))
                        Mark(p,p.Y+p.Dy/2+35);
                return;
            }
            foreach(var p in parts.Where(p=>p.Role is "Carcass" or "Shelf" or "Partition" or "Hardware" or "DrawerFront" or "Plinth" or "Counter")){
                if(p.Name.Contains("把手")&&!p.Name.StartsWith("抽屜")||doorsVisible.Checked==true&&p.Name=="插座面板"&&spec.Cell(p.Cell).Doors!="無")continue;
                if(p.Name=="插座面板"){
                    g.FillRectangle(Colors.WhiteSmoke,X(p.X),Y(p.Z-spec.Elevation+p.Dz),(float)p.Dx*scale,(float)p.Dz*scale);
                    g.DrawRectangle(Colors.SlateGray,X(p.X),Y(p.Z-spec.Elevation+p.Dz),(float)p.Dx*scale,(float)p.Dz*scale);
                    foreach(var (x,z,w,h) in SocketFace.Slots)
                        g.FillRectangle(Colors.DarkSlateGray,X(p.X+x),Y(p.Z-spec.Elevation+z+h),Math.Max(1,(float)w*scale),Math.Max(1,(float)h*scale));
                    continue;
                }
                g.FillRectangle(p.Role=="Shelf"?Color.FromArgb(0,137,127):Color.FromArgb(130,113,91),X(p.X),Y(p.Z-spec.Elevation+p.Dz),Math.Max(1,(float)p.Dx*scale),Math.Max(1,(float)p.Dz*scale));
            }
            if(doorsVisible.Checked==true){
                foreach(var p in parts.Where(p=>p.Role is "Door" or "Frame" or "Glass" or "Blind")){
                    var c=p.Role=="Glass"?Colors.LightBlue:Colors.BurlyWood;
                    float x=X(p.X), y=Y(p.Z-spec.Elevation+p.Dz), w=(float)p.Dx*scale, h=(float)p.Dz*scale;
                    g.FillRectangle(c,x,y,w,h);
                    g.DrawRectangle(Colors.SlateGray,x,y,w,h);
                }
            }
            if(doorsVisible.Checked==true){
                foreach(var door in parts.Where(p=>p.Role=="Door")){
                    using var dash=new Pen(Colors.DarkSlateGray,1.6f);
                    foreach(var (x,z,u,v) in DoorDrawing.Dashes(spec,door,parts,10/scale))
                        g.DrawLine(dash,X(x),Y(z-spec.Elevation),X(u),Y(v-spec.Elevation));
                }
                foreach(var p in parts.Where(p=>p.Name.EndsWith("把手")))
                    g.FillRectangle(Colors.DarkSlateGray,X(p.X),Y(p.Z-spec.Elevation+p.Dz),(float)p.Dx*scale,(float)p.Dz*scale);
            }
            if(showDetails.Checked==true&&dimensions.Checked==true){
                if(doorsVisible.Checked==true){
                    foreach(var p in parts.Where(p=>p.Cell==current&&p.Role is "Door" or "DrawerFront"))
                        Caption($"{DoorDrawing.Width(p,parts):0.#} × {p.Dz:0.#}",
                            new PointF(X(p.X+DoorDrawing.Width(p,parts)/2),Y(p.Z-spec.Elevation+p.Dz*.62)));
                }else{
                    using var gapPen=new Pen(Colors.SlateGray);
                    foreach(var (lo,hi) in ShelfGaps()){
                        float x=X(x0+widths[current]*.68);
                        float y1=Y(lo-spec.Elevation),y2=Y(hi-spec.Elevation);
                        if(y1-y2<15)continue;
                        g.DrawLine(gapPen,x,y1,x,y2);
                        g.DrawLine(gapPen,x-4,y1,x+4,y1);
                        g.DrawLine(gapPen,x-4,y2,x+4,y2);
                        Caption($"{hi-lo:0.#}",new PointF(x,(y1+y2)/2));
                    }
                }
                foreach(var p in parts.Where(p=>p.Cell==current).OrderByDescending(p=>p.Role=="Hardware")){
                    bool exterior=doorsVisible.Checked==true&&spec.Cell(current).Doors!="無";
                    if(p.Role=="Hardware"&&(!exterior||p.Name.Contains("把手"))&&
                        (doorsVisible.Checked==true||!p.Name.Contains("門片把手")))Measure(p,false);
                    if(!exterior&&p.Role is "DrawerFront" or "Shelf")Measure(p,false);
                }
                foreach(var p in parts.Where(p=>p.Role=="Counter"||p.Role=="Plinth").DistinctBy(p=>p.Role))Measure(p,false);
            }
            if(names.Checked==true){
                var visible=doorsVisible.Checked!=true?parts.Where(p=>p.Role is "Shelf" or "Carcass" or "DrawerFront" or "Hardware" or "Partition" or "Counter" or "Plinth"):
                    parts.Where(p=>p.Role is "Door" or "DrawerFront" or "Blind" or "Counter" or "Carcass" or "Glass"||p.Name.EndsWith("把手"));
                foreach(var p in visible.OrderByDescending(p=>p.Cell==current))
                    Mark(p,p.Z-spec.Elevation+p.Dz/2);
            }
        };
        canvas.MouseDown+=(_,e)=>{
            if(view.SelectedIndex==2){orbit=e.Location;return;}
            if(parts.Count==0||scale<=0)return;
            double x=(e.Location.X-left)/scale,z=(bottom-e.Location.Y)/scale;
            var widths=spec.Widths();double start=spec.Thickness;
            for(int i=0;i<widths.Length;i++){
                if(x>=start&&x<=start+widths[i]){
                    cells.SelectedIndex=i;
                    if(view.SelectedIndex==0&&doorsVisible.Checked!=true&&placeSocket.Checked==true){
                        var cell=spec.Cell(i);
                        bool oldSocket=cell.Socket;
                        double oldX=cell.SocketX,oldZ=cell.SocketZ;
                        cell.Socket=true;
                        cell.SocketX=Math.Round(x-start-60);
                        cell.SocketZ=Math.Round(z-35);
                        try{parts=Planner.Build(spec);}
                        catch(ArgumentException ex){
                            cell.Socket=oldSocket;cell.SocketX=oldX;cell.SocketZ=oldZ;
                            note.Text=ex.Message;return;
                        }
                        loading=true;LoadCell();loading=false;
                        placeSocket.Checked=false;
                        UpdateView();
                        return;
                    }
                    drag=view.SelectedIndex!=0||doorsVisible.Checked==true?-1:parts.Where(p=>p.Cell==i&&p.Name=="層板").ToList().FindIndex(p=>Math.Abs(p.Z-spec.Elevation+p.Dz/2-z)<8/scale);
                    UpdateView();break;
                }
                start+=widths[i]+spec.Thickness;
            }
        };
        canvas.MouseDoubleClick+=(_,e)=>{
            expand.Checked=false;
            if(widthHit.Contains(e.Location)){tabs.SelectedIndex=0;numbers["寬度"].Focus();return;}
            if(heightHit.Contains(e.Location)){tabs.SelectedIndex=0;numbers[view.SelectedIndex==1?"深度":"高度（含底座）"].Focus();return;}
            if(view.SelectedIndex!=2)tabs.SelectedIndex=2;
        };
        canvas.MouseMove+=(_,e)=>{
            if(!e.Buttons.HasFlag(MouseButtons.Primary)){orbit=null;drag=-1;return;}
            if(view.SelectedIndex==2&&orbit is PointF previous){
                yaw+=(e.Location.X-previous.X)*.012;
                pitch=Math.Clamp(pitch+(e.Location.Y-previous.Y)*.012,-1.4,1.4);
                orbit=e.Location;canvas.Invalidate();return;
            }
            if(drag<0)return;
            var c=spec.Cell(current);
            int index=drag+1;
            bool had=c.Levels.TryGetValue(index,out var old);
            double z=Math.Round((bottom-e.Location.Y)/scale-spec.Thickness/2);
            c.Levels[index]=z;
            try{parts=Planner.Build(spec);canvas.Invalidate();note.Text=$"第 {current+1} 格　第 {index} 片底面距櫃底 {z} mm";}
            catch(ArgumentException ex){if(had)c.Levels[index]=old;else c.Levels.Remove(index);note.Text=ex.Message;}
        };
        canvas.MouseUp+=(_,_)=>{drag=-1;orbit=null;};
        return layout;
    }
}
