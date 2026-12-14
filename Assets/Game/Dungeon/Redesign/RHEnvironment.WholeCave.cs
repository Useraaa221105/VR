using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            readonly Vector4[] _wholeCaveLanterns = new Vector4[8];

            internal void DressWholeAtlasCave()
            {
                if(!OpenFirstFloor) return;
                Vector3[] directions={Vector3.right,Vector3.left,Vector3.right,Vector3.forward,
                    Vector3.forward,Vector3.left,Vector3.left,Vector3.left};
                var wetStone=new Color(.64f,.72f,.60f);
                var paleStone=new Color(.77f,.82f,.72f);
                var caveRock=new Color(.13f,.23f,.22f);

                for(int i=0;i<8;i++){
                    var r=Rooms[i]; var f=directions[i]; var s=Vector3.Cross(Vector3.up,f);
                    float edge=Mathf.Abs(f.x)>.5f?r.extents.x:r.extents.z;
                    var rim=r.center+f*edge;
                    float yaw=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
                    Vector3 P(float x,float y,float z)=>rim+s*x+f*z+Vector3.up*y;

                    // Light marks a founded stone pier, never the walkable centre or a doorway.
                    float side=(i==1||i==4||i==6)?-1:1;
                    float x=side*(i==4?4.7f:2.5f);
                    var foot=P(x,-1.62f,i==4?1.80f:.76f);
                    var cap=foot+Vector3.up*2.50f;
                    GrottoModel("pillar",foot,new Vector3(.65f,2.52f,.70f),yaw,wetStone,PilotMasonry);
                    GrottoModel("floor_tile_small_broken_A",cap-Vector3.up*.08f,new Vector3(.53f,.16f,.48f),yaw,paleStone,PilotMasonry);
                    var copper=new Color(.112f,.086f,.050f);
                    var flame=new Color(1.42f,.62f,.135f);
                    Vector3 V(float dx,float dy,float dz)=>cap+s*dx+Vector3.up*dy+f*dz;
                    for(int n=-1;n<=1;n+=2)for(int m=-1;m<=1;m+=2)
                        Tube(V(n*.115f,.04f,m*.104f),V(n*.094f,.32f,m*.086f),.017f,.017f,copper,4);
                    GrottoModel("floor_tile_small_broken_A",cap+Vector3.up*.31f,new Vector3(.29f,.08f,.27f),yaw,wetStone,PilotMasonry);
                    CaveWater(V(-.105f,.07f,0),V(.105f,.07f,0),V(.063f,.30f,0),V(-.059f,.30f,0),flame,AtlasEmber);
                    CaveWater(V(0,.07f,.095f),V(0,.07f,-.095f),V(0,.30f,-.061f),V(0,.30f,.059f),flame,AtlasEmber);
                    var light=_world.TransformPoint(cap+Vector3.up*.20f);
                    _wholeCaveLanterns[i]=new Vector4(light.x,light.y,light.z,i==6?.72f:1f);

                    // Reference foreplanes: asymmetric rock ribs carved from the same
                    // bed as the near bank; the upper edge leaves the vista open.
                    if(i==3||i==5||i==7){
                        float bank=(i==3||i==7)?1:-1;
                        CaveScan(P(bank*(i==2?7.2f:6.25f),-1.82f,i==5?7.95f:5.48f),
                            new Vector3(i==5?8.4f:6.65f,i==5?12.4f:9.55f,7.25f),yaw+bank*31,caveRock);
                    }
                    // Silt collects by the masonry. Small groups grow only on that sill.
                    if(i!=6&&i!=4){
                        var shelf=P(x+side*.96f,-1.67f,1.27f);
                        GrottoModel("floor_tile_small_broken_A",shelf,new Vector3(1.83f,1.53f,1.29f),yaw+34*side,wetStone,PilotMasonry);
                        void Cap(float dx,float dz,float h,float w,float hue) =>
                            GrottoModel("fungus_inkcap",shelf+s*dx+f*dz+Vector3.up*1.25f,new Vector3(w,h,w*.92f),
                                yaw+dx*57,new Color(hue,.56f,0),PilotFungus);
                        Cap(-.31f,-.07f,.62f,.48f,.25f);
                        Cap(.16f,.04f,.47f,.37f,.33f);
                        Cap(.03f,-.18f,.31f,.29f,.53f);
                    }
                }
            }
        }
    }
}
