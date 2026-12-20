using System;
using UnityEngine;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // Read-only blue-area callbacks. Rotated geometry is tested before it is attached.
        static void EmitRuinsCityArt(Func<Rect,bool> safe,Func<Rect,bool> farSafe,
            Func<float,float,float> ground,Action<Batch,string> emit)
        {
            void Site(string name,float x,float z,float yaw,Rect envelope,int seed,bool distant,
                Action<Batch,Func<float,float,float>> build)
            {
                var origin=new Vector3(x,0,z);
                var rotation=Quaternion.Euler(0,yaw,0);
                float Foot(float u,float v){
                    var p=origin+rotation*new Vector3(u,0,v);
                    return ground(p.x,p.z);
                }
                var b=new Batch(new System.Random(seed),2,envelope);
                build(b,Foot);
                if(b.Vertices.Count==0)return;
                b.RuinRotateVista(origin,yaw);
                var lo=b.Vertices[0];var hi=lo;
                foreach(var p in b.Vertices){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
                var a=Rect.MinMaxRect(lo.x-.06f,lo.z-.06f,hi.x+.06f,hi.z+.06f);
                if((distant?farSafe(a):safe(a)))emit(b,"Ancient city / "+name);
            }

            // 16: the lower crossing is close enough to read its piers, open barrels
            // and the line of water beneath, without touching either playable bank.
            Site("lower ravine aqueduct",-42.3f,-34.9f,-144f,new Rect(-18,-5,36,10),255399,true,
                (b,g)=>b.CityArtViaduct(g,4,5.40f,3.8f,9f,0));
            // 09: a separate aqueduct at upper depth. The dark cavern stays visible
            // through the barrels. The upper relic is intentionally incomplete.
            Site("upper garden aqueduct",-62.8f,33.2f,-90f,new Rect(-18,-4.7f,36,9.4f),419561,true,
                (b,g)=>b.CityArtViaduct(g,5,4.35f,3.4f,33.1f,1));
            // 06: broad silhouette behind the floor, with foundations continuing
            // into the riverbed and quarters stepped off the route.
            Site("northern crossing",23,98,9f,new Rect(-18,-5,36,10),693141,true,
                (b,g)=>b.CityArtViaduct(g,4,5.75f,3.5f,10.8f,2));
            Site("southern gate and stone quarter",-39.2f,-49.2f,-18f,new Rect(-9,-5,18,10),22321,true,
                (b,g)=>b.CityArtQuarter(g,1,1.9f));
            Site("south-west cloister and bell tower",-49,-58,17f,new Rect(-10,-5.7f,20,11.4f),131121,true,
                (b,g)=>b.CityArtQuarter(g,0,3.15f));
            Site("cistern skyline houses",102,40,-23f,new Rect(-7.3f,-4.4f,14.6f,8.8f),15731,true,
                (b,g)=>b.CityArtQuarter(g,2,2.1f));
            Site("west embankment terrace",-35,-5,-9f,new Rect(-5.1f,-3.1f,10.2f,6.2f),66821,false,
                (b,g)=>b.CityArtQuarter(g,3,.75f));

            // Separate, hand-placed silhouettes for each exposed side of the
            // floor. Camera sightlines are the approved 10–15, not gameplay axes.
            Site("southern market skyline",16,-36,-12f,new Rect(-13,-6.5f,26,13),424371,true,
                (b,g)=>b.CityArtSkyline(g,0,15.2f));
            Site("south-eastern spillway quarter",101,-5,98f,new Rect(-13,-6.5f,26,13),9629,true,
                (b,g)=>b.CityArtSkyline(g,1,16.3f));
            Site("west north buttress city",-64,68,-83f,new Rect(-13,-6.5f,26,13),451741,true,
                (b,g)=>b.CityArtSkyline(g,2,19.5f));
            Site("north temple terrace",2,91,9f,new Rect(-13,-6.5f,26,13),72461,true,
                (b,g)=>b.CityArtSkyline(g,1,14.4f));
            Site("eastern flooded gate",107,25,117f,new Rect(-13,-6.5f,26,13),49711,true,
                (b,g)=>b.CityArtSkyline(g,2,14.0f));
            Site("stairs distant district",105,76,108f,new Rect(-13,-6.5f,26,13),93581,true,
                (b,g)=>b.CityArtSkyline(g,0,14.6f));

            Site("market approach foundations",17,-15,-6f,new Rect(-5.1f,-3.05f,10.2f,6.1f),73831,false,
                (b,g)=>b.CityArtQuarter(g,3,.5f));
        }

        sealed partial class Batch
        {
            // Lightly chipped solid courses. The side faces have coherent outward
            // normals and vertical texture scale; the object never projects collision.
            void CityArtCourse(float x,float z,float w,float d,float low,float high,Color col,float taper=1f)
            {
                var a=P(x-w*.5f,low,z-d*.5f);var b=P(x+w*.5f,low,z-d*.5f);
                var c=P(x+w*.5f,low,z+d*.5f);var e=P(x-w*.5f,low,z+d*.5f);
                var aa=P(x-w*.5f*taper,high,z-d*.5f*taper);var bb=P(x+w*.5f*taper,high,z-d*.5f*taper);
                var cc=P(x+w*.5f*taper,high,z+d*.5f*taper);var ee=P(x-w*.5f*taper,high,z+d*.5f*taper);
                Q(a,aa,bb,b,Shade(col));Q(b,bb,cc,c,Shade(col));Q(c,cc,ee,e,Shade(col));Q(e,ee,aa,a,Shade(col));
                Q(aa,ee,cc,bb,col);Q(a,b,c,e,Color.Lerp(col,_dark,.35f));
            }

            // Stone barrel with open passage, variable voussoirs, intrados
            // and irregular broken parapet. No dark opaque plane in the opening.
            void CityArtArch(float x,float z,float r,float spring,float halfDepth,float coping,float stoneWidth,int style)
            {
                int n=style==3?8:12;
                float outer=r+stoneWidth;
                var band=Color.Lerp(_stone,_accent,.44f); band.a=.115f;
                var inside=Color.Lerp(_stone,_dark,.29f); inside.a=.115f;
                for(int i=0;i<n;i++){
                    float a=Mathf.PI*i/n,b=Mathf.PI*(i+1)/n;
                    Vector3 Arc(float t,float rad,float v)=>P(x-Mathf.Cos(t)*rad,spring+Mathf.Sin(t)*rad,v);
                    float f=z-halfDepth,back=z+halfDepth;
                    var a0=Arc(a,r,f);var b0=Arc(b,r,f);
                    var a1=Arc(a,r,back);var b1=Arc(b,r,back);
                    var u=Arc(a,outer,f);var v=Arc(b,outer,f);
                    var uu=Arc(a,outer,back);var vv=Arc(b,outer,back);
                    Q(a0,b0,b1,a1,Shade(inside,.77f,.98f));
                    Q(a0,u,v,b0,Shade(band,.79f,1.16f));Q(a1,b1,vv,uu,Shade(band,.76f,1.08f));
                    var cu=P(u.x,coping,f);var cv=P(v.x,coping,f);
                    var cU=P(u.x,coping,back);var cV=P(v.x,coping,back);
                    Q(u,cu,cv,v,Shade(_stone,.84f,1.06f));Q(uu,vv,cV,cU,Shade(_stone,.80f,.99f));
                    Q(cu,cU,cV,cv,Shade(band));
                    if(style!=3 && i%3==1){
                        float t=(a+b)*.5f,da=(b-a)*.30f;
                        float rx=style==0 && i==n/2?outer+.12f:outer-.065f;
                        var m=Arc(t-da,r-.025f,f-.06f);var n0=Arc(t+da,r-.025f,f-.06f);
                        Q(m,Arc(t-da,rx,f-.08f),Arc(t+da,rx,f-.08f),n0,Shade(band,.92f,1.17f));
                    }
                }
            }

            internal void CityArtViaduct(Func<float,float,float> ground,int spans,float pitch,float depth,float crown,int style)
            {
                var masonry=Color.Lerp(_stone,_accent,.23f); masonry.a=.115f;
                float r=pitch*.38f, half=depth*.5f, spring=crown-r-.85f;
                for(int i=0;i<=spans;i++){
                    float x=(i-spans*.5f)*pitch;
                    float low=Mathf.Min(ground(x-1f,0),Mathf.Min(ground(x+1f,0),
                        Mathf.Min(ground(x,-half),ground(x,half))))-.62f;
                    low=Mathf.Min(low,spring-2f);
                    float shoulder=Mathf.Min(spring-.72f,low+Mathf.Max(1.25f,(spring-low)*.24f));
                    RuinConnectedFooting(x,0,pitch*.29f,depth*.9f,low-.55f,shoulder,7);
                    CityArtCourse(x,0,pitch*.31f,depth*1.14f,shoulder-.23f,spring+.24f,masonry,.82f);
                    CityArtCourse(x,0,pitch*.32f,depth*1.13f,spring-.36f,spring+.22f,_accent,.93f);
                    if(i>0&&i<spans){
                        float seam=Mathf.Max(.22f,pitch-2f*(r+.56f)+.04f);
                        CityArtCourse(x,0,seam,depth*.96f,spring+.10f,crown+.04f,masonry);
                    }
                    if(i==0||i==spans){
                        CityArtCourse(x,0,pitch*.47f,depth*1.18f,spring+.12f,crown+.04f,masonry,.80f);
                        if((i==0&&style!=2)||(i==spans&&style==2))
                            CityArtCourse(x,0,pitch*.35f,depth*.88f,crown-.04f,crown+F(2.6f,4.1f),masonry,.88f);
                    }
                }
                for(int i=0;i<spans;i++){
                    float x=(i+.5f-spans*.5f)*pitch;
                    CityArtArch(x,0,r,spring,half,crown,.56f,style);
                    if(i==1||i==spans-1)PaintRuinsFoliage(P(x,crown+.04f,half*.96f),Vector3.forward,true,style==1?.76f:.63f);
                    CityArtCourse(x,0,pitch+.035f,depth*1.09f,crown-.14f,crown+.19f,masonry,.95f);
                    for(int j=0;j<4;j++){
                        if((i+j+style)%5==0||(style==1&&i==spans-1&&j>0))continue;
                        float dx=(j-1.5f)*pitch*.239f;
                        CityArtCourse(x+dx,-half*.86f,pitch*.246f,.34f,crown+.15f,crown+F(.48f,1.02f),
                            Shade(Color.Lerp(masonry,_lichen,(i+j)%3*.12f)),.86f);
                    }
                }
            }


            internal void CityArtSkyline(Func<float,float,float> ground,int style,float tier)
            {
                var grey=new Color(.39f,.46f,.40f,.115f).linear;
                grey.a=.115f;
                var brick=new Color(.56f,.51f,.35f,.115f).linear;
                brick.a=.115f;
                float lo=Mathf.Min(ground(-8,-2),Mathf.Min(ground(0,0),ground(8,2)))-1.0f;
                for(int i=0;i<3;i++){
                    float x=(i-1)*6.7f, z= -.91f+1.67f*i;
                    float h=tier-(i==1?0f:style==1&&i==0?4.3f:5.7f);
                    float w=i==1?3.94f:3.26f, dep=i==1?3.45f:2.86f;
                    RuinTerraceSeat(x,z,w+1.08f,dep+1.24f,lo,h-.03f);
                    CityArtCourse(x,z,w*1.52f,dep*1.41f,h-.52f,h+.17f,grey,.97f);
                    float front=z-dep*.73f;
                    float r=(i==1?1.12f:.91f),spring=h+1.52f;
                    if(style==0&&i==2){
                        // Bell house, missing roof. Keep voids between the posts.
                        CityArtCourse(x-1.10f,front,1.08f,1.42f,h, h+6.05f,brick,.80f);
                        CityArtCourse(x+1.10f,front,1.08f,1.42f,h, h+5.25f,grey,.88f);
                        CityArtCourse(x,front,3.10f,1.48f,h+4.0f,h+4.6f,brick,.91f);
                    }else if(style==1&&i==0){
                        CityArtCourse(x-1.24f,front,.7f,1.6f,h,h+2.7f,grey,.81f);
                        CityArtCourse(x+1.32f,front,.81f,1.42f,h,h+2.12f,brick,.88f);
                        CityArtCourse(x+1.10f,z+1.0f,1.15f,1.38f,h,h+3.06f,brick,.91f);
                    }else{
                        CityArtArch(x,front,r,spring,.57f,h+4.02f,.38f,3);
                        CityArtCourse(x-r-.22f,front,.68f,1.16f,h,spring+.04f,brick,.89f);
                        CityArtCourse(x+r+.22f,front,.68f,1.16f,h,spring+.04f,grey,.91f);
                        CityArtCourse(x-w*.43f,z+.75f,.63f,2.4f,h,h+4.28f,grey,.96f);
                    }
                    if(i==1||i==style)PaintRuinsFoliage(P(x+w*.38f,h+.14f,z+dep*.39f),Vector3.back,false,.70f);
                    if(i==2)RuinGroundGrowth(x-1.7f,h-.08f,z-dep*.27f,.92f,false,style%3);
                }
            }

            internal void CityArtQuarter(Func<float,float,float> ground,int style,float tier)
            {
                var c=Color.Lerp(_stone,_accent,.28f); c.a=.115f;
                int units=style==3?3:5;
                for(int i=0;i<units;i++){
                    float x=style==3?(i-1)*2.65f:(i-2)*3.05f;
                    float z=i%2==0?-.75f:1.55f;
                    float foundation=ground(x,z)+.25f;
                    float y=foundation+tier*(.38f+i*.12f);
                    float w=style==3?2.36f:2.9f, d=style==3?2.35f:3.40f;
                    float low=Mathf.Min(ground(x-w*.49f,z),Mathf.Min(ground(x+w*.49f,z),
                        Mathf.Min(ground(x,z-d*.49f),ground(x,z+d*.49f))))-.58f;
                    RuinConnectedFooting(x,z,w*.54f,d*.54f,low-.43f,y,7);
                    CityArtCourse(x,z,w*1.06f,d*1.05f,y-.40f,y+.08f,c,.97f);
                    float h=style==3?F(1.30f,2.24f):F(2.32f,4.46f);
                    float e=z-d*.47f;
                    float r=w*.30f,depth=.31f;
                    float archSpring=y+h*.35f;
                    CityArtArch(x,e,r,archSpring,depth,h+y,.34f,3);
                    CityArtCourse(x-r-.17f,e,.37f,.67f,y,archSpring+.08f,c);
                    CityArtCourse(x+r+.17f,e,.37f,.67f,y,archSpring+.08f,c);
                    CityArtCourse(x-w*.44f,z,.30f,d*.90f,y,y+h*F(.45f,.85f),c,.98f);
                    CityArtCourse(x+w*.44f,z,.31f,d*.88f,y,y+h*F(.30f,.75f),c,.96f);
                    if(style!=3 && (i+style)%3==0){
                        CityArtCourse(x,z+d*.36f,w*.83f,.58f,y,y+h*1.04f,c,.94f);
                        CityArtCourse(x,z+d*.36f,w*.94f,.74f,y+h*.94f,y+h*1.12f,c);
                    }
                    if(style==0&&i==3){
                        float cy=y+h*.87f;
                        CityArtCourse(x,z+1.6f,w*.70f,d*.47f,y,cy+3.45f,c,.82f);
                        CityArtCourse(x,z+1.60f,w*.77f,d*.53f,cy+3.35f,cy+3.72f,_accent,.89f);
                        CityArtCourse(x,z+1.60f,w*.62f,d*.37f,cy+3.68f,cy+4.40f,c,.68f);
                    }
                }
            }
        }
    }
}

