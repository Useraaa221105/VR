using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {

            void BuildAshenHillsides()
            {
                var shade = new Color(.22f,.19f,.22f);
                var shale = new Color(.33f,.28f,.30f);
                var brick = new Color(.46f,.34f,.29f);
                var roof = new Color(.22f,.19f,.22f);
                var flame = new Color(.78f,.31f,.078f);
                // Only the visible hillsides above the arena's north skyline.
                // All terraced retaining walls descend into scanned bedrock.
                for (int s=-1;s<=1;s+=2)
                {
                    CaveScan(new Vector3(s*46,-2,67+s*3),
                        new Vector3(36,38,33),s*32,shade);
                    CaveScan(new Vector3(s*61,-4,81-s*3),
                        new Vector3(35,51,43),-s*31,shale);
                    CaveScan(new Vector3(s*31,-8,58+s*3),
                        new Vector3(20,25,26),s*86,shade*.86f);
                    for(int i=0;i<4;i++)
                    {
                        float x=s*(25.4f+i*5.5f);
                        float z=49.0f+i*2.7f+s*2f;
                        float y=9.6f+i*2.9f+(s>0?1.6f:0);
                        float yaw=-s*(14+4*i);
                        var q=Quaternion.Euler(0,yaw,0);
                        Vector3 P(float hx,float hy,float hz)=>new Vector3(x,y,z)+q*new Vector3(hx,hy,hz);
                        float h=4.8f+(i%3)*1.12f;
                        var tone=Color.Lerp(shale,brick,.52f+(i%2)*.24f);
                        float thick=6.9f+i*.55f;
                        // Masonry visible beneath each house supports the rows
                        // even where the scanned cliff breaks away.
                        StrataBlock(P(0,(-12-y)*.5f,.45f),new Vector3(6.6f,y+12,thick),shade,yaw);
                        StrataBlock(P(0,-.17f,-.15f),new Vector3(7.05f,.36f,thick+.26f),tone,yaw);
                        StrataBlock(P(0,h*.5f,0),new Vector3(4.72f,h,4.27f),tone,yaw);
                        // Broken alternating gables keep the roofs recognizable.
                        Prism(P(0,h+1.07f,.02f),new Vector3(5.15f,2.25f,4.75f),roof,yaw);
                        StrataBlock(P((i%2==0?1:-1)*1.25f,h+1.51f,.69f),new Vector3(.69f,2.45f,.85f),shade,yaw);
                        for(int k=-1;k<=1;k+=2)
                        {
                            float wx=k*1.10f, wy=h*.60f, wz=-2.18f;
                            // Recesses with jambs / stone sill, not lit wall boxes.
                            StrataBlock(P(wx,wy,wz),new Vector3(.85f,1.58f,.07f),shade*.66f,yaw);
                            StrataBlock(P(wx,wy-.82f,wz-.14f),new Vector3(1.05f,.14f,.39f),tone,yaw);
                            StrataBlock(P(wx,wy+.78f,wz-.105f),new Vector3(1.19f,.27f,.34f),tone,yaw);
                            if((i+k+s)%3!=0)
                                CaveWater(P(wx-.24f,wy-.56f,wz-.06f),P(wx+.24f,wy-.56f,wz-.06f),
                                    P(wx+.24f,wy+.43f,wz-.06f),P(wx-.24f,wy+.43f,wz-.06f),
                                    flame*(.58f+.08f*i),AtlasEmber);
                        }
                    }
                }
            }
            // Atlas 51, 53 & 58: paired ruined galleries framing the arena;
            // clear eyes on the centre avenue, warm flues low on broken stone.
            internal void DressPolishedCity()
            {
                if (_atlas == null) return;
                BuildAshenHillsides();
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
