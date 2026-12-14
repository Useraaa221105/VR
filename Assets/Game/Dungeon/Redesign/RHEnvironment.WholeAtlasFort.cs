using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Call for floor 3 after the landmark passes, before Flush.
            internal void DressWholeAtlasFortress()
            {
                if(_atlas==null || Rooms.Length<4)return;
                for(int type=0;type<RoomTypes.Names[3].Length;type++){
                    // Use the generation's actual room assignment, not a room
                    // array index: the return gate and stair hall move with seed.
                    Transform node=_world.Find("Decor_"+RoomTypes.Names[3][type]);
                    if(node==null || type==3)continue;
                    var at=_world.InverseTransformPoint(node.position);
                    Bounds room=Rooms[0];
                    foreach(var q in Rooms)
                        if((q.center-at).sqrMagnitude<(room.center-at).sqrMagnitude)room=q;
                    if((room.center-at).sqrMagnitude>1.1f)continue;
                    var stone=new Color(.40f,.48f,.59f);
                    var gold=new Color(.58f,.39f,.17f);
                    var cloth=new Color(.28f,.052f,.085f);
                    var wood=new Color(.30f,.18f,.095f);
                    float w=room.extents.x,d=room.extents.z;
                    Vector3 P(float x,float y,float z)=>room.center+new Vector3(x,y,z);
                    void Surface(Vector3 a,Vector3 b,Vector3 c,Vector3 e,Color ink,float role=.912f)
                        =>CaveWater(a,b,c,e,ink,role);
                    void Slab(float x,float y,float z,float width,float depth,Color ink)
                        =>Surface(P(x-width/2,y,z-depth/2),P(x-width/2,y,z+depth/2),
                            P(x+width/2,y,z+depth/2),P(x+width/2,y,z-depth/2),ink);
                    void Lantern(float x,float y,float z,float flame)
                    {
                        // Shelf behind the flame reads as attached masonry,
                        // not a detached point or a second functional trap.
                        GrottoModel("floor_tile_small_broken_A",P(x,y-.22f,z),new Vector3(.43f,.22f,.49f),0,gold*.76f,AtlasStone);
                        FarEmbers(P(x,y-.015f,z),Vector3.forward,Vector3.right,flame);
                    }
                    // The stone ribs grow from the capitals already in this room.
                    // Continuous barrel masonry joins them without changing any solid.
                    float spring=4.64f, width=w-.27f, rise=(room.size.x+.6f)*.18f;
                    Vector3 Vault(float a,float z,float offset)=>P(
                        -(width+offset)*Mathf.Cos(a),spring+(rise+offset)*Mathf.Sin(a),z);
                    for(int i=0;i<24;i++){
                        float a=i*Mathf.PI/24,b=(i+1)*Mathf.PI/24;
                        var cut=Color.Lerp(stone,stone*.80f,.48f+.43f*Mathf.Sin(3.43f*i));
                        float e=d-.59f;
                        // Divide the barrel to anchor stone tone and leave short reveals at thresholds.
                        for(int strip=0;strip<5;strip++){
                            float z0=Mathf.Lerp(-e,e,strip/5f), z1=Mathf.Lerp(-e,e,(strip+1)/5f);
                            Surface(Vault(a,z0,0),Vault(a,z1,0),Vault(b,z1,0),Vault(b,z0,0),
                                cut*(.93f+.10f*Mathf.Sin(i*.39f+strip)),AtlasStone);
                        }
                        foreach(int sign in new[]{-1,1}){
                            float z=sign*(d-1.14f);
                            var trim=Color.Lerp(stone,gold,type==7?.30f:.04f)*1.13f;
                            Surface(Vault(a,z-.23f,-.21f),Vault(a,z+.23f,-.21f),Vault(b,z+.23f,-.21f),
                                Vault(b,z-.23f,-.21f),trim,AtlasStone);
                            Surface(Vault(a,z-.23f,0),Vault(a,z-.23f,-.21f),Vault(b,z-.23f,-.21f),Vault(b,z-.23f,0),trim*.84f,AtlasStone);
                            Surface(Vault(a,z+.23f,-.21f),Vault(a,z+.23f,0),Vault(b,z+.23f,0),Vault(b,z+.23f,-.21f),trim*.84f,AtlasStone);
                        }
                    }
                    void Sun(float x,float z,float rad)
                    {
                        for(int i=0;i<16;i++){
                            float a=i*Mathf.PI/8,b=a+Mathf.PI/8;
                            Vector3 S(float r,float angle)=>P(x+r*Mathf.Cos(angle),.017f,z+r*Mathf.Sin(angle));
                            Surface(S(rad,a),S(rad,b),S(rad-.034f,b),S(rad-.034f,a),gold);
                            Surface(S(.22f*rad,a-.12f),S(rad*.90f,a),S(.22f*rad,a+.12f),S(.08f*rad,a),gold*.88f);
                        }
                    }
                    void Panel(int side,float y,float z,float h,float depth,Color color,float inset=0)
                    {
                        float x=side*(w-.24f-inset);
                        Surface(P(x,y,z-depth*.5f),P(x,y+h,z-depth*.5f),P(x,y+h,z+depth*.5f),
                            P(x,y,z+depth*.5f),color);
                    }
                    switch(type){
                    case 0: // Guard court: stone portal edges and paired open braziers.


                        Sun(0,d*.40f,Mathf.Min(.89f,w*.25f));
                        for(int k=-1;k<=1;k+=2){
                            float x=k*(w-.53f),z=d*.54f;
                            GrottoModel("pillar",P(x,0,z),new Vector3(.49f,1.06f,.60f),0,stone,AtlasStone);
                            Lantern(x,1.05f,z,.30f);
                        }
                        break;
                    case 1: // Armoury / forge from Atlas. No duplicate weapons.

                        GrottoModel("wall_archedwindow_open",P(-w+.31f,.10f,d*.62f),
                            new Vector3(1.82f,2.95f,.48f),90,stone*.78f,AtlasStone);
                        Lantern(-w+.51f,.56f,d*.62f,.34f);
                        for(int j=0;j<3;j++)
                            Panel(1,2.24f,d*.53f-.67f*j,.85f,.48f,j%2==0?wood:gold*.53f);
                        break;
                    case 2: // Barracks: existing beds get wall-side strips and scheduled sconces.


                        foreach(int k in new[]{-1,1}){
                            Slab(k*(w-1.10f),.015f,-d*.52f,.47f,1.48f,cloth*.8f);
                            Slab(k*(w-1.10f),.018f,-d*.52f,.028f,1.48f,gold*.88f);
                            GrottoModel("pillar",P(k*(w-.33f),0,d*.60f),new Vector3(.31f,2.55f,.42f),0,stone,AtlasStone);
                            Lantern(k*(w-.33f),2.52f,d*.60f,.20f);
                        }
                        break;
                    case 4: // Treasury: architectural gilding, not fake loot.

                        Sun(0,-d*.47f,.71f);
                        foreach(int k in new[]{-1,1}){
                            float x=k*(w-.28f),z=d*.60f;
                            GrottoModel("wall_archedwindow_open",P(x,.38f,z),new Vector3(1.66f,3.54f,.52f),
                                90,Color.Lerp(stone,gold,.52f),AtlasStone);
                            GrottoModel("pillar",P(k*(w-.39f),0,-d*.66f),new Vector3(.47f,1.09f,.47f),0,stone,AtlasStone);
                            Lantern(k*(w-.39f),1.08f,-d*.66f,.25f);
                        }
                        break;
                    case 5: // Pantry: high side-mounted shelf frames, existing barrels remain.

                        foreach(int k in new[]{-1,1}){
                            float z=k*d*.57f;
                            Panel(k,2.04f,z,.98f,1.45f,wood*.75f);
                            for(int j=0;j<3;j++)
                                GrottoModel("floor_tile_small_broken_A",P(k*(w-.21f),2.09f+j*.43f,z),
                                    new Vector3(.36f,.11f,1.48f),0,wood*.88f,AtlasStone);
                            GrottoModel("pillar",P(k*(w-.35f),0,z-k*.85f),new Vector3(.30f,2.33f,.34f),0,stone,AtlasStone);
                            Lantern(k*(w-.35f),2.28f,z-k*.85f,.18f);
                        }
                        break;
                    case 6: // Chapel: inset stained glass over the original altar and two ribs.


                        Panel(1,2.70f,d*.62f,1.67f,1.21f,gold*.91f);
                        Panel(1,2.76f,d*.62f,1.54f,.023f,new Color(.15f,.41f,.59f),.012f);
                        for(int k=-2;k<=2;k++)
                            Panel(1,2.88f-(Mathf.Abs(k)*.07f),d*.62f+k*.20f,
                                1.28f+(.1f-Mathf.Abs(k)*.12f),.15f,k%2==0?new Color(.14f,.38f,.54f):cloth*1.45f,.008f);
                        foreach(int k in new[]{-1,1}){
                            float x=k*(w-.40f);
                            GrottoModel("pillar",P(x,0,-d*.64f),new Vector3(.38f,1.31f,.47f),0,stone,AtlasStone);
                            Lantern(x,1.29f,-d*.64f,.25f);
                        }
                        break;
                    case 7: // Golden gate: trim the hall well outside stair and trigger access.


                        foreach(int k in new[]{-1,1})
                        foreach(int edge in new[]{-1,1}){
                            float x=k*(w-.32f),z=edge*d*.66f;
                            GrottoModel("pillar",P(x,0,z),new Vector3(.46f,3.78f,.51f),0,
                                Color.Lerp(stone,gold,.54f),AtlasStone);
                            Panel(k,1.28f,z,2.15f,.18f,gold);
                            Lantern(x,3.71f,z,.23f);
                        }
                        break;
                    }
                }
            }
        }
    }
}
