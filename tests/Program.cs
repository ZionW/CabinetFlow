using CabinetFlow;
int passed=0;
void Assert(bool condition,string message){if(!condition)throw new Exception(message);passed++;}
void Clean(CabinetSpec s){var parts=Planner.Build(s);var hits=Planner.Collisions(parts);Assert(hits.Count==0,"碰撞："+string.Join(";",hits.Select(h=>h.A.Name+"/"+h.B.Name)));Assert(parts.All(p=>p.Dx>0&&p.Dy>0&&p.Dz>0),"正尺寸");}
var basic=new CabinetSpec();Clean(basic);
Assert(Planner.Build(basic).Single(p=>p.Name=="背板").Dz==2264,"背板淨高");
var shelves=new CabinetSpec{Columns=3};for(int i=0;i<3;i++)shelves.Cell(i).Shelves=4;Clean(shelves);
var doors=new CabinetSpec{Columns=2};doors.Cell(0).Doors="雙開";doors.Cell(1).Doors="右開";Clean(doors);doors.Cell(0).Overlay=false;doors.Cell(1).Overlay=false;Clean(doors);
foreach(bool above in new[]{true,false})foreach(bool overlay in new[]{true,false})
{
    var d=new CabinetSpec();var c=d.Cell(0);c.Drawers=4;c.GapAbove=above;c.Overlay=overlay;c.Shelves=3;Clean(d);
    var fronts=Planner.Build(d).Where(p=>p.Role=="DrawerFront").OrderBy(p=>p.Z).ToArray();
    Assert(Math.Abs(fronts.Last().Z+fronts.Last().Dz-fronts.First().Z-(800-d.DoorGap))<0.001,"抽屜端點不重複留指縫");
    for(int i=1;i<fronts.Length;i++)Assert(Math.Abs(fronts[i].Z-(fronts[i-1].Z+fronts[i-1].Dz)-23)<0.001,"每介面一次指縫");
}
foreach(int cols in new[]{1,3,5})foreach(int rows in new[]{1,3,5}){var tray=new CabinetSpec();var c=tray.Cell(0);c.Tray=true;c.TrayColumns=cols;c.TrayRows=rows;Clean(tray);}
var rod=new CabinetSpec();rod.Cell(0).Rod=true;Clean(rod);
var counter=new CabinetSpec{Counter=true,Elevation=1200,BaseHeight=0};Clean(counter);
void Invalid(CabinetSpec s){try{Planner.Build(s);}catch(ArgumentException){passed++;return;}throw new Exception("非法參數未拒絕");}
Invalid(new CabinetSpec{Width=10});Invalid(new CabinetSpec{Width=double.NaN});Invalid(new CabinetSpec{Thickness=0});Invalid(new CabinetSpec{Columns=21});
var invalid=new CabinetSpec();invalid.Cell(0).Drawers=20;Invalid(invalid);
invalid=new CabinetSpec();invalid.Cell(0).Rod=true;invalid.Cell(0).Shelves=2;Invalid(invalid);
invalid=new CabinetSpec();invalid.Cell(0).Doors="雙開";invalid.Cell(0).Drawers=2;Invalid(invalid);
// Combination coverage for realistic multi-bay wardrobes.
for(int n=1;n<=5;n++){var s=new CabinetSpec{Width=n*600,Columns=n};for(int i=0;i<n;i++){if(i%3==0)s.Cell(i).Shelves=4;else if(i%3==1)s.Cell(i).Drawers=3;else s.Cell(i).Rod=true;}Clean(s);}
for(int i=0;i<Templates.Names.Length;i++){var t=Templates.Create(i);Clean(t);var parts=Planner.Build(t);Assert(parts.Count(p=>p.Name=="層板")==t.Cells.Values.Sum(c=>c.Shelves),"層板統計");Assert(parts.Count(p=>p.Role=="Door")==new[]{3,0,2,2,2,3}[i],"門片統計");}
Console.WriteLine($"PASS: {passed} assertions; carcass, shelves, doors, drawers, trays, rods, collision and invalid dimensions.");
foreach(var style in new[]{"平板","框玻璃","格柵","推拉","上掀","無把手"}){
    var a=Templates.Create(3);a.Cell(0).Style=style;Clean(a);
    var cuts=Estimate.Nest(a,2440,1220,3);
    foreach(var c in cuts) Assert(!cuts.Any(q=>q!=c&&q.Sheet==c.Sheet&&q.X<c.X+c.L&&q.X+q.L>c.X&&q.Y<c.Y+c.W&&q.Y+q.W>c.Y),"裁切相交");
}
for(int i=1;i<6;i++)Clean(Kitchen.Make(i));
var book=Templates.Create(1);book.Cell(1).Weight=2;book.Cell(0).Levels[1]=350;Clean(book);
Assert(Planner.Build(book).First(p=>p.Name=="層板").Z==350,"指定層板");
Assert(Estimate.Quote(book,new double[]{0,0,0,0,500},1).Last().EndsWith("500.00"),"報價");
Console.WriteLine($"Total PASS {passed}");
var fitted=Templates.Create(3);
fitted.Cell(0).Handle="直式拉把";
fitted.Cell(0).Socket=true;
fitted.Cell(0).SocketZ=250;
Clean(fitted);
var fittings=Planner.Build(fitted);
Assert(fittings.Count(p=>p.Name.EndsWith("把手"))==2,"雙開門各一個把手");
Assert(fittings.Single(p=>p.Name=="插座面板").Dz==70,"插座尺寸");
fitted.Cell(0).SocketZ=fittings.Single(p=>p.Name=="層板").Z;
Invalid(fitted);
Console.WriteLine($"All PASS {passed}");
var ifcCabinet=Templates.Create(0);
ifcCabinet.OriginX=1234.5;
ifcCabinet.Angle=28;
ifcCabinet.Cell(2).Handle="圓鈕";
ifcCabinet.Cell(2).Socket=true;
ifcCabinet.Cell(2).SocketZ=250;
var exchange=IfcExchange.Write(new[]{ifcCabinet,Templates.Create(1)});
var reloaded=IfcExchange.Read(exchange);
Assert(exchange.Contains("FILE_SCHEMA(('IFC4'))")&&reloaded.Count==2,"兩座 IFC4 家具");
Assert(reloaded[0].OriginX==1234.5&&reloaded[0].Angle==28&&reloaded[0].Id==ifcCabinet.Id,"保留櫃號位置與角度");
Assert(Planner.Build(reloaded[0]).SequenceEqual(Planner.Build(ifcCabinet)),"回匯幾何一致");
Console.WriteLine($"IFC PASS {passed}");
if(args.Length==1)File.WriteAllText(args[0],exchange);
var run=new[]{Kitchen.Make(1),Templates.Create(3),Kitchen.Make(3)};
Assert(CabinetRun.Arrange(run,0,0,0)[2].X==1600,"並排定位");
Assert(CabinetRun.Arrange(run,2,90,20)[2].X==2240,"外轉角定位");
var inner=CabinetRun.Arrange(run,1,-90,10);
Assert(inner[1].Y<0&&inner[2].Y==inner[1].Y-810,"內轉角定位");
Console.WriteLine($"Run PASS {passed}");
var cornerUnits=new[]{Templates.Create(3),Templates.Create(3)};
var compact=CabinetRun.Arrange(cornerUnits,1,-90,0,65);
Assert(CornerCheck.Check(compact).Length>0,"內轉角雙開門干涉");
cornerUnits[0].RunId="test";cornerUnits[0].RunIndex=0;
var fillers=Planner.Build(cornerUnits[0]).Where(p=>p.Role=="Filler").ToArray();
Assert(fillers.Length==2&&fillers[0].Dx==65,"兩片轉角收口");
Assert(fillers[1].Y+fillers[1].Dy==fillers[0].Dy,"封板全厚接合");
Clean(cornerUnits[0]);
Assert(CornerCheck.Check(CabinetRun.Arrange(cornerUnits,1,-90,0,550))=="","增加退距消除干涉");
Console.WriteLine($"Corner PASS {passed}");
