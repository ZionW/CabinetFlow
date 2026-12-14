using Rhino;
using Rhino.DocObjects;
using System.Drawing;

namespace CabinetFlow;

internal static class CabinetLayers
{
    internal static int Get(RhinoDoc doc,string role,bool plan,bool separate)
    {
        const string root="CabinetFlow";
        int parent=doc.Layers.FindByFullPath(root,-1);
        if(parent<0)parent=doc.Layers.Add(root,Color.Tan);
        string path=root;
        if(!plan&&separate){
            path+="::3D";
            int model=doc.Layers.FindByFullPath(path,-1);
            if(model<0)model=doc.Layers.Add(new Layer{Name="3D",ParentLayerId=doc.Layers[parent].Id,Color=Color.Tan});
            parent=model;
        }
        int index=doc.Layers.FindByFullPath(path+"::"+role,-1);
        if(index<0)index=doc.Layers.Add(new Layer{
            Name=role,ParentLayerId=doc.Layers[parent].Id,Color=plan?Color.SlateGray:Color.Tan
        });
        if(index<0||doc.Layers[index].IsLocked)throw new InvalidOperationException($"請確認 {role} 圖層可編輯。");
        var layer=doc.Layers[index];
        if(separate&&!doc.IsHeadless){
            bool changed=false;
            foreach(var view in doc.Views){
                if(view is Rhino.Display.RhinoPageView)continue;
                var vp=view.ActiveViewport;
                var direction=vp.CameraDirection;
                direction.Unitize();
                bool top=vp.IsParallelProjection&&direction.Z<-.99999;
                if(layer.PerViewportIsVisible(vp.Id)==(plan==top))continue;
                layer.SetPerViewportVisible(vp.Id,plan==top);
                changed=true;
            }
            if(changed)doc.Layers.Modify(layer,index,true);
        }
        return index;
    }
}
