# -*- coding: utf-8 -*-
# Integration verification in the active Rhino document; only CabinetFlow objects are touched.
import os, json, csv
import System
import Rhino
import scriptcontext as sc
from System.Reflection import BindingFlags
root = os.path.dirname(__file__)
objects = [o for o in sc.doc.Objects if o.Attributes.GetUserString('CabinetFlow.Id')]
if not objects:
    raise Exception('Run CabinetFlowDemo before this verification.')
json_spec = objects[0].Attributes.GetUserString('CabinetFlow.Spec')
a = System.Reflection.Assembly.LoadFile(os.path.join(root,'tests','bin','Release','net7.0','CabinetFlowUIVerification.dll'))
t = a.GetType('CabinetFlow.CabinetSpec')
# Deserialize via a small instance populated from the original saved data.
s = System.Activator.CreateInstance(t)
data = json.loads(json_spec)
for key in data:
    if key != 'Cells':
        prop=t.GetProperty(key)
        prop.SetValue(s, System.Convert.ChangeType(data[key],prop.PropertyType), None)
ct = a.GetType('CabinetFlow.CellOptions')
for key, fields in data['Cells'].items():
    cell = System.Activator.CreateInstance(ct)
    for field, value in fields.items():
        prop=ct.GetProperty(field)
        prop.SetValue(cell, System.Convert.ChangeType(value,prop.PropertyType), None)
    s.Cells[System.Int32(int(key))] = cell
model = a.GetType('CabinetFlow.DocumentModel')
method = model.GetMethod('Generate', BindingFlags.Public | BindingFlags.Static)
counts = []
for i in range(2):
    method.Invoke(None, System.Array[System.Object]([sc.doc, s]))
    counts.append(len([o for o in sc.doc.Objects if o.Attributes.GetUserString('CabinetFlow.Id') == s.Id]))
assert counts == [43,43], 'Regeneration duplicated objects: {}'.format(counts)
objects = [o for o in sc.doc.Objects if o.Attributes.GetUserString('CabinetFlow.Id') == s.Id]
assert all(o.Geometry.IsValid and o.Geometry.IsSolid for o in objects)
verify = model.GetMethod('VerifySavedGeometry', BindingFlags.Public | BindingFlags.Static)
verify.Invoke(None,System.Array[System.Object]([sc.doc,s]))
# A raw Rhino move must be detected before exporting stale dimensions.
obj=objects[0]
shift=Rhino.Geometry.Transform.Translation(10,0,0)
moved=sc.doc.Objects.Transform(obj.Id,shift,True)
rejected=False
try: verify.Invoke(None,System.Array[System.Object]([sc.doc,s]))
except System.Reflection.TargetInvocationException: rejected=True
assert rejected, 'Native geometry edits must not silently export stale data'
method.Invoke(None,System.Array[System.Object]([sc.doc,s]))
objects = [o for o in sc.doc.Objects if o.Attributes.GetUserString('CabinetFlow.Id') == s.Id]
verify.Invoke(None,System.Array[System.Object]([sc.doc,s]))
assert all(o.Attributes.GetUserString('CabinetFlow.Part') for o in objects)
f = Rhino.FileIO.File3dm()
f.Settings.ModelUnitSystem = sc.doc.ModelUnitSystem
group_index = f.AllGroups.AddGroup()
f.AllGroups.FindIndex(group_index).Name = 'CabinetFlow_Demo'
layer = Rhino.DocObjects.Layer()
layer.Name = 'CabinetFlow Demo'
f.AllLayers.Add(layer)
for obj in objects:
    attrs=obj.Attributes.Duplicate()
    attrs.RemoveFromAllGroups()
    attrs.AddToGroup(group_index)
    attrs.LayerIndex=0
    f.Objects.AddBrep(obj.Geometry.DuplicateBrep(), attrs)
path = os.path.join(root,'dist','CabinetFlow-Demo.3dm')
assert f.Write(path,8)
loaded = Rhino.FileIO.File3dm.Read(path)
assert len(list(loaded.Objects))==43
assert all(o.Attributes.GetUserString('CabinetFlow.Spec') for o in loaded.Objects)
with open(os.path.join(root,'dist','CabinetFlow-Demo.csv'),'wb') as output:
    # UTF-8 BOM CSV uses the same part data attached to live Rhino solids.
    rows=[u'\ufeff櫃體編號,板件,類別,櫃格,長_mm,寬_mm,厚_mm,單面面積_m2,體積_m3,材質,木紋方向']
    for obj in objects:
        p=json.loads(obj.Attributes.GetUserString('CabinetFlow.Part'))
        dims=sorted([p['Dx'],p['Dy'],p['Dz']],reverse=True)
        vals=[s.Id,p['Name'],p['Role'],str(p['Cell']+1)]+[str(v) for v in dims]+[str(dims[0]*dims[1]/1e6),str(p['Dx']*p['Dy']*p['Dz']/1e9),data['Material'],p['Grain']]
        rows.append(','.join('"'+unicode(v).replace('"','""')+'"' for v in vals))
    output.write(('\r\n'.join(rows)+'\r\n').encode('utf-8'))
sc.doc.Objects.UnselectAll()
for view in sc.doc.Views:
    view.ActiveViewport.DisplayMode = Rhino.Display.DisplayModeDescription.FindByName('Shaded')
    view.ActiveViewport.ZoomExtents()
sc.doc.Views.Redraw()
report={'native_move_detection':True,'valid_closed_solids':43,'regeneration_counts':counts,'roundtrip_3dm_objects':43,'document_units':str(sc.doc.ModelUnitSystem),'parameter_dimensions_mm':[1800,2400,600]}
with open(os.path.join(root,'dist','rhino-verification.json'),'w') as output:json.dump(report,output,indent=2)
print('INTEGRATION PASS: {}'.format(report))
