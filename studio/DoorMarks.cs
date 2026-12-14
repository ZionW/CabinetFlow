namespace CabinetFlow;

static class DoorMarks
{
    public static IEnumerable<(double X,double Z,double U,double V)> Segments(
        string style,bool right,double x,double z,double w,double h)
    {
        if(style=="推拉"){
            double start=x+w*(right?.75:.25),end=x+w*(right?.25:.75),middle=z+h/2;
            double tail=end+(right?1:-1)*Math.Min(w/8,45);
            yield return (start,middle,end,middle);
            yield return (tail,middle+25,end,middle);
            yield return (tail,middle-25,end,middle);
        }else if(style=="上掀"){
            yield return (x,z,x+w/2,z+h);
            yield return (x+w,z,x+w/2,z+h);
        }else{
            double hinge=right?x+w:x,latch=right?x:x+w;
            yield return (latch,z,hinge,z+h/2);
            yield return (hinge,z+h/2,latch,z+h);
        }
    }
}

static class DoorDrawing
{
    public static double Width(Part door,List<Part> parts)
    {
        var frame=parts.FirstOrDefault(p=>p.Cell==door.Cell&&p.Role=="Frame"&&p.Name[0]==door.Name[0]&&p.Name.EndsWith("框右"));
        return frame==null?door.Dx:frame.X+frame.Dx-door.X;
    }

    public static IEnumerable<(double X,double Z,double U,double V)> Dashes(
        CabinetSpec spec,Part door,List<Part> parts,double pitch)
    {
        if(!spec.ShowDoorSwing)yield break;
        foreach(var (x,z,u,v) in DoorMarks.Segments(spec.Cell(door.Cell).Style,door.Name.StartsWith("右"),
            door.X,door.Z,Width(door,parts),door.Dz)){
            int count=Math.Max(2,(int)Math.Ceiling(Math.Sqrt(Math.Pow(u-x,2)+Math.Pow(v-z,2))/pitch));
            for(int i=0;i<count;i++){
                double a=i/(count-.4),b=(i+.6)/(count-.4);
                yield return (x+(u-x)*a,z+(v-z)*a,x+(u-x)*b,z+(v-z)*b);
            }
        }
    }
}
