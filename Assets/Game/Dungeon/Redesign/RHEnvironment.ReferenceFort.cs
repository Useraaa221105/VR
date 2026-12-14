using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Call for floor 3 after PolishFortress and before Flush.
            internal void DressReferenceKnightHall()
            {
                if(_atlas==null || Rooms.Length<4)return;
                Bounds hall=Rooms[0];
                foreach(var room in Rooms)
                    if((room.center-_atlasHall).sqrMagnitude<(hall.center-_atlasHall).sqrMagnitude)hall=room;
                if((hall.center-_atlasHall).sqrMagnitude>1.25f)return;

                Vector3 P(float x,float y,float z)=>hall.center+new Vector3(x,y,z);
                var stone=new Color(.40f,.48f,.59f);
                var trim=new Color(.59f,.61f,.63f);
                var silk=new Color(.274f,.043f,.078f);
                var seam=new Color(.19f,.027f,.043f);
                var gold=new Color(.55f,.34f,.134f);
                var glow=new Color(1f,.54f,.15f);
                const float textile=.907f;
                void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tone,float role=textile)
                    =>CaveWater(a,b,c,d,tone,role);
                void Floor(float x,float z,float w,float h,float y,Color tone)
                    =>Face(P(x-w/2,y,z-h/2),P(x-w/2,y,z+h/2),P(x+w/2,y,z+h/2),P(x+w/2,y,z-h/2),tone);
                void Jewel(float x,float z,float rx,float rz,Color tone)
                    =>Face(P(x-rx,.024f,z),P(x,.024f,z+rz),P(x+rx,.024f,z),P(x,.024f,z-rz),tone);
                float length=hall.extents.z*2-.85f, w=Mathf.Min(1.47f,hall.extents.x*.32f);
                for(int n=0;n<12;n++){
                    float l=length/12;
                    float z=-length/2+(n+.5f)*l;
                    Floor(0,z,w*2,l,.014f,Color.Lerp(silk,seam,.20f+.15f*Mathf.Sin(n*1.3f)));
                    foreach(int side in new[]{-1,1}){
                        Floor(side*(w-.10f),z,.035f,l,.020f,gold);
                        Floor(side*(w-.24f),z,.022f,l,.020f,gold*.82f);
                        Jewel(side*(w-.17f),z,.047f,.26f,gold*.9f);
                    }
                }
                foreach(float z in new[]{-length*.33f,0,length*.33f}){
                    Jewel(0,z,.62f,.70f,gold*.77f);
                    Face(P(-.38f,.026f,z),P(0,.026f,z+.47f),P(.38f,.026f,z),P(0,.026f,z-.47f),silk);
                    Face(P(-.22f,.029f,z),P(0,.029f,z+.24f),P(.22f,.029f,z),P(0,.029f,z-.24f),gold);
                }
                for(int i=-1;i<=1;i+=2)
                    Floor(0,i*(length/2-.055f),w*2,.055f,.021f,gold);

                float radius=hall.extents.x-.57f;
                float spring=4.48f;
                for(int bay=0;bay<3;bay++){
                    float z=(bay-1)*hall.extents.z*.52f;
                    Vector3 Arc(float a,float z0,float offset=0)
                        =>P(-(radius+offset)*Mathf.Cos(a),spring+(1.54f+offset)*Mathf.Sin(a),z0);
                    for(int i=0;i<17;i++){
                        float a=(i+.023f)*Mathf.PI/17,b=(i+.977f)*Mathf.PI/17;
                        var tint=Color.Lerp(stone,trim,.44f+.19f*Mathf.Sin(i*2.7f+bay));
                        Face(Arc(a,z-.22f),Arc(a,z+.22f),Arc(b,z+.22f),Arc(b,z-.22f),tint,AtlasStone);
                        Face(Arc(a,z-.22f),Arc(b,z-.22f),Arc(b,z-.22f,.22f),Arc(a,z-.22f,.22f),tint,AtlasStone);
                        Face(Arc(a,z+.22f,.22f),Arc(b,z+.22f,.22f),Arc(b,z+.22f),Arc(a,z+.22f),tint,AtlasStone);
                    }
                    foreach(int side in new[]{-1,1}){
                        // Side piers and lamps occupy the wall-side strips;
                        // there are no props on the aisle or portals.
                        float x=side*radius;
                        GrottoModel("pillar",P(x,.006f,z),new Vector3(.31f,spring,.48f),0,stone,AtlasStone);
                        GrottoModel("floor_tile_small_broken_A",P(x,.08f,z),new Vector3(.57f,.21f,.66f),0,trim,AtlasStone);
                        GrottoModel("floor_tile_small_broken_A",P(x,4.23f,z),new Vector3(.54f,.21f,.66f),0,trim,AtlasStone);
                        var bracket=P(x-side*.22f,2.0f,z-.11f);
                        GrottoModel("floor_tile_small_broken_A",bracket-Vector3.up*.12f,new Vector3(.34f,.18f,.39f),0,
                            new Color(.52f,.37f,.16f),AtlasStone);
                        FarEmbers(bracket+Vector3.up*.12f,Vector3.right,-Vector3.forward,.21f);
                    }
                }
            }
        }
    }
}
