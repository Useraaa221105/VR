using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Atlas -4 entrance / shelter / three perches / overview.
            // Repeated landmarks connect each view without changing playable geometry.
            internal void DressWholeCity()
            {
                if(_atlas==null || Eye.z > -18f) return;
                var ash=new Color(.27f,.21f,.22f);
                var ashlar=new Color(.57f,.44f,.38f);
                var bronze=new Color(.48f,.31f,.20f);
                var roof=new Color(.25f,.28f,.29f);
                var inset=new Color(.86f,.36f,.084f);
                // High imperial rotunda above the existing, lower palace.
                // All foundations run down to the cliff, not floating above it.
                var c=new Vector3(-5.4f,30.1f,70.2f);
                CaveScan(c+new Vector3(0,-17,7),new Vector3(25,34,18),48,ash);
                const float radius=6.9f;
                void Ring(float y,float height,float rad,Color tint)
                {
                    CaveSkin((u,v)=>{float a=u*Mathf.PI*2;
                        return c+new Vector3(Mathf.Cos(a)*rad,y+v*height,Mathf.Sin(a)*rad);
                    },32,2,_=>tint,AtlasStone);
                }
                Ring(-25.8f,26.6f,6.12f,ashlar*.53f);
                Ring(-10.2f,.66f,6.46f,ashlar*.72f);
                Ring(-5.9f,.38f,6.50f,bronze);
                Ring(0,1.08f,7.23f,ashlar);
                Ring(.89f,1.01f,6.85f,ashlar*.77f);
                Ring(1.9f,4.52f,6.23f,ashlar*.68f);
                Ring(6.31f,.26f,7.05f,bronze);
                Ring(6.57f,.55f,7.14f,ashlar);
                for(int i=0;i<14;i++)
                {
                    float a=2*Mathf.PI*i/14;
                    var outward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var side=Vector3.Cross(Vector3.up,outward);
                    float yaw=Mathf.Atan2(outward.x,outward.z)*Mathf.Rad2Deg;
                    var sill=c+outward*6.53f+Vector3.up*2.19f;
                    GrottoModel("pillar",c+outward*6.16f+Vector3.down*10.0f,
                        new Vector3(.74f,10f,.74f),yaw,ashlar*.61f,AtlasStone);
                    GrottoModel("wall_archedwindow_open",sill,new Vector3(2.62f,4.13f,.61f),
                        yaw,ashlar,AtlasStone);
                    if(i%4!=3)
                    {
                        var light=sill-outward*.14f+Vector3.up*.29f;
                        CaveWater(light-side*.43f,light+side*.43f,light+side*.41f+Vector3.up*1.65f,
                            light-side*.41f+Vector3.up*1.65f,inset*(.60f+(i%3)*.14f),AtlasEmber);
                    }
                }
                Vector3 Dome(float u,float v)
                {
                    float a=u*Mathf.PI*2, t=Mathf.Clamp01(v)*Mathf.PI*.5f;
                    float r=radius*Mathf.Cos(t);
                    // Raised copper ribs break the large monotonous roof.
                    r*=1+.023f*Mathf.Pow(.5f+.5f*Mathf.Cos(a*16),3);
                    return c+new Vector3(r*Mathf.Cos(a),7.1f+5.33f*Mathf.Sin(t),r*Mathf.Sin(a));
                }
                CaveSkin(Dome,64,14,p=>
                {
                    float a=Mathf.Atan2(p.z-c.z,p.x-c.x);
                    float rib=Mathf.Pow(.5f+.5f*Mathf.Cos(a*16),4);
                    return Color.Lerp(roof,bronze,rib*.73f);
                },AtlasStone);
                Tube(c+Vector3.up*12.23f,c+Vector3.up*13.8f,.45f,.085f,bronze,10);

                for(int s=-1;s<=1;s+=2)
                {
                    // A lateral bridge under the cliffs, visible between cover pieces
                    // and behind the nests when looking outward. Beyond x=18 boundary.
                    float baseX=s*24.5f;
                    for(int i=0;i<6;i++)
                    {
                        float z=-11.2f+5.17f*i;
                        float x=baseX+s*(i*.52f+(s>0?1.5f:0));
                        float y=-3.6f+.54f*i;
                        float yaw=s*-83f;
                        var at=new Vector3(x,y,z);
                        StrataBlock(at-Vector3.up*1.95f,new Vector3(5.36f,4.3f,3.8f),ash,yaw);
                        GrottoModel("wall_doorway_sides",at,new Vector3(5.32f,5.92f,1.1f),
                            yaw,Color.Lerp(ashlar,bronze,.15f*(i%3)),AtlasStone);
                        if(i%3!=1)
                            FarEmbers(at+new Vector3(-s*.27f,.33f,.08f),Vector3.left*s,Vector3.forward,.43f+(i%2)*.13f);
                        if(i%2==0)
                        {
                            var high=at+new Vector3(s*1.4f,6.1f,.07f);
                            StrataBlock(high-Vector3.up*.27f,new Vector3(5.45f,.68f,3.7f),ashlar*.77f,yaw);
                            GrottoModel("wall_archedwindow_open",high,new Vector3(4.44f,3.68f,.89f),
                                yaw,ashlar*.76f,AtlasStone);
                        }
                    }
                    // Beyond every gallery, three separated fall lines in the dark rock,
                    // grounded into the ledge. Pure distance emissive, no damage surface.
                    for(int j=0;j<3;j++)
                    {
                        float x=s*(34.2f+3.1f*j), z=12.1f+5.7f*j;
                        var p=new Vector3(x,-4.5f,z);
                        CaveScan(p+new Vector3(s*2.1f,4.8f,1.3f),new Vector3(9.9f,14.4f,8.2f),
                            41+s*13*j,ash*.81f);
                        float h=6.75f+j*1.58f;
                        for(int k=0;k<8;k++)
                        {
                            Vector3 T(int step,float across)
                            {
                                float t=step/8f;
                                return p+new Vector3(-s*(3.25f+t*.3f),h*t,
                                    across*(.64f-.28f*t)+Mathf.Sin(t*4.8f+j)*.31f);
                            }
                            CaveWater(T(k,-.34f),T(k,.34f),T(k+1,.34f),T(k+1,-.34f),
                                inset*(.61f+.26f*Mathf.Sin(k*.66f+j)),AtlasEmber);
                        }
                    }
                }
            }
        }
    }
}