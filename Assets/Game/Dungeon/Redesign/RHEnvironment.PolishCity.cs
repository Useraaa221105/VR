using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Atlas 51, 53 & 58: paired ruined galleries framing the arena;
            // clear eyes on the centre avenue, warm flues low on broken stone.
            internal void DressPolishedCity()
            {
                if (_atlas == null) return;
                var ash = new Color(.40f,.32f,.31f);
                var slate = new Color(.21f,.18f,.22f);
                var lintel = new Color(.66f,.49f,.40f);
                var fire = new Color(1.0f,.36f,.076f);

                for(int s=-1;s<=1;s+=2)
                {
                    var q=Quaternion.Euler(0,-s*16f,0);
                    var anchor=new Vector3(s*12.3f,-1.7f,25.25f);
                    var front=q*Vector3.back;
                    var tangent=q*Vector3.right;
                    Vector3 P(float x,float y,float z)=>anchor+q*new Vector3(s*x,y,z);
                    // Continuous footings with a shallow front buttress. No
                    // visual additions within z <= 18 (the playable arena).
                    StrataBlock(P(0,.18f,.12f),new Vector3(7.7f,.74f,3.8f),slate,-s*16f);
                    StrataBlock(P(0,.58f,-1.08f),new Vector3(7.35f,.27f,1.08f),ash,-s*16f);
                    StrataBlock(P(0,.74f,-1.40f),new Vector3(6.88f,.18f,.56f),lintel*.75f,-s*16f);
                    // A broken gallery rather than another duplicate doorway.
                    for(int i=0;i<3;i++)
                    {
                        var baseAt=P(-2.56f+2.56f*i,.55f,.21f);
                        GrottoModel("pillar",baseAt,new Vector3(.65f,i==0?2.36f:4.65f,.73f),
                            -s*16,Color.Lerp(ash,lintel,.35f+i*.12f),AtlasStone);
                    }
                    GrottoModel("wall_archedwindow_open",P(1.26f,3.41f,.21f),
                        new Vector3(2.98f,2.52f,.67f),-s*16f,lintel,AtlasStone);
                    GrottoModel("wall_cracked",P(-1.86f,.55f,.64f),
                        new Vector3(1.44f,2.08f,.48f),-s*16f,ash,AtlasStone);
                    // Glowing material beneath a cracked sill; no fake
                    // walkable bridge, trigger, point light or damage volume.
                    var foot=P(.9f,.73f,-1.29f);
                    FarEmbers(foot,front,tangent,.44f);
                    for(int i=0;i<4;i++)
                    {
                        var p=P(-2.54f+i*.72f,.71f,-1.76f);
                        var a=tangent*(.20f+i*.018f);
                        var n=front*(.035f+i*.009f);
                        CaveWater(p-a-n,p+a-n,p+a+n,p-a+n,fire*(.62f+i*.12f),AtlasEmber);
                    }
                }
            }
        }
    }
}