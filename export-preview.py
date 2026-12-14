import os
import Rhino
import System.Drawing
import scriptcontext as sc
root=os.path.dirname(__file__)
view=next((v for v in sc.doc.Views if v.ActiveViewport.IsPerspectiveProjection),sc.doc.Views.ActiveView)
k=Rhino.RhinoMath.UnitScale(Rhino.UnitSystem.Millimeters,sc.doc.ModelUnitSystem)
view.ActiveViewport.SetCameraLocations(Rhino.Geometry.Point3d(900*k,250*k,1200*k),Rhino.Geometry.Point3d(4000*k,-6000*k,3800*k))
view.ActiveViewport.CameraUp=Rhino.Geometry.Vector3d.ZAxis
view.ActiveViewport.ZoomExtents()
view.ActiveViewport.DisplayMode=Rhino.Display.DisplayModeDescription.FindByName('Shaded')
sc.doc.Objects.UnselectAll()
sc.doc.Views.Redraw()
bitmap=view.CaptureToBitmap(System.Drawing.Size(1100,900))
path=os.path.join(root,'dist','CabinetFlow-Demo.png')
bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png)
bitmap.Dispose()
print('Preview saved: '+path)
