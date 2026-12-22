using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        // Separate background geography beyond the play footprint. No original actors, colliders, lights, or portals.


        // A continuous geological outcrop, split into slanted beds with undercut silhouettes.
        static void CaveBedding(Backdrop b, Vector3 center, Vector3 size, Color deep, Color pale, int seed)
        {
            const int rings=7, sectors=16;
            var p=new Vector3[rings,sectors];
            for(int k=0;k<rings;k++)for(int j=0;j<sectors;j++){
                float t=k/(float)(rings-1);
                float a=j*Mathf.PI*2f/sectors, u=Mathf.Cos(a), v=Mathf.Sin(a);
                float n=Mathf.PerlinNoise(4+seed*.271f+u*.79f,27+seed*.074f+v*.84f+t*.59f);
                float r=(.49f-.21f*t)*( .85f+.25f*n)+((k==1||k==4)?.065f:0);
                float layer=t-.5f + u*.13f+v*.085f+.05f*Mathf.Sin(a*2.2f+t*3+seed);
                p[k,j]=center+new Vector3(size.x*(u*r+.18f*(t-.5f)),size.y*layer,size.z*v*r);
            }
            for(int k=0;k<rings-1;k++)for(int j=0;j<sectors;j++){
                int next=(j+1)%sectors;
                float tone=.28f+.28f*Mathf.PerlinNoise(seed*.21f+j*.37f,k*.91f+4)+(k==2||k==5?.22f:0);
                b.StrataQuad(p[k,j],p[k+1,j],p[k+1,next],p[k,next],Color.Lerp(deep,pale,tone));
                if(k==rings-2)
                    b.StrataQuad(p[k+1,j],center+Vector3.up*size.y*.51f,center+Vector3.up*size.y*.51f,p[k+1,next],Color.Lerp(deep,pale,.67f));
            }
        }


        static void Ruins(Backdrop b)
        {
            var stone = new Color(.54f,.485f,.337f);
            var gold = new Color(.68f,.569f,.364f);
            var dark = new Color(.261f,.27f,.19f);
            var earth = new Color(.275f,.355f,.182f);
            var ivy = new Color(.33f,.46f,.17f);
            var crown = new Color(.46f,.55f,.235f);
            var timber = new Color(.31f,.24f,.143f);
            var roof = new Color(.46f,.32f,.225f);
            float x=b.Eye.x*.54f+b.C.x*.46f, left=b.Min.x, right=b.Max.x, z=b.Max.z;
            float street=x+3.4f;

            // Lower terraces read from play as an inhabited district, not another attached square chamber.
            b.Rock(new Vector3(x,-9.7f,z+38),new Vector3(110,12,85),earth,1931);
            b.Rock(new Vector3(left-19,-7.8f,b.C.z+4),new Vector3(25,8.0f,51),earth,1932);
            b.Rock(new Vector3(right+23,-10.7f,b.C.z+15),new Vector3(35,7.2f,59),dark,1933);
            for(int i=0;i<10;i++) {
                float step=i*.72f;
                var a=new Vector3(street,-3.63f-step*.055f,z+8.5f+i*3.1f);
                b.Block(a,new Vector3(8.5f+Mathf.Sin(i)*1.2f,.34f,3.23f),i%3==0?gold:stone,i%2==0?1.5f:-2.15f);
                b.Block(a+new Vector3(-5.18f,-.19f,.09f),new Vector3(.92f,.42f,3.28f),dark,1.3f);
                b.Block(a+new Vector3(5.02f,-.23f,-.08f),new Vector3(.65f,.32f,3.10f),gold,-1.1f);
            }
            // A separate amphitheater stair falls away to a ruined cloister plaza.
            for(int i=0;i<9;i++){
                var p=new Vector3(street-8.65f,-2.7f-i*.37f,z+12+i*.92f);
                b.Block(p,new Vector3(9.1f-i*.35f,.53f,1.55f),i%2==0?gold:stone,-8);
            }
            b.Block(new Vector3(street-8.7f,-6.05f,z+26),new Vector3(19.5f,.58f,12.4f),stone,-9);
            for(int i=0;i<7;i++) {
                float at=street-15+2.15f*i;
                var p=new Vector3(at,-5.64f,z+30.4f+Mathf.Sin(i*.39f));
                NatureColumn(b,p,1.45f+(i%4)*.94f,i%2==0?gold:stone,dark,i);
                if(i%3==0) NatureIvy(b,p+new Vector3(.42f,2.45f,-.52f),2.0f+(i%2)*.62f,ivy,crown,i);
            }
            NatureHerald(b,new Vector3(street-11.0f,-5.71f,z+20.6f),gold,stone);
            NatureHerald(b,new Vector3(street-5.3f,-5.71f,z+20.4f),stone,dark);
            b.Model("ruin",new Vector3(street-17.25f,-5.87f,z+25.15f),new Vector3(3.7f,2.55f,1.12f),75,stone);
            b.Model("ruin",new Vector3(left-16.7f,-3.68f,b.C.z-3.9f),new Vector3(4.7f,2.2f,.96f),37,gold);
            // Roofline/open arcades and silhouette breaks define the axes rather than blocking them.
            NatureArch(b,new Vector3(street+1.15f,-3.61f,z+28),4.8f,6.9f,stone,gold,false);
            NatureArch(b,new Vector3(street+1.7f,-4.05f,z+45),5.2f,7.3f,stone,gold,true);
            NatureArch(b,new Vector3(left-17,-3.22f,b.C.z+11),5.9f,6.6f,stone,gold,false);
            NatureArch(b,new Vector3(left-11,-4.09f,b.C.z+4),3.3f,4.28f,gold,stone,true);
            NatureIvy(b,new Vector3(street-4.65f,1.5f,z+27.32f),4.03f,ivy,crown,4);
            NatureIvy(b,new Vector3(street+4.62f,1.12f,z+27.34f),3.41f,ivy,crown,6);
            NatureIvy(b,new Vector3(left-23.2f,1.08f,b.C.z+10.1f),3.16f,ivy,crown,3);

            for(int i=0;i<8;++i) {
                int side=i%2==0?-1:1;
                var at=new Vector3(street+side*(11.6f+(i%3)*3.6f),-5.2f+(i%3)*.49f,z+20+i*6.8f);
                b.Rock(new Vector3(at.x,at.y-4.8f,at.z+1),new Vector3(14.5f,10f,14f),earth,2771+i);
                NatureHouse(b,at,side*(6.3f+i%4*2.3f),new Vector3(5.7f+(i%3)*.84f,4.6f+(i%4)*.7f,5.2f+(i%2)*1.31f),
                    i%3!=1,stone,gold,roof,timber,i);
                if(i%3!=2) NatureTree(b,at+new Vector3(side*3.45f,0,3.51f),3.7f+(i%4)*.66f,timber,ivy,crown,i);
                // Leave breathing room along the broken district wall.
            }
            // The lateral court adds a close visual sequence: stone plinths, tree canopies and a broken crossing.
            for(int i=0;i<5;++i){
                var a=new Vector3(left-12-(i%2)*6.5f,-3.75f,b.C.z-13+i*8.8f);
                b.Block(a+Vector3.down*.32f,new Vector3(7.2f,.65f,7.5f),i%2==0?stone:earth,5-i*3);
                NatureTree(b,a,4.7f+i*.42f,timber,ivy,crown,i+8);
                if(i%2==0) NatureColumn(b,a+new Vector3(-2.4f,0,2.0f),1.24f+i*.31f,gold,dark,i+4);
            }
            NatureStoneSpan(b,new Vector3(left-39,-1,b.C.z+21),new Vector3(left-19,-1.5f,b.C.z+33),stone,gold);
            NatureStoneSpan(b,new Vector3(right+14,-1.2f,z+35),new Vector3(right+39,1.2f,z+59),stone,gold);

            // Distant neighborhoods rise in several districts behind the foreground settlement.
            for(int i=0;i<13;++i) {
                float dx=(i-6)*9.85f+Mathf.Sin(i*1.8f)*4.2f, zz=z+67+(i%3)*14.5f, h=5.6f+(i*3%7)*1.08f;
                var at=new Vector3(x+dx,-4.5f+(i%4)*1.07f,zz);
                b.Rock(new Vector3(at.x,at.y-8.9f,at.z+2),new Vector3(23+(i%3)*4,18,23),i%2==0?earth:dark,3519+i);
                NatureHouse(b,at,(i%4-2)*9,new Vector3(6.4f+(i%4)*1.55f,h,6.9f+(i%3)),i%3!=0,Color.Lerp(stone,dark,.38f),gold*.79f,roof*.79f,timber*.75f,i+12);
                if(i%3==1) b.Rock(new Vector3(at.x,1.4f,at.z+28),new Vector3(29,34+i%5,32),dark,2812+i);
            }
            for(int i=0;i<5;++i){
                var at=new Vector3(x-39+i*19.2f,-4.7f,z+106+i%2*8);
                b.Block(at+Vector3.up*6.5f,new Vector3(6.25f,13f+(i%3)*2.2f,6.25f),dark,15-i*7);
                b.Prism(at+Vector3.up*(15.65f+i%3*.95f),new Vector3(8.25f,6.4f,7.85f),roof*.65f,15-i*7);
            }

            // Rock wraps the skyline behind the district; the clear diagonal is a sightline, not a playable bridge.
            var limestone=new Color(.24f,.24f,.203f);
            var fault=new Color(.392f,.354f,.266f);

            // The hillside is anchored in one limestone cliff. Abutting beds continue
            // past the framing instead of turning the sky into a row of floating rocks.
            const int slices=25, layers=9;
            Vector3 Escarpment(int a,int h)
            {
                float u=(a-12f)*11.3f,t=h/(float)layers;
                float n=Mathf.PerlinNoise(a*.31f+74.1f,h*.46f+17.3f);
                return new Vector3(x+u+(n-.5f)*6, -24+t*97+Mathf.Sin(a*.46f)*6f+(n-.5f)*5.5f,
                    z+106+Mathf.Sin(a*.37f)*18f+Mathf.Sin(a*.88f+.4f)*7f-t*t*47+(n-.5f)*12);
            }
            for(int a=0;a<slices;a++)for(int h=0;h<layers;h++)
            {
                float tint=.11f+.41f*Mathf.PerlinNoise(84+a*.28f,13+h*.71f);
                b.VaultFace(Escarpment(a,h),Escarpment(a,h+1),Escarpment(a+1,h+1),Escarpment(a+1,h),Color.Lerp(limestone,fault,tint));
            }
            // The long north cliff is the nearest layer. Carry a lower-contrast
            // cavern shell all around the district, including its lateral views.
            const int around=50, above=8;
            Vector3 Wrap(int u,int h)
            {
                float az=(u%around)*Mathf.PI*2/around;
                float t=h/(float)above;
                float radius=Mathf.Lerp(142f,25f,Mathf.Pow(t,1.35f));
                float fold=4.2f*Mathf.Sin(az*3+t*4)+3.6f*Mathf.Sin(az*8-t*5);
                return b.C+new Vector3(Mathf.Sin(az)*(radius+fold),
                    Mathf.Lerp(-28f,96f,t)+3.7f*Mathf.Sin(az*5+t*3),Mathf.Cos(az)*(radius+fold)*1.13f);
            }
            for(int u=0;u<around;u++)for(int h=0;h<above;h++)
                b.VaultFace(Wrap(u,h),Wrap(u,h+1),Wrap(u+1,h+1),Wrap(u+1,h),limestone);
            for(int u=0;u<around;u++)
                b.VaultFace(Wrap(u,above),b.C+Vector3.up*100,Wrap(u+1,above),Wrap(u,above),limestone);
            for(int j=0;j<7;j++)
            {
                float u=(j-3)*30f;
                var p=new Vector3(x+u,-1+Mathf.Cos(j*.62f)*5,z+101+Mathf.Sin(j*.94f)*9);
                CaveBedding(b,p,new Vector3(26+j%3*4,36-j%4*2,26+j%2*12),limestone,fault*.89f,200+j*13);
            }            // A ruined hillside aqueduct hints at what fed the old settlement.
            for(int i=0;i<6;i++){
                var p=new Vector3(x-29+i*8.7f,-5.2f+i*.47f,z+63+i*4.15f);
                float height=8.1f+(i%3)*.85f;
                NatureArch(b,p,5.25f,height,stone*.81f,gold*.76f,i==3||i==5);
                if(i!=3 && i!=4)
                    b.Block(p+new Vector3(.60f,height-.22f,.28f),new Vector3(7.8f,.74f,2.35f),dark,Mathf.Sin(i*.42f)*11);
                var baseP=p+new Vector3(-1.9f,-1.1f,.18f);
                CaveBedding(b,baseP,new Vector3(10.5f,3.0f,7.5f),earth,dark,403+i);
                if(i%2==0) NatureIvy(b,p+new Vector3(-2.8f,height*.49f,-.78f),2.3f+i*.33f,ivy,crown,i+27);
            }
        }

        static void NatureWater(Backdrop b,float x,float y,float z,float right,float far,Color c)
        {
            b.WaterQuad(new Vector3(x,y,z),new Vector3(x,y,far),new Vector3(right,y,far),new Vector3(right,y,z),c);
        }
        static void NatureDouble(Backdrop b,Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color tone)
        {
            b.Quad(a,c,d,e,tone); b.Quad(e,d,c,a,tone);
        }

        static void NatureStoneSpan(Backdrop b,Vector3 from,Vector3 to,Color stone,Color cap)
        {
            var dir=Vector3.ProjectOnPlane(to-from,Vector3.up); float yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            var side=Vector3.Cross(Vector3.up,dir.normalized);
            for(int j=0;j<9;++j){
                if(j==4 || j==5) continue;
                var p=Vector3.Lerp(from,to,(j+.5f)/9f);
                b.Block(p,new Vector3(4.35f,.58f,dir.magnitude/8.55f),stone,yaw+(j%2==0?0.5f:-1.2f));
                if(j%2==0) b.Block(p+side*1.96f+Vector3.up*.54f,new Vector3(.43f,.78f,1.15f),cap,yaw);
                if(j%3==0) b.Tube(p-Vector3.up*4.9f,p-Vector3.up*.28f,.43f,.65f,stone,6);
            }
        }

        static void NatureHerald(Backdrop b,Vector3 p,Color stone,Color shadow)
        {
            b.Block(p+Vector3.up*.2f,new Vector3(1.32f,.40f,1.11f),shadow,10);
            b.Block(p+Vector3.up*.5f,new Vector3(1.02f,.25f,.92f),stone,10);
            if(b.Model("statue",p+Vector3.up*.61f,new Vector3(1.0f,2.2f,.95f),12,stone)) return;
            // Readable weathered robed totem rather than a reused living character model.
            b.Tube(p+Vector3.up*.57f,p+new Vector3(.07f,1.47f,.015f),.42f,.29f,stone,6);
            b.Tube(p+new Vector3(.07f,1.47f,.015f),p+new Vector3(.04f,1.94f,.045f),.30f,.24f,stone,6);
            b.Rock(p+new Vector3(.04f,2.15f,.06f),new Vector3(.43f,.43f,.34f),stone,3012);
            b.Tube(p+new Vector3(-.18f,1.89f,.09f),p+new Vector3(-.31f,1.59f,-.25f),.13f,.10f,shadow,5);
            b.Tube(p+new Vector3(.23f,1.9f,.1f),p+new Vector3(.33f,1.55f,-.23f),.12f,.085f,stone,5);
        }
        static void NatureColumn(Backdrop b,Vector3 p,float h,Color body,Color baseTint,int seed)
        {
            b.Block(p+Vector3.up*.115f,new Vector3(1.42f,.23f,1.36f),baseTint,seed*2.1f);
            b.Tube(p+Vector3.up*.21f,p+new Vector3(.09f*Mathf.Sin(seed),h,.10f),.48f,.34f,body,8);
            if(h>3) b.Block(p+Vector3.up*(h-.045f),new Vector3(1.13f,.25f,1.01f),body*1.12f,seed*2.1f);
        }
        static void NatureArch(Backdrop b,Vector3 p,float half,float h,Color stone,Color gold,bool broken)
        {
            for(int side=-1;side<=1;side+=2) {
                var a=p+Vector3.right*(side*half);
                NatureColumn(b,a,h*.62f,stone,gold,side+4);
                b.Block(a+Vector3.up*h*.43f,new Vector3(1.45f,.43f,1.34f),gold,side*2);
            }
            for(int j=0;j<15;++j) {
                if(broken && j>6 && j<11) continue;
                float t=(j+.5f)*Mathf.PI/15;
                var a=p+new Vector3(Mathf.Cos(t)*half,h*.62f+Mathf.Sin(t)*h*.39f,.015f*(j%4));
                var size=new Vector3(half*.29f,.49f+(j%2)*.13f,1.1f);
                // b.Block supports yaw only. Taper the wedge between annular rails for an actual radial voussoir silhouette.
                float t0=t-.102f,t1=t+.102f;
                Vector3 Arc(float angle,float radius,float width)=>p+new Vector3(Mathf.Cos(angle)*(half+radius),h*.62f+Mathf.Sin(angle)*(h*.39f+radius),width);
                Vector3 a0=Arc(t0,-.32f,-.53f),a1=Arc(t1,-.32f,-.53f),a2=Arc(t1,.32f,-.53f),a3=Arc(t0,.32f,-.53f);
                Vector3 z0=Arc(t0,-.32f,.49f),z1=Arc(t1,-.32f,.49f),z2=Arc(t1,.32f,.49f),z3=Arc(t0,.32f,.49f);
                var shade=(j%5==0?gold:stone)*(j%2==0?1f:.86f);
                NatureDouble(b,a0,a1,a2,a3,shade);
                NatureDouble(b,z0,z1,z2,z3,shade*.92f);
                NatureDouble(b,a0,a1,z1,z0,shade*.76f);
                NatureDouble(b,a3,a2,z2,z3,shade*1.13f);
                if(!broken && (j==0 || j==14)) b.Block(a,size,shade);
            }
        }
        static void NatureIvy(Backdrop b,Vector3 p,float h,Color vine,Color leaves,int seed)
        {
            for(int i=0;i<3;++i) {
                var a=p+Vector3.right*((i-1)*.33f);
                var q=a+new Vector3(Mathf.Sin(seed+i)*.18f,-h*.53f,-.12f);
                var e=q+new Vector3(Mathf.Cos(seed+i*2)*.28f,-h*.43f,-.02f);
                b.Tube(a,q,.043f,.031f,vine,4); b.Tube(q,e,.035f,.012f,vine,4);
                for(int j=1;j<6;++j) {
                    var m=Vector3.Lerp(a,e,j/7f)+Vector3.back*.072f;
                    var v=(j%2==0?1:-1)*.17f;
                    NatureDouble(b,m,m+new Vector3(v,.063f,0),m+new Vector3(v*1.52f,-.14f,0),m+new Vector3(0,-.135f,0),j%2==0?leaves:vine);
                }
            }
        }
        static void NatureTree(Backdrop b,Vector3 p,float h,Color timber,Color leaves,Color top,int seed)
        {
            if(b.Model("tree",p,new Vector3(h*.95f,h,h*.86f),seed*47,leaves)) return;
            var mid=p+new Vector3(.13f*h,.57f*h,.035f*h);
            b.Tube(p,mid,h*.085f,h*.036f,timber,6);
            for(int j=0;j<3;++j) {
                float a=seed*.71f+j*2.39996f;
                var c=mid+new Vector3(Mathf.Sin(a)*h*.23f,h*(.12f+.07f*j),Mathf.Cos(a)*h*.22f);
                b.Tube(p+Vector3.up*(h*.42f),c,h*.042f,h*.011f,timber,5);
                b.Rock(c+Vector3.up*(h*.15f),new Vector3(h*.59f,h*.49f,h*.57f),j==0?leaves:top,2171+seed*4+j);
            }
        }
        static void NatureHouse(Backdrop b,Vector3 p,float yaw,Vector3 size,bool collapsed,Color stone,Color trim,Color roof,Color timber,int seed)
        {
            var q=Quaternion.Euler(0,yaw,0);
            var a=p+q*new Vector3(0,size.y*.43f,0);
            b.Block(a,new Vector3(size.x,size.y*.86f,size.z),stone,yaw);
            b.Block(p+q*new Vector3(0,.18f,0),new Vector3(size.x*1.06f,.36f,size.z*1.05f),trim*.9f,yaw);
            var frontZ=-size.z*.508f;
            var seam=p+q*new Vector3(0,size.y*.59f,frontZ);
            b.Block(seam,new Vector3(size.x*1.03f,.16f,.18f),timber,yaw);
            for(int i=-1;i<=1;++i){
                var at=p+q*new Vector3(i*size.x*.31f,size.y*.47f,frontZ-.06f);
                b.Block(at,new Vector3(size.x*.122f,size.y*.32f,.16f),timber*.59f,yaw);
                b.Block(at+Vector3.up*size.y*.163f,new Vector3(size.x*.194f,.14f,.30f),trim,yaw);
            }
            if(collapsed) {
                b.Prism(p+q*new Vector3(size.x*.225f,size.y*.87f,size.z*.17f),
                    new Vector3(size.x*.57f,size.y*.46f,size.z*.66f),roof*.83f,yaw);
                b.Block(p+q*new Vector3(-size.x*.33f,size.y*.89f,size.z*.30f),new Vector3(size.x*.25f,.78f,size.z*.39f),stone*.82f,yaw);
                b.Block(p+q*new Vector3(-size.x*.48f,size.y*.42f,.3f),new Vector3(.43f,size.y*.91f,size.z*1.01f),trim*.94f,yaw);
            } else {
                if(!b.Model("house",p+q*new Vector3(0,size.y*.83f,0),new Vector3(size.x*1.12f,size.y*.54f,size.z*1.13f),yaw,roof))
                    b.Prism(p+q*new Vector3(0,size.y*.92f,0),new Vector3(size.x*1.12f,size.y*.58f,size.z*1.13f),roof,yaw);
                b.Block(p+q*new Vector3(size.x*.26f,size.y*1.035f,size.z*.175f),new Vector3(.68f,size.y*.73f,.78f),trim*.82f,yaw);
            }
        }
    }
}

