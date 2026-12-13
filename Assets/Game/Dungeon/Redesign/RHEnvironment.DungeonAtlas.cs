using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const float AtlasStone=.816f, AtlasPaving=.823f, AtlasEmber=.838f;
            MaterialPropertyBlock _atlas;

            internal void SetAtlas(int floor)
            {
                Texture2D Load(string name)=>Resources.Load<Texture2D>(PilotAssets+name);
                var wall=Load("wall_albedo");var paving=Load("floor_albedo");
                if(wall==null||paving==null)return;
                _atlas=new MaterialPropertyBlock();
                _atlas.SetFloat("_AtlasFloor",floor);
                _atlas.SetVector("_AtlasOrigin",_world.TransformPoint(C));
                _atlas.SetTexture("_GrottoWall",wall);
                _atlas.SetTexture("_GrottoFloor",paving);
                var wallNormal=Load("wall_normal");var floorNormal=Load("floor_normal");var rock=Load("rock_albedo");
                if(wallNormal!=null)_atlas.SetTexture("_GrottoWallNormal",wallNormal);
                if(floorNormal!=null)_atlas.SetTexture("_GrottoFloorNormal",floorNormal);
                if(rock!=null)_atlas.SetTexture("_GrottoRock",rock);
                Vector3 Site(float x,float y,float z)=>_world.TransformPoint(new Vector3(x,y,z));
                var r=Rooms.Length>4?Rooms[4]:Rooms[0];
                Vector3 a=Site(r.center.x-3.65f,2.6f,r.center.z+3.8f);
                Vector3 b=Site(r.center.x+4.7f,2.15f,r.center.z+7.7f);
                Vector3 c=Site(Eye.x+2.5f,2.4f,Eye.z+4);
                if(floor==2){a=Site(r.center.x-4.5f,5.4f,r.center.z+7);b=Site(C.x+6.6f,8.4f,Max.z+25);c=Site(Eye.x-3,3,Eye.z+3.8f);}
                if(floor==3){a=Site(C.x-7,3.1f,Max.z+6);b=Site(C.x+4,7.7f,Max.z+21);c=Site(Eye.x+3,2.4f,Eye.z+3.4f);}
                if(floor==4){a=Site(-13,.7f,24);b=Site(13,-2.6f,30);c=Site(-8,2f,-13);}
                _atlas.SetVector("_AtlasA",a);_atlas.SetVector("_AtlasB",b);_atlas.SetVector("_AtlasC",c);
            }

            void BindAtlas(MeshRenderer renderer)
            {
                if(_atlas==null)return;
                renderer.SetPropertyBlock(_atlas);
            }

            bool AtlasOriginal(MeshFilter filter, MeshRenderer render, int floor, RedesignView view)
            {
                if(_atlas==null) return false;
                var name=filter.name;
                var parent=filter.transform.parent;
                bool room=parent!=null&&(parent.name.StartsWith("Room_")||parent.name.StartsWith("FortressRoom_")||
                    parent.name.StartsWith("Corridor_")||parent.name.StartsWith("FortressPassage_")||parent.name.StartsWith("F2_Room_"));
                if(floor==2&&room&&(name=="BroadGroundLeaves"||name=="SmallOchreFlowers"||name=="IrregularMossPatch")&&
                    filter.GetComponent<Collider>()==null)
                { view.Hidden.Add(render);return true; }
                bool paving=floor==2&&(name=="BrokenPavingOverSoftEarth"||name=="EarthAndStoneFoundation");
                paving|=(floor==3&&room||floor==4)&&name=="Floor"&&filter.GetComponent<Collider>()!=null;
                paving |= floor==4 && parent!=null && (parent.name=="Брусчатка площади"||parent.name=="Камень мостовой") && (name=="Limestone"||name=="BlueMortar");
                bool outerColumn=floor==4&&parent!=null&&(parent.name=="MassiveWallColumn"||parent.name=="Кольцевая башня с проломами") && filter.GetComponent<Collider>()==null;
                outerColumn|=floor==2&&room&&name=="WeatheredStoneColumn"&&filter.GetComponent<Collider>()==null;
                if(!paving&&!outerColumn) return false;
                var mesh=filter.sharedMesh;
                if(mesh==null||!mesh.isReadable)return false;
                var m=_world.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var nmat=m.inverse.transpose;
                var p=mesh.vertices;var n=mesh.normals;var idx=mesh.triangles;
                if(idx.Length<3)return false;
                for(int i=0;i<p.Length;i++)p[i]=m.MultiplyPoint3x4(p[i]);
                for(int i=0;i<n.Length;i++)n[i]=nmat.MultiplyVector(n[i]).normalized;
                var ink=floor==2?new Color(.77f,.72f,.58f,AtlasPaving):floor==3?
                    new Color(.49f,.57f,.68f,AtlasPaving):new Color(.76f,.56f,.44f,AtlasPaving);
                if(outerColumn) ink=floor==2?new Color(.69f,.65f,.48f,AtlasStone):new Color(.53f,.46f,.44f,AtlasStone);
                if(floor==4&&paving&&name=="BlueMortar")ink=new Color(.44f,.43f,.40f,AtlasPaving);
                bool haveN=n.Length==p.Length;
                for(int i=0;i+2<idx.Length;i+=3){
                    int a=idx[i],b=idx[i+1],c=idx[i+2];
                    CaveTriangle(p[a],p[b],p[c],haveN?n[a]:Vector3.zero,haveN?n[b]:Vector3.zero,haveN?n[c]:Vector3.zero,ink,ink,ink);
                }
                view.Hidden.Add(render);
                return true;
            }

            internal void FarEmbers(Vector3 foot,Vector3 n,Vector3 tangent,float scale)
            {
                var fire=new Color(.88f,.30f,.060f);
                for(int j=0;j<5;j++){
                    float x=(j-2)*.40f*scale;
                    var p=foot+tangent*x;
                    float h=(1.31f+.66f*Mathf.Sin(j*1.8f+1f))*scale;
                    var top=p+Vector3.up*h+tangent*.24f*scale;
                    var late=Vector3.Lerp(p,top,.55f)+n*.15f;
                    float w=(.15f+.052f*(j%2))*scale;
                    CaveWater(p-tangent*w,p+tangent*w,late+tangent*w*.21f,top,fire,AtlasEmber);
                    CaveWater(p-n*w,top,late+n*w*.33f,p+n*w,new Color(.77f,.21f,.066f),AtlasEmber);
                }
            }

            internal void AtlasDistrict(int floor)
            {
                if(_atlas==null)return;
                var arch="wall_doorway_sides";
                var pier="pillar";
                var fragment="wall_cracked";
                var r=Rooms.Length>4?Rooms[4]:Rooms[0];
                var x=r.center.x;var z=r.max.z;
                if(floor==1&&HasReferencePilot){
                    // Recessed shore lights and the surviving resort of the flooded viaduct.
                    var ink=new Color(.54f,.74f,.69f);
                    GrottoModel(arch,new Vector3(x-13.4f,-2.25f,z+29.6f),new Vector3(6.86f,5.18f,1.58f),-11,ink,AtlasStone);
                    GrottoModel(arch,new Vector3(x-20.1f,-2.2f,z+31.1f),new Vector3(6.65f,5.0f,1.58f),-11,ink,AtlasStone);
                    CaveScan(new Vector3(x-20.5f,-4.2f,z+31.5f),new Vector3(14,3.8f,5.6f),-11,new Color(.23f,.33f,.30f));
                }
                if(floor==2){
                    // Stepped cloister ruins at the side of the terrace, tangent to the existing route.
                    var ink=new Color(.72f,.71f,.50f);
                    for(int i=0;i<3;i++){
                        var at=new Vector3(x-12.8f-i*4.4f,-2.9f-i*.71f,z+5.7f+i*5.37f);
                        GrottoModel(arch,at,new Vector3(5.43f,5.29f+i*.79f,1.66f),41,ink,AtlasStone);
                        CaveScan(at+new Vector3(0,-2f,.36f),new Vector3(7.1f,2.7f,6),41,new Color(.36f,.41f,.25f));
                    }
                    GrottoModel(pier,new Vector3(x+9,-2.15f,z+6.39f),new Vector3(1.17f,4.28f,1.24f),-14,ink,AtlasStone);
                    GrottoModel(fragment,new Vector3(x+11,-2.18f,z+5.8f),new Vector3(3.4f,3.35f,1.61f),23,ink,AtlasStone);
                }
                if(floor==3){
                    // Arcades along the moat and a warm gate against blue clerestory stone.
                    var ink=new Color(.66f,.72f,.82f);
                    float axis=Mathf.Lerp(C.x,Eye.x,.48f);
                    for(int side=-1;side<=1;side+=2){
                        for(int j=0;j<3;j++)
                            GrottoModel(arch,new Vector3(axis+side*(9.4f+5.6f*j),-2.2f,Max.z+10.7f+1.84f*j),new Vector3(5.57f,6.85f,2.35f),side*-18,ink,AtlasStone);
                        FarEmbers(new Vector3(axis+side*4.8f,.20f,Max.z+11.15f),Vector3.forward,Vector3.right,.28f);
                    }
                }
                if(floor==4){
                    // Broken atrium framing the palace and heat below (strictly outside the arena).
                    var ink=new Color(.82f,.51f,.39f);
                    for(int side=-1;side<=1;side+=2){
                        GrottoModel(arch,new Vector3(side*14.6f,-2.18f,29.1f),new Vector3(8.9f,7.6f,2.63f),side*-18,ink,AtlasStone);
                        GrottoModel(fragment,new Vector3(side*19.65f,-2.38f,33.2f),new Vector3(5.4f,5.14f,2.05f),side*13,ink,AtlasStone);
                        for(int j=0;j<3;j++)FarEmbers(new Vector3(side*(11.2f+j*4.39f),-.2f+j*.16f,25.6f+j*4.52f),Vector3.forward,Vector3.right,.28f+j*.11f);
                    }
                }
            }
        }
    }
}
