using UnityEngine;

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        // A single, continuous cavity. All coordinates are relative to the same floor
        // centre; no room-dependent horizon, collider, gameplay or terrain component.
        static readonly Color GeoSoilSlate = new Color(.245f,.302f,.310f,.1f);
        static readonly Color GeoBedrockBlue = new Color(.185f,.252f,.277f,.1f);
        static readonly Color GeoPaleLimestone = new Color(.365f,.401f,.381f,.1f);
        static readonly Color GeoWetStone = new Color(.233f,.309f,.312f,.1f);
        static readonly Color GeoCaveMoss = new Color(.310f,.361f,.249f,.1f);
        static readonly Color GeoCourseSlate = new Color(.31f,.33f,.30f,.2f);

        Vector3[] GeoSkylightPins; // Actual aperture mouths for directional sun shafts.

        void BuildGeology()
        {
            using(BeginObject("Lake bed - continuous bedrock",new Vector3(0f,-58f,0f))) BuildLowerBasin();
            BuildCavernShell();
            for (int i=0;i<RoomBounds.Length;i++) BuildRoomFoundation(RoomBounds[i],i);
            if(RoomBounds.Length==8)
            {
                int[,] links={{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
                for(int i=0;i<links.GetLength(0);i++) BuildPassageUndercroft(RoomBounds[links[i,0]],RoomBounds[links[i,1]],i);
            }

            // Unequal-size near shelves reinforce the eight-room platform network
            // while every top stays well below the original playable horizon.
            BuildLanding(-30f, 18f,-8.7f, 8.0f,5.3f,23);
            BuildLanding(-17f, 32f,-11f, 9.0f,6.7f,24);
            BuildLanding( 21f, 31f,-13f, 9.1f,5.1f,25);
            BuildLanding( 31f, 18f,-9.6f,7.6f,4.0f,26);
            BuildLanding(-22f,-28f,-12f,7.2f,6.0f,27);
            BuildLanding( 4f,-32f,-9.4f,11.0f,4.9f,28);
            BuildLanding(-31f,-24f,-22f,12.0f,8.0f,29);
            BuildLanding( 43f,-14f,-29f,10.4f,8.6f,30);
            BuildLanding( 33f, 44f,-29f,11.0f,6.5f,31);
            BuildLanding(-10f, 42f,-31f,9.5f,7.0f,32);
            // Agreed landings for the decorative W/NW bridge network.
            BuildLanding(-38f,-5f,-15f,5.8f,5.2f,41);
            BuildLanding(-54f,42f,-15f,7.7f,6.7f,42);
            BuildLanding(-43f,-20f,-30f,5.0f,4.1f,43);

            BuildLanding( 57f, 47f,-10.2f,14.2f,8.5f,61);
            BuildLanding(-65f, 24f,-12.1f,12.5f,6.8f,62);
            BuildLanding( 79f,-23f,-13.7f,15.2f,8.4f,63);
            BuildLanding(-84f,-13f,-15.0f,9.3f,13.2f,64);
            BuildLanding( 30f,-81f,-11.3f,15.5f,10.5f,65);

            // Raised organic shelves at the east-facing fungal grove, selected
            // outside the playable footprint and water face.
            BuildLanding(34f,9f,.8f,5.2f,4f,71);
            BuildLanding(44f,17f,1.5f,5.7f,4.3f,72);
            BuildLanding(37f,25f,1.5f,4.2f,3.8f,73);

            // Flanks of the northern cataract: the actual stream runs through
            // x=-29..-11, z=28..63. The two shelves leave that channel open.
            BuildEscarpment(-36f,59f,12f,19f,10.8f,101,true);
            BuildEscarpment(-3f,60f,12f,16f,8.5f,102,true);

            // At least three genuinely distinct radial layers. No massive wall
            // in front of the western gallery, keep, aqueduct or cascade.
            float[,] ridges={
                {106,103,34,27,29},{-132,104,39,34,32},
                {151,4,43,30,31},{146,-95,42,31,37},
                {52,-167,52,32,27},{-150,-119,47,37,35},
                {-177,14,55,43,42},{17,158,43,34,36},
                {197,131,55,40,47},{223,-48,42,36,43},
                {-204,-94,56,39,48},{-222,87,46,43,49},
                {13,226,60,45,46},{-19,-229,56,43,47}
            };
            for(int i=0;i<ridges.GetLength(0);i++)
                BuildEscarpment(ridges[i,0],ridges[i,1],ridges[i,2],ridges[i,3],ridges[i,4],200+i,true);
            Debug.Log("[F1 exterior geology] Continuous cave bed, 8 room foundations, 7 supported undercrofts, 21 natural landings, 16 bedrock escarpments and 3 skylight throats; render-only.");
        }
        // Stable inexpensive pseudo-random detail; no UnityEngine.Random state is touched.
        static float GeoHash(int x,int y)
        {
            unchecked
            {
                uint h=(uint)(x*73856093 ^ y*19349663 ^ 0x5EED31);
                h ^= h>>16; h *= 0x7feb352dU; h ^= h>>15; h *= 0x846ca68bU; h ^= h>>16;
                return (h & 0x00ffffffU) / 16777215f;
            }
        }

        float GeoRoofHeight(float x,float z)
        {
            // Asymmetric broad vaults and hanging ribs, closer to the played
            // spaces. Keep a tall pocket above the foremost city tower.
            float wave=7.1f*Mathf.Sin(x*.034f+z*.019f+.8f)
                +4.6f*Mathf.Sin(z*.063f-x*.009f+1.4f)
                +6.7f*Mathf.Sin(x*.023f-z*.037f-.6f);
            float ridge=5.1f*Mathf.Sin((x+.48f*z)*.092f+1.3f);
            float cityPocket=19f*Mathf.Exp(-((x-62f)*(x-62f)+(z-73f)*(z-73f))/(43f*43f));
            float centrePocket=7f*Mathf.Exp(-(x*x+z*z)/(42f*42f));
            return Mathf.Clamp(59f+wave+ridge+cityPocket+centrePocket,43f,80f);
        }
        void BuildLowerBasin()
        {
            // Terrain reaches beyond the cave walls, so the water cannot expose
            // an unmodelled edge. Exact SurfaceY contract used by all other
            // exterior components for their supports and lake placement.
            const int n=46;
            const float step=15f;
            Vector3[,] p = new Vector3[n+1,n+1];
            for(int x=0;x<=n;x++) for(int z=0;z<=n;z++)
            {
                float X=(x-n*.5f)*step, Z=(z-n*.5f)*step;
                // Internal coordinates vary slightly so diagonals do not produce
                // uniform checkerboard hills, while boundary vertices align.
                if(x>0 && x<n)X+=(GeoHash(x,z*3+101)-.5f)*1.5f;
                if(z>0 && z<n)Z+=(GeoHash(x+211,z*5)-.5f)*1.5f;
                p[x,z]=new Vector3(X,SurfaceY(X,Z),Z);
            }
            Color GroundColor(Vector3 pos,int a,int b)
            {
                float shore=Mathf.InverseLerp(-63f,-35f,pos.y);
                Color c=Color.Lerp(GeoBedrockBlue,GeoSoilSlate,shore);
                c=Color.Lerp(c,GeoCaveMoss,Mathf.Clamp01((Mathf.Sin(pos.x*.07f+pos.z*.11f)-.15f)*.21f)*shore);
                return Tint(c,.88f+.22f*GeoHash(a,b));
            }
            for(int x=0;x<n;x++)for(int z=0;z<n;z++)
            {
                Vector3 a=p[x,z], b=p[x,z+1], c=p[x+1,z+1], d=p[x+1,z];
                var ca=GroundColor((a+b+c)*.333f,x,z);
                var cb=GroundColor((a+c+d)*.333f,x,z+177);
                if(((x+z)&1)==0)
                {
                    Tri(a,b,c,ca,Vector3.up);Tri(a,c,d,cb,Vector3.up);
                }
                else
                {
                    Tri(a,b,d,ca,Vector3.up);Tri(b,c,d,cb,Vector3.up);
                }
            }
        }

        void BuildCavernShell()
        {
            // Closed outer cavity: irregular radial wall surfaces join exactly to
            // the overhead ring. Normals point inward and the roof towards the floor.
            const int n=112;
            float[] levels={-85f,-62f,-38f,-20f,-6f,8f,19f,31f,43f,58f};
            Vector3[,] wall=new Vector3[levels.Length,n];
            float[] angles=new float[n];
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2f/n+.008f*Mathf.Sin(i*2.35f);
                angles[i]=a;
                float sx=Mathf.Cos(a),sz=Mathf.Sin(a);
                float r=289f+14f*Mathf.Sin(a*3f+.35f)+8f*Mathf.Sin(a*5f+2.3f)
                    +4.6f*Mathf.Cos(a*11f+.8f)+5f*Mathf.Sin(a+.5f);
                for(int j=0;j<levels.Length;j++)
                {
                    float y=levels[j] + 7.3f*Mathf.Sin(a*4f+j*.21f)
                        + 4.7f*Mathf.Cos(a*11f-j*.68f);
                    if(j==0)y=-86f; // buried under terrain
                    if(j==levels.Length-1)y=Mathf.Clamp(y,39f,70f);
                    float shelf=4.2f*Mathf.Sin(j*1.7f+a*6f)+3.6f*Mathf.Sin(j*.74f-a*3f)
                        +11.5f*Mathf.Sin(a*7f+j*.37f)+6.3f*Mathf.Cos(a*19f-j*.68f);
                    if(j==0)shelf=8f;
                    wall[j,i]=new Vector3(sx*(r+shelf)*1.025f,y,sz*(r+shelf)*.96f);
                }
            }
            const int sectionCount=8;
            for(int sect=0;sect<sectionCount;sect++)
            using(BeginObject("Cave wall sector "+sect,wall[5,sect*n/sectionCount+n/(2*sectionCount)]))
            for(int j=0;j<levels.Length-1;j++)for(int i=sect*n/sectionCount;i<(sect+1)*n/sectionCount;i++)
            {
                int k=(i+1)%n;
                var a=wall[j,i];var b=wall[j,k];var c=wall[j+1,k];var d=wall[j+1,i];
                float minerals=.88f+.10f*GeoHash(i/3,j)+.09f*Mathf.Sin(i*.21f+j*.72f);
                var shade=Color.Lerp(GeoBedrockBlue,GeoWetStone,Mathf.InverseLerp(-30f,52f,(a.y+c.y)*.5f)*.68f);
                shade=Color.Lerp(shade,GeoPaleLimestone,.13f*Mathf.Clamp01(Mathf.Sin(i*.07f+j*.84f)));

                var inward=-(a+c)*.5f;inward.y=0f;
                // Broad colour variation by position, not continuous bands.
                Color ca=GeoBackdrop(a),cb=GeoBackdrop(b),cc=GeoBackdrop(c),cd=GeoBackdrop(d);
                Vector3 In(Vector3 p)=>new Vector3(-p.x,.18f*Mathf.Sin(p.y*.2f),-p.z).normalized;
                SmoothTri(a,b,c,In(a),In(b),In(c),ca,cb,cc);
                SmoothTri(a,c,d,In(a),In(c),In(d),ca,cc,cd);
            }

            float[] radii={.035f,.09f,.16f,.235f,.36f,.51f,.67f,.83f,1f};
            Vector3[,] roof=new Vector3[radii.Length,n];
            Vector3 core=new Vector3(-6f,GeoRoofHeight(-6f,4f),4f);
            for(int j=0;j<radii.Length;j++)for(int i=0;i<n;i++)
            {
                Vector3 rim=wall[levels.Length-1,i];
                if(j==radii.Length-1) {roof[j,i]=rim;continue;}
                float f=radii[j]*(1f+.023f*Mathf.Sin(angles[i]*7f+j*.73f));
                float x=Mathf.Lerp(core.x,rim.x,f),z=Mathf.Lerp(core.z,rim.z,f);
                float y=GeoRoofHeight(x,z)+2.4f*Mathf.Sin(angles[i]*9f+j*.78f)
                    +1.6f*Mathf.Cos(i*.83f+j*1.18f);
                // The cavity closes towards the side walls but develops distinct
                // raised and collapsed shelves in its middle, not a flat disk.
                y=Mathf.Lerp(y,rim.y,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.58f,1f,f)));
                roof[j,i]=new Vector3(x,y,z);
            }
            using(BeginObject("Vault central rock core",core))
            for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                SmoothTri(core,roof[0,i],roof[0,k],Vector3.down,Vector3.down,Vector3.down,GeoBackdrop(core),GeoBackdrop(roof[0,i]),GeoBackdrop(roof[0,k]));
            }
            int[,] windows={{2,1,3},{2,39,3},{2,78,3}};
            for(int sect=0;sect<sectionCount;sect++)
            using(BeginObject("Vault sector "+sect,roof[4,sect*n/sectionCount+n/(2*sectionCount)]))
            for(int j=0;j<radii.Length-1;j++)for(int i=sect*n/sectionCount;i<(sect+1)*n/sectionCount;i++)
            {
                int k=(i+1)%n;
                bool aperture=false;
                for(int w=0;w<windows.GetLength(0);w++)
                    if(j==windows[w,0] && i>=windows[w,1] && i<windows[w,1]+windows[w,2])aperture=true;
                if(aperture)continue;
                var a=roof[j,i];var b=roof[j,k];var c=roof[j+1,k];var d=roof[j+1,i];
                var style=Color.Lerp(GeoBedrockBlue,GeoSoilSlate,.46f+.22f*Mathf.Sin(j*1.6f+i*.095f));
                Vector3 N(int r,int col){
                    Vector3 t=roof[r,(col+1)%n]-roof[r,(col+n-1)%n];
                    Vector3 v=roof[Mathf.Min(r+1,radii.Length-1),col]-roof[Mathf.Max(r-1,0),col];
                    var norm=Vector3.Cross(t,v).normalized;return norm.y>0f?-norm:norm;
                }
                var ca=GeoBackdrop(a);var cb=GeoBackdrop(b);var cc=GeoBackdrop(c);var cd=GeoBackdrop(d);
                SmoothTri(a,b,c,N(j,i),N(j,k),N(j+1,k),ca,cb,cc);
                SmoothTri(a,c,d,N(j,i),N(j+1,k),N(j+1,i),ca,cc,cd);
            }

            FungalRoofPins = new[]{roof[3,12],roof[3,29],roof[4,68],roof[3,102]};
            BuildCeilingFissures(roof,windows);
            int[,] ribs={{4,13},{5,26},{4,46},{5,69},{4,91},{5,105}};
            for(int r=0;r<ribs.GetLength(0);r++){
                Vector3 pin=roof[ribs[r,0],ribs[r,1]]+Vector3.up*2f;
                using(BeginObject("Hanging stone rib "+r,pin)) BuildVaultRib(pin,18f+8f*GeoHash(r,601),9f+6f*GeoHash(r,602),13f+7f*GeoHash(r,603),r+700);
            }

            // The stalactites start ABOVE the exact rendered surface and emerge
            // directly through it. Anchors are distributed in asymmetric clusters.
            // No far plane cards, sky holes or detached rocks.
            int[,] clusters={{4,6,3},{5,14,2},{4,24,3},{5,39,2},{6,52,2},{3,62,3},{5,76,2},{6,88,2},{4,103,3}};
            for(int g=0;g<clusters.GetLength(0);g++)
            {
                int j=clusters[g,0],origin=clusters[g,1],count=clusters[g,2];
                using(BeginObject("Stalactite cluster "+g,roof[j,origin]))
                for(int k=0;k<count;k++)
                {
                    int i=(origin+k*2+(k%2==0?0:1))%n;
                    Vector3 pin=roof[j,i]+Vector3.up*1.2f;
                    float radius=1.8f+5.6f*GeoHash(i,j+127);
                    float len=9f+17f*GeoHash(i+59,j);
                    if(g==4 && k==1){radius=8.6f;len=28f;}
                    // These remain high: no geometry enters the 0–12m gameplay air.
                    float tip=Mathf.Max(21f,pin.y-len);
                    BuildGeologicalSpire(pin,tip,radius,radius*.76f,160+g*11+k,true);
                    if(k%2==0)
                    {
                        Vector3 adjacent=roof[j,(i+n-1)%n]+Vector3.up*.6f;
                        BuildGeologicalSpire(adjacent,Mathf.Max(30f,adjacent.y-len*.38f),
                            radius*.41f,radius*.31f,290+g*11+k,true);
                    }
                }
            }

        }

        Color GeoBackdrop(Vector3 p)
        {
            // Different deep rock families blend continuously in world space;
            // the cave is never a single unlit blue plane.
            float patch=.5f+.5f*Mathf.Sin(p.x*.063f+p.z*.049f+p.y*.052f)
                *Mathf.Cos(p.z*.097f-p.x*.036f+p.y*.035f);
            float seam=.5f+.5f*Mathf.Sin(p.y*.42f+2.7f*Mathf.Sin(p.x*.032f+p.z*.042f));
            var stone=Color.Lerp(new Color(.15f,.21f,.235f,.1f),new Color(.31f,.365f,.345f,.1f),patch);
            return Tint(stone,.83f+.18f*seam);
        }

        // Wide natural stepped cliffs, NOT cones or vertical bedrock cylinders.
        // Each mass is rooted below the actual deep bed. There are genuine
        // inset crevices and wide exposed shelves between successive ring levels.
        void BuildEscarpment(float x,float z,float width,float depth,float top,int seed,bool shelf)
        {
            float baseY=SurfaceY(x,z)-5f;
            Vector3 p=new Vector3(x,top,z);
            using(BeginObject("Stratified escarpment "+seed,p))
                BuildGeoMass(p,baseY,width*.5f,depth*.5f,seed,false);
            if(!shelf)return;
            Vector3 inward=-new Vector3(x,0f,z).normalized;
            if(inward.sqrMagnitude<.01f)inward=Vector3.forward;
            Vector3 tang=Vector3.Cross(Vector3.up,inward);
            float protrude=Mathf.Min(width,depth)*.32f;
            Vector3 ledge=p+inward*protrude+tang*(GeoHash(seed,91)-.5f)*width*.28f;
            ledge.y=top-5f-3f*GeoHash(seed,92);
            float rx=3.0f+5.0f*GeoHash(seed,93),rz=3.0f+4.0f*GeoHash(seed,94);
            using(BeginObject("Eroded ledge "+seed,ledge))
                BuildGeoMass(ledge,ledge.y-(4f+5f*GeoHash(seed,95)),rx,rz,seed+300,true);
        }

        void BuildGeoMass(Vector3 top,float bottom,float rx,float rz,int seed,bool outcrop)
        {
            int n=outcrop?14:(Mathf.Abs(top.x)+Mathf.Abs(top.z)>245f?16:22);
            float height=top.y-bottom;
            if(height<1f)return;
            float[] levels={0f,.07f,.22f,.30f,.44f,.53f,.67f,.75f,.88f,.95f,1f};
            float[] spreads={1.16f,1.10f,1.03f,1.13f,.90f,.92f,.73f,.84f,.69f,.74f,.60f};
            var rings=new Vector3[levels.Length,n];
            var colors=new Color[levels.Length,n];
            float phase=GeoHash(seed,12)*Mathf.PI*2f;
            int cleft=seed%n;
            for(int j=0;j<levels.Length;j++)for(int i=0;i<n;i++)
            {
                float t=levels[j], a=i*Mathf.PI*2f/n+phase;
                float dent=.13f*Mathf.Sin(a*4f+seed+t*4f)+.15f*Mathf.Sin(a*7f-t*2f+phase);
                int seamDist=Mathf.Min((i-cleft+n)%n,(cleft-i+n)%n);
                float notch=(seamDist==0?.30f:seamDist==1?.09f:0f)*Mathf.Sin(t*Mathf.PI);
                float r=spreads[j]*(1f+dent-notch);
                float y=bottom+height*t;
                if(j>0 && j<levels.Length-1)
                    y+=Mathf.Min(height*.025f,1.9f)*Mathf.Sin(a*3f+j*.52f+seed)
                      +Mathf.Min(height*.014f,.8f)*Mathf.Sin(a*8f-j*.83f);
                if(j==levels.Length-1 && !outcrop)y+=Mathf.Min(height*.025f,1.25f)*Mathf.Sin(a*4+seed);
                float sx=Mathf.Sin(t*2.7f+phase)*rx*.16f*t;
                float sz=Mathf.Cos(t*3.1f+phase)*rz*.20f*t;
                Vector3 p=new Vector3(top.x+rx*Mathf.Cos(a)*r+sx,y,top.z+rz*Mathf.Sin(a)*r+sz);
                rings[j,i]=p;
                colors[j,i]=Tint(GeoRockSurface(p,top.y,seed),1f-notch*.68f);
            }
            for(int j=0;j<levels.Length-1;j++)for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                var a=rings[j,i];var b=rings[j,k];var c=rings[j+1,k];var d=rings[j+1,i];
                var na=GeoRadialNormal(rings,j,i,top);var nb=GeoRadialNormal(rings,j,k,top);
                var nc=GeoRadialNormal(rings,j+1,k,top);var nd=GeoRadialNormal(rings,j+1,i,top);
                if(((j+i)&1)==0){
                    SmoothTri(a,b,c,na,nb,nc,colors[j,i],colors[j,k],colors[j+1,k]);
                    SmoothTri(a,c,d,na,nc,nd,colors[j,i],colors[j+1,k],colors[j+1,i]);
                }else{
                    SmoothTri(a,b,d,na,nb,nd,colors[j,i],colors[j,k],colors[j+1,i]);
                    SmoothTri(b,c,d,nb,nc,nd,colors[j,k],colors[j+1,k],colors[j+1,i]);
                }
            }
            int last=levels.Length-1;
            for(int i=0;i<n;i++){
                int k=(i+1)%n;
                SmoothTri(top,rings[last,i],rings[last,k],Vector3.up,Vector3.up,Vector3.up,
                    GeoRockSurface(top,top.y,seed),colors[last,i],colors[last,k]);
            }
        }

        // Asymmetric hanging ribs: large slabs anchored into the exact roof,
        // with rounded organic cross-section and a broken tapered lower lip.
        void BuildVaultRib(Vector3 pin,float rx,float rz,float length,int seed)
        {
            const int n=20;
            float[] levels={0f,.16f,.31f,.53f,.77f,1f};
            float[] widths={1f,.96f,.80f,.57f,.36f,.15f};
            var r=new Vector3[levels.Length,n];
            float phase=GeoHash(seed,190)*Mathf.PI*2f;
            for(int j=0;j<levels.Length;j++)for(int i=0;i<n;i++){
                float t=levels[j],a=i*Mathf.PI*2f/n;
                float radial=widths[j]*(1f+.21f*Mathf.Sin(a*3f+t*3f+seed)+.12f*Mathf.Sin(a*7f-t+seed));
                float X=Mathf.Cos(a)*rx*radial, Z=Mathf.Sin(a)*rz*radial;
                float dx=Mathf.Sin(t*3f+phase)*rx*.32f*t;
                var v=new Vector3(X*Mathf.Cos(phase)-Z*Mathf.Sin(phase)+dx,-length*t+Mathf.Sin(a*4f+seed+t*3f)*1.6f,
                    X*Mathf.Sin(phase)+Z*Mathf.Cos(phase));
                if(j==0)v.y=Mathf.Max(v.y,GeoRoofHeight(pin.x+v.x,pin.z+v.z)-pin.y+4.5f);
                r[j,i]=pin+v;
            }
            for(int j=0;j<levels.Length-1;j++)for(int i=0;i<n;i++){
                int k=(i+1)%n;
                var a=r[j,i];var b=r[j,k];var c=r[j+1,k];var d=r[j+1,i];
                var na=GeoRadialNormal(r,j,i,pin);var nb=GeoRadialNormal(r,j,k,pin);
                var nc=GeoRadialNormal(r,j+1,k,pin);var nd=GeoRadialNormal(r,j+1,i,pin);
                SmoothTri(a,b,c,na,nb,nc,GeoBackdrop(a),GeoBackdrop(b),GeoBackdrop(c));
                SmoothTri(a,c,d,na,nc,nd,GeoBackdrop(a),GeoBackdrop(c),GeoBackdrop(d));
            }
            Vector3 tip=pin-Vector3.up*(length+.5f);
            for(int i=0;i<n;i++)SmoothTri(tip,r[levels.Length-1,i],r[levels.Length-1,(i+1)%n],
                Vector3.down,Vector3.down,Vector3.down,GeoBackdrop(tip),GeoBackdrop(r[levels.Length-1,i]),GeoBackdrop(r[levels.Length-1,(i+1)%n]));
        }
        // Actual open skylight throats: omitted roof patches are bridged upwards
        // by contiguous rock rims, terminating in warm, distant light, not void.
        void BuildCeilingFissures(Vector3[,] roof,int[,] windows)
        {
            GeoSkylightPins = new Vector3[windows.GetLength(0)];
            for(int g=0;g<windows.GetLength(0);g++)
            {
                int j=windows[g,0], first=windows[g,1], count=windows[g,2];
                int n=count*2+2;
                Vector3[] edge=new Vector3[n], lip=new Vector3[n], mouth=new Vector3[n];
                int k=0;
                for(int i=0;i<=count;i++) edge[k++]=roof[j,first+i];
                for(int i=count;i>=0;i--) edge[k++]=roof[j+1,first+i];
                Vector3 center=Vector3.zero;
                for(int i=0;i<n;i++)center+=edge[i]/n;
                GeoSkylightPins[g]=center+Vector3.up*.25f;
                using(BeginObject("Skylight stone throat "+g,center)){
                Vector3 drift=new Vector3(1.7f*Mathf.Cos(g*2.7f),0f,-1.7f*Mathf.Sin(g*2.7f));
                for(int i=0;i<n;i++)
                {
                    Vector3 delta=edge[i]-center;
                    lip[i]=center+delta*(.72f+.19f*GeoHash(g,i))+Vector3.up*(2.5f+2.4f*GeoHash(g,i+21))+drift*.5f;
                    mouth[i]=center+delta*(.42f+.18f*GeoHash(g+3,i))+Vector3.up*(8f+GeoHash(g+3,i+42)*2.8f)+drift;
                }
                Color stone=Tint(GeoPaleLimestone,.79f);
                for(int i=0;i<n;i++)
                {
                    int next=(i+1)%n;
                    Vector3 inward=center-(edge[i]+edge[next])*.5f;
                    inward.y=0f;
                    Quad(edge[i],edge[next],lip[next],lip[i],Tint(stone,.84f+.18f*GeoHash(i,g)),inward);
                    Quad(lip[i],lip[next],mouth[next],mouth[i],Tint(stone,1.08f+.16f*GeoHash(i,g+8)),inward);
                    // The opening is filled with distant warm sky luminance at the
                    // far end of its genuine 10m-deep passage; no black opening.
                    Tri(center+Vector3.up*11.3f+drift,mouth[i],mouth[next],
                        new Color(.83f,.75f,.49f,.8f),Vector3.down);
                }
                }
            }
        }

        // Continuous world-coordinate mottling and slope-aware geometry normals.
        // Adjacent triangles share the same vertex tint; strata are not painted
        // as solid horizontal rings. No material instances or extra draw calls.
        Color GeoRockSurface(Vector3 p,float crest,int seed)
        {
            float depth=Mathf.Max(0f,crest-p.y);
            float wet=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,26f,depth));
            float cloud=.5f+.5f*Mathf.Sin(p.x*.62f+p.z*.44f+p.y*.27f+seed*.8f)
                *Mathf.Cos(p.z*.85f-p.x*.21f+p.y*.31f);
            float vein=.5f+.5f*Mathf.Sin(p.y*1.14f+p.x*.43f+p.z*.61f
                +2.6f*Mathf.Sin(p.z*.26f-p.x*.28f)+seed*.24f);
            Color stone=Color.Lerp(new Color(.35f,.392f,.333f,.1f),GeoWetStone,wet*.75f);
            stone=Color.Lerp(stone,GeoBedrockBlue,wet*.29f+.12f*cloud);
            float moss=(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.5f,7f,depth)))
                *Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.18f,.76f,cloud))*.76f;
            stone=Color.Lerp(stone,GeoCaveMoss,moss);
            return Tint(stone,.91f+.19f*cloud+.075f*vein);
        }

        Vector3 GeoRadialNormal(Vector3[,] rings,int row,int i,Vector3 center)
        {
            int n=rings.GetLength(1),last=rings.GetLength(0)-1;
            var p=rings[row,i];
            var tangent=rings[row,(i+1)%n]-rings[row,(i+n-1)%n];
            var vertical=rings[Mathf.Max(0,row-1),i]-rings[Mathf.Min(last,row+1),i];
            Vector3 outward=p-center;outward.y=0f;
            Vector3 normal=Vector3.Cross(tangent,vertical);
            if(Vector3.Dot(normal,outward)<0f)normal=-normal;
            if(normal.sqrMagnitude<.0001f)normal=outward;
            return normal.normalized;
        }

        void GeoRockSide(Vector3[,] rings,int j,int i,Vector3 center,float crest,int seed)
        {
            int k=(i+1)%rings.GetLength(1);
            var a=rings[j,i];var b=rings[j,k];var c=rings[j+1,k];var d=rings[j+1,i];
            var na=GeoRadialNormal(rings,j,i,center);
            var nb=GeoRadialNormal(rings,j,k,center);
            var nc=GeoRadialNormal(rings,j+1,k,center);
            var nd=GeoRadialNormal(rings,j+1,i,center);
            var ca=GeoRockSurface(a,crest,seed);var cb=GeoRockSurface(b,crest,seed);
            var cc=GeoRockSurface(c,crest,seed);var cd=GeoRockSurface(d,crest,seed);
            if(((i+j)&1)==0)
            {
                SmoothTri(a,b,c,na,nb,nc,ca,cb,cc);
                SmoothTri(a,c,d,na,nc,nd,ca,cc,cd);
            }
            else
            {
                SmoothTri(a,b,d,na,nb,nd,ca,cb,cd);
                SmoothTri(b,c,d,nb,nc,nd,cb,cc,cd);
            }
        }
        void BuildRoomFoundation(Bounds room,int seed)
        {
            using(BeginObject("Room bedrock support "+(seed+1),room.center)) BuildRoomFoundationGeometry(room,seed);
        }
        void BuildRoomFoundationGeometry(Bounds room,int seed)
        {
            // Perimeter-only top; the central pool is not replaced or covered.
            // Each rock foot is shaped from the actual room bounds, including
            // any future generator shift, and connected to the lower basin.
            const int n=40;
            float baseY=Mathf.Min(-51f,SurfaceY(room.center.x,room.center.z)-3f);
            float[] ys={-.19f,-.65f,-1.4f,-2.8f,-3.65f,-4.7f,-6.8f,-9.6f,-12.1f,-16.2f,-20.4f,-32.2f,-43f,baseY};
            float[] scales={1.135f,1.16f,1.18f,1.24f,1.26f,1.26f,1.24f,1.21f,1.18f,1.15f,1.11f,1.23f,1.44f,1.63f};
            Vector3[,] rings=new Vector3[ys.Length,n];
            for(int j=0;j<ys.Length;j++)for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2f/n;
                float cx=Mathf.Cos(a),cz=Mathf.Sin(a);
                // Superellipse gives a close grounded contour below rectangular
                // rooms, with a rounded broken cliff silhouette underneath.
                float exp=j<3?.11f:j<7?.29f:.60f;
                float x=Mathf.Sign(cx)*Mathf.Pow(Mathf.Abs(cx),exp)*room.extents.x;
                float z=Mathf.Sign(cz)*Mathf.Pow(Mathf.Abs(cz),exp)*room.extents.z;
                float jagged=j==0?.06f:(.13f+(j<3?.09f:.065f)*j)*Mathf.Sin(a*7f+seed*.83f+j*.59f)
                    +.14f*Mathf.Cos(a*11f+j*1.3f+seed);
                float y=ys[j]+(j==0?.03f:j==1?.09f:j==2?.16f:Mathf.Min(.89f,.24f+.053f*j))*Mathf.Sin(a*5f+seed+j*.43f);
                if(j>=3 && j<ys.Length-1){
                    jagged+=.42f*Mathf.Sin(a*3f+seed+j*.56f)+.21f*Mathf.Sin(a*13f-j*.57f);
                    y+=.22f*Mathf.Sin(a*9f+seed+j*.48f);
                }
                float driftX=j<3?0f:Mathf.Sin(j*.74f+seed)*(j-2)*.17f;
                float driftZ=j<3?0f:Mathf.Cos(j*.66f+seed*.56f)*(j-2)*.20f;
                if(j==ys.Length-1){
                    jagged=1.03f*Mathf.Sin(a*7f+seed*.83f+5.9f)+.14f*Mathf.Cos(a*11f+13f+seed);
                    y=ys[j]+1.29f*Mathf.Sin(a*5f+seed+4.3f);
                    driftX=Mathf.Sin(7.4f+seed)*8f*.17f;driftZ=Mathf.Cos(6.6f+seed*.56f)*8f*.20f;
                }
                rings[j,i]=room.center+new Vector3(x*scales[j]+cx*jagged+driftX,y,z*scales[j]+cz*jagged+driftZ);
            }
            // Annular cap only beneath the existing exterior rim. The centre is
            // deliberately open; in-floor water pools and holes are untouched.
            for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                Vector3 a=rings[0,i], b=rings[0,k];
                Vector3 c=room.center+(b-room.center)*.87f, d=room.center+(a-room.center)*.87f;
                c.y=d.y=room.center.y-.17f;
                SmoothTri(a,b,c,Vector3.up,Vector3.up,Vector3.up,GeoRockSurface(a,room.center.y,seed),GeoRockSurface(b,room.center.y,seed),GeoRockSurface(c,room.center.y,seed));
                SmoothTri(a,c,d,Vector3.up,Vector3.up,Vector3.up,GeoRockSurface(a,room.center.y,seed),GeoRockSurface(c,room.center.y,seed),GeoRockSurface(d,room.center.y,seed));
            }

            for(int j=0;j<ys.Length-1;j++)for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                var a=rings[j,i];var b=rings[j,k];var c=rings[j+1,k];var d=rings[j+1,i];
                GeoRockSide(rings,j,i,room.center,room.center.y,seed);
            }
        }

        void BuildPassageUndercroft(Bounds a,Bounds b,int seed)
        {
            using(BeginObject("Passage bedrock support "+(seed+1),(a.center+b.center)*.5f)) BuildPassageUndercroftGeometry(a,b,seed);
        }
        void BuildPassageUndercroftGeometry(Bounds a,Bounds b,int seed)
        {
            Vector3 dir=(b.center-a.center);dir.y=0f;dir.Normalize();
            Vector3 side=Vector3.Cross(Vector3.up,dir);
            float da=Mathf.Abs(dir.x)>.5f?a.extents.x:a.extents.z;
            float db=Mathf.Abs(dir.x)>.5f?b.extents.x:b.extents.z;
            Vector3 x=a.center+dir*(da-.30f),z=b.center-dir*(db-.30f);
            float length=Vector3.Distance(x,z);if(length<1f)return;
            Vector3 mid=(x+z)*.5f;
            float half=length*.5f;
            float width=1.27f;
            Vector3 P(float s,float y,float t)=>mid+dir*s+Vector3.up*y+side*t;
            // Under-floor slab and heavy sill. y<0 always; the original tunnel and
            // floor are never touched. Shaped masonry arch supports the span.
            Color stone=Tint(GeoCourseSlate,.83f+.1f*GeoHash(seed,81));
            for(int i=0;i<5;i++)
            {
                float l=Mathf.Lerp(-half,half,i/5f),r=Mathf.Lerp(-half,half,(i+1)/5f);
                var c=Tint(stone,.91f+.19f*GeoHash(seed*5+i,83));
                Quad(P(l,-.58f,-width),P(r,-.58f,-width),P(r,-1.37f,-width),P(l,-1.37f,-width),c,-side);
                Quad(P(r,-.58f,width),P(l,-.58f,width),P(l,-1.37f,width),P(r,-1.37f,width),c,side);
                Quad(P(l,-.58f,width),P(r,-.58f,width),P(r,-.58f,-width),P(l,-.58f,-width),Tint(c,1.06f),Vector3.up);
                Quad(P(l,-1.37f,-width),P(r,-1.37f,-width),P(r,-1.37f,width),P(l,-1.37f,width),Tint(c,.78f),Vector3.down);
            }
            float radius=Mathf.Max(.42f,half-.23f);
            float height=Mathf.Min(4.0f,2.1f+length*.18f);
            float spring=-1.75f-height;
            const int stones=11;
            Vector3 Ring(float angle,float thickness,float sign)
            {
                return P(Mathf.Cos(angle)*(radius+thickness),spring+Mathf.Sin(angle)*(height+thickness),
                    sign*width);
            }
            for(int i=0;i<stones;i++)
            {
                float l=(i+.018f)*Mathf.PI/stones,r=(i+1-.018f)*Mathf.PI/stones;
                float thick=.51f;
                Color ink=Tint(stone,.88f+.18f*GeoHash(i,seed+200));
                for(int sideSign=-1;sideSign<=1;sideSign+=2)
                    Quad(Ring(l,0f,sideSign),Ring(r,0f,sideSign),Ring(r,thick,sideSign),Ring(l,thick,sideSign),
                        ink,side*sideSign);
                Quad(Ring(l,0f,-1f),Ring(l,0f,1f),Ring(r,0f,1f),Ring(r,0f,-1f),Tint(ink,.72f),Vector3.down);
                Quad(Ring(l,thick,-1f),Ring(r,thick,-1f),Ring(r,thick,1f),Ring(l,thick,1f),Tint(ink,.85f),Vector3.up);
            }
        }

        // An island is a closed layered volume, not a detached mesh. The top
        // height is explicitly part of the shared world contract for bridge landings.
        void BuildLanding(float x,float z,float top,float rx,float rz,int seed)
        {
            using(BeginObject("Natural rock landing "+seed,new Vector3(x,top,z))) BuildLandingGeometry(x,z,top,rx,rz,seed);
        }
        void BuildLandingGeometry(float x,float z,float top,float rx,float rz,int seed)
        {
            // The whole island is strictly below -8m. Touching a room's deep rock foot is intended.
            if(top>-.8f && Protected(new Vector3(x,top,z),Mathf.Max(rx,rz)+.3f))return;
            float bottom=Mathf.Min(-53f,SurfaceY(x,z)-3f);
            const int n=20;
            float[] y={top,top-.62f,top-1.6f,top-3.1f,top-5f,Mathf.Lerp(top,bottom,.45f),Mathf.Lerp(top,bottom,.72f),bottom};
            float[] widths={1f,1.035f,1.09f,1.12f,1.18f,.93f,.87f,1.28f};
            Vector3[,] rings=new Vector3[y.Length,n];
            for(int j=0;j<y.Length;j++)for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2f/n, radius=widths[j]*(1f+.08f*Mathf.Sin(a*5f+seed+j*.58f));
                float Y=y[j]+(j==0?.07f:.32f)*Mathf.Sin(a*4f+j+seed*.8f);
                if(j>0 && j<y.Length-1){radius+=.075f*Mathf.Sin(a*3f+j*.83f+seed)+.035f*Mathf.Cos(a*9f-j*.42f);Y+=.22f*Mathf.Cos(a*7f+j*.75f+seed);}
                var drift=j==0?Vector3.zero:new Vector3(Mathf.Sin(j*.7f+seed),0f,Mathf.Cos(j*.8f+seed))*(j*.25f);
                if(j==y.Length-1){radius=1.28f*(1f+.08f*Mathf.Sin(a*5f+seed+2.9f));Y=bottom+.47f*Mathf.Sin(a*4f+5f+seed*.8f);drift=new Vector3(Mathf.Sin(3.5f+seed),0f,Mathf.Cos(4f+seed))*1.25f;}
                rings[j,i]=new Vector3(x+rx*radius*Mathf.Cos(a),Y,z+rz*radius*Mathf.Sin(a))+drift;
            }
            Vector3 crest=new Vector3(x,top,z);
            for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                Color surface=GeoRockSurface(crest,top,seed);
                SmoothTri(crest,rings[0,i],rings[0,k],Vector3.up,Vector3.up,Vector3.up,surface,GeoRockSurface(rings[0,i],top,seed),GeoRockSurface(rings[0,k],top,seed));
                for(int j=0;j<y.Length-1;j++)
                {
                    var a=rings[j,i];var b=rings[j,k];var c=rings[j+1,k];var d=rings[j+1,i];
                    var dir=(a+c)*.5f-new Vector3(x,0f,z);dir.y=0;
                    GeoRockSide(rings,j,i,crest,top,seed);
                }
            }
            // A few uneven broken, anchored stone silhouettes on selected
            // natural ledges. Agreed bridge landings stay visually open.
            if(seed<40)
                for(int k=0;k<3;k++)
                {
                    float a=seed*.75f+k*2.09f;
                    Vector3 p=crest+new Vector3(Mathf.Cos(a)*rx*.60f,.27f,Mathf.Sin(a)*rz*.60f);
                    Rock(p,new Vector3(1.7f+GeoHash(k,seed)*2.1f,1.3f+GeoHash(k,seed+5)*1.8f,
                        1.6f+GeoHash(k+10,seed)*2.0f),Tint(GeoWetStone,.93f+.13f*GeoHash(k+50,seed)),seed*17+k);
                }
        }

        // Tapered layered profile. The start is the attachment (ground or
        // visible roof); both caps are closed. No tiny repeated cube forms.
        void BuildGeologicalSpire(Vector3 anchor,float endY,float rx,float rz,int seed,bool hanging)
        {
            const int n=10, bands=7;
            float h=endY-anchor.y;
            if(Mathf.Abs(h)<1f)return;
            Vector3[,] rings=new Vector3[bands+1,n];
            for(int j=0;j<=bands;j++)for(int i=0;i<n;i++)
            {
                float t=j/(float)bands,a=i*Mathf.PI*2f/n+j*.055f;
                float shape=hanging?(Mathf.Lerp(1f,.045f,Mathf.Pow(t,.79f))*(1f+.14f*Mathf.Sin(t*10.4f+seed)*Mathf.Sin(t*Mathf.PI))):
                    (.64f+.37f*Mathf.Abs(2f*t-1f)+.10f*Mathf.Sin(t*Mathf.PI*3f));
                float detail=1f+.16f*Mathf.Sin(a*3f+seed+j*.44f)+.11f*Mathf.Sin(a*7f+seed-j*.31f)+.06f*(GeoHash(i+seed,j)-.5f);
                float ox=Mathf.Sin(t*2.7f+seed)*rx*.32f*t;
                float oz=Mathf.Cos(t*3.1f+seed*.64f)*rz*.25f*t;
                var v=new Vector3(Mathf.Cos(a)*rx*shape*detail+ox,
                    t*h+Mathf.Sin(a*3f+j+seed)*Mathf.Min(.4f,Mathf.Abs(h)*.015f),
                    Mathf.Sin(a)*rz*shape*detail+oz);
                rings[j,i]=anchor+v;
            }
            for(int j=0;j<bands;j++)for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                var a=rings[j,i];var b=rings[j,k];var c=rings[j+1,k];var d=rings[j+1,i];
                Vector3 outwards=(a+c)*.5f-anchor;outwards.y=0;
                Color col=Color.Lerp(GeoBedrockBlue,GeoWetStone,.36f+.25f*Mathf.Sin(j*1.2f+seed*.51f));
                Quad(a,b,c,d,Tint(col,.80f+.24f*GeoHash(i/2+seed,j+503)),outwards);
            }
            Vector3 tip=anchor+Vector3.up*h;
            for(int i=0;i<n;i++)
            {
                int k=(i+1)%n;
                Tri(anchor,rings[0,i],rings[0,k],GeoBedrockBlue,hanging?Vector3.up:Vector3.down);
                Tri(tip,rings[bands,i],rings[bands,k],GeoWetStone,hanging?Vector3.down:Vector3.up);
            }
        }
    }
}
