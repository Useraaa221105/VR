using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        // Bastion: wet blue slate / warm limestone / blood-red standards.
        // Cinder Ward: smoke-dark timber and sallow plaster below the copper Crown.
        // Positive Z points out of a district; its street-facing side is local -Z.
        // These buildings are silhouettes and scenic models, never gameplay objects.
        static void Fort(Backdrop b)
        {
            var m=new CrownMasonry(b,false);
            m.Vault();
            var axis=Mathf.Lerp(b.C.x,b.Eye.x,.48f);
            var n=m.Front(new Vector3(axis,0,b.Max.z),0);
            // A high donjon and massive arched barbican form a single landmark,
            // not an unbroken wall drawn level with the playable parapet.
            m.Stronghold(n);
            var e=m.Front(new Vector3(b.Max.x,0,b.C.z),90);
            var w=m.Front(new Vector3(b.Min.x,0,b.C.z),-90);
            float reach=(b.Max.z-b.Min.z)*.5f+8;
            m.HighWalk(e,reach,13f,8.2f,false);
            m.Outpost(e,-reach-1,13,6.4f,16,true);
            m.Outpost(e,reach+1,13,5.6f,12,false);
            m.Outpost(w,-reach+6,18,6.1f,14,true);
            m.Outpost(w,reach-7,21,6.8f,19,false);
            m.Hall(w,-1,16,Mathf.Max(10,reach*.84f),9f);
            // The back vista looks down over a split causeway to the watch-gate.
            var s=m.Front(new Vector3(b.Eye.x,0,b.Min.z),180);
            m.HighWalk(s,26,19,1.1f,true);
            m.Outpost(s,-23,20,5.7f,11,false);
            m.Outpost(s,17,21,6.5f,15,true);
            m.March(s,4,37,24,6);
            m.March(w,1,44,23,13);
            m.March(e,6,53,26,15);
            m.Horizon();
        }

        static void City(Backdrop b)
        {
            var m=new CrownMasonry(b,true);
            m.Vault();
            // The old arrival street extends behind the arena from -18 to -25.
            // Keep the open avenue exactly in line with the player's entry view.
            var n=m.Front(new Vector3(0,0,18),0);
            var s=m.Front(new Vector3(0,0,-25.5f),180);
            var e=m.Front(new Vector3(18,0,0),90);
            var w=m.Front(new Vector3(-18,0,0),-90);
            m.Palace(n);
            m.Ward(n,0);
            m.Ward(e,1);
            m.Ward(s,2);
            m.Ward(w,3);
            // Opposite sides have different skylines: a broken viaduct on the
            // west, a leaning chimney district and a burnt bell tower east.
            m.HighWalk(w,26f,21f,8.8f,true);
            m.Outpost(w,-26,21,5.5f,13,false);
            m.BellTower(e,4,16,4.8f,15);
            m.BellTower(s,-8,23,6,12);
            m.MarshFire(w,9,-1,12,1.1f);
            m.MarshFire(e,-8,-1,9,.87f);
            m.MarshFire(s,14,-1,8,.74f);
            m.MarshFire(n,-15,-1,11,1.3f);
            m.Horizon();
        }

        sealed class CrownMasonry
        {
            readonly Backdrop b;
            readonly bool burnt;
            readonly Color stone, light, dark, shale, cloth, accent, coal, glow;
            readonly Color wood=new Color(.19f,.125f,.109f);
            readonly Color iron=new Color(.133f,.133f,.164f);
            static readonly Vector3 Y=Vector3.up;
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

            public CrownMasonry(Backdrop landscape,bool city)
            {
                b=landscape; burnt=city;
                stone=city?new Color(.444f,.317f,.261f):new Color(.445f,.493f,.541f);
                light=city?new Color(.665f,.489f,.324f):new Color(.731f,.674f,.55f);
                dark=city?new Color(.255f,.188f,.201f):new Color(.239f,.28f,.353f);
                shale=city?new Color(.345f,.216f,.215f):new Color(.27f,.322f,.406f);
                cloth=city?new Color(.52f,.121f,.055f):new Color(.51f,.134f,.103f);
                accent=new Color(.973f,.657f,.223f);
                coal=new Color(.103f,.079f,.093f);
                glow=new Color(1f,.345f,.078f);
            }

            public struct Facade
            {
                public Vector3 origin, right, forward;
                public float heading;
                public Vector3 P(float x,float y,float z)=>origin+right*x+Y*y+forward*z;
            }
            public Facade Front(Vector3 o,float heading)
            {
                var q=Quaternion.Euler(0,heading,0);
                return new Facade{origin=o,right=q*Vector3.right,forward=q*Vector3.forward,heading=heading};
            }
            void Block(Facade f,float x,float y,float z,float w,float h,float d,Color color)
                            {
                if(color==stone || color==dark || color==light || color==shale)
                    b.StrataBlock(f.P(x,y,z),V(w,h,d),color,f.heading);
                else b.Block(f.P(x,y,z),V(w,h,d),color,f.heading);
            }
            void Quad(Facade f,float x,float y,float z,float w,float h,Color c)
            {
                var p=f.P(x,y,z); var a=f.right*(w*.5f); var u=Y*(h*.5f);
                b.Quad(p-a-u,p-a+u,p+a+u,p+a-u,c);
            }

            // A continuous inward-facing faceted shell with offsets at the lip,
            // teeth at two depths and an asymmetrical coloured opening overhead.
            public void Vault()
            {
                Color low=burnt?new Color(.348f,.182f,.178f):new Color(.185f,.253f,.323f);
                Color high=burnt?new Color(.46f,.236f,.167f):new Color(.246f,.332f,.394f);
                Color rim=burnt?new Color(.84f,.362f,.173f):new Color(.423f,.591f,.659f);
                var pivot=b.C;
                b.Block(pivot-Y*28f,V(294,1,294),low*.38f);
                const int N=31;
                var rings=new Vector3[6,N];
                for(int k=0;k<N;k++)
                {
                    float a=2*Mathf.PI*k/N;
                    var dir=V(Mathf.Sin(a),0,Mathf.Cos(a));
                    float u=Mathf.Sin(2.73f*k+.3f),v=Mathf.Cos(1.33f*k);
                    rings[0,k]=pivot+dir*(123+8*u)-Y*31;
                    rings[1,k]=pivot+dir*(113+9*v)+Y*(19+6*u);
                    rings[2,k]=pivot+dir*(91+12*u)+Y*(45+6*v);
                    rings[3,k]=pivot+dir*(57+8*v)+Y*(63+5*u)+V(-7,0,4);
                    rings[4,k]=pivot+dir*(25+4*u)+Y*(74+4*v)+V(-12,0,9);
                    rings[5,k]=pivot+dir*(18+2*v)+Y*(79+3*u)+V(-14,0,11);
                }
                for(int k=0;k<N;k++)
                {
                    int j=(k+1)%N;
                    for(int r=0;r<5;r++)
                    {
                        float d=.73f+.26f*(.5f+.5f*Mathf.Cos(k*2.37f+r*.53f));
                        var tint=r==4?rim:Color.Lerp(low,high,.22f*r);
                        b.Quad(rings[r,k],rings[r+1,k],rings[r+1,j],rings[r,j],tint*d);
                    }
                    if(k%3==1)continue;
                    float t=6+(k*23)%14;
                    var p=rings[k%2==0?3:2,k]+Y*2;
                    b.Tube(p,p+V(1,-t,2),3.55f,.28f,low*.82f,5);
                    if(k%2==0)b.Tube(p+V(4,1,-2),p+V(5,-t*.59f,-1),2.05f,.18f,low,5);
                }
                // A full three-dimensional lip covers the opening if the original
                // camera uses a solid background rather than an authored sky.
                b.Block(pivot+V(-14,86,11),V(59,2,55),Color.Lerp(rim,light,.38f));
            }

            public void Horizon()
            {
                // Far LOD: a handful of coarse masses, no room-sized kit meshes.
                for(int j=0;j<21;j++)
                {
                    float a=(j+.41f)*Mathf.PI*2/21;
                    var dir=V(Mathf.Sin(a),0,Mathf.Cos(a));
                    var p=b.C+dir*(82+(j*37)%17);
                    float top=3+(j*13)%21;
                    var tint=Color.Lerp(shale,dark,.38f+.25f*Mathf.Sin(j*2));
                    b.Rock(p+Y*(top*.5f-15),V(25+j%3*7,top+40,26+j%4*4),tint,4401+j);
                    if(j%3==0)continue;
                    float h=5+(j*31)%13;
                    b.Tube(p+Y*(top-6),p+Y*(top+h),4.8f,3.7f,tint*.76f,7);
                    b.Tube(p+Y*(top+h),p+Y*(top+h+4+j%5),4.1f,.24f,tint*.55f,7);
                    var wing=p+V(5,top,2);
                    b.Block(wing,V(8,9,4),tint);
                    b.Prism(wing+Y*6,V(5,3,8.8f),tint*.62f,90);
                }
            }

            // Two tapered corbel bands, slit windows, machicolations and spires
            // alternate with the original licensed square tower kit.
            void Spire(Facade f,float x,float foot,float z,float r,float h,bool regal)
            {
                var p=f.P(x,foot,z);
                var q=p+Y*h;
                var wall=regal?light:stone;
                b.Tube(p,q,r*1.09f,r,wall,8);
                b.Tube(q-Y*r*.64f,q-Y*r*.34f,r,r*1.19f,dark,8);
                b.Tube(q-Y*r*.35f,q+Y*r*.05f,r*1.19f,r*1.22f,wall,8);
                float l=r*(regal?3.08f:1.74f);
                var tip=q+Y*l;
                b.Tube(q,tip,r*1.36f,.10f,regal?new Color(.256f,.324f,.33f):dark*.78f,8);
                if(regal)
                {
                    b.Tube(q+Y*l*.59f,q+Y*l*.66f,r*.64f,r*.535f,accent,8);
                    b.Tube(tip-Y*.25f,tip+Y*1.68f,.32f,.035f,accent,5);
                }
                for(int i=-1;i<=1;i++)
                {
                    var dir=f.forward*(-Mathf.Cos(.785398f*i))+f.right*Mathf.Sin(.785398f*i);
                    var at=q+dir*(r*1.012f)-Y*r*1.26f;
                    b.Block(at,V(r*.22f,r*.84f,r*.20f),regal?accent:iron,f.heading-45*i);
                }
            }


            void WardTower(Facade f,float x,float baseY,float z,float r,float h)
            {
                var foot=f.P(x,baseY,z);
                var head=f.P(x,baseY+h,z);
                b.Tube(foot,head,r*1.11f,r,stone,12);
                b.Tube(head-Y*.65f,head+Y*.13f,r,r*1.17f,dark,12);
                b.Tube(head+Y*.13f,head+Y*.54f,r*1.17f,r*1.18f,shale,12);
                for(int i=0;i<12;i++){
                    float a=i*Mathf.PI/6;
                    var radial=f.right*Mathf.Sin(a)-f.forward*Mathf.Cos(a);
                    var withYaw=f.heading-i*30f;
                    if(i%3!=1)
                        b.StrataBlock(head+radial*(r*1.02f)+Y*(1.04f+(i%3)*.09f),V(r*.33f,1.11f,r*.30f),stone,withYaw);
                    if(i%2==0){
                        var w=foot+Y*(h*.68f)+radial*(r*1.035f);
                        b.Block(w,V(r*.11f,1.92f,.24f),iron,withYaw);
                        b.StrataBlock(w+Y*1.04f,V(r*.19f,.22f,.31f),light*.60f,withYaw);
                    }
                }
            }

            void Standard(Facade f,float x,float top,float z,float w,float h)
            {
                var p=f.P(x,top,z);
                var a=f.right*(w*.5f);
                var mid=p-Y*(h*.72f)-f.forward*.16f;
                var tail=p-Y*h-f.forward*.23f;
                b.Tube(p-a*1.22f,p+a*1.22f,.075f,.075f,accent,5);
                b.Quad(mid-a,p-a,p+a,mid+a,cloth);
                b.Quad(tail-a,mid-a,mid,tail+Y*(h*.19f),cloth);
                b.Quad(tail+Y*(h*.19f),mid,mid+a,tail+a,cloth);
                var c=p-Y*(.34f*h)-f.forward*.14f;
                b.Quad(c-a*.68f,c+Y*w*.5f,c+a*.68f,c-Y*w*.5f,accent);
            }

            // Thick arch intrados cast into the bridge: an actual hole through
            // the structure rather than an arch painted onto a rectangular wall.
            void Span(Facade f,float x,float y,float z,float width,float rise,float depth,Color stoneColor)
            {
                var n=f.forward*depth; var soffit=stoneColor*.58f;
                var u=f.P(x-width*.5f,y-rise,z-depth*.5f);
                var t=f.P(x-width*.5f,y+.62f,z-depth*.5f);
                for(int i=1;i<=8;i++)
                {
                    float a=i*Mathf.PI/8;
                    float dx=x-width*.5f*Mathf.Cos(a);
                    var v=f.P(dx,y-rise+rise*Mathf.Sin(a),z-depth*.5f);
                    var l=f.P(dx,y+.62f,z-depth*.5f);
                    b.Quad(u,t,l,v,i%2==0?stoneColor:stoneColor*.91f);
                    b.Quad(u+n,v+n,l+n,t+n,stoneColor*.82f);
                    b.Quad(u,v,v+n,u+n,soffit);
                    t=l;u=v;
                }
            }

            public void HighWalk(Facade f,float reach,float z,float y,bool broken)
            {
                int count=Mathf.Clamp(Mathf.RoundToInt(reach*.25f),4,8);
                float step=reach*2/count;
                for(int i=0;i<=count;i++)
                {
                    float x=-reach+i*step;
                    bool breach=broken && i==count/2;
                    float top=breach?y-3.0f:y;
                    Block(f,x,(top-24)*.5f,z,1.68f,top+24,3.55f,dark);
                    Block(f,x,top-.7f,z,2.21f,1.15f,3.9f,stone);
                    if(breach)
                    {
                        b.Rock(f.P(x,top,z),V(2.6f,2.1f,4.2f),shale,621);
                        continue;
                    }
                    if(i==count || (broken && i+1==count/2))continue;
                    float center=x+step*.5f;
                    Span(f,center,y-.4f,z,step-1.6f,step*.42f,3.35f,stone);
                    Block(f,center,y+.22f,z,step+.01f,.48f,3.9f,light);
                    Block(f,center,y+.64f,z-1.7f,step,.58f,.35f,dark);
                    for(int q=-1;q<=1;q++)
                        Block(f,center+q*step/3f,y+1.22f,z-1.7f,step*.16f,.59f,.54f,stone);
                    if(!burnt && i%2==0)Standard(f,x,y+.05f,z-2.03f,1.2f,3.8f);
                }
            }

            public void Outpost(Facade f,float x,float z,float w,float top,bool crowned)
            {
                var g=f.P(x,top-w*1.32f,z);
                var c=burnt?shale:stone;
                Block(f,x,(g.y-26)*.5f,z,w*.89f,26+g.y,w*.89f,dark);
                b.Rock(f.P(x,-13,z),V(2.3f*w,28,2.1f*w),shale,801+(int)z+(int)(x*3));
                if(!b.Model("tower",g,V(w,w*1.36f,w),f.heading,c))
                {
                    Block(f,x,g.y+w*.61f,z,w*.88f,w*1.22f,w*.88f,c);
                    Block(f,x,top-.5f,z,w,1,w,light);
                    for(int i=-2;i<=2;i++)Block(f,x+i*w*.20f,top+.38f,z-w*.45f,w*.11f,.88f,.7f,c);
                }
                if(crowned)
                {
                    b.Prism(f.P(x,top+w*.30f,z),V(.98f*w,.84f*w,.92f*w),shale*.72f,f.heading);
                    Block(f,x,top+w*.70f,z,.29f,.26f,w,light);
                }
                if(!burnt)Standard(f,x,top-w*.32f,z-w*.52f,w*.34f,w*.96f);
                else Quad(f,x,top-w*.63f,z-w*.505f,.65f,w*.36f,glow);
            }

            public void Stronghold(Facade f)
            {
                // North cliff: keep, lower gate, raised guards' bridge and
                // flanking salients are offset enough for a readable profile.
                b.Rock(f.P(-3,-9,39),V(49,39,30),shale,331);
                Block(f,-3,1,40,28,21,15,dark);
                Block(f,-3,16,41,19,18,11,stone);
                Block(f,-3,24.5f,41,20.5f,1.65f,12,light);
                Block(f,-3,25.92f,41,16.9f,1.25f,10.9f,shale);
                for(int x=-3;x<=3;x++)Block(f,-3+x*2.31f,27.05f,35.78f,1.29f,1.29f,1.18f,stone);

                // War-facing silhouette: plain paired drum towers and a stepped keep,
                // with louvered sally-port openings behind the curtain instead of palace spires.
                WardTower(f,-10,7,36,3.35f,20);
                WardTower(f,5,7,36,3.5f,16);
                WardTower(f,-1,13,43,4.85f,20);
                for(int k=-2;k<=2;k++)Quad(f,-3+k*2.13f,20,35.4f,.82f,4.68f,k==0?shale:iron);
                for(int side=-1;side<=1;side+=2)
                {
                    Outpost(f,side*8,21,7.8f,side<0?14:17,side>0);
                    Block(f,side*18,1.5f,24,14,15,3.1f,stone);
                    Block(f,side*18,8.95f,24,14,.76f,4,light);
                    // Staggered plinths and buttresses break the blank curtain into bays.
                    for(int pier=0;pier<3;pier++)
                    {
                        float tx=side*(13.4f+pier*4.41f);
                        Block(f,tx,-1.75f,21.82f,1.4f,13.67f,1.21f,stone);
                        Block(f,tx,-6.7f,21.57f,1.95f,2.82f,1.56f,shale);
                        Block(f,tx,5.04f,21.78f,1.72f,.46f,1.4f,light*.76f);
                        for(int course=0;course<5;course++)
                            b.StrataBlock(f.P(tx+(course%2==0?.06f:-.08f),-5.18f+course*2.3f,21.1f),
                                V(1.48f,.24f,.27f),Color.Lerp(stone,shale,.62f),f.heading);
                    }
                    for(int j=0;j<6;j++)Block(f,side*(12+j*2.4f),9.85f,23,1.24f,1.16f,1.54f,stone);
                    Spire(f,side*25,-10,25,3.3f,20,false);
                    Standard(f,side*16.9f,8.91f,22.18f,2.85f,6.01f);
                }
                Block(f,0,-7,21,11,14,6,shale);
                if(!b.Model("gate",f.P(0,-.23f,21),V(3.75f,10.1f,10.7f),90,light))
                {
                    Span(f,0,8,21,10,5.12f,3.8f,light);
                    for(int side=-1;side<=1;side+=2)Block(f,side*4.7f,1.45f,21,1.28f,3,3.81f,stone);
                }
                Block(f,0,10.22f,21,12,.81f,4.4f,dark);
                for(int i=-3;i<=3;i++)Block(f,1.65f*i,10.97f,20,.9f,1.25f,1,light);
                for(int i=-3;i<=3;i++)Block(f,.63f*i,2.6f,21,.12f,5.4f,.14f,iron);
                // Broken forward apron: doesn't invite the player into a dead path.
                var p=f.P(0,-5.55f,14);
                if(!b.Model("bridge",p,V(11,5.7f,5.6f),90,stone))
                    Block(f,0,-.38f,14,5,.76f,11,stone);
                b.Rock(f.P(0,-4.75f,9),V(6.2f,8.73f,5.9f),dark,614);
                March(f,-32,47,13,10);
                March(f,34,45,16,7);
            }

            public void March(Facade f,float x,float z,float r,float y)
            {
                Block(f,x,(y-24)*.5f,z,r*2,y+24,4.6f,dark);
                Block(f,x,y-.51f,z,2*r,1.03f,5.52f,stone);
                for(int j=0;j<10;j++)Block(f,x+r*(j-4.5f)*.2f,y+.78f,z-1.9f,r*.103f,1.65f,1.1f,stone);
                Spire(f,x-r,-17,z,3.8f,y+23,false);
                Spire(f,x+r,-18,z,3.1f,y+21,false);
            }

            public void Hall(Facade f,float x,float z,float w,float y)
            {
                Block(f,x,(y-23)*.5f,z,w,y+23,8,stone);
                b.Prism(f.P(x,y+2.52f,z),V(9.2f,5.52f,w+1),dark*.76f,f.heading+90);
                Block(f,x,y-4.68f,z-4.68f,w+1,.55f,2.84f,dark);
                Block(f,x,y,z-4.8f,w+.6f,.52f,2.68f,light);
                for(int k=-2;k<=2;k++)
                {
                    float px=x+k*w*.195f;
                    Block(f,px,y-2.18f,z-5.52f,.48f,4.62f,.58f,light);
                    if(k!=2)Quad(f,px+w*.098f,y-2.37f,z-4.07f,.92f,2.50f,k==0?shale:iron);
                }
                if(!b.Model("wall",f.P(x,y-4.59f,z-5.83f),V(.74f,1.4f,w+.5f),f.heading+90,stone))
                    Block(f,x,y-3.96f,z-5.83f,w+1,1.32f,.6f,stone);
                Standard(f,x,y-.35f,z-6.27f,2.31f,5.15f);
            }

            // Palace on a shelf beyond the old road. The central spire and two
            // flanking roofs share a copper silhouette against the vault light.
            public void Palace(Facade f)
            {
                b.Rock(f.P(0,-8,44),V(53,38,33),dark,1915);
                Block(f,0,-3,45,38,26,22,dark);
                Block(f,0,10,45,39,1.16f,23,light);
                Block(f,0,17,45,26,15,13,stone);
                Block(f,0,24.6f,45,28,1.32f,14,light);
                b.Prism(f.P(0,28,45),V(15,6.9f,29),new Color(.213f,.30f,.31f),90);

                // The palace burned inward. Its open lantern stands in silhouette against the rock,
                // with the neighboring west tower and stairs interrupted by the collapse.
                var p=f.P(0,35,46);
                b.Tube(p,p+Y*3.1f,4.75f,4.34f,coal,12);
                for(int j=0;j<12;j++){
                    float a=j*Mathf.PI/6;
                    var u=f.right*Mathf.Sin(a)+f.forward*Mathf.Cos(a);
                    float h=3f+(j*13%7)*.37f;
                    if(j==3||j==4||j==5)continue;
                    b.StrataBlock(p+u*4.03f+Y*(2.72f+h*.5f),V(.67f,h,1.12f),j%3==0?stone:shale,f.heading+j*30f);
                    if(j%3==0)
                        b.Block(p+u*4.13f+Y*6.43f,V(.79f,.28f,.89f),dark,f.heading+j*30f);
                }
                // Two soot fans read as one damaged face with a lighter surviving wall behind.
                for(int j=0;j<6;j++){
                    float dx=-11f+j*1.42f;
                    var a=f.P(dx,13,38.325f);
                    var k=f.P(dx-1.5f,19+j%3*1.4f,38.325f);
                    var t=f.P(dx-2.9f,22+j%3*.78f,38.325f);
                    b.StrataQuad(a,k,t,a+f.right*1.21f,Color.Lerp(shale,coal,(j+2)/9f));
                }

                for(int side=-1;side<=1;side+=2)
                {
                    Spire(f,side*11,9,39,3.03f,18,true);
                    if(side>0) Spire(f,side*18,-10,36,3.50f,28,true);
                    else WardTower(f,side*18,-10,36,3.63f,25);
                    Spire(f,side*7,10,34,1.7f,10,false);
                    Block(f,side*13,5,33,11,11,6,stone);
                    Block(f,side*13,11,33,11,.62f,6.71f,light);
                    for(int k=0;k<4;k++)Quad(f,side*(9+2*k),7,29.9f,.64f,3,k==0?accent:coal);
                }
                for(int j=-3;j<=3;j++)
                {
                    float y=18.6f-.8f*Mathf.Abs(j);
                    Quad(f,j*2.1f,y,38.38f,1.28f,(y-12)*1.42f,j%2==0?accent:iron);
                    Block(f,j*2.1f+1.02f,17,38.14f,.36f,13.68f,.98f,light);
                }
                Block(f,0,16.91f,34.4f,13,1.1f,5.25f,light);
                Span(f,0,15.94f,34,10,5,4.6f,light);
                for(int i=0;i<16;i++)
                {
                    float t=i/15f;
                                        float breakSide=i%5==1?.55f:i%5==2?-.66f:0;
                    Block(f,breakSide,5*t-1,13+1.33f*i,11-t*3-Mathf.Abs(breakSide)*1.5f,1.6f+10*t,1.42f,i%4==3?light*.84f:stone);
                    if(i%5==1 || i%5==3 || i==14){
                        float w=11-t*3-Mathf.Abs(breakSide)*1.5f;
                        float side=i%5==1?-1:1;
                        float rockX=breakSide+side*(w*.5f-.94f);
                        float rockY=10*t-.20f+.20f;
                        var rubble=f.P(rockX,rockY,13+1.33f*i);
                        b.Rock(rubble,V(1.46f+i%4*.13f,.72f+i%3*.13f,1.06f),Color.Lerp(stone,coal,.34f),1750+i);
                    }                }
                for(int i=-1;i<=1;i+=2)
                    Block(f,8.15f*i,-1.2f,20,3.9f,3.64f,23,dark);
                Block(f,0,-.93f,6,13,1.2f,13,dark);
            }

            public void Ward(Facade f,int sector)
            {
                // Each side opens onto a different street. The centre line of
                // the processional avenue remains clear towards the palace.
                float avenue=sector==0?0:(sector==2?-2:2.5f);
                Block(f,0,-2.64f,12,38.3f,3.82f,24.3f,shale);
                Block(f,avenue,-.74f,12,6,.15f,24.16f,stone);
                for(int side=-1;side<=1;side+=2)
                    Block(f,avenue+side*3.17f,-.65f,12,.21f,.19f,24.2f,light);
                for(int j=0;j<4;j++)
                {
                    int index=j+4*sector;
                    float x=(j<2?-1:1)*(j%2==0?7.4f:14.1f);
                    float z=5.45f+(index*3)%5;
                    float h=3.25f+(index*7)%6;
                    if(sector==0 && j%2==0){x*=1.22f; h*=.77f;}
                    var house=Front(f.P(x,-.74f,z),f.heading+(index%3-1)*9);
                    House(house,4.15f+.36f*(index%4),h,index);
                }
                for(int j=-3;j<=3;j++)
                {
                    if(sector==0 && Mathf.Abs(j)<2)continue;
                    float x=j*6.38f, h=5+((j+4)*7+sector*3)%8;
                    float z=27+Mathf.Sin(j*6.77f+sector*2.11f)*3;
                    Block(f,x,h*.5f-8,z,5.6f,h+15,6.7f,(j%2==0?stone:dark)*.85f);
                    b.Prism(f.P(x,h+1,z),V(6.21f,3.61f,7.2f),shale*.64f,f.heading);
                    if(j%2==0)Block(f,x+1.18f,h+2,z,.78f,3.75f,1.08f,dark);
                    for(int k=-1;k<=1;k++)Quad(f,x+1.48f*k,h-2.5f,z-3.4f,.72f,1.64f,(j+k+sector)%4==0?glow:coal);
                }
                // Charred shells and stone fins interrupt each corner.
                float cx=23+sector;
                b.Rock(f.P(cx,-9,11),V(16,21,23),dark,510+sector);
                b.Rock(f.P(cx+1,-8,16),V(11,25,9),shale,610+sector);
                Spire(f,22,-9,22,2.34f,14+sector*2,false);
                if(sector!=0)March(f,-6,46,19,6+sector*1.8f);
            }

            void House(Facade f,float w,float h,int index)
            {
                Color plaster=Color.Lerp(stone,light,(index%5)*.137f);
                float d=5.24f;
                bool broken=index%3==1;
                Block(f,0,h*.5f,0,w,h,d,plaster);
                Block(f,0,h-.2f,0,w+.25f,.38f,d+.31f,wood);
                for(int side=-1;side<=1;side+=2)
                {
                    Block(f,side*(w*.5f-.16f),h*.5f,-2.7f,.26f,h,.24f,dark);
                    Quad(f,side*w*.259f,h-.98f,-2.68f,.68f,1.08f,(index+side)%4==0?glow:coal);
                }
                Quad(f,0,1.22f,-2.68f,1.28f,2.44f,wood);
                if(broken)
                {
                    b.Model("ruin",f.P(0,h-.31f,1.53f),V(.63f,2.12f,w),f.heading+90,dark);
                    for(int i=-1;i<=1;i++)
                    {
                        b.Tube(f.P(-w*.5f,h,i*1.76f),f.P(.58f,h+2.25f,i*1.76f),.18f,.12f,wood,4);
                        b.Tube(f.P(w*.5f,h,i*1.76f),f.P(w*.22f,h+.74f+i*.45f,i*1.76f),.18f,.12f,coal,4);
                    }
                    b.Rock(f.P(.84f,h+.1f,-.88f),V(2.65f,.7f,2),coal,207+index);
                }
                else
                {
                    bool detailed=index%4==0 && b.Model("house",f.P(0,h-.14f,0),V(d+.78f,2.77f,w+.65f),f.heading+90,shale);
                    if(!detailed)b.Prism(f.P(0,h+1.12f,0),V(w+.7f,2.59f,d+.65f),index%2==0?dark:shale,f.heading);
                    Block(f,w*.27f,h+1.46f,.66f,.75f,3.19f,.79f,dark);
                }
            }

            public void BellTower(Facade f,float x,float z,float w,float top)
            {
                Block(f,x,(top-14)*.5f,z,w,top+6,w,shale);
                Block(f,x,top-3.81f,z,w+.39f,.6f,w+.39f,light);
                for(int i=-1;i<=1;i+=2)
                    for(int j=-1;j<=1;j+=2)
                        Block(f,x+i*w*.405f,top-1.91f,z+j*w*.405f,.71f,4,.71f,stone);
                Block(f,x,top,z,w+.31f,.65f,w+.31f,stone);
                b.Tube(f.P(x,top-2.78f,z),f.P(x,top-.48f,z),1.19f,.54f,accent*.68f,8);
                b.Tube(f.P(x,top+.22f,z),f.P(x+1.1f,top+7.7f,z+.51f),w*.78f,.15f,iron,4);
                Quad(f,x,top-6.6f,z-w*.5f-.1f,.91f,2.46f,glow);
            }

            public void MarshFire(Facade f,float x,float y,float z,float scale)
            {
                // Opaque ash plumes and embers: no transparent sorting or live
                // point lights. Fires are behind the arena, not combat hazards.
                var p=f.P(x,y,z);
                for(int j=0;j<5;j++)
                {
                    var o=p+f.right*((j-2)*scale*.6f);
                    var tip=o+Y*((3+Mathf.Sin(j*2f)*1.65f)*scale)+f.right*scale*.67f;
                    b.Tube(o,tip,.66f*scale,.032f,glow,5);
                    b.Tube(o-f.forward*.51f,Vector3.Lerp(o,tip,.52f)-f.forward*.43f,.38f*scale,.03f,accent,4);
                }
                for(int i=0;i<6;i++)
                {
                    var q=p+V(.26f*i*i,3+i*1.92f,.7f*i)*scale;
                    float r=1.91f+.72f*i;
                    b.Rock(q,V(r,3.27f+i*.42f,r)*scale,Color.Lerp(coal,shale,i*.15f),1137+i);
                    for(int k=0;k<3;k++)
                    {
                        var c=q+V((float)Mathf.Sin(k*4.12f+i*.5f)*r,.41f*k,-r*.63f);
                        b.Tube(c,c+V(.07f,.31f,.05f),.081f,.016f,(k==1?glow:accent),3);
                    }
                }
            }
        }
    }
}

