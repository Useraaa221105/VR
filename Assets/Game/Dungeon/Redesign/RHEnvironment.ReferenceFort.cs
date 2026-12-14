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
                if(_atlas==null || Rooms.Length<4 || HasAuthoredKnightHall())return;
                Bounds hall=Rooms[0];
                foreach(var room in Rooms)
                    if((room.center-_atlasHall).sqrMagnitude<(hall.center-_atlasHall).sqrMagnitude)hall=room;
                if((hall.center-_atlasHall).sqrMagnitude>1.25f)return;

                KnightHallCarpet(hall);
            }

            void KnightHallCarpet(Bounds hall)
            {
                Vector3 P(float x,float y,float z)=>hall.center+new Vector3(x,y,z);
                var silk=new Color(.274f,.043f,.078f);
                var seam=new Color(.19f,.027f,.043f);
                var gold=new Color(.55f,.34f,.134f);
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
            }
        }
    }
}
