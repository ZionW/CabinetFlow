# Rhino 8: RunPythonScript this file to load the adjacent compiled plug-in.
import os
import Rhino
path = os.path.join(os.path.dirname(__file__), 'dist', 'CFStudio.rhp')
result = Rhino.PlugIns.PlugIn.LoadPlugIn(path)
print('CFStudio load result: {}'.format(result))
