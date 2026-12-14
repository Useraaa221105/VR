using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // The approach street is a reliable discriminator for the authored 36 m court.
            // Keep the legacy fallback room on its own terrain, including its original skyline.
            internal bool UsesAtlasKingdom => _atlas != null && Eye.z <= -18f;

            // Atlas 51–54: one civic monument seen in perspective from the threshold,
            // through the broken shelters and from behind the three landing columns.
            // Everything here is folded into the existing scenery batches. No prefabs
            // with behaviour, scene lights, material instances or extra colliders.
            internal void DressWholeCity()
            {
                if(!UsesAtlasKingdom) return;
                var shadow = new Color(.163f,.132f,.154f);
                var slate  = new Color(.265f,.226f,.24f);
                var stone  = new Color(.54f,.425f,.37f);
                var bevel  = new Color(.72f,.527f,.383f);
                var metal  = new Color(.54f,.296f,.142f);
                var ember  = new Color(.93f,.277f,.043f);
                var up = Vector3.up;

                // Polar axis points back toward the player. U is reversed to give the
                // exposed face a correct normal. Surface caps close the cornices seen
                // from below instead of leaving a stack of disconnected hoops.
                Vector3 Ray(float a) => new Vector3(Mathf.Sin(a),0,-Mathf.Cos(a));
                void Course(Vector3 c,float y,float h,float r0,float r1,Color tint,int count)
                {
                    CaveSkin((u,v)=>c+up*(y+v*h)+Ray(-u*(2*Mathf.PI))*Mathf.Lerp(r0,r1,v),
                        count,1,q=>tint,AtlasStone);
                }
                void Cap(Vector3 c,float y,float r,float over,Color tint,int count)
                {
                    Course(c,y,.26f,r,r+over,tint*.61f,count);
                    Course(c,y+.26f,.38f,r+over,r+over,tint,count);
                    Course(c,y+.64f,.095f,r+over,r-.06f,tint*.78f,count);
                }

                // An intact inner drum, spalled outer galleries and thin ledges pick
                // up different parts of the underlight. The aperture is not a flat
                // glowing decal: each window looks onto a deeply recessed inner wall.
                var apsis = new Vector3(0,0,39.2f);
                Course(apsis,-10,12.5f,15.65f,14.32f,slate,48);
                Cap(apsis,1.80f,14.36f,.78f,bevel,48);
                for(int tier=0;tier<2;tier++)
                {
                    int bays=tier==0?9:11;
                    float y=tier==0?2.51f:10.38f;
                    float height=tier==0?7.16f:5.13f;
                    float radius=tier==0?13.65f:12.61f;
                    float pitch=Mathf.PI/bays;
                    float width=2*radius*Mathf.Tan(pitch*.5f);
                    Course(apsis,y,height+.02f,radius-1.48f,radius-1.48f,shadow,48);
                    for(int i=0;i<bays;i++)
                    {
                        float a=(i-(bays-1)*.5f)*pitch;
                        var outward=Ray(a);
                        var tangent=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        var sill=apsis+outward*radius+up*y;
                        var shade=i==bays/2?bevel:Color.Lerp(stone,slate,.12f+.36f*Mathf.Abs(outward.x));
                        GrottoModel(tier==0?"wall_doorway_sides":"wall_archedwindow_open",
                            sill,new Vector3(width+.03f,height,1.10f),-a*Mathf.Rad2Deg,shade,AtlasStone);
                        bool lit=tier==0?i==1||i==4||i==6||i==7:i==3||i==5||i==8;
                        if(lit)
                        {
                            // A sliver of lava at the back of the vault, not a row of yellow panes.
                            var foot=sill-outward*.76f+up*.035f;
                            var band=tangent*(width*.34f);
                            CaveWater(foot-band,foot+band,foot+band+up*.17f,foot-band+up*.17f,ember*.75f,AtlasEmber);
                            FarEmbers(foot+outward*.32f,outward,tangent,tier==0?.64f:.36f);
                        }
                    }
                    for(int i=0;i<=bays;i++)
                    {
                        float a=(i-bays*.5f)*pitch;
                        float w=tier==0?1.14f:.76f;
                        var toe=apsis+Ray(a)*(radius+.54f)+up*(y-.07f);
                        GrottoModel("pillar",toe,new Vector3(w,height+.10f,w),-a*Mathf.Rad2Deg,
                            Color.Lerp(stone,bevel,i%3==0?.45f:.12f),AtlasStone);
                    }
                    Cap(apsis,y+height-.03f,radius+.36f,.91f,bevel*.91f,48);
                }
                // A broken crown, not another pointed castle roof. A dark demi-dome
                // behind it is deliberately lower than the two surrounding rock faces.
                Course(apsis,16.17f,1.01f,12.85f,12.31f,stone*.82f,48);
                CaveSkin((u,v)=>{
                    float phi=Mathf.Min(v,.999f)*Mathf.PI*.5f;
                    return apsis+Ray(-u*2*Mathf.PI)*(11.93f*Mathf.Cos(phi))+up*(17.15f+5.3f*Mathf.Sin(phi));
                },48,8,q=>Color.Lerp(slate,shadow,Mathf.InverseLerp(17,23,q.y)),AtlasStone);
                for(int k=-3;k<=3;k++)
                {
                    if(k==1||k==2)continue;
                    float a=k*.312f;
                    GrottoModel("wall_cracked",apsis+Ray(a)*11.98f+up*17.02f,
                        new Vector3(3.77f,k<0?2.45f:1.34f,.97f),-a*Mathf.Rad2Deg,stone*.79f,AtlasStone);
                }
                CaveScan(new Vector3(-21,-9,61),new Vector3(41,58,27),-22,slate*.77f);
                CaveScan(new Vector3(22,-12,70),new Vector3(40,50,30),23,shadow);
                CaveScan(new Vector3(5,-10,87),new Vector3(78,62,25),2,slate*.65f);

                // Grand stairways following the walls of the cleft. Lowest step is
                // already beyond z=20, leaving the spawn, door, arena and exits alone.
                void Stair(int side)
                {
                    var origin=new Vector3(side*10.2f,-.93f,22.0f);
                    var across=new Vector3(.707107f,0,-side*.707107f);
                    var forward=new Vector3(side*.707107f,0,.707107f);
                    Vector3 P(float x,float y,float z)=>origin+across*x+up*y+forward*z;
                    const int count=29;
                    const float run=.495f,rise=.298f,w=2.09f;
                    for(int i=0;i<count;i++)
                    {
                        float z=i*run, y=i*rise;
                        CaveWater(P(-w,y,z),P(-w,y+rise,z),P(w,y+rise,z),P(w,y,z),
                            i%5==1?stone:stone*.74f,AtlasStone);
                        CaveWater(P(-w,y+rise,z),P(-w,y+rise,z+run),P(w,y+rise,z+run),
                            P(w,y+rise,z),bevel*.87f,AtlasPaving);
                    }
                    for(int edge=-1;edge<=1;edge+=2)
                    {
                        float x=edge*w,b=edge*(w+.43f);
                        float length=count*run,top=count*rise;
                        CaveWater(P(b,-8,0),P(b,.55f,0),P(b,top+.55f,length),P(b,-8,length),slate,AtlasStone);
                        CaveWater(P(x,.55f,0),P(x,top+.55f,length),P(b,top+.55f,length),P(b,.55f,0),stone,AtlasStone);
                        CaveWater(P(x,0,0),P(x,.55f,0),P(x,.55f+top,length),P(x,top,length),stone*.67f,AtlasStone);
                        CaveWater(P(x,-8,0),P(x,.55f,0),P(b,.55f,0),P(b,-8,0),stone*.67f,AtlasStone);
                        for(int i=0;i<=4;i++)
                        {
                            var basePoint=P(b,-.26f+i*top*.25f,i*length*.25f);
                            GrottoModel("pillar",basePoint,new Vector3(.79f,1.69f,.79f),side*45f,stone,AtlasStone);
                            if(i==0||i==3)
                                FarEmbers(basePoint+up*1.42f,-forward,across,.49f);
                        }
                    }
                    CaveWater(P(-w,-8,0),P(-w,0,0),P(w,0,0),P(w,-8,0),slate,AtlasStone);
                }

                // The stair landings terminate in two round sanctuaries. The west
                // shrine lost half its drum and roof; the east retains its bronze ribs.
                void Shrine(int side)
                {
                    var c=new Vector3(side*21.5f,0,34.53f);
                    Course(c,-10,17.15f,5.37f,4.84f,slate,24);
                    Cap(c,6.96f,4.82f,.6f,stone,24);
                    Course(c,7.67f,4.81f,2.74f,2.74f,shadow,24);
                    for(int i=0;i<10;i++)
                    {
                        float a=i*(Mathf.PI*.20f);
                        var p=c+Ray(a)*3.72f+up*7.68f;
                        bool lost=side<0&&(i==8||i==7||i==6);
                        GrottoModel("pillar",p,new Vector3(.79f,lost?1.61f:4.85f,.79f),
                            -a*Mathf.Rad2Deg,stone,AtlasStone);
                        if(i==0||i==3||i==9)
                            FarEmbers(p+Ray(a)*.56f,Ray(a),new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),.61f);
                    }
                    if(side<0)
                    {
                        for(int i=-1;i<=4;i++)
                        {
                            float a=(i+.5f)*Mathf.PI*.20f;
                            GrottoModel("wall_cracked",c+Ray(a)*3.58f+up*12.41f,
                                new Vector3(2.39f,1.05f,1.12f),-a*Mathf.Rad2Deg,stone,AtlasStone);
                        }
                        return;
                    }
                    Cap(c,12.4f,3.93f,.51f,bevel,24);
                    Course(c,13.04f,.42f,4.13f,3.94f,metal,24);
                    CaveSkin((u,v)=>{
                        float a=-u*2*Mathf.PI,t=Mathf.Min(v,.999f)*Mathf.PI*.5f;
                        float radius=3.98f*Mathf.Cos(t)*(1+.047f*Mathf.Pow(.5f+.5f*Mathf.Cos(a*10),3));
                        return c+Ray(a)*radius+up*(13.39f+3.42f*Mathf.Sin(t));
                    },40,7,q=>{
                        float a=Mathf.Atan2(q.x-c.x,c.z-q.z);
                        return Color.Lerp(slate,metal,Mathf.Pow(.5f+.5f*Mathf.Cos(a*10),3));
                    },AtlasStone);
                }

                // Flanking aqueducts descend to the fault. They are broken in
                // different bays to make east and west identifiable at eye height.
                void Gallery(int side)
                {
                    float x=side*28.7f;
                    float yaw=side*90f;
                    for(int i=0;i<7;i++)
                    {
                        float z=-18.4f+i*6.23f;
                        float sill=side<0?3.73f:5.26f;
                        var anchor=new Vector3(x,0,z);
                        bool breach=side>0?i==3:i==1||i==2;
                        if(!breach)
                        {
                            GrottoModel("wall_doorway_sides",anchor-up*6.5f,
                                new Vector3(6.26f,sill+6.54f,2.83f),yaw,stone*.84f,AtlasStone);
                            StrataBlock(anchor+up*(sill+.22f),new Vector3(6.25f,.61f,3.32f),stone,yaw);
                            GrottoModel(i==0||i==5?"wall_cracked":"wall_archedwindow_open",
                                anchor+up*(sill+.48f),new Vector3(6.23f,i==5?1.84f:4.86f,1.23f),yaw,stone*.76f,AtlasStone);
                        }
                        else
                        {
                            CaveScan(anchor-up*8.45f,new Vector3(10.3f,8.9f,8.9f),45+i*19,slate);
                        }
                        if(i==2||i==4||i==6)
                        {
                            var toe=anchor+new Vector3(-side*1.33f,-7.15f,3.08f);
                            GrottoModel("pillar",toe,new Vector3(1.34f,sill+8.97f,1.63f),yaw,stone,AtlasStone);
                            FarEmbers(toe+up*(sill+8.95f),Vector3.left*side,Vector3.forward,.80f);
                        }
                    }
                    // Lit fault behind the viaduct, interrupted by the masonry.
                    var flank=new Vector3(side*46.7f,-13,-4.5f);
                    CaveScan(flank,new Vector3(29.7f,48f,49),side*-14f,slate);
                    CaveScan(flank+new Vector3(side*1.7f,0,31),new Vector3(24.5f,35f,24),side*21,shadow);
                    for(int i=0;i<2;i++)
                    {
                        var lip=new Vector3(side*34f, i==0?9.9f:3.4f, i==0?-2.4f:15.4f);
                        CaveScan(lip+new Vector3(side*4.1f,-10f,0),new Vector3(9.9f,10.1f,11.4f),side*14,shadow);
                        var fall=lip+new Vector3(-side*3.41f,-6.37f-lip.y,.67f);
                        var band=Vector3.forward*(i==0?.4f:.25f);
                        var outflow=lip+new Vector3(-side*1.48f,-1.74f,.82f);
                        lip+=new Vector3(side*2.88f,-.86f,.04f);
                        CaveWater(lip-band,lip+band,outflow+band*.94f,outflow-band*.94f,ember*.72f,AtlasEmber);
                        CaveWater(outflow-band*.94f,outflow+band*.94f,fall+band*.57f,fall-band*.57f,ember*.77f,AtlasEmber);
                        var offset=Vector3.left*(side*.035f);
                        CaveWater(offset+outflow-band*.23f,offset+outflow+band*.25f,offset+fall+band*.17f,offset+fall-band*.18f,
                            new Color(.98f,.56f,.137f),AtlasEmber);
                        FarEmbers(fall,Vector3.left*side,Vector3.forward,1.12f);
                    }
                }

                for(int side=-1;side<=1;side+=2)
                {
                    Stair(side);
                    Shrine(side);
                    Gallery(side);
                    // South silhouette seen on turning back from the nests.
                    var slope=new Vector3(side*20,-10,-42.4f);
                    CaveScan(slope,new Vector3(41,39,24),side*13,slate*.85f);
                    for(int i=0;i<3;i++)
                    {
                        var foot=new Vector3(side*(5.22f+i*6.82f),-6f,-33.9f+i*1.44f);
                        GrottoModel("wall_doorway_sides",foot,new Vector3(7.05f,13f,2.52f),
                            side*-12,stone*.68f,AtlasStone);
                        StrataBlock(foot+up*13.12f,new Vector3(7.1f,.68f,2.78f),stone,side*-12);
                        if(i!=1)GrottoModel("wall_cracked",foot+up*13.24f,
                            new Vector3(6.2f,3.22f,1.9f),side*-12,stone*.77f,AtlasStone);
                    }
                }
            }
        }
    }
}
