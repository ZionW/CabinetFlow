#! python 3
import Rhino, System, scriptcontext
d=scriptcontext.doc
a=Rhino.PlugIns.PlugIn.Find(System.Guid('74c84dec-9ceb-465f-a850-2208cc58c424')).GetType().Assembly
def call(t,m,*args):
 return a.GetType("CabinetFlow."+t).GetMethod(m).Invoke(None,System.Array[System.Object](args))


assert d.Objects.Count==0 and not d.Modified and str(d.ModelUnitSystem)=='Millimeters'
for i in range(11):
 s=call("Templates","Create",System.Int32(i)) if i<6 else call("Kitchen","Make",System.Int32(i-5))
 if i<6:s.Cell(0).Style=['格柵','平板','框玻璃','推拉','上掀','無把手'][i]
 if i==1:
  s.Cell(1).Weight=1.35
  s.Cell(0).Levels[1]=350.
 if i in [2,3,4,6,7,8,9,10]:s.Material="白色"
 s.OriginX=float([0,2010,3440,5160,5160,6160,0,820,1640,2306,3262][i])
 s.OriginY=0. if i<6 else -3200.
 call("DocumentModel","Generate",d,s)
 call("SheetCommand","Draw",d,s,Rhino.Geometry.Point3d((i%4)*4200,4000+(i//4)*5400,0))

d.Objects.UnselectAll()
v=d.Views.ActiveView
vp=v.ActiveViewport
pt=Rhino.Geometry.Point3d
vp.SetCameraLocations(pt(3500,-1200,900),pt(8400,-15600,8100))
vp.ZoomBoundingBox(Rhino.Geometry.BoundingBox(pt(-200,-3500,0),pt(7550,800,2500)))
for view in d.Views:
 if view.ActiveViewport.Name=='Top':view.ActiveViewport.ZoomExtents()
d.Views.Redraw()
print(vp.Name,d.Name,d.Path,d.IsHeadless)
