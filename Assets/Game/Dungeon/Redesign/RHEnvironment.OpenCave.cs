using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // The existing bounds and door graph are the gameplay contract. All the
            // bays below share a lake and a cavern horizon; none are colliders.
            internal bool OpenFirstFloor => HasReferencePilot && Rooms.Length == 8;

            internal void DressOpenFirstFloor()
            {
                if (!OpenFirstFloor) return;
                var wet = new Color(.24f,.34f,.30f);
                var dark = new Color(.18f,.27f,.24f);
                var stone = new Color(.81f,.87f,.80f);
                var ancient = new Color(.68f,.79f,.73f);
                // These headings point at dead edges, not along a connected passage.
                Vector3[] headings = { Vector3.right,Vector3.left,Vector3.right,Vector3.forward,
                    Vector3.forward,Vector3.left,Vector3.left,Vector3.left };
                float[] pitch = { 6f, 4.4f, 4.2f, 5.1f, 0f, 6.1f, 4.25f, 4.8f };
                Vector3[] bays = new Vector3[8];
                for(int i=0;i<8;i++){
                    var room=Rooms[i];var f=headings[i];var side=Vector3.Cross(Vector3.up,f);
                    float reach=Mathf.Abs(f.x)>.5f?room.extents.x:room.extents.z;
                    bays[i]=room.center+f*(reach+pitch[i]+2.4f)+side*(i%2==0?1.7f:-1.25f);
                }
                Vector3 P(int i,float x,float y,float z)
                {
                    var f=headings[i]; return bays[i]+Vector3.Cross(Vector3.up,f)*x+f*z+Vector3.up*y;
                }
                float Yaw(int i)=>Mathf.Atan2(headings[i].x,headings[i].z)*Mathf.Rad2Deg;
                void RockBase(int i,float x,float y,float z,float w,float h,float l,float twist,Color c)
                {
                    Vector3 size=Mathf.Abs(headings[i].x)>.5f?new Vector3(l,h,w):new Vector3(w,h,l);
                    CaveScan(P(i,x,y,z),size,Yaw(i)+twist,c);
                }
                void Fungus(int i,float x,float y,float z,float h,float width,int type,float hue)
                {
                    GrottoModel(type==0?"fungus_inkcap":"fungus_bolete",P(i,x,y,z),
                        new Vector3(width,h,width*.91f),Yaw(i)+19*x,new Color(hue,.89f,0),PilotFungus);
                }
                void Arch(int i,float x,float y,float z,float width,float height,bool broken=false)
                {
                    // Re-cut the existing limestone tile kit into a round arch. The
                    // dry flat foundation and height remain visibly connected.
                    float rad=width*.5f, spring=height*.52f, rise=height*.39f;
                    float yaw=Yaw(i), thickness=Mathf.Lerp(.65f,1.12f,width/9f);
                    for(int s=-1;s<=1;s+=2)
                        GrottoModel("pillar",P(i,x+s*rad,y,z),new Vector3(thickness*1.25f,spring,thickness*1.45f),
                            yaw,ancient,PilotMasonry);
                    const int blocks=13;
                    for(int n=0;n<blocks;n++){
                        if(broken&&n>=7&&n<=9)continue;
                        float a=(n+.5f)*Mathf.PI/blocks;
                        var at=P(i,x+rad*Mathf.Cos(a),y+spring+rise*Mathf.Sin(a)-thickness*.32f,z);
                        GrottoModel("floor_tile_small_broken_A",at,
                            new Vector3(rad*.265f+.05f,thickness,thickness*1.48f),
                            yaw,Color.Lerp(stone,ancient,.53f+.25f*Mathf.Sin(n*2)),PilotMasonry,a*Mathf.Rad2Deg-90);
                    }
                }
                // One layered bedrock basin supports the existing ledges. The
                // crowns stay below the walkable floor and never bridge the route.
                for(int i=0;i<Rooms.Length;i++){
                    var r=Rooms[i];
                    CaveScan(r.center+new Vector3(0,-4.37f,.22f),
                        new Vector3(r.size.x+2.9f,3.95f,r.size.z+3.5f),18f+i*33f,dark);
                }
                // Rock silhouettes sit ahead of the vault and behind the close
                // islands, with intentional gaps for the blue distance.
                Vector3[] cliffs={
                    new Vector3(48,-8,-26),new Vector3(53,-9,-3),new Vector3(63,-10,18),
                    new Vector3(62,-9,42),new Vector3(46,-8,67),new Vector3(26,-7,81),
                    new Vector3(-39,-8,75),new Vector3(-57,-8,65),new Vector3(-64,-8,36),
                    new Vector3(-69,-9,10),new Vector3(-57,-8,-18),new Vector3(-37,-9,-39),
                    new Vector3(-12,-10,-51),new Vector3(19,-8,-44)
                };
                for(int i=0;i<cliffs.Length;i++){
                    var r=cliffs[i];
                    CaveScan(r,new Vector3(27f+i%3*4,18f+i%4*4,19f+i%5*2),
                        i*47f,new Color(.20f,.33f,.36f));
                    if(i==0||i==3||i==8||i==11)
                        GrottoModel("fungus_bolete",r+Vector3.up*(8+i%4*4),new Vector3(9,11,8),
                            i*47f,new Color(.35f,.49f,0),PilotFungus);
                }
                // 0: reveal from the return-portal terrace; a receding row of ruins.
                RockBase(0,0,-4.3f,.2f,13.8f,4.0f,8.5f,22,wet);
                Arch(0,-1.9f,-.78f,-.75f,5.8f,6.25f);
                RockBase(0,-6.6f,-4.55f,10.5f,10.9f,6.75f,10,32,dark);
                Arch(0,-6.6f,1.18f,10.1f,6.4f,6.2f);
                Fungus(0,2.5f,-.31f,-.9f,1.32f,1.50f,0,.34f);
                Fungus(0,3.3f,-.36f,-1.13f,.78f,.86f,0,.27f);
                // 1: shallow pools framed by a submerged ruin and two shelves.
                RockBase(1,1.2f,-4.25f,-.85f,12.1f,4.22f,7.2f,29,wet);
                Arch(1,.4f,-.70f,-.06f,6.2f,4.65f);
                RockBase(1,-5f,-5.95f,8.4f,13f,7.9f,13.25f,-12,wet);
                GrottoModel("wall_cracked",P(1,-4.8f,1.03f,7.2f),new Vector3(6.07f,3.8f,1.55f),Yaw(1)-21,ancient,PilotMasonry);
                Fungus(1,2.45f,-.36f,-2.15f,1.4f,1.60f,0,.46f);
                // 2: the forest is the dominant landmark, not grass in the lane.
                RockBase(2,.8f,-5.4f,2.4f,17.1f,6.25f,15.2f,35,wet);
                Fungus(2,-2.6f,.18f,1.1f,9.1f,8.6f,1,.41f);
                Fungus(2,4.30f,-.23f,3.72f,6.1f,5.75f,1,.53f);
                Fungus(2,1.7f,.30f,-1.65f,2.84f,2.66f,0,.24f);
                Fungus(2,2.9f,.13f,-1.86f,1.50f,1.25f,0,.47f);
                RockBase(2,-9.2f,-6.1f,14.9f,22f,10.2f,17.2f,-34,dark);
                Fungus(2,-12.1f,.80f,16.45f,12.0f,9.1f,1,.33f);
                // 3: collapsed terrace overlooking the northern gulf.
                RockBase(3,-1.3f,-5.95f,.55f,14.7f,6.93f,10.88f,21,wet);
                Arch(3,-2.3f,-.35f,-.03f,7.5f,7.2f,true);
                RockBase(3,5.1f,-6.9f,12.7f,17.4f,10.8f,17.35f,34,dark);
                Arch(3,4.9f,2.78f,10.1f,6.88f,6.95f);
                Fungus(3,5.6f,-1.7f,.65f,3.52f,3.47f,1,.48f);
                // 4: keep the exact gallery direction that the player liked.
                // 5: a high ravine with its original falling-stone hazards intact.
                RockBase(5,0,-7.8f,11.6f,20.6f,18.7f,13.8f,24,dark);
                RockBase(5,4.9f,-6.0f,16.2f,17.1f,19.3f,15.2f,-34,dark*.91f);
                RockBase(5,-2.8f,-5.3f,-1.1f,11.1f,5.08f,8.7f,-42,wet);
                Arch(5,-2.8f,-1.0f,-1.04f,4.1f,5.08f,true);
                Fungus(5,-.70f,-.60f,-2.3f,1.50f,1.82f,0,.32f);
                // 6: calmer outlook near the actual camp; an amber accent from
                // the existing camp contrasts with the cool water.
                RockBase(6,-2.5f,-4.9f,1.5f,12.7f,5.05f,10.8f,-25,wet);
                Arch(6,-2f,-.84f,1.8f,6.2f,5.8f);
                RockBase(6,5.5f,-6.8f,8.7f,15.4f,9.4f,12.25f,-19,dark);
                Fungus(6,4.6f,.12f,7.1f,6.30f,5.9f,1,.32f);
                // 7: a framing ruin outside the stair lane, not a fake exit.
                RockBase(7,-1.7f,-4.2f,.74f,12.55f,4.1f,10.8f,18,wet);
                Arch(7,-1.5f,-.7f,-.35f,7.9f,6.95f);
                RockBase(7,-6.9f,-5.55f,10.1f,18.8f,7.9f,14.7f,29,dark);
                Arch(7,-6.4f,1.7f,10.55f,5.6f,5.9f,true);
                Fungus(7,2.2f,-.42f,-2.15f,1.9f,1.87f,0,.28f);
                // Secondary cascades split into braid and rejoin at the lake.
                void Fall(int room,float x,float z,float head,float width)
                {
                    Vector3 S(float u,float t)
                    {
                        float drift=Mathf.Sin(u*13.7f+t*1.9f)*(.09f+.31f*t);
                        return P(room,x+(u-.5f)*width*(.74f+.51f*t*t)+drift,
                            Mathf.Lerp(head,-1.31f,t),z+.55f-1.25f*t-2.75f*t*t*t+.28f*Mathf.Sin(10*u));
                    }
                    for(int i=0;i<12;i++)for(int j=0;j<10;j++)
                        CaveWater(S(i/12f,j/10f),S(i/12f,(j+1)/10f),S((i+1)/12f,(j+1)/10f),S((i+1)/12f,j/10f),
                            new Color(.24f,.56f,.50f),.78f);
                }
                Fall(3,2.8f,8.72f,3.48f,1.8f);
                Fall(5,1.65f,6.8f,8.8f,2.55f);
                Fall(5,3.34f,8.1f,8.0f,.79f);
                Fall(7,-4.25f,6.2f,1.05f,1.16f);
            }
        }
    }
}
