using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CabinetFlow;

public static class IfcExchange
{
    public const string PropertyName = "CFStudioParametersV1";

    static string Quoted(string value)
    {
        var result = new StringBuilder("'");
        foreach(char c in value)
        {
            if(c=='\'') result.Append("''");
            else if(c>=32 && c<=126 && c!='\\') result.Append(c);
            else result.AppendFormat(CultureInfo.InvariantCulture,"\\X2\\{0:X4}\\X0\\",(int)c);
        }
        return result.Append('\'').ToString();
    }

    static string Number(double value)
    {
        string number=value.ToString("0.############",CultureInfo.InvariantCulture);
        return number.Contains('.')?number:number+".";
    }

    static string GlobalId(Guid guid)
    {
        const string alphabet="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";
        var number=new BigInteger(Convert.FromHexString(guid.ToString("N")),true,true);
        var result=new char[22];
        for(int i=result.Length-1;i>=0;i--)
        {
            number=BigInteger.DivRem(number,64,out var digit);
            result[i]=alphabet[(int)digit];
        }
        return Quoted(new string(result));
    }

    public static string Write(IEnumerable<CabinetSpec> specifications)
    {
        var cabinets=specifications.ToArray();
        if(cabinets.Length==0)throw new InvalidOperationException("文件沒有可匯出的櫃體。");
        var step=new StringBuilder(
            "ISO-10303-21;\nHEADER;\nFILE_DESCRIPTION(('ViewDefinition [DesignTransferView]'),'2;1');\n"+
            $"FILE_NAME('CFStudio.ifc','{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss}',('CFStudio'),(''),'CFStudio','CFStudio','');\n"+
            "FILE_SCHEMA(('IFC4'));\nENDSEC;\nDATA;\n");
        int next=0;
        string Add(string entity,string fields)
        {
            string id="#"+(++next).ToString(CultureInfo.InvariantCulture);
            step.AppendLine($"{id}={entity}({fields});");
            return id;
        }
        string G()=>GlobalId(Guid.NewGuid());
        string Point(double x,double y,double z)=>Add("IFCCARTESIANPOINT",$"({Number(x)},{Number(y)},{Number(z)})");
        string Axis(string origin,string direction="$")=>Add("IFCAXIS2PLACEMENT3D",$"{origin},$,{direction}");
        string List(IEnumerable<string> ids)=>"("+string.Join(",",ids)+")";
        var origin=Point(0,0,0);
        var axis=Axis(origin);
        var up=Add("IFCDIRECTION","(0.,0.,1.)");
        var world=Add("IFCGEOMETRICREPRESENTATIONCONTEXT",$"$,'Model',3,0.00001,{axis},$");
        var body=Add("IFCGEOMETRICREPRESENTATIONSUBCONTEXT",$"'Body','Model',*,*,*,*,{world},$,.MODEL_VIEW.,$");
        var mm=Add("IFCSIUNIT","*,.LENGTHUNIT.,.MILLI.,.METRE.");
        var units=Add("IFCUNITASSIGNMENT",$"({mm})");
        var project=Add("IFCPROJECT",$"{G()},$,'CFStudio',$,$,$,$,({world}),{units}");
        var placement=Add("IFCLOCALPLACEMENT",$"$,{axis}");
        var building=Add("IFCBUILDING",$"{G()},$,'Building',$,$,{placement},$,$,.ELEMENT.,$,$,$");
        var floorPlacement=Add("IFCLOCALPLACEMENT",$"{placement},{axis}");
        var floor=Add("IFCBUILDINGSTOREY",$"{G()},$,'Cabinets',$,$,{floorPlacement},$,$,.ELEMENT.,0.");
        Add("IFCRELAGGREGATES",$"{G()},$,$,$,{project},({building})");
        Add("IFCRELAGGREGATES",$"{G()},$,$,$,{building},({floor})");
        var furniture=new List<string>();
        foreach(var spec in cabinets)
        {
            var parts=Planner.Build(spec);
            var solids=new List<string>();
            foreach(var part in parts)
            {
                var rectangle=Add("IFCRECTANGLEPROFILEDEF",$".AREA.,$,$,{Number(part.Dx)},{Number(part.Dy)}");
                var center=Point(part.X+part.Dx/2,part.Y+part.Dy/2,part.Z);
                solids.Add(Add("IFCEXTRUDEDAREASOLID",$"{rectangle},{Axis(center)},{up},{Number(part.Dz)}"));
            }
            var shape=Add("IFCSHAPEREPRESENTATION",$"{body},'Body','SweptSolid',{List(solids)}");
            var product=Add("IFCPRODUCTDEFINITIONSHAPE",$"$,$,({shape})");
            double angle=spec.Angle*Math.PI/180;
            var direction=Add("IFCDIRECTION",$"({Number(Math.Cos(angle))},{Number(Math.Sin(angle))},0.)");
            var local=Add("IFCLOCALPLACEMENT",$"{floorPlacement},{Axis(Point(spec.OriginX,spec.OriginY,spec.OriginZ),direction)}");
            var element=Add("IFCFURNITURE",
                $"{GlobalId(Guid.Parse(spec.Id))},$,{Quoted(spec.Kind)},$,{Quoted(spec.Kind)},{local},{product},{Quoted(spec.Id)},.USERDEFINED.");
            furniture.Add(element);
            string Property(string name,string type,string value)=>Add("IFCPROPERTYSINGLEVALUE",$"{Quoted(name)},$,{type}({value}),$");
            var data=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(spec));
            var props=new[]{
                Property(PropertyName,"IFCTEXT",Quoted(data)),
                Property("Material","IFCLABEL",Quoted(spec.Material)),
                Property("Width","IFCLENGTHMEASURE",Number(spec.Width)),
                Property("Depth","IFCLENGTHMEASURE",Number(spec.Depth)),
                Property("Height","IFCLENGTHMEASURE",Number(spec.Height+(spec.Counter?spec.CounterThickness:0))),
                Property("DoorCount","IFCINTEGER",parts.Count(p=>p.Role=="Door").ToString(CultureInfo.InvariantCulture)),
                Property("ShelfCount","IFCINTEGER",parts.Count(p=>p.Name=="層板").ToString(CultureInfo.InvariantCulture))
            };
            var pset=Add("IFCPROPERTYSET",$"{G()},$,'CFStudio_Cabinet',$,{List(props)}");
            Add("IFCRELDEFINESBYPROPERTIES",$"{G()},$,$,$,({element}),{pset}");
        }
        Add("IFCRELCONTAINEDINSPATIALSTRUCTURE",$"{G()},$,$,$,{List(furniture)},{floor}");
        return step.Append("ENDSEC;\nEND-ISO-10303-21;\n").ToString();
    }

    public static List<CabinetSpec> Read(string step)
    {
        var result=new List<CabinetSpec>();
        var pattern=@"IFCPROPERTYSINGLEVALUE\s*\(\s*'"+PropertyName+@"'\s*,\s*\$\s*,\s*IFCTEXT\s*\(\s*'([A-Za-z0-9+/=]+)'";
        var ids=new HashSet<Guid>();
        foreach(Match match in Regex.Matches(step,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
        {
            var spec=JsonSerializer.Deserialize<CabinetSpec>(Convert.FromBase64String(match.Groups[1].Value))
                ??throw new FormatException("IFC 櫃體參數無法讀取。");
            if(!Guid.TryParse(spec.Id,out var id)||!ids.Add(id))throw new FormatException("IFC 櫃體編號無效或重複。");
            Planner.Build(spec);
            result.Add(spec);
        }
        if(result.Count==0)throw new FormatException("IFC 內沒有 CFStudio 重建參數。");
        return result;
    }
}

