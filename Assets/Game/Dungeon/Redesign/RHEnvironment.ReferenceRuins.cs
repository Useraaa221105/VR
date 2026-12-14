using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            internal void DressReferenceRuins()
            {
                if (Rooms.Length != 8 || _atlas == null) return;
                var room = Rooms[6];
                var stone = new Color(.65f,.59f,.39f);
                var edgeStone = new Color(.80f,.69f,.46f);
                var moss = new Color(.35f,.40f,.17f);
                var green = new Color(.53f,.57f,.23f);
                var basin = new Color(.22f,.46f,.33f);
                Vector3 P(float x,float y,float z)=>new Vector3(room.max.x+x,y,room.center.z+z);
                void Stone(string id,float x,float y,float z,float w,float h,float d,float yaw,Color c,float roll=0)
                    =>GrottoModel(id,P(x,y,z),new Vector3(w,h,d),yaw,c,AtlasStone,roll);
                void Arcade(float x,float z,float floor,float halfSpan,float rise,int n)
                {
                    float spring=rise*.57f, arch=rise-spring;
                    for(int s=-1;s<=1;s+=2){
                        float pier=z+s*halfSpan;
                        Stone("floor_tile_small_broken_A",x,floor-.13f,pier,1.56f,.40f,1.5f,90,stone);
                        Stone("pillar",x,floor+.12f,pier,.91f,spring,1.08f,90,stone);
                        Stone("floor_tile_small_broken_A",x,floor+spring-.04f,pier,1.14f,.22f,1.26f,90,edgeStone);
                        NatureIvy(this,P(x-.44f,floor+spring+.08f,pier-.11f),1.85f+.31f*(n%2),moss,green,n*31+s);
                    }
                    for(int j=0;j<12;j++){
                        float a=(j+.50f)*Mathf.PI/12f;
                        Stone("floor_tile_small_broken_A",x,floor+spring+arch*Mathf.Sin(a)-.20f,
                            z-halfSpan*Mathf.Cos(a),.62f,.47f,1.01f,90,j%3==0?edgeStone:stone,90-a*Mathf.Rad2Deg);
                    }
                    NatureIvy(this,P(x-.55f,floor+rise-.13f,z+.87f),.95f,moss,green,n+29);
                }
                // East of the existing wall and every real room/corridor. The
                // nearest arcade is a reveal, not a functional entrance.
                CaveScan(P(3.55f,-5.22f,-.2f),new Vector3(6.75f,5.25f,11.02f),23,moss);
                Arcade(2.40f,-.82f,.12f,2.38f,4.32f,1);
                Arcade(6.18f,.18f,-.14f,2.42f,3.98f,2);
                for(int j=0;j<4;j++){
                    float z=-4.15f+j*.61f;
                    Stone("wall_cracked",2.4f,.13f,z,.68f,.44f,.53f,90,stone,j%2==0?3:-4);
                }

                // Separate elevated terraces with founded paving, little
                // open channels and flowing water down towards the lower basin.
                void Bank(float x,float y,float z,float width,float depth,int n){
                    CaveScan(P(x,y-4.25f,z),new Vector3(depth,4.30f,width),n*33,moss*.93f);
                    // Close the exposed end of the suspended spillway, as seen
                    // looking back from the nest, with a retained stone abutment.
                    Stone("wall_cracked",x,y-4.17f,z-width*.45f,depth+.02f,4.20f,.89f,0,stone*.78f);
                    for(int j=-2;j<=2;j++)
                        Stone("floor_tile_small_broken_A",x,y-.33f,z+j*width*.17f,width*.26f,.36f,depth*.77f,
                            90+j*2,j%2==0?stone:edgeStone*.87f);
                }
                Bank(9.80f,-1.28f,2.18f,9.3f,4.9f,3);
                Bank(14.55f,.39f,2.93f,10.6f,4.83f,6);
                Bank(20.20f,2.02f,3.53f,10.7f,5.24f,7);
                Arcade(20.75f,4.53f,2.03f,2.68f,5.49f,3);
                Stone("wall_cracked",20.61f,2.02f,8.08f,2.2f,3.3f,1.12f,87,stone);
                void Water(float a,float z0,float wy,float b,float z1)
                    => NatureWater(this,P(a,wy,z0).x,wy,P(a,wy,z0).z,P(b,wy,z1).x,P(b,wy,z1).z,basin);
                Water(6.8f,-1.4f,-1.22f,11.56f,4.36f);
                Water(11.9f,-.75f,.45f,16.71f,5.25f);
                Water(16.92f,1.35f,2.08f,20.06f,5.82f);
                void Spill(float source,float sink,float top,float bottom,float z,float width)
                {
                    float tip=width*.53f;
                    var foam=new Color(.22f,.46f,.32f,.647f);
                    var quiet=new Color(.22f,.46f,0,.647f);
                    var impact=P(sink-.08f,bottom+.012f,z);
                    for(int i=0;i<16;i++){
                        Vector3 Rim(int j){
                            float angle=j*Mathf.PI*2/16;
                            return impact+new Vector3(.43f*Mathf.Cos(angle),0,tip*Mathf.Sin(angle));
                        }
                        CaveTriangle(impact,Rim(i+1),Rim(i),Vector3.up,Vector3.up,Vector3.up,foam,quiet,quiet);
                    }
                    for(int k=0;k<8;k++){
                        float f=(k-3.5f)/8f;
                        float at=z+f*width;
                        float w=width*.077f;
                        var s=P(source,top+.036f*Mathf.Sin(k*3.4f),at);
                        var m=P(Mathf.Lerp(source,sink,.57f),Mathf.Lerp(top,bottom,.27f),at+.03f*(k%2));
                        var e=P(sink,bottom+.025f,at+.18f*f);
                        var tone=Color.Lerp(basin,new Color(.47f,.66f,.55f),.25f+(k%3)*.13f);
                        WaterQuad(s-Vector3.forward*w,m-Vector3.forward*w,m+Vector3.forward*w,s+Vector3.forward*w,tone);
                        WaterQuad(m-Vector3.forward*w,e-Vector3.forward*w,e+Vector3.forward*w,m+Vector3.forward*w,tone*.93f);
                    }
                }
                Spill(16.93f,16.12f,2.08f,.45f,3.45f,2.42f);
                Spill(11.92f,10.86f,.45f,-1.22f,1.65f,3.04f);

                for(int j=0;j<5;j++){
                    float z=5.21f+j*.64f;
                    Stone("floor_tile_small_broken_A",13.15f+j*.69f,.41f+j*.27f,z,
                        1.77f,.31f,1.44f,61,stone);
                }
                GrottoModel("tree_detailed",P(17.6f,.49f,5.78f),new Vector3(4.35f,5.1f,4.62f),34,
                    new Color(.48f,.63f,.14f),RuinGarden);
                RuinBlossom(P(2.42f,.105f,-3.40f),1.25f,31);
                RuinBlossom(P(2.60f,.105f,-2.58f),.78f,0);
                RuinBlossom(P(19.41f,2.05f,6.12f),1.60f,17);
                RuinBlossom(P(20.48f,2.05f,6.24f),.97f,76);
            }
        }
    }
}
