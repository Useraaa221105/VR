using UnityEngine;

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        // The fungal species have their own geology-supported habitats. Everything
        // is expressed in the shared floor coordinate system; no room object,
        // physics volume, game spawn or individual GameObject is created here.
        static readonly Color[] FungalCaps =
        {
            new Color(.055f,.32f,.328f,.50f), // jade turquoise
            new Color(.080f,.255f,.36f,.50f), // mist-blue
            new Color(.20f,.30f,.18f,.50f), // moss/olive
            new Color(.43f,.29f,.13f,.50f), // pale amber
            new Color(.37f,.31f,.20f,.50f)  // cream
        };
        static readonly Color[] FungalStems =
        {
            new Color(.24f,.32f,.24f,.50f),new Color(.20f,.28f,.28f,.50f),
            new Color(.35f,.40f,.29f,.50f),new Color(.52f,.40f,.25f,.50f),
            new Color(.60f,.54f,.39f,.50f)
        };
        static readonly Color[] FungalGills =
        {
            new Color(.37f,.855f,.80f,.55f),new Color(.24f,.68f,.79f,.55f),
            new Color(.36f,.61f,.48f,.55f),new Color(.76f,.54f,.27f,.55f),
            new Color(.72f,.67f,.42f,.55f)
        };
        struct FungalShelf
        {
            internal readonly Vector3 Center;
            internal readonly float Rx, Rz;
            internal readonly int Seed;
            internal FungalShelf(float x,float z,float y,float rx,float rz,int seed)
            { Center=new Vector3(x,y,z);Rx=rx;Rz=rz;Seed=seed; }
        }

        static float FungFloat(System.Random r,float lo,float hi)
            => lo+(hi-lo)*(float)r.NextDouble();

        // Exact vertices supplied by the geology pass; never infer anchors at
        // open light fissures from approximate positions.
        Vector3[] FungalRoofPins;
        int BuildCeilingRoots()
        {
            if(FungalRoofPins==null)return 0;
            int amount=0;
            for(int i=0;i<FungalRoofPins.Length;i++)
            {
                var pin=FungalRoofPins[i];
                using(BeginObject($"Fungi_CeilingRoot_{i}",pin))
                {
                float len=18f+5.5f*(i%3);
                float drift=5.1f+i*.65f;
                float angle=.67f+i*2.39f;
                var dir=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                var side=Vector3.Cross(Vector3.up,dir);
                Vector3 RootPoint(float t)=>pin+Vector3.up*(2.25f-len*t)
                    +dir*(drift*t*t)+side*(Mathf.Sin(t*Mathf.PI*2.2f)*1.6f*t);
                var points=new Vector3[9];
                for(int k=0;k<points.Length;k++)points[k]=RootPoint(k/(float)(points.Length-1));
                var bark=new Color(.255f,.208f,.128f,.30f);
                FungalRoot(points,1.05f+i*.13f,bark,8);amount++;
                for(int b=0;b<3;b++)
                {
                    float t=.19f+b*.175f;
                    Vector3 start=RootPoint(t);
                    float sign=b%2==0?1f:-1f;
                    Vector3 end=start+Vector3.down*(len*(.37f-.055f*b))
                        +side*sign*(4.4f+b*.7f)+dir*(2.1f+b*.4f);
                    var branch=new Vector3[5];
                    for(int j=0;j<branch.Length;j++)
                    {
                        float k=j/(float)(branch.Length-1);
                        branch[j]=Vector3.Lerp(start,end,k)+dir*(Mathf.Sin(k*Mathf.PI)*.8f);
                    }
                    FungalRoot(branch,.42f-.075f*b,Tint(bark,.91f),6);
                }
                }
            }
            return amount;
        }

        void BuildFungi()
        {
            int specimens=0,understory=0;
            // Room 3: view from accessible east edge x20.8 / z16. THREE real
            // separate terraces are constructed in geology, with staggered
            // height/depth. Each cap has an independent object and growth pivot.
            float[,] grove={{34f,9f,.8f,8.5f},{44f,17f,1.5f,6.1f},{37f,25f,1.5f,4.7f}};
            for(int i=0;i<3;i++)
            {
                Vector3 p=new Vector3(grove[i,0],grove[i,2]-.10f,grove[i,1]);
                float h=grove[i,3];
                if(Protected(p,h*.55f+1f))continue;
                FungalMushroom(p,h,i==1?1:0,i,500101+i,true);specimens++;
                // Low understory clusters do not share the dominant silhouette.
                Vector3 side=new Vector3(-.2f,0,.98f);
                for(int j=0;j<3;j++)
                {
                    Vector3 q=p+side*(j-1)*.84f+new Vector3(2.1f,.12f,-.5f);
                    if(Protected(q,.9f))continue;
                    FungalFern(q,.84f,j%2==0?615:629,5);
                    FungalMoss(q+new Vector3(.3f,.04f,-.2f),.65f,675+j%2);
                    understory++;
                    if(j%2==0)
                    {
                        FungalMushroom(q+new Vector3(.40f,-.04f,.36f),.94f,2,0,770,false);
                        specimens++;
                    }
                }
            }

            // Remaining silhouette groups leave water, the city horizon and
            // aqueduct readable. No 20–29m umbrellas in the near field.
            var shelves=new[]
            {
                new FungalShelf(35,-12,-12.1f,6.6f,7.3f,813),
                new FungalShelf(45,-36,-13.7f,9.0f,9.3f,926),
                new FungalShelf(67,-45,-16.2f,10.4f,9.1f,771),
                new FungalShelf(-8,-43,-15f,6.0f,6.3f,842),
                new FungalShelf(-36,-49,-14.5f,7.5f,7.7f,614),
                new FungalShelf(-65,24,-12.1f,12.5f,6.8f,739),
                new FungalShelf(57,47,-10.2f,14.2f,8.5f,915),
                new FungalShelf(-84,-13,-15f,9.3f,13.2f,1171),
                new FungalShelf(79,-23,-13.7f,15.2f,8.4f,1213),
                new FungalShelf(30,-81,-11.3f,15.5f,10.5f,1259),
                new FungalShelf(82,115,-13.4f,15.2f,13.4f,1277)
            };
            for(int i=0;i<shelves.Length;i++)
            {
                var s=shelves[i]; var r=new System.Random(s.Seed);
                bool near=i<=4;
                float geometricTop=Mathf.Max(s.Center.y,SurfaceY(s.Center.x,s.Center.z)+2.5f);
                if(Protected(s.Center,Mathf.Max(s.Rx,s.Rz)+.5f))continue;
                if(i<=4||i==10)BuildFungalShelf(s,geometricTop);
                Vector3 p=s.Center; p.y=geometricTop-.12f;
                var used=new System.Collections.Generic.List<Vector4>();
                float tall=near?8.2f:14f;
                Place(new Vector2(-s.Rx*.20f,s.Rz*.09f),tall,i%2,i%3);
                Place(new Vector2(s.Rx*.43f,-s.Rz*.32f),near?5.0f:10.4f,1,(i+2)%3);
                Place(new Vector2(.05f,s.Rz*.53f),near?3.5f:6.4f,2,(i+1)%3);
                for(int attempt=0,placed=0;attempt<80&&placed<(near?4:2);attempt++)
                {
                    float angle=FungFloat(r,0,Mathf.PI*2f);
                    float radius=FungFloat(r,.30f,.74f);
                    var off=new Vector2(Mathf.Cos(angle)*s.Rx*radius,Mathf.Sin(angle)*s.Rz*radius);
                    float h=near?(placed%2==0?1.4f:2.2f):3.1f;
                    if(Place(off,h,placed%3,r.Next(3)))placed++;
                }
                int families=near?2:1;
                for(int k=0;k<families;k++)
                {
                    float a=2.399963f*k+i*.91f;
                    Vector3 cl=p+new Vector3(Mathf.Cos(a)*s.Rx*.62f,.12f,Mathf.Sin(a)*s.Rz*.62f);
                    for(int t=0;t<3;t++)
                    {
                        float b=a+2.399963f*t;
                        var loc=cl+new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*(.21f+t*.32f);
                        if(Protected(loc,1.3f))continue;
                        float h=t%2==0?.93f:1.35f;
                        FungalFern(loc,h,t%2==0?615:629,near?5:4);
                        FungalMoss(loc+new Vector3(.35f,.04f,-.2f),.65f,t%2==0?675:676);understory++;
                    }
                }
                // Root-and-ivy is a single selectable composition; its foot
                // physically meets the exact shelf crown and wraps down its side.
                for(int k=0;k<(near?4:2);k++)
                {
                    float a=2.399963f*k+i*.40f;
                    Vector3 at=p+new Vector3(Mathf.Cos(a)*s.Rx*.68f,.12f,Mathf.Sin(a)*s.Rz*.68f);
                    Vector3 shoulder=p+new Vector3(Mathf.Cos(a)*s.Rx*.98f,-1.05f,Mathf.Sin(a)*s.Rz*.98f);
                    Vector3 middle=p+new Vector3(Mathf.Cos(a+.035f)*s.Rx*1.065f,-3.3f,Mathf.Sin(a+.035f)*s.Rz*1.065f);
                    Vector3 tuck=p+new Vector3(Mathf.Cos(a+.08f)*s.Rx*.76f,-FungFloat(r,5.0f,8.1f),Mathf.Sin(a+.08f)*s.Rz*.76f);
                    var runner=new[]{at,shoulder,middle,tuck};
                    using(BeginObject($"Fungi_RootRunner_{s.Seed}_{k}",at))
                    {
                        FungalRoot(runner,near?.23f:.18f,new Color(.19f,.17f,.095f,.30f),6);
                        if(near)FungalIvy(runner,a,s.Seed+k*77);
                    }
                }
                bool Place(Vector2 off,float h,int species,int form)
                {
                    var q=p+new Vector3(off.x,0f,off.y);
                    float cr=h*(form==1?.44f:form==2?.40f:.37f);
                    if(Protected(q,cr+h*.18f+.65f))return false;
                    if(Mathf.Abs(off.x)>s.Rx*.77f||Mathf.Abs(off.y)>s.Rz*.77f)return false;
                    float keep=h>=4f?h*.14f:.16f+h*.12f;
                    for(int j=0;j<used.Count;j++)
                    {
                        var v=used[j];
                        float gap=keep+v.w;
                        if((new Vector2(v.x,v.z)-off).sqrMagnitude<gap*gap)return false;
                    }
                    used.Add(new Vector4(off.x,0,off.y,keep));
                    // Geometry and prefab names are deliberately reusable;
                    // local shape is independent of the placement world point.
                    int variant=9000+species*31+form*137+(int)(h*10+.5f)*11;
                    FungalMushroom(q,h,species,form,variant,near);specimens++;
                    return true;
                }
            }

            // Visible cliff edges; compact fern groups are reused model variants.
            float[,] ledges={{-30f,18f,-8.7f,8f,5.3f},{-17f,32f,-11f,9f,6.7f},
                {21f,31f,-13f,9.1f,5.1f},{31f,18f,-9.6f,7.6f,4f},
                {-22f,-28f,-12f,7.2f,6f},{4f,-32f,-9.4f,11f,4.9f},
                {-38f,-5f,-15f,5.8f,5.2f}};
            for(int i=0;i<ledges.GetLength(0);i++)
            {
                Vector3 center=new Vector3(ledges[i,0],ledges[i,2]-.12f,ledges[i,1]);
                Vector3 dir=new Vector3(center.x,0,center.z).normalized;
                Vector3 side=Vector3.Cross(Vector3.up,dir);
                Vector3 anchor=center+new Vector3(dir.x*ledges[i,3]*.49f,0,dir.z*ledges[i,4]*.49f);
                for(int j=0;j<3;j++)
                {
                    Vector3 loc=anchor+side*(j-1)*.75f;
                    if(Protected(loc,1.8f))continue;
                    FungalFern(loc,j%2==0?.93f:1.35f,j%2==0?615:629,5);
                    FungalMoss(loc,.65f,j%2==0?675:676);understory++;
                    if(j%2==0){FungalMushroom(loc+dir*.60f,.94f,2,0,770,false);specimens++;}
                }
            }
            // Far profile: only large silhouettes, repeated selectable models.
            for(int k=0;k<8;k++)
            {
                float a=k*2.399963f+.35f;
                float rad=227f+(k%3)*7f;
                Vector2 c=new Vector2(Mathf.Cos(a)*rad,Mathf.Sin(a)*rad);
                for(int j=0;j<3;j++)
                {
                    float b=2.399963f*j+a*.45f,rr=3f+2.2f*j;
                    float x=c.x+Mathf.Cos(b)*rr,z=c.y+Mathf.Sin(b)*rr;
                    float y=SurfaceY(x,z);
                    if(y<LakeY+.5f)continue;
                    float h=j==0?15.6f:j==1?10.4f:8.3f;
                    FungalMushroom(new Vector3(x,y-.8f,z),h,k%2,j,18001+(k%2)*107+j*37,false);specimens++;
                }
            }
            BuildRootLabyrinthArch();
            int ceilingRoots=BuildCeilingRoots();
            Debug.Log($"[F1 exterior fungi] independent model instances: {specimens} fungi, {understory} fern patches, {ceilingRoots} ceiling root groups, rooted ruined arch.");
        }

        // Real room 4 exterior arch built by the city pass:
        // base (37,-2,46), front normal(-.65,0,-.76),
        // opening width 4.2, overall height 8.15, depth 1.65.
        void BuildRootLabyrinthArch()
        {
            Vector3 basePoint=new Vector3(37,-2,46);
            Vector3 front=new Vector3(-.65f,0,-.76f).normalized;
            Vector3 horizontal=Vector3.Cross(Vector3.up,front).normalized;
            Vector3 P(float s,float y,float depth)=>basePoint+horizontal*s+Vector3.up*y+front*depth;
            if(Protected(basePoint,4.2f))return;
            Color bark=new Color(.27f,.185f,.105f,.30f);
            Color woodShadow=new Color(.18f,.12f,.064f,.30f);
            using(BeginObject("Fungi_RootLabyrinth_RuinedArch_RootComposition",P(-3.1f,0,1.0f)))
            {
                // Dark rock fissure between the flank of the pier and the
                // surrounding platform. Actual volumes flank the visible gap.
                Rock(P(-3.18f,.22f,1.15f),new Vector3(1.3f,.69f,1.25f),new Color(.14f,.155f,.14f,.10f),285);
                Rock(P(-2.66f,.11f,1.62f),new Vector3(.85f,.70f,1.20f),new Color(.18f,.17f,.12f,.10f),286);
                // One thick root enters that fissure, climbs against the
                // stone face, arcs OVER the arch and follows its other flank.
                var main=new[]{
                    P(-3.00f,-.30f,1.28f),P(-2.68f,.44f,1.12f),
                    P(-2.54f,1.50f,.99f),P(-2.72f,2.77f,1.03f),
                    P(-2.54f,4.15f,.98f),P(-2.35f,5.45f,.97f),
                    P(-1.84f,6.66f,1.05f),P(-.95f,7.58f,.99f),
                    P(.10f,7.77f,1.03f),P(1.18f,7.32f,.96f),
                    P(2.08f,6.56f,.96f),P(2.59f,5.48f,1.02f),
                    P(2.63f,4.54f,.95f),P(2.56f,3.30f,.99f)};
                FungalRoot(main,.38f,bark,9);
                // Branches return to the stone face without covering the open
                // center in the room-4 sightline. Some anchor behind the arch.
                FungalRoot(new[]{main[3],P(-2.84f,2.98f,1.02f),P(-3.02f,3.72f,.55f),P(-2.88f,4.65f,-.35f),P(-2.57f,5.18f,-.77f)},.18f,woodShadow,7);
                FungalRoot(new[]{main[6],P(-2.04f,6.97f,.46f),P(-1.48f,7.55f,-.11f),P(-.65f,7.87f,-.60f),P(.25f,7.87f,-.88f)},.17f,bark,7);
                FungalRoot(new[]{main[11],P(2.68f,4.30f,1.02f),P(2.51f,3.10f,1.05f),P(2.75f,1.83f,1.01f),P(2.93f,.38f,1.25f),P(3.12f,-.20f,1.39f)},.20f,woodShadow,7);
                FungalIvy(main,Mathf.Atan2(front.z,front.x),19274);
                FungalIvy(new[]{main[6],main[7],main[8],main[9]},Mathf.Atan2(front.z,front.x),19275);
            }
            FungalFern(P(-3.05f,.015f,1.9f),1.35f,629,5);
            FungalFern(P(3.0f,.01f,1.5f),.93f,615,5);
        }

        void BuildFungalShelf(FungalShelf s,float top) { using(BeginObject($"Fungi_Island_{s.Seed}",new Vector3(s.Center.x,top,s.Center.z))) BuildFungalShelfMesh(s,top); }
        void BuildFungalShelfMesh(FungalShelf s,float top)
        {
            const int n=16;
            Color stone=new Color(.27f,.36f,.355f,.10f);
            Color moss=new Color(.27f,.34f,.20f,.10f);
            var rings=new Vector3[5,n];
            float[] shape={1f,1.08f,.96f,1.18f,1.33f};
            for(int j=0;j<n;j++)
            {
                float a=j*Mathf.PI*2f/n;
                float f=1f+.10f*Mathf.Sin(a*3f+s.Seed*.13f)+.065f*Mathf.Cos(a*7f-s.Seed*.1f);
                for(int k=0;k<5;k++)
                {
                    float x=s.Center.x+Mathf.Cos(a)*s.Rx*f*shape[k];
                    float z=s.Center.z+Mathf.Sin(a)*s.Rz*f*shape[k];
                    float bottom=SurfaceY(x,z)-1.8f;
                    float y=k==0?top:k==1?top-1.6f:k==2?Mathf.Lerp(top,bottom,.27f):
                        k==3?Mathf.Lerp(top,bottom,.59f):bottom;
                    if(k>0&&k<4)y+=Mathf.Sin(a*3.1f+k*.9f+s.Seed)*.48f;
                    rings[k,j]=new Vector3(x,y,z);
                }
            }
            var center=new Vector3(s.Center.x,top,s.Center.z);
            for(int j=0;j<n;j++)
            {
                int next=(j+1)%n;
                Tri(center,rings[0,j],rings[0,next],Tint(moss,.88f+.12f*Mathf.Cos(j*2.7f)),Vector3.up);
                for(int k=0;k<4;k++)
                {
                    var a=rings[k,j];var b=rings[k,next];var c=rings[k+1,next];var d=rings[k+1,j];
                    Vector3 normal=new Vector3((a.x+b.x)*.5f-center.x,0,(a.z+b.z)*.5f-center.z).normalized;
                    float tone=(k==0?.97f:k==1?.82f:k==2?.75f:.60f)*(.89f+.16f*Mathf.Sin(j*1.76f+k*2.04f));
                    Quad(a,b,c,d,Tint(k==0?moss:stone,tone),normal);
                    // Only upper and middle rock faces get a narrow weathered
                    // geological stratum. It is integral to the cliff, not floating.
                    if(k==1||k==2)
                    {
                        var e=Vector3.Lerp(a,d,.42f)+normal*.018f;
                        var f=Vector3.Lerp(b,c,.42f)+normal*.018f;
                        var g=Vector3.Lerp(b,c,.47f)+normal*.018f;
                        var h=Vector3.Lerp(a,d,.47f)+normal*.018f;
                        Quad(e,f,g,h,Tint(stone,tone*.72f),normal);
                    }
                }
            }
        }

        void FungalMushroom(Vector3 foot,float height,int species,int form,int seed,bool near)
        { using(BeginObject($"Fungi_Mushroom_Form{form+1}_H{(int)(height*10+.5f)}_{seed}",foot)) BuildFungalMushroomMesh(foot,height,species,form,seed,near); }
        void BuildFungalMushroomMesh(Vector3 foot,float height,int species,int form,int seed,bool near)
        {
            bool hero=near&&seed>=500000&&height>=4.5f;
            int n=hero?40:near?(height>4?18:8):(height>14?14:height>4?9:7);
            int sn=hero?22:near?(height>4?10:6):(height>14?8:6);
            int stemRings=hero?7:near&&height>4?5:3;
            int crownRings=hero?8:near&&height>4?5:3;
            var random=new System.Random(seed);
            float capRadius=height*(form==0?.37f:form==1?.44f:.40f);
            float shaft=height*(form==0?.69f:form==1?.71f:.73f);
            float crown=height-shaft;
            float stemRadius=height*(form==2?.064f:form==1?.071f:.083f);
            float direction=FungFloat(random,0,Mathf.PI*2);
            var bend=new Vector3(Mathf.Cos(direction),0,Mathf.Sin(direction))*height*FungFloat(random,.090f,.170f);
            Vector3 cross=new Vector3(-bend.z,0,bend.x);
            float spin=FungFloat(random,0,Mathf.PI*2);
            float phase=FungFloat(random,0,6.28f);
            float xscale=FungFloat(random,.99f,1.12f),zscale=FungFloat(random,.82f,.99f);
            Color cap=FungalCaps[species],stem=FungalStems[species],glow=FungalGills[species];
            Vector3 StemCenter(float t)
            {
                return foot+Vector3.up*(t*shaft)+bend*(t*t*.87f+.13f*t)
                    +cross*(.35f*Mathf.Sin(t*Mathf.PI*1.6f)*t);
            }
            Vector3 StemPoint(float t,float a)
            {
                // A heavy foot, tightening neck, curved structural core, an
                // organically ribbed taper instead of thin cylindrical stalks.
                Vector3 tangent=(StemCenter(t+.006f)-StemCenter(t-.006f)).normalized;
                Vector3 u=Vector3.Cross(tangent,Vector3.forward).normalized;
                Vector3 v=Vector3.Cross(u,tangent).normalized;
                float r=stemRadius*(1.10f-.49f*t+.66f*Mathf.Exp(-t*11f)+.30f*Mathf.Exp(-Mathf.Pow((t-.97f)*7f,2)));
                float rib=1f+.092f*Mathf.Sin(a*4f+t*3.1f+phase)+.055f*Mathf.Sin(a*7f-t*2f-phase);
                return StemCenter(t)+(u*Mathf.Cos(a)*xscale+v*Mathf.Sin(a)*zscale)*(r*rib);
            }
            Vector3 StemNorm(float t,float a)
            {
                Vector3 pa=StemPoint(t,a+.008f)-StemPoint(t,a-.008f);
                Vector3 pt=StemPoint(t+.006f,a)-StemPoint(t-.006f,a);
                Vector3 v=Vector3.Cross(pa,pt).normalized;
                return Vector3.Dot(v,StemPoint(t,a)-StemCenter(t))<0?-v:v;
            }
            void StemPatch(float t,float nt,float a,float b)
            {
                Vector3 p=StemPoint(t,a),q=StemPoint(t,b),r=StemPoint(nt,b),s=StemPoint(nt,a);
                Vector3 np=StemNorm(t,a),nq=StemNorm(t,b),nr=StemNorm(nt,b),ns=StemNorm(nt,a);
                Color StemColor(float u,float angle)
                {
                    float rib=.90f+.14f*Mathf.Sin(angle*3f+phase+u*1.3f)+.065f*Mathf.Sin(angle*7f-u*2.7f);
                    float weather=.73f+.30f*Mathf.Sin(u*Mathf.PI*.85f);
                    var root=Color.Lerp(stem,new Color(.25f,.22f,.13f,.50f),.28f*Mathf.Exp(-u*5f));
                    return Tint(root,rib*weather);
                }
                Color ca=StemColor(t,a),cb=StemColor(t,b),cc=StemColor(nt,b),cd=StemColor(nt,a);
                SmoothTri(p,q,r,np,nq,nr,ca,cb,cc);SmoothTri(p,r,s,np,nr,ns,ca,cc,cd);
            }
            for(int k=0;k<stemRings;k++)for(int j=0;j<sn;j++)
                StemPatch(k/(float)stemRings,(k+1)/(float)stemRings,spin+j*2*Mathf.PI/sn,spin+(j+1)*2*Mathf.PI/sn);

            Vector3 origin=StemCenter(1f);
            Vector3 CapRadial(float a)
            {
                // A potentially asymmetric silhouette and fine waviness increase
                // toward the margin. Individual fungi never share identical outlines.
                float shape=1f+.11f*Mathf.Sin(a*3f+phase)+.070f*Mathf.Cos(a*5f-phase*.6f)+.030f*Mathf.Sin(a*7f);
                return new Vector3(Mathf.Cos(a)*xscale,0,Mathf.Sin(a)*zscale)*(capRadius*shape);
            }
            float Wave(float a,float t)
                =>t*t*(.18f*Mathf.Sin(a*3f+phase)+.065f*Mathf.Sin(a*6f-phase))+
                  t*.10f*Mathf.Cos(a-direction);
            Vector3 CapTop(float t,float a)
            {
                float profile=form==0?Mathf.Pow(Mathf.Max(0,1f-t*t),.58f)*.96f+.045f:
                    form==1?Mathf.Pow(Mathf.Max(0,Mathf.Cos(t*Mathf.PI*.50f)),1.44f)*.90f+.10f-t*t*.20f:
                    .38f+.65f*Mathf.Sin(t*Mathf.PI*.86f);
                return origin+CapRadial(a)*t+Vector3.up*(crown*(profile+Wave(a,t)));
            }
            Vector3 CapNormal(float t,float a)
            {
                if(t<.001f)return Vector3.up;
                float l=Mathf.Max(.002f,t-.0017f),h=Mathf.Min(.9999f,t+.0017f);
                Vector3 dr=CapTop(h,a)-CapTop(l,a),da=CapTop(t,a+.002f)-CapTop(t,a-.002f);
                Vector3 normal=Vector3.Cross(dr,da).normalized;
                return normal.y<0?-normal:normal;
            }
            for(int j=0;j<n;j++)
            {
                float a=spin+j*2*Mathf.PI/n,b=spin+(j+1)*2*Mathf.PI/n;
                for(int k=0;k<crownRings;k++)
                {
                    float t=k/(float)crownRings,nt=(k+1)/(float)crownRings;
                    // Deeper saturated crown toward the side, silky organic
                    // radial streaks and a few soft warm mottles (no polka dots).
                    Color CapPigment(float u,float angle)
                    {
                        // Smooth organic rings, radial fibers and bruised
                        // patches; no flat colour discontinuity per polygon.
                        float scatter=Mathf.Clamp01(u*4f); float radial=1.02f+scatter*(.15f*Mathf.Sin(angle*3f+phase+u*3.1f)+.10f*Mathf.Sin(angle*7f-phase+u*6f));
                        float band=.94f+.13f*Mathf.Sin(u*19f+Mathf.Sin(angle*2f+phase)*1.6f*scatter);
                        float fade=Mathf.SmoothStep(0f,1f,u);
                        Color baseCol=Color.Lerp(cap,new Color(cap.r*.69f,cap.g*.90f,cap.b*1.12f,.50f),fade*.66f);
                        Color crease=Color.Lerp(baseCol,new Color(.19f,.32f,.25f,.50f),.22f*Mathf.Max(0f,Mathf.Sin(angle*4f+phase+u*9f))*fade);
                        return Tint(crease,(1.18f-.36f*u)*radial*band);
                    }
                    Vector3 p=CapTop(t,a),q=CapTop(t,b),r=CapTop(nt,b),s=CapTop(nt,a);
                    Vector3 np=CapNormal(t,a),nq=CapNormal(t,b),nr=CapNormal(nt,b),ns=CapNormal(nt,a);
                    Color ca=CapPigment(t,a),cb=CapPigment(t,b),cc=CapPigment(nt,b),cd=CapPigment(nt,a);
                    if(k==0)SmoothTri(p,r,s,np,nr,ns,ca,cc,cd);
                    else{SmoothTri(p,q,r,np,nq,nr,ca,cb,cc);SmoothTri(p,r,s,np,nr,ns,ca,cc,cd);}
                }
            }

            // Continuous underside surface and thick scalloped rim. Lamellae
            // are true inward radiating folded plates against this surface.
            Vector3 BottomEdge(float a)=>CapTop(1,a)-Vector3.up*(height*.027f)-CapRadial(a)*.014f;
            Vector3 Under(float t,float a)
            {
                float edgeY=BottomEdge(a).y-origin.y;
                float yc=Mathf.Lerp(-height*.032f,edgeY,t)+Mathf.Sin(t*Mathf.PI)*height*.018f;
                return origin+CapRadial(a)*(t*.986f)+Vector3.up*yc;
            }
            Vector3 UnderNormal(float t,float a)
            {
                if(t<.002f)return Vector3.down;
                Vector3 dr=Under(t+.002f,a)-Under(t-.002f,a),da=Under(t,a+.002f)-Under(t,a-.002f);
                Vector3 norm=Vector3.Cross(dr,da).normalized;
                return norm.y>0?-norm:norm;
            }
            Color hood=Color.Lerp(stem,glow,.26f);hood.a=.50f;
            Color lip=Color.Lerp(cap,stem,.39f);lip.a=.50f;
            for(int j=0;j<n;j++)
            {
                float a=spin+j*2*Mathf.PI/n,b=spin+(j+1)*2*Mathf.PI/n;
                Vector3 oa=CapTop(1,a),ob=CapTop(1,b),ua=BottomEdge(a),ub=BottomEdge(b);
                Vector3 na=CapRadial(a).normalized,nb=CapRadial(b).normalized;
                SmoothTri(oa,ob,ub,na,nb,nb,Tint(lip,.86f));SmoothTri(oa,ub,ua,na,nb,na,Tint(lip,.86f));
                int rings=hero?3:near&&height>4?2:1;
                for(int k=0;k<rings;k++)
                {
                    float t=k/(float)rings,nt=(k+1)/(float)rings;
                    Vector3 p=Under(t,a),q=Under(t,b),r=Under(nt,b),s=Under(nt,a);
                    Vector3 np=UnderNormal(t,a),nq=UnderNormal(t,b),nr=UnderNormal(nt,b),ns=UnderNormal(nt,a);
                    Color col=Tint(hood,.75f+.19f*t+.06f*Mathf.Sin(j*1.37f));
                    if(k==0)SmoothTri(p,r,s,np,nr,ns,col);
                    else{SmoothTri(p,q,r,np,nq,nr,col);SmoothTri(p,r,s,np,nr,ns,col);}
                }
            }
            int gills=hero?n*2:near&&height>4?n:near&&height>2.5f?n/2:0;
            for(int j=0;j<gills;j++)
            {
                float a=spin+j*Mathf.PI*2/gills;
                float start=j%2==0?.13f:(hero?.33f:.23f),end=.945f;
                Vector3 side=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a));
                // Plate bases share the underside curvature. Tapered ridges
                // swell midway and emerge gently near the edge; alternating
                // full/short lamellae replicate the real mushroom anatomy.
                Vector3 p=Under(start,a),q=Under(.59f,a),r=Under(end,a);
                float ridge=height*(hero?.013f:.009f);
                Vector3 qr=q-Vector3.up*ridge;
                float w=height*(hero?.0018f:.0025f);
                Color face=Tint(glow,.39f+.19f*Mathf.Sin(j*1.31f+phase));
                Color bright=Tint(glow,.59f+.15f*Mathf.Cos(j*1.47f));
                if(hero){
                    Vector3 footMid=Under(.41f,a),tipMid=Under(.76f,a);
                    Vector3 frontRidge=footMid-Vector3.up*(ridge*.72f),backRidge=tipMid-Vector3.up*(ridge*.47f);
                    Color inner=Tint(glow,j%2==0?.96f:.42f),middle=Tint(glow,j%2==0?.72f:.34f),outer=Tint(glow,.22f);
                    SmoothTri(p,footMid,frontRidge,side,side,side,inner,inner,middle);
                    SmoothTri(frontRidge,footMid,tipMid,side,side,side,middle,inner,outer);
                    SmoothTri(frontRidge,tipMid,backRidge,side,side,side,middle,outer,outer);
                    SmoothTri(backRidge,tipMid,r,side,side,side,outer,outer,outer);
                    Vector3 other=-side;
                    SmoothTri(p,frontRidge,footMid,other,other,other,inner,middle,inner);
                    SmoothTri(frontRidge,backRidge,tipMid,other,other,other,middle,outer,outer);
                    SmoothTri(frontRidge,tipMid,footMid,other,other,other,middle,outer,inner);
                    SmoothTri(backRidge,r,tipMid,other,other,other,outer,outer,outer);
                }
                else
                {
                    Tri(p,qr,r,bright,Vector3.down+side);
                    Tri(p,r,qr,face,Vector3.down-side);
                }
            }
        }

        // Real leaf volumes along the same anchored woody runner. Every blade
        // is attached at a visible node, not suspended outside the rock shelf.
        void FungalIvy(Vector3[] runner,float angle,int seed)
        {
            var random=new System.Random(seed);
            Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 aside=Vector3.Cross(Vector3.up,radial);
            Color green=new Color(.18f,.31f,.095f,.40f);
            for(int i=1;i<=2;i++)
            {
                for(int j=0;j<5;j++)
                {
                    float t=.05f+j*.19f;
                    Vector3 p=Vector3.Lerp(runner[i],runner[i+1],t);
                    float sign=j%2==0?1f:-1f;
                    float len=FungFloat(random,.26f,.63f);
                    Vector3 d=(aside*sign*.75f-Vector3.up*.90f+radial*.14f).normalized;
                    Vector3 u=Vector3.Cross(d,radial).normalized;
                    Vector3 mid=p+d*(len*.42f)+radial*.03f,tip=p+d*len;
                    Vector3 q=mid+u*len*.36f,r=mid-u*len*.36f;
                    Tri(p,q,mid+radial*.06f,Tint(green,.89f),radial);
                    Tri(p,mid+radial*.06f,r,Tint(green,.72f),radial);
                    Tri(q,tip,mid+radial*.06f,Tint(green,1.10f),radial);
                    Tri(r,mid+radial*.06f,tip,Tint(green,.85f),radial);
                }
            }
        }

        void FungalFern(Vector3 foot,float size,int seed,int frondCount) { using(BeginObject($"Fungi_Fern_{seed}_{frondCount}",foot)) BuildFungalFernMesh(foot,size,seed,frondCount); }
        void BuildFungalFernMesh(Vector3 foot,float size,int seed,int frondCount)
        {
            Color green=new Color(.29f,.43f,.21f,.40f);
            Color shade=new Color(.20f,.32f,.16f,.40f);
            for(int k=0;k<frondCount;k++)
            {
                float a=k*2.399963f+seed*.071f;
                Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                Vector3 across=Vector3.Cross(Vector3.up,d);
                float len=size*(.72f+.25f*Mathf.Sin(k*1.3f+seed));
                Vector3 Spine(float t)=>foot+d*(len*t*.91f)+Vector3.up*(len*(.61f*Mathf.Sin(t*Mathf.PI*.88f)));
                int steps=4;
                for(int j=0;j<steps;j++)
                {
                    float t=(j==0?0f:j+.14f)/steps,nt=(j+.95f)/steps;
                    var p=Spine(t);var q=Spine(nt);
                    float blade=len*(.26f-.17f*t)*(.95f+.12f*Mathf.Sin(j*2.3f+k));
                    Quad(p-across*.012f*size,p+across*.012f*size,q+across*.007f*size,q-across*.007f*size,
                        Tint(green,.77f),Vector3.up);
                    // A folded lanceolate pair has actual ridges and pointed ends.
                    for(int side=-1;side<=1;side+=2)
                    {
                        Vector3 tip=p+across*(blade*side)+d*(len*.105f)-Vector3.up*(len*.07f);
                        Vector3 ridge=p+across*(blade*.46f*side)+d*(len*.067f)+Vector3.up*(len*.026f);
                        Vector3 back=p-d*(len*.025f);
                        Tri(back,ridge,tip,Tint(green,.88f+.10f*Mathf.Sin(j*1.9f+seed)),Vector3.up);
                        Tri(ridge,q,tip,Tint(shade,1.18f),Vector3.up);
                    }
                }
                Tri(Spine(.83f)-across*len*.055f,Spine(.83f)+across*len*.055f,Spine(1f),
                    Tint(green,1.02f),Vector3.up);
            }
        }

        void FungalMoss(Vector3 p,float size,int seed) { using(BeginObject($"Fungi_Moss_{seed}",p)) BuildFungalMossMesh(p,size,seed); }
        void BuildFungalMossMesh(Vector3 p,float size,int seed)
        {
            Color moss=new Color(.33f,.44f,.21f,.40f);
            for(int j=0;j<7;j++)
            {
                float a=2.399963f*j+seed*.37f;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Vector3.Cross(Vector3.up,d);
                Vector3 a0=p+d*size*.14f;
                Vector3 b=p+d*size*(.32f+.08f*Mathf.Sin(a*3f))+Vector3.up*.055f;
                Tri(a0-side*size*.12f,a0+side*size*.13f,b,Tint(moss,.86f+.12f*Mathf.Sin(j*2f)),Vector3.up);
            }
        }

        void FungalRoot(Vector3[] points,float width,Color color,int sides)
        {
            // Connected ring mesh with averaged tangents at each joint. Sharing
            // the ring geometrically avoids little open seams when roots curve.
            var ring=new Vector3[points.Length,sides];
            for(int k=0;k<points.Length;k++)
            {
                Vector3 tangent=(points[Mathf.Min(k+1,points.Length-1)]-points[Mathf.Max(k-1,0)]).normalized;
                Vector3 u=Vector3.Cross(tangent,Vector3.forward).normalized;
                if(u.sqrMagnitude<.1f)u=Vector3.Cross(tangent,Vector3.right).normalized;
                Vector3 v=Vector3.Cross(tangent,u).normalized;
                float r=width*Mathf.Lerp(1f,.075f,k/(float)(points.Length-1));
                for(int j=0;j<sides;j++)
                {
                    float a=j*Mathf.PI*2f/sides;
                    ring[k,j]=points[k]+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*r*(1f+.07f*Mathf.Sin(j*1.7f+k*.44f));
                }
            }
            for(int k=0;k<points.Length-1;k++)for(int j=0;j<sides;j++)
            {
                int next=(j+1)%sides;
                Vector3 n=ring[k,j]+ring[k,next]-points[k]*2f;
                Quad(ring[k,j],ring[k,next],ring[k+1,next],ring[k+1,j],
                    Tint(color,.82f+.15f*Mathf.Sin(j*1.7f)),n.normalized);
            }
            int last=points.Length-1;
            for(int j=0;j<sides;j++)
            {
                int next=(j+1)%sides;
                Tri(points[last],ring[last,j],ring[last,next],Tint(color,.74f),(points[last]-points[last-1]).normalized);
            }
        }

    }
}
