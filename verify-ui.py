import System
import Rhino
import os
path=os.path.join(os.path.dirname(__file__),'tests','bin','Release','net7.0','CabinetFlowUIVerification.dll')
a=System.Reflection.Assembly.LoadFile(path)
s=System.Activator.CreateInstance(a.GetType('CabinetFlow.CabinetSpec'))
e=System.Activator.CreateInstance(a.GetType('CabinetFlow.Editor'), System.Array[System.Object]([s]))
e.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow)
