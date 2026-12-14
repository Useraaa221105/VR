using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Fits the retained ruin doorway collision envelope; no piece crosses its clear opening.
            bool RebuildRuinArch(MeshFilter source)
            {
                if(source.name!="ArchVoussoirs" || source.transform.parent?.name!="OldMasonryArch" ||
                   source.GetComponent<Collider>()!=null)return false;
                var m=_world.worldToLocalMatrix*source.transform.localToWorldMatrix;
                Vector3 P(float x,float y,float z)=>m.MultiplyPoint3x4(new Vector3(x,y,z));
                var lime=new Color(.65f,.60f,.43f);
                const float spring=2.04f, clear=1.48f, rise=.875f;
                // The mortar bed is continuous. The faces of the wedge stones sit just proud of it.
                Vector3 Rim(float a,float z,bool outer,float rebate=0f)=>P(
                    Mathf.Cos(a)*(clear+(outer?.365f:0)+rebate),spring+Mathf.Sin(a)*(rise+(outer?.312f:0)+rebate),z);
                void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ink)=>
                    CaveWater(a,b,c,d,ink,AtlasStone);
                for(int s=-1;s<=1;s+=2){
                    for(int i=0;i<5;i++){
                        float y=i*spring/5;
                        var tint=lime*(.79f+.15f*Mathf.Sin(21*i+s));
                        var off=Quaternion.LookRotation(m.MultiplyVector(Vector3.forward)).eulerAngles.y;
                        GrottoModel("floor_tile_small_broken_A",P(s*1.67f,y-.025f,0),
                            new Vector3(.37f,spring/5+.037f,.57f),off,tint,AtlasStone);
                    }
                    var yaw=Quaternion.LookRotation(m.MultiplyVector(Vector3.forward)).eulerAngles.y;
                    GrottoModel("floor_tile_small_broken_A",P(s*1.72f,-.015f,0),
                        new Vector3(.465f,.19f,.69f),yaw,lime,AtlasStone);
                    GrottoModel("floor_tile_small_broken_A",P(s*1.68f,spring-.092f,0),
                        new Vector3(.41f,.15f,.64f),yaw,lime*1.03f,AtlasStone);
                }
                const int stones=17;
                for(int i=0;i<stones;i++){
                    float a=i*Mathf.PI/stones,b=(i+1)*Mathf.PI/stones;
                    var ink=lime*(.84f+.18f*Mathf.Sin(i*2.7f));
                    Face(Rim(a,-.24f,false),Rim(a,.24f,false),Rim(b,.24f,false),Rim(b,-.24f,false),lime*.66f);
                    Face(Rim(a,-.24f,true),Rim(b,-.24f,true),Rim(b,.24f,true),Rim(a,.24f,true),lime*.78f);
                    foreach(int s in new[]{-1,1}){
                        Face(Rim(a,s*.219f,false),Rim(b,s*.219f,false),Rim(b,s*.219f,true),Rim(a,s*.219f,true),lime*.63f);
                        var aa=a+.0042f;var bb=b-.0042f;
                        float z=s*(i==8?.325f:.279f);
                        Face(Rim(aa,z,false,.009f),Rim(bb,z,false,.009f),Rim(bb,z,true),Rim(aa,z,true),i==8?lime*1.11f:ink);
                    }
                }
                return true;
            }

            // A rounded cast-iron bowl with lip, coal bed and intersecting flame backed
            // by the existing stone shelf. All parts share the batched scenic material.
            internal void AtlasBrazier(Vector3 sill,float scale)
            {
                var iron=new Color(.185f,.147f,.105f); var brass=new Color(.43f,.28f,.135f);
                Vector3 At(int n,float r,float y){
                    float a=n*Mathf.PI/6;
                    return sill+new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r)*scale;
                }
                for(int i=0;i<12;i++){
                    CaveWater(At(i,.23f,.025f),At(i+1,.23f,.025f),At(i+1,.48f,.25f),At(i,.48f,.25f),iron,AtlasStone);
                    CaveWater(At(i,.50f,.245f),At(i+1,.50f,.245f),At(i+1,.50f,.286f),At(i,.50f,.286f),brass,AtlasStone);
                    CaveWater(At(i,.50f,.286f),At(i+1,.50f,.286f),At(i+1,.41f,.286f),At(i,.41f,.286f),brass*.83f,AtlasStone);
                    CaveWater(At(i,.41f,.283f),At(i+1,.41f,.283f),At(i+1,.33f,.105f),At(i,.33f,.105f),iron*.56f,AtlasStone);
                }
                for(int i=0;i<6;i++){
                    float a=(i+.3f)*Mathf.PI/3;
                    var p=sill+new Vector3(Mathf.Cos(a)*.23f,.143f,Mathf.Sin(a)*.23f)*scale;
                    var e=new Vector3(.076f,0,.068f)*scale;
                    CaveWater(p-e,p+new Vector3(-e.x,0,e.z),p+e,p+new Vector3(e.x,0,-e.z),
                        new Color(.93f,.24f,.043f),AtlasEmber);
                }
                FarEmbers(sill+Vector3.up*(.20f*scale),Vector3.forward,Vector3.right,scale*.32f);
            }

            // The saved temple has short, solid columns; roof support stays
            // above head clearance and only bridges the existing footprints.
            internal void ConnectRuinsColonnade()
            {
                if(_atlas==null||Rooms.Length<=6)return;
                float SpringAt(float x)=>3.12f+2.08f*Mathf.Sqrt(Mathf.Clamp01(1-x*x/(3.72f*3.72f)));
                var columns=new System.Collections.Generic.List<Bounds>();
                foreach(var f in _world.GetComponentsInChildren<MeshFilter>(true)){
                    if(f.name!="WeatheredStoneColumn"||f.sharedMesh==null) continue;
                    var xf=_world.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var b=f.sharedMesh.bounds;
                    var cc=xf.MultiplyPoint3x4(b.center);
                    var top=xf.MultiplyPoint3x4(b.center+Vector3.up*b.extents.y).y;
                    var low=xf.MultiplyPoint3x4(b.center-Vector3.up*b.extents.y).y;
                    if(Mathf.Abs(cc.x-_atlasHall.x)>3.52f || Mathf.Abs(cc.z-_atlasHall.z)>3.40f || top<1.95f || top>3.9f)continue;
                    columns.Add(new Bounds(cc,new Vector3(1,top-low,1)));
                }
                foreach(var b in columns){
                    var cc=b.center; float corner=cc.x-_atlasHall.x;
                    var ink=new Color(.59f,.55f,.39f);
                    float roof=Mathf.Min(SpringAt(corner-.18f),SpringAt(corner+.18f));
                    float start=b.max.y-.15f;
                    if(roof<start+.15f)continue;
                    var p=new Vector3(cc.x,start,cc.z);
                    GrottoModel("pillar",p,new Vector3(.58f,roof-start+.04f,.57f),0,ink,AtlasStone);
                    GrottoModel("floor_tile_small_broken_A",p+Vector3.up*(roof-start-.13f),
                        new Vector3(.85f,.25f,.82f),0,ink*.97f,AtlasStone);
                    var wick=new Vector3(cc.x-Mathf.Sign(corner)*.35f,Mathf.Max(1.95f,start-.37f),cc.z);
                    GrottoModel("floor_tile_small_broken_A",wick-Vector3.up*.12f,new Vector3(.27f,.15f,.33f),0,ink*.70f,AtlasStone);
                    AtlasBrazier(wick,.35f);
                }
            }
        }
    }
}
