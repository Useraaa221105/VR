using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            internal void BuildAtlasShafts(int floor,RedesignView view)
            {
                if(_atlas==null || (floor!=1 && floor!=2 && floor!=3))return;
                if(floor==1 && (!OpenFirstFloor || Rooms.Length!=8))return;
                var shader=Resources.Load<Shader>("DungeonRedesign/AtlasLightShafts");
                if(shader==null||!shader.isSupported)return;
                if(floor==3){
                    bool centreExists=false;
                    foreach(var room in Rooms) if((room.center-_atlasHall).sqrMagnitude<1.25f)centreExists=true;
                    if(!centreExists)return;
                    if (_panorama != null)
                    {
                        if (_panorama.Shaft != null)
                        {
                            var shafts = Object.Instantiate(_panorama.Shaft, _host, false);
                            shafts.localPosition += _atlasHall;
                            shafts.name = _panorama.Shaft.name;
                        }
                        return;
                    }
                }
                var material=new Material(shader){name="Atlas - shaft scattering"};
                view?.OwnedMaterials.Add(material);
                var points=new List<Vector3>();var normals=new List<Vector3>();
                var uv=new List<Vector2>();var colors=new List<Color>();var triangles=new List<int>();
                void Shaft(Vector3 top,Vector3 foot,float small,float wide,Color color)
                {
                    const int sides=12, steps=6;
                    var tangent=(foot-top).normalized;
                    var x=Vector3.Cross(tangent,Vector3.forward).normalized;
                    var z=Vector3.Cross(tangent,x).normalized;
                    int first=points.Count;
                    for(int i=0;i<=steps;i++)for(int j=0;j<=sides;j++){
                        float t=i/(float)steps,a=j*Mathf.PI*2/sides;
                        var n=Mathf.Cos(a)*x+Mathf.Sin(a)*z;
                        points.Add(Vector3.Lerp(top,foot,t)+n*Mathf.Lerp(small,wide,t));
                        normals.Add(n);
                        uv.Add(new Vector2(t,j/(float)sides));colors.Add(color);
                    }
                    for(int i=0;i<steps;i++)for(int j=0;j<sides;j++){
                        var a=first+i*(sides+1)+j;var b=a+sides+1;
                        triangles.Add(a);triangles.Add(a+1);triangles.Add(b+1);
                        triangles.Add(a);triangles.Add(b+1);triangles.Add(b);
                    }
                }
                if(floor==1){
                    // Local volumetric shafts terminate within the existing room footprint.
                    // Geometry and sky stay untouched; the shader supports both XR eyes.
                    for(int i=0;i<Rooms.Length;i++){
                        if(i==4 || i==5 || i==6) continue;
                        var roomBounds=Rooms[i];
                        var foot=roomBounds.center+new Vector3(-.18f*roomBounds.extents.x,.04f,.24f*roomBounds.extents.z);
                        var top=foot+new Vector3(-2.50f,4.80f,1.50f);
                        float energy=i==0 || i==7 ? .060f : .042f;
                        Shaft(top,foot,.16f,.92f,new Color(1f,.83f,.52f,energy));
                        if(i==0 || i==2 || i==7)
                            Shaft(top+new Vector3(.30f,0,.24f),foot+new Vector3(.88f,0,.54f),.085f,.37f,
                                new Color(1f,.90f,.64f,energy*.68f));
                    }
                }else if(floor==2){
                    Vector3 P(float x,float y,float z)=>_atlasHall+new Vector3(x,y,z);
                    // Slant each pair towards the same world-space breaks
                    // in the canopy as the patterned light on the paving.
                    for(int i=0;i<Rooms.Length;i++){
                        if(i==6) continue;
                        var foot=Rooms[i].center+new Vector3(1.33f,.08f,-.88f);
                        var top=foot+new Vector3(-5.5f,10.75f,2.23f);
                        Shaft(top,foot,.16f,.92f,new Color(1f,.79f,.40f,.072f));
                        Shaft(top+new Vector3(.57f,.28f,.42f),foot+new Vector3(1.02f,0,.76f),
                            .082f,.33f,new Color(1f,.87f,.57f,.056f));
                    }
                    Shaft(P(-1.78f,5.87f,-.50f),P(1.35f,.04f,1.34f),.21f,.66f,new Color(1f,.79f,.43f,.095f));
                    Shaft(P(-1.10f,5.88f,.09f),P(2.06f,.04f,2.77f),.14f,.39f,new Color(.99f,.87f,.62f,.074f));
                    Shaft(P(-1.52f,5.84f,-1.24f),P(.81f,.08f,.48f),.088f,.32f,new Color(.86f,.91f,.59f,.059f));
                }else{
                    Vector3 P(float x,float y,float z)=>_atlasHall+new Vector3(x,y,z);
                    Shaft(P(.04f,7.19f,1.0f),P(-1.9f,.06f,2.7f),.18f,.76f,new Color(.35f,.61f,1f,.105f));
                    Shaft(P(.50f,7.20f,.75f),P(-.28f,.06f,2.2f),.13f,.46f,new Color(.61f,.72f,1f,.083f));
                }
                var mesh=new Mesh{name=floor==1?"F1 interior - warm volumetric shafts":"Atlas - anchored light shafts"};
                mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);
                mesh.SetTriangles(triangles,0);view?.Meshes.Add(mesh);
                var go=new GameObject(mesh.name);
                go.transform.SetParent(_host,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            }
        }
    }
}
