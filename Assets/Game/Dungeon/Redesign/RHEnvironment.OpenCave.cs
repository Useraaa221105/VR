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


            Vector3 _campFire;
            bool _hasCampFire;

            internal void DressCamp(RedesignView view)
            {
                Transform camp=null;
                foreach(var child in _world.GetComponentsInChildren<Transform>())
                    if(child.name=="AdventurerCamp"){camp=child;break;}
                if(camp==null)return;
                _campFire=_world.InverseTransformPoint(camp.position);
                _hasCampFire=true;
                // Replace only the renderers of the old camp, never the room or its physics.
                foreach(var r in camp.GetComponentsInChildren<MeshRenderer>())
                    if(r.enabled&&!view.Hidden.Contains(r))view.Hidden.Add(r);

                Vector3 P(float x,float y,float z)=>_campFire+new Vector3(x,y,z);
                // Angled, individually grounded flints with a break toward the trail.
                for(int i=0;i<8;i++){
                    float a=(i+.11f*Mathf.Sin(33*i))*Mathf.PI/4f;
                    CaveScan(P(Mathf.Cos(a)*.415f,-.035f,Mathf.Sin(a)*.35f),
                        new Vector3(.235f+(i%3)*.032f,.18f+(i%2)*.055f,.23f),i*49,
                        Color.Lerp(new Color(.30f,.30f,.26f),new Color(.48f,.42f,.32f),(i%3)*.5f));
                }
                // Charred bark, split exposed ends and a charcoal bed under the flame.
                void Log(Vector3 a,Vector3 b,float thickness)
                {
                    var d=(b-a).normalized;
                    var side=Vector3.Cross(d,Vector3.up).normalized;
                    var up=Vector3.Cross(side,d);
                    const float role=.964f; const int sides=9;
                    Vector3 Rim(Vector3 at,int i,float r){
                        float k=i*Mathf.PI*2/sides;
                        return at+(side*Mathf.Cos(k)+up*Mathf.Sin(k))*r*(.92f+.12f*Mathf.Sin(i*2.3f));
                    }
                    Color bark=new Color(.22f,.092f,.038f,role);
                    Color cut=new Color(.40f,.237f,.111f,role);
                    Color coal=new Color(.073f,.037f,.023f,role);
                    for(int i=0;i<sides;i++){
                        var a0=Rim(a,i,thickness);var a1=Rim(a,(i+1)%sides,thickness);
                        var b0=Rim(b,i,thickness*.87f);var b1=Rim(b,(i+1)%sides,thickness*.87f);
                        CaveTriangle(a0,b0,b1,Vector3.zero,Vector3.zero,Vector3.zero,bark,coal,coal);
                        CaveTriangle(a0,b1,a1,Vector3.zero,Vector3.zero,Vector3.zero,bark,coal,bark);
                        CaveTriangle(a,a0,a1,Vector3.zero,Vector3.zero,Vector3.zero,cut,bark,bark);
                        CaveTriangle(b,b1,b0,Vector3.zero,Vector3.zero,Vector3.zero,cut,coal,coal);
                    }
                }
                Log(P(-.29f,.10f,.055f),P(.26f,.12f,-.075f),.067f);
                Log(P(-.14f,.11f,-.25f),P(.075f,.21f,.26f),.070f);
                Log(P(.27f,.10f,.16f),P(-.23f,.20f,-.13f),.064f);
                Log(P(.16f,.105f,-.23f),P(-.09f,.22f,.12f),.059f);
                void Flame(float x,float z,float h,float width,float lean,float phase)
                {
                    Vector3 Form(float u,float v){
                        float a=u*Mathf.PI*2, f=Mathf.Clamp01(v);
                        float r=width*(.50f+1.22f*f)*Mathf.Pow(1-f,1.10f);
                        return P(x+Mathf.Cos(a)*r+lean*f*f,.14f+h*f,
                            z+Mathf.Sin(a)*r*.72f+.048f*Mathf.Sin(f*5f+phase)*f);
                    }
                    CaveSkin(Form,12,10,point=>{
                        float y=Mathf.Clamp01((point.y-_campFire.y-.14f)/h);
                        return Color.Lerp(new Color(1.63f,.87f,.24f),new Color(1.15f,.23f,.025f),Mathf.SmoothStep(0,1,y));
                    },.957f);
                }
                Flame(-.04f,.01f,.47f,.15f,-.10f,.40f);
                Flame(.105f,-.06f,.34f,.10f,.135f,2.25f);
                Flame(-.105f,.11f,.25f,.098f,-.11f,1.25f);
                // A weathered stone seat on one side, instead of two rectangular mats.
                CaveScan(P(-.83f,-.04f,.61f),new Vector3(.78f,.30f,.41f),101,new Color(.34f,.33f,.26f));
            }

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
                    // A weathered arcade, with bonded footings, springers and an unbroken
                    // barrel soffit. The stonework is built only beyond the authored rooms.
                    const int blocks=19;
                    float rad=width*.5f, spring=height*.52f, rise=height*.39f;
                    float yaw=Yaw(i), band=Mathf.Lerp(.58f,1.02f,width/9f), depth=band*.94f;
                    float front=-depth*.56f,back=depth*.70f;
                    for(int side=-1;side<=1;side+=2){
                        var baseAt=P(i,x+side*rad,y-.37f,z);
                        GrottoModel("floor_tile_small_broken_A",baseAt,new Vector3(band*1.92f,.56f,band*2.1f),yaw,ancient*.86f,PilotMasonry);
                        GrottoModel("pillar",P(i,x+side*rad,y-.07f,z),new Vector3(band*1.22f,spring+.07f,band*1.49f),yaw,ancient,PilotMasonry);
                        GrottoModel("floor_tile_small_broken_A",P(i,x+side*rad,y+spring-.20f,z),new Vector3(band*1.63f,.39f,band*1.75f),yaw,stone*.88f,PilotMasonry);
                    }
                    Vector3 Rim(float a,float d,float t){
                        float wav=.049f*Mathf.Sin(a*10.5f)+.067f*Mathf.Sin(a*4.3f);
                        return P(i,x+Mathf.Cos(a)*(rad-band*.37f+t*band+wav),y+spring+
                            Mathf.Sin(a)*(rise-band*.26f+t*band+wav),z+d);
                    }
                    for(int n=0;n<blocks;n++){
                        if(broken && n>=8 && n<=11)continue;
                        float a=n*Mathf.PI/blocks,b=(n+1)*Mathf.PI/blocks;
                        Color face=Color.Lerp(stone,ancient,.53f+.31f*Mathf.Sin(n*2.164f));
                        CaveWater(Rim(a,front,0),Rim(a,back,0),Rim(b,back,0),Rim(b,front,0),ancient*.62f,PilotMasonry);
                        CaveWater(Rim(a,front,1),Rim(b,front,1),Rim(b,back,1),Rim(a,back,1),ancient*.76f,PilotMasonry);
                        foreach(int sign in new[]{-1,1}){
                            float d=sign<0?front:back;
                            CaveWater(Rim(a,d,0),Rim(b,d,0),Rim(b,d,1),Rim(a,d,1),ancient*.79f,PilotMasonry);
                            float raised=d+sign*(n==9?.11f:.050f);
                            float aa=a+.0033f,bb=b-.0033f;
                            CaveWater(Rim(aa,raised,.055f),Rim(bb,raised,.055f),Rim(bb,raised,.94f),Rim(aa,raised,.94f),
                                n==9?face*1.08f:face,PilotMasonry);
                        }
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
                // Retired exterior arch: its old pair intersected the playable Room_06.
                RockBase(1,-5f,-5.95f,8.4f,13f,7.9f,13.25f,-12,wet);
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

                // The walls of the grotto rise from the same rock below the water.
                // Avoid isolated overhangs: each rib reaches down to a non-walkable bank.
                var shoulder=new Color(.145f,.202f,.198f);
                RockBase(0,-8.9f,-2.85f,4.2f,8.4f,18.2f,10.5f,26,shoulder);
                // Keep the west shoulder behind the bank, clear of the 6-to-7 descent corridor.
                RockBase(1,-8.0f,-3.92f,14.6f,8.6f,13.9f,10.2f,-32,shoulder);
                RockBase(6,9.2f,-4.12f,11.3f,10.9f,14.1f,11.7f,47,shoulder);
                RockBase(7,-10.7f,-3.0f,8.0f,11.2f,17.5f,14.8f,59,shoulder);
                // A once-continuous aqueduct beyond the flooded passage. Its span is visible
                // from several rooms, while the closer lake and waterfalls remain legible.
                RockBase(4,-20f,-4.50f,37f,29f,4.65f,9.4f,-9,dark*.91f);
                Arch(4,-25.4f,-1.62f,38.5f,9.1f,11.0f);
                Arch(4,-15.8f,-1.62f,38.1f,8.1f,10.1f);
                GrottoModel("wall_archedwindow_open",P(4,-24f,7.65f,39.3f),new Vector3(6.1f,3.45f,2.28f),Yaw(4)-5,ancient,PilotMasonry);
                // Moisture follows horizontal ledges. Small fungi are grouped in catches
                // of sediment; the large silhouetted forms stay on the far terrace.
                Fungus(1,-6.1f,.64f,8.9f,1.44f,1.1f,0,.27f);
                Fungus(1,-5.53f,.65f,9.2f,.85f,.65f,0,.32f);
                Fungus(2,4.30f,-.20f,5.07f,.86f,.72f,0,.24f);
                Fungus(2,4.96f,-.16f,4.67f,1.52f,1.27f,0,.35f);
                Fungus(7,-6.65f,1.60f,10.12f,.65f,.70f,0,.26f);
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
