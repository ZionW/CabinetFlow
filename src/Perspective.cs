using Eto.Drawing;

namespace CabinetFlow;

public sealed partial class Editor
{
    static void Perspective(CabinetSpec spec,Graphics graphics, Size viewport, List<Part> parts,bool showDoors,
        double yaw, double pitch, Action<string,PointF>? label)
    {
        if(viewport.Width<40||viewport.Height<40)return;
        double minX=parts.Min(p=>p.X), maxX=parts.Max(p=>p.X+p.Dx);
        double minY=parts.Min(p=>p.Y), maxY=parts.Max(p=>p.Y+p.Dy);
        double minZ=parts.Min(p=>p.Z), maxZ=parts.Max(p=>p.Z+p.Dz);
        double span=Math.Sqrt(Math.Pow(maxX-minX,2)+Math.Pow(maxY-minY,2)+Math.Pow(maxZ-minZ,2));
        double distance=1.9*span;
        double focal=(Math.Min(viewport.Width,viewport.Height)-32)*1.55;
        var right=(X:Math.Cos(yaw),Y:Math.Sin(yaw));
        var front=(X:Math.Sin(yaw)*Math.Cos(pitch),Y:-Math.Cos(yaw)*Math.Cos(pitch),Z:Math.Sin(pitch));
        (PointF Point,double Depth) Project(double x,double y,double z)
        {
            x-=(minX+maxX)/2;y-=(minY+maxY)/2;z-=(minZ+maxZ)/2;
            double depth=distance-x*front.X-y*front.Y-z*front.Z;
            double up=-x*Math.Sin(yaw)*Math.Sin(pitch)+y*Math.Cos(yaw)*Math.Sin(pitch)+z*Math.Cos(pitch);
            return (new PointF((float)(viewport.Width/2.0+focal*(x*right.X+y*right.Y)/depth),
                (float)(viewport.Height/2.0-focal*up/depth)),depth);
        }

        var faces=new List<(Part Part,PointF[] Points,double Depth,Color Color)>();
        int[][] corners={new[]{0,4,6,2},new[]{1,3,7,5},new[]{0,1,5,4},
            new[]{2,6,7,3},new[]{0,2,3,1},new[]{4,5,7,6}};
        foreach(var p in parts)
        {
            if(!showDoors&&(p.Role is "Door" or "Frame" or "Glass" or "Blind"||p.Name.Contains("門片把手")))continue;
            var points=Enumerable.Range(0,8).Select(i=>Project(p.X+((i&1)!=0?p.Dx:0),
                p.Y+((i&2)!=0?p.Dy:0),p.Z+((i&4)!=0?p.Dz:0))).ToArray();
            double[] facing={-front.X,front.X,-front.Y,front.Y,-front.Z,front.Z};
            for(int i=0;i<6;i++){
                if(facing[i]<=0)continue;
                var face=corners[i].Select(j=>points[j]).ToArray();
                var color=p.Role switch{
                    _ when p.Name=="插座面板"=>Colors.WhiteSmoke,"Glass"=>Colors.LightBlue,"Hardware"=>Colors.SlateGray,"Counter"=>Colors.Gainsboro,
                    "Door" or "DrawerFront"=>Colors.BurlyWood,_=>Colors.Tan
                };
                float shade=i>=4?1f:i>=2?.91f:.77f;
                faces.Add((p,face.Select(q=>q.Point).ToArray(),face.Average(q=>q.Depth),
                    new Color(color.R*shade,color.G*shade,color.B*shade)));
            }
        }
        using var edge=new Pen(Colors.DarkSlateGray,.65f);
        foreach(var face in faces.OrderByDescending(f=>f.Depth)){
            using var brush=new SolidBrush(face.Color);
            graphics.FillPolygon(brush,face.Points);
            graphics.DrawPolygon(edge,face.Points);
        }
        if(front.Y<0&&showDoors&&spec.ShowDoorSwing){
            using var pen=new Pen(Colors.DarkSlateGray,1.5f);
            foreach(var door in parts.Where(p=>p.Role=="Door"))
                foreach(var (x,z,u,v) in DoorDrawing.Dashes(spec,door,parts,10*distance/focal))
                    graphics.DrawLine(pen,Project(x,door.Y,z).Point,Project(u,door.Y,v).Point);
        }
        if(front.Y<0){
            using var slotBrush=new SolidBrush(Colors.DarkSlateGray);
            foreach(var p in parts.Where(p=>p.Name=="插座面板")){
                foreach(var (x,z,w,h) in SocketFace.Slots){
                    var corners2=new[]{Project(p.X+x,p.Y,p.Z+z),Project(p.X+x+w,p.Y,p.Z+z),
                        Project(p.X+x+w,p.Y,p.Z+z+h),Project(p.X+x,p.Y,p.Z+z+h)};
                    var center=Project(p.X+x+w/2,p.Y,p.Z+z+h/2);
                    if(!faces.Any(f=>f.Part!=p&&f.Depth<center.Depth&&Contains(f.Points,center.Point)))
                        graphics.FillPolygon(slotBrush,corners2.Select(q=>q.Point).ToArray());
                }
            }
        }
        if(label==null)return;
        foreach(var face in faces.Where(f=>f.Part.Role!="Hardware").OrderBy(f=>f.Depth).DistinctBy(f=>f.Part)){
            var center=new PointF(face.Points.Average(q=>q.X),face.Points.Average(q=>q.Y));
            if(!faces.Any(f=>f.Depth<face.Depth&&Contains(f.Points,center)))label(face.Part.Name,center);
        }
    }

    static bool Contains(PointF[] polygon,PointF point)
    {
        int sign=0;
        for(int i=0;i<polygon.Length;i++){
            var a=polygon[i];var b=polygon[(i+1)%polygon.Length];
            int side=Math.Sign((b.X-a.X)*(point.Y-a.Y)-(b.Y-a.Y)*(point.X-a.X));
            if(side==0)continue;
            if(sign!=0&&side!=sign)return false;
            sign=side;
        }
        return true;
    }
}
