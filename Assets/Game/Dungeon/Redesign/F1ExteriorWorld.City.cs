using System;
using UnityEngine;

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        // Original procedural room geometry does not participate in this city.
        // All coordinates are relative to the centre of the authored floor.
        static readonly Color CityStone = new Color(.21f,.235f,.225f,.20f);
        static readonly Color CityTrim = new Color(.31f,.29f,.22f,.20f);
        static readonly Color CityMortar = new Color(.12f,.15f,.155f,.20f);
        static readonly Color CityRoof = new Color(.15f,.21f,.19f,.20f);
        static readonly Color CityDark = new Color(.13f,.19f,.21f,.20f);
        static readonly Color CityLantern = new Color(1f,.60f,.23f,.80f);

        void BuildCity()
        {
            // Major landmarks form a single world-space skyline. The E-facing
            // and W-facing terraces are the bridge team's exact landing sites.
            CityDeck(60,70,30,32,6,11);
            CityGrandKeep();
            CityWestGallery();
            CityRootGate();
            CityDeck(-70,61,30,30,-7,31);
            CityTemple(-73,-7,63,18,14,24,1);
            CityTower(new Vector3(-80,-7,51),3.7f,15f,8,2,false,true);
            CityTower(new Vector3(-61,-7,71),3.2f,14f,8,7,true,false);
            CityCourt(new Vector3(-76,-7,73),14,5,4,0f,9);
            CityWall(-83,-7,61,16,6,90f,12);
            CityWall(-70,-7,47,19,4,0f,21);

            // Mid-depth inhabited terraces. Their silhouettes differ from the
            // monumental upper keep: long arcades, steep gables, round towers.
            CityDistrict(new Vector3(-5,-11,91),25,21,22,0);
            CityDistrict(new Vector3(-57,-15,-27),26,23,14,1);
            CityDistrict(new Vector3(-25,-13,-103),31,24,42,2);
            CitySouthernBasilica();
            CitySouthwestGate();
            CityDistrict(new Vector3(91,-11,-55),28,23,55,3);
            // Horizon layer: architectural groups read from all eight rooms,
            // not separate decorations spawned by room or camera.
            CityDistrict(new Vector3(-105,-8,94),34,24,61,4);
            CityDistrict(new Vector3(110,-6,-105),34,25,79,5);
            CityDistrict(new Vector3(18,-8,-135),32,24,83,6);
            CityDistrict(new Vector3(-125,0,-56),31,24,91,7);
            CityDistrict(new Vector3(120,-7,36),30,22,97,8);
            CityDistrict(new Vector3(22,0,132),34,24,111,9);

            // The ruined water-line civic quarter is on the bottom tier.
            CityLowRuin(new Vector3(-37,-21,42),18,13,121);
            CityLowRuin(new Vector3(37,-21,-57),12,16,122);
            CityLowRuin(new Vector3(-76,-20,-75),20,14,123);
            CityLowRuin(new Vector3(95,-20,15),17,14,124);
            // Very distant silhouettes are built on the rising cave shelves,
            // not rectangular islands. Their tall shapes read through mist.
            CityHorizon(new Vector3(-160,0,119),34,22,301);
            CityHorizon(new Vector3(161,0,-103),45,21,321);
            CityHorizon(new Vector3(-177,0,-112),40,28,341);
            CityHorizon(new Vector3(37,0,190),31,24,361);
            CityHorizon(new Vector3(17,0,-206),43,25,381);
        }

        // Geometric stonework, not GameObjects, lights or collision. Every face
        // is emitted via the shared spatial-batch builder.
        static float CityHash(int seed)
        {
            uint x=unchecked((uint)seed);
            x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15;
            x *= 0x846ca68bu; x ^= x >> 16;
            return (x & 65535u) * (1f/65535f);
        }
        static Vector3 CityDir(float yaw) => new Vector3(Mathf.Sin(yaw*Mathf.Deg2Rad),0,Mathf.Cos(yaw*Mathf.Deg2Rad));
        Vector3 CityPt(Vector3 c,float angle,float radius,float y) =>
            c + new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
        Color CityVariation(Color col,int seed,float amount=.18f)
        {
            float val=1-amount*.5f+CityHash(seed)*amount;
            Color family=new Color(col.r*(.88f+.22f*CityHash(seed/17+3)),
                col.g*(.89f+.20f*CityHash(seed/31+14)),col.b*(.85f+.31f*CityHash(seed/19+29)),col.a);
            return Tint(family,val);
        }

        // A short constructed retaining course at exact approved elevation,
        // standing on a weathered natural rock mesa. Jagged strata below the
        // masonry carry the settlement continuously down into the cavern.
        void CityDeck(float x,float z,float width,float depth,float top,int seed)
        {
            if(Protected(new Vector3(x,top,z),Mathf.Max(width,depth)*.5f+3)) return;
            Vector3 centred=new Vector3(x,0,z);
            float a=width*.5f,b=depth*.5f,k=Mathf.Min(a,b)*.24f;
            Vector3[] oct={
                new Vector3(-a+k,0,-b),new Vector3(a-k,0,-b),
                new Vector3(a,0,-b+k),new Vector3(a,0,b-k),
                new Vector3(a-k,0,b),new Vector3(-a+k,0,b),
                new Vector3(-a,0,b-k),new Vector3(-a,0,-b+k)
            };
            // Subdivide each original edge while preserving the original
            // bridge landing and every city-asset's exact top footprint.
            const int count=16;
            Vector3[] profile=new Vector3[count];
            for(int i=0;i<8;i++)
            {
                profile[i*2]=oct[i];
                profile[i*2+1]=Vector3.Lerp(oct[i],oct[(i+1)%8],.5f);
            }
            float bottom=Mathf.Min(top-6,SurfaceY(x,z)-2f);
            foreach(Vector3 p in profile)
                bottom=Mathf.Min(bottom,SurfaceY(x+p.x*1.48f,z+p.z*1.48f)-2.5f);
            using var modelScope = BeginObject("City-Terrace-"+seed,new Vector3(x,top,z));
            float rise=top-bottom;
            float cap=Mathf.Clamp(rise*.075f,1.0f,3.8f);
            float rockyHeight=rise-cap;
            Color darkRock=new Color(.20f,.27f,.27f,.1f);
            Color litRock=new Color(.29f,.35f,.34f,.1f);
            // Alternating broad and narrow shelves create real strata rather
            // than concentric manufactured wall panels. Every intermediate
            // ring shifts radially and vertically in a deterministic pattern.
            float[] levels={0,.20f,.27f,.48f,.57f,.78f,.87f,1f};
            float[] spreads={1.43f,1.34f,1.42f,1.23f,1.31f,1.09f,1.19f,1f};
            Vector3[][] strata=new Vector3[levels.Length][];
            for(int layer=0;layer<levels.Length;layer++)
            {
                strata[layer]=new Vector3[count];
                for(int i=0;i<count;i++)
                {
                    bool end=layer==levels.Length-1;
                    float edge=CityHash(seed*17+i*337);
                    float noise=CityHash(seed*123+layer*61+i*31);
                    float rough=end?0f:(.15f*(edge-.5f)+.17f*(noise-.5f));
                    float factor=spreads[layer]+rough;
                    float y=bottom+levels[layer]*rockyHeight;
                    if(layer!=0&&!end)
                        y+=(CityHash(seed*9+layer*53+i*27)-.5f)*Mathf.Min(rockyHeight*.05f,2.4f);
                    strata[layer][i]=centred+profile[i]*factor+Vector3.up*y;
                }
            }
            for(int layer=0;layer<levels.Length-1;layer++)
            {
                Vector3[] low=strata[layer],high=strata[layer+1];
                for(int i=0;i<count;i++)
                {
                    int n=(i+1)%count;
                    Vector3 middle=(low[i]+low[n])*.5f-centred;middle.y=0;
                    Color c=Color.Lerp(darkRock,litRock,(layer+.35f)/(levels.Length-1f));
                    c=CityVariation(c,seed*29+layer*37+i,.35f);
                    // Adjacent faces diverge in shade and actual normals;
                    // not a painted line on an artificial concrete pillar.
                    Tri(low[i],low[n],high[n],c,middle.normalized);
                    Tri(low[i],high[n],high[i],Tint(c,.88f+.22f*CityHash(seed+layer*13+i*19)),middle.normalized);
                }
            }
            // Natural protruding ribs on a handful of tall mesas. Each lobe is
            // deliberately embedded into the continuous rock body, not afloat.
            if(rockyHeight>24f)
                for(int j=0;j<2;j++)
                {
                    int i=(seed+j*7)%count;
                    Vector3 p=Vector3.Lerp(strata[2][i],strata[4][i],.44f);
                    Vector3 radial=p-centred;radial.y=0;
                    p-=radial.normalized*1.0f;
                    Vector3 size=new Vector3(Mathf.Min(7,width*.22f),Mathf.Min(17,rockyHeight*.40f),Mathf.Min(7,depth*.23f));
                    if(!Protected(p,Mathf.Max(size.x,size.z)*.5f))
                        Rock(p,size,CityVariation(darkRock,seed+j*11,.38f),seed*31+j);
                }
            Vector3[] upper=strata[levels.Length-1];
            for(int i=0;i<count;i++)
            {
                int n=(i+1)%count;
                Vector3 p=centred+profile[i]+Vector3.up*top,q=centred+profile[n]+Vector3.up*top;
                Vector3 dir=(p+q)*.5f-centred;dir.y=0;
                Vector3 ledgeP=p-Vector3.up*.39f,ledgeQ=q-Vector3.up*.39f;
                Color stone=CityVariation(CityStone,seed+i*17,.22f);
                Quad(upper[i],upper[n],ledgeQ,ledgeP,Tint(stone,.84f),dir.normalized);
                Quad(ledgeP,ledgeQ,q,p,CityVariation(CityTrim,seed+i,.18f),dir.normalized);
                Tri(centred+Vector3.up*top,p,q,Tint(CityStone,1.06f),Vector3.up);
                // A few short structural buttresses tie the dressed masonry
                // course into the upper rock shelf; their feet remain buried
                // in the underlying spurs, and none reaches above deck level.
                if(cap>2.65f && i%4==1 && ((i+seed)%3)!=0)
                {
                    Vector3 nrm=dir.normalized;
                    Vector3 foot=upper[i]-Vector3.up*2.7f-nrm*.62f;
                    if(!Protected(foot,1.8f))
                        CityButtress(foot,nrm,1.45f,cap+2.35f,1.15f,seed*29+i);
                }
                // Discrete recessed fissure strips between the retaining stones.
                // Tiny offset prevents z-fighting without altering the outline.
                if(i%2==1&&cap>1.6f)
                {
                    Vector3 lo=Vector3.Lerp(upper[i],ledgeP,.16f)+dir.normalized*.013f;
                    Vector3 hi=Vector3.Lerp(upper[i],ledgeP,.88f)+dir.normalized*.013f;
                    Vector3 t=(q-p).normalized*.034f;
                    Quad(lo-t,lo+t,hi+t,hi-t,Tint(CityMortar,.62f),dir.normalized);
                }
            }
        }

        void CityCylinder(Vector3 bottom,float r0,float r1,float h,int n,Color c,int seed,bool cap=true)
        {
            if(h<=.01f)return;
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n,b=(i+1)*Mathf.PI*2/n;
                Vector3 v0=CityPt(bottom,a,r0,0),v1=CityPt(bottom,b,r0,0);
                Vector3 v2=CityPt(bottom,b,r1,h),v3=CityPt(bottom,a,r1,h);
                var normal=new Vector3(Mathf.Cos((a+b)*.5f),0,Mathf.Sin((a+b)*.5f));
                Quad(v0,v1,v2,v3,CityVariation(c,seed+i),normal);
                if(cap)Tri(bottom+Vector3.up*h,v3,v2,c,Vector3.up);
            }
        }
        void CityPost(Vector3 at,float size,float height,int seed)
        {
            Box(at+Vector3.up*.29f,new Vector3(size*1.35f,.58f,size*1.35f),CityTrim);
            CityCylinder(at+Vector3.up*.52f,size*.53f,size*.46f,height-.98f,6,CityVariation(CityStone,seed),seed,false);
            Box(at+Vector3.up*(height-.24f),new Vector3(size*1.34f,.48f,size*1.34f),Tint(CityTrim,.89f));
        }

        // A recessed pointed/rounded arch is cut into a stone silhouette;
        // the dark inside is optional. Filled small tower windows carry a
        // dim inner glow, not a local dynamic light.
        void CityArch(Vector3 bottom,Vector3 normal,float width,float height,float thickness,float depth,int seed,bool filled,bool lit)
        {
            using var modelScope = BeginObject(filled ? "City-Window-"+seed : "City-Arch-"+seed,bottom-normal*depth*.5f);
            Vector3 tangent=Vector3.Cross(Vector3.up,normal).normalized;
            float half=width*.5f;
            float spring=height-width*.47f;
            float archR=height-spring;
            int n=10;
            Vector3 P(float s,float y,float off=0)=>bottom+tangent*s+Vector3.up*y+normal*off;
            Vector3 A(float angle,float r,float yr,float off=0)=>P(Mathf.Cos(angle)*r,spring+Mathf.Sin(angle)*yr,off);
            float t=thickness;
            if(filled)
            {
                Quad(P(-half,0),P(half,0),P(half,spring),P(-half,spring),CityDark,normal);
                for(int k=0;k<n;k++)
                {
                    float a=Mathf.PI*k/n,b=Mathf.PI*(k+1)/n;
                    Tri(P(0,spring),A(a,half,archR),A(b,half,archR),CityDark,normal);
                }
                if(lit)
                {
                    Color glow=Tint(CityLantern,.60f+.22f*CityHash(seed));
                    float fy=Mathf.Min(spring*.75f,height*.55f);
                    Quad(P(-half*.42f,.18f,.008f),P(half*.38f,.18f,.008f),P(half*.38f,fy,.008f),P(-half*.42f,fy,.008f),glow,normal);
                }
                // Mullion and stone inner sill keep large windows medieval.
                if(width>1.3f)
                {
                    float w=.06f*width;
                    Quad(P(-w,0,.03f),P(w,0,.03f),P(w,spring+.28f,.03f),P(-w,spring+.28f,.03f),CityMortar,normal);
                }
            }
            // Jambs and soffit path have depth and independently toned wedges.
            foreach(float sign in new[]{-1f,1f})
            {
                float x0=sign*half,x1=sign*(half+t);
                Vector3 a=P(x0,-.05f,.015f),b=P(x1,-.05f,.015f),c=P(x1,spring,.015f),d=P(x0,spring,.015f);
                Quad(a,b,c,d,CityVariation(CityTrim,seed+(int)sign+9),normal);
                Quad(a,a-normal*depth,d-normal*depth,d,CityMortar,tangent*(-sign));
                if(!filled)
                {
                    Quad(a-normal*depth,b-normal*depth,c-normal*depth,d-normal*depth,Tint(CityTrim,.86f),-normal);
                    Quad(b,b-normal*depth,c-normal*depth,c,Tint(CityStone,.8f),tangent*sign);
                    Quad(a,b,b-normal*depth,a-normal*depth,CityMortar,Vector3.down);
                }
            }
            for(int j=0;j<n;j++)
            {
                float a=j*Mathf.PI/n,b=(j+1)*Mathf.PI/n;
                Color stone=CityVariation(CityTrim,seed+j*17,.22f);
                Vector3 a0=A(a,half,archR,.015f),a1=A(a,half+t,archR+t,.015f);
                Vector3 b0=A(b,half,archR,.015f),b1=A(b,half+t,archR+t,.015f);
                Quad(a0,a1,b1,b0,stone,normal);
                if(!filled&&width>=3f)
                {
                    // Individual wedge face with 3 cm bevel, dark exposed joint
                    // and a larger, visibly projected keystone at crown.
                    float gap=(b-a)*.024f,project=(j==n/2-1||j==n/2) ? .085f : .04f;
                    Vector3 u0=A(a+gap,half+.025f,archR+.025f,project);
                    Vector3 u1=A(a+gap,half+t-.025f,archR+t-.025f,project);
                    Vector3 v0=A(b-gap,half+.025f,archR+.025f,project);
                    Vector3 v1=A(b-gap,half+t-.025f,archR+t-.025f,project);
                    Color shade=Tint(stone,.71f+.33f*CityHash(seed+j*31));
                    Quad(u0,u1,v1,v0,shade,normal);
                    Quad(a0,b0,v0,u0,Tint(shade,.7f),normal);
                    Quad(u1,v1,b1,a1,Tint(shade,.89f),normal);
                    if(j%3==0)
                        Tri(A(a,half+t,archR+t,-depth*.30f)+Vector3.up*.034f,A(b,half+t,archR+t,-depth*.25f)+Vector3.up*.034f,
                            A((a+b)*.5f,half+t,archR+t,-depth*.71f)+Vector3.up*.034f,
                            new Color(.23f,.27f,.16f,.10f),Vector3.up);
                }
                Quad(a0,b0,b0-normal*depth,a0-normal*depth,Tint(stone,.72f),-Vector3.up);
                if(!filled)
                {
                    Quad(a1,a1-normal*depth,b1-normal*depth,b1,Tint(stone,.87f),Vector3.up);
                    // A rear masonry face keeps the open ring solid from all
                    // compass directions and during upper/below technical views.
                    Quad(a0-normal*depth,a1-normal*depth,b1-normal*depth,b0-normal*depth,Tint(stone,.86f),-normal);
                }
            }
            // sill except when the arch is fully open (walkway/gallery).
            if(filled)
                Quad(P(-half-t,-.10f,.10f),P(half+t,-.10f,.10f),P(half+t,.035f,.10f),P(-half-t,.035f,.10f),CityTrim,normal);
        }

        // Construct each tower face around the opening instead of painting a
        // glowing rectangle onto a closed cylinder. Inner masonry reveals
        // and a recessed warm chamber back provide genuine stereo parallax.
        void CityWindowPanel(Vector3 at,Vector3 normal,float halfSpan,float height,
            float w,float h,int seed,bool lit,bool distant,bool door=false)
        {
            Vector3 tangent=Vector3.Cross(Vector3.up,normal).normalized;
            float half=w*.5f,baseY=door ? .045f : Mathf.Max(.22f,(height-h)*.38f);
            float archR=Mathf.Min(w*.50f,h*.43f),spring=baseY+h-archR;
            float inset=Mathf.Min(.42f,w*.31f);
            int arcs=distant?4:7;
            Vector3 P(float x,float y,float off=0)=>at+tangent*x+Vector3.up*y+normal*off;
            Vector3 A(float angle,float off=0)=>P(Mathf.Cos(angle)*half,spring+Mathf.Sin(angle)*archR,off);
            Color stone=CityVariation(CityStone,seed,.23f);
            // Real opening: no underlying cylinder or face across the aperture.
            Quad(P(-halfSpan,0),P(halfSpan,0),P(halfSpan,baseY),P(-halfSpan,baseY),stone,normal);
            foreach(float sign in new[]{-1f,1f})
            {
                float a=sign*half,b=sign*halfSpan;
                Quad(P(a,baseY),P(b,baseY),P(b,spring),P(a,spring),Tint(stone,.92f),normal);
                Quad(P(a,baseY),P(a,baseY,-inset),P(a,spring,-inset),P(a,spring),CityMortar,tangent*(-sign));
                Quad(P(a,spring),P(b,spring),P(b,height),P(a,height),stone,normal);
            }
            Color inner=lit?Tint(CityLantern,.67f+.25f*CityHash(seed)):CityDark;
            Quad(P(-half,baseY,-inset),P(half,baseY,-inset),P(half,spring,-inset),P(-half,spring,-inset),inner,normal);
            Quad(P(-half,baseY),P(half,baseY),P(half,baseY,-inset),P(-half,baseY,-inset),CityMortar,Vector3.up);
            for(int j=0;j<arcs;j++)
            {
                float a=Mathf.PI*j/arcs,b=Mathf.PI*(j+1)/arcs;
                Vector3 v=A(a),q=A(b);
                Quad(v,q,P(Mathf.Cos(b)*half,height),P(Mathf.Cos(a)*half,height),CityVariation(stone,seed+j,.15f),normal);
                Quad(v,q,A(b,-inset),A(a,-inset),CityMortar,Vector3.down);
                Tri(P(0,spring,-inset),A(a,-inset),A(b,-inset),inner,normal);
            }
            if(!distant)
            {
                // Independent projecting stone sill and lintel wedges.
                float t=.12f+half*.065f;
                // Jamb and wedge trim only, using the existing aperture reveal
                // instead of building another duplicate, invisible arch shell.
                foreach(float sign in new[]{-1f,1f})
                    Quad(P(sign*half,baseY,.022f),P(sign*(half+t),baseY,.022f),
                        P(sign*(half+t),spring,.022f),P(sign*half,spring,.022f),CityTrim,normal);
                for(int j=0;j<arcs;j++)
                {
                    float a=Mathf.PI*j/arcs,b=Mathf.PI*(j+1)/arcs;
                    Quad(P(Mathf.Cos(a)*half,spring+Mathf.Sin(a)*archR,.022f),
                        P(Mathf.Cos(b)*half,spring+Mathf.Sin(b)*archR,.022f),
                        P(Mathf.Cos(b)*(half+t),spring+Mathf.Sin(b)*(archR+t),.022f),
                        P(Mathf.Cos(a)*(half+t),spring+Mathf.Sin(a)*(archR+t),.022f),CityVariation(CityTrim,seed+j),normal);
                }
                if(w>1.3f)
                    Quad(P(-.055f,baseY,-inset*.53f),P(.055f,baseY,-inset*.53f),
                        P(.055f,spring,-inset*.53f),P(-.055f,spring,-inset*.53f),CityMortar,normal);
            }
        }

        void CityTower(Vector3 at,float radius,float height,int sides,int seed,bool ruined,bool pointed,bool distant=false)
        {
            using var modelScope = BeginObject("City-Tower-"+seed,at);
            CityCylinder(at,radius*1.17f,radius*1.12f,.58f,sides,CityTrim,seed);
            float shaft=height*.73f;
            float current=.58f;
            int storeys=distant?3:height>29?5:height>19?4:3;
            for(int k=0;k<storeys;k++)
            {
                float top=shaft*(k+1)/storeys;
                float r=radius*(1-.09f*current/height);
                float band=.22f+radius*.035f;
                float faceR=Mathf.Cos(Mathf.PI/sides)*r;
                float faceHalf=Mathf.Sin(Mathf.PI/sides)*r;
                for(int j=0;j<sides;j++)
                {
                    float angle=(j+.5f)*Mathf.PI*2/sides;
                    Vector3 normal=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    Vector3 tangent=Vector3.Cross(Vector3.up,normal).normalized;
                    Vector3 p=at+normal*faceR+Vector3.up*current;
                    float H=top-current,w=Mathf.Min(1.95f,Mathf.Min(radius*.52f,faceHalf*1.28f)),h=Mathf.Min(H*.70f,4.2f);
                    if((j+seed+k)%3==1&&k==0 || distant&&(Vector3.Dot(normal,-at.normalized)<-.28f || (j+k+seed)%3==0))
                        Quad(p-tangent*faceHalf,p+tangent*faceHalf,p+tangent*faceHalf+Vector3.up*H,
                            p-tangent*faceHalf+Vector3.up*H,CityVariation(CityStone,seed+j+k*80),normal);
                    else
                        {
                        bool door=!distant&&k==0&&(j+seed)%sides==0;
                        if(door)
                        {
                            w=Mathf.Min(1.7f,faceHalf*1.35f);h=Mathf.Min(2.2f,H*.81f);
                            // Low stone threshold and approach steps reach the
                            // aperture, providing a human-scale entrance.
                            BridgeBlock(p+normal*.38f-Vector3.up*.22f,normal,.76f,w*1.28f,.44f,CityTrim);
                            BridgeBlock(p+normal*.91f-Vector3.up*.41f,normal,.36f,w*1.37f,.33f,CityMortar);
                        }
                        CityWindowPanel(p,normal,faceHalf,H,w,h,seed+j*8+k,!door&&(j+2*k+seed)%4==0,distant,door);
                    }
                }
                CityCylinder(at+Vector3.up*(top-band),r*1.035f,r*1.035f,band,sides,CityTrim,seed+k*8,false);
                current=top;
            }
            float crownR=radius*.99f;
            CityCylinder(at+Vector3.up*(shaft-.22f),crownR,crownR*1.10f,.65f,sides,CityTrim,seed+7,false);
            CityCylinder(at+Vector3.up*(shaft+.43f),crownR*1.10f,crownR*1.07f,.40f,sides,CityMortar,seed+12,true);
            float crownBase=shaft+.83f;
            if(distant && !pointed)
            {
                // Very distant belfries are solid cores with alternating broken
                // crown ribs; omit tiny open galleries invisible from play area.
                float h=Mathf.Max(1f,(height-crownBase)*.75f);
                CityCylinder(at+Vector3.up*crownBase,crownR*.88f,crownR*.80f,h,sides,CityMortar,seed+21,true);
                for(int j=0;j<sides;j++)
                {
                    if((j+seed)%4==0 || ruined&&j==2)continue;
                    float a=j*Mathf.PI*2/sides;
                    Vector3 p=CityPt(at,a,crownR*.82f,crownBase+h);
                    Box(p+Vector3.up*.60f,new Vector3(radius*.25f,1.2f+(j%3)*.33f,radius*.25f),CityStone);
                }
            }
            else if(pointed)
            {
                CityCylinder(at+Vector3.up*crownBase,crownR*1.07f,.16f,height-crownBase,sides,CityRoof,seed+71);
                CityCylinder(at+Vector3.up*(height-.02f),.17f,.035f,.70f,sides,CityTrim,seed+82);
            }
            else
            {
                // A genuinely open upper arcade belfry. Each arch sits on
                // two corner posts. The damaged side has missing roof sectors.
                float hh=Mathf.Max(1.75f,height-crownBase-.72f);
                for(int j=0;j<sides;j++)
                {
                    float a=j*Mathf.PI*2/sides,b=(j+1)*Mathf.PI*2/sides;
                    var p0=CityPt(at,a,crownR,crownBase);
                    float post=Mathf.Max(.50f,radius*.15f);
                    bool missing=ruined && (j==1||j==2);
                    if(!missing)
                    {
                        CityPost(p0,post,hh,seed+j);
                        var p1=CityPt(at,b,crownR,crownBase);
                        Vector3 normal=new Vector3(Mathf.Cos((a+b)*.5f),0,Mathf.Sin((a+b)*.5f));
                        float width=Vector3.Distance(p0,p1)-post;
                        bool archIntact=!ruined || (((j+1)%sides)!=1&&((j+1)%sides)!=2);
                        if(width>1&&archIntact)
                            CityArch((p0+p1)*.5f+normal*.045f,normal,width,hh-.10f,.22f,.40f,seed+j+42,false,false);
                        // Crown rim and individual surviving merlons. Ruined
                        // sections end at the actual missing roof rib.
                        var q0=p0+Vector3.up*hh;var q1=p1+Vector3.up*hh;
                        if(archIntact)Quad(q0,q1,q1+Vector3.up*.48f,q0+Vector3.up*.48f,CityTrim,normal);
                        if(archIntact&&(j+seed)%3!=0)
                        {
                            var q=(q0+q1)*.5f+Vector3.up*(.87f+(j%3)*.10f);
                            Box(q,new Vector3(post*1.18f,.9f+(j%3)*.2f,post*1.18f),CityVariation(CityStone,seed+j));
                        }
                    }
                    else
                    {
                        // Fractured stump below the missing arch, not floating.
                        CityCylinder(p0,post*.52f,post*.39f,hh*.31f,6,CityMortar,seed+j);
                    }
                }
            }
        }

        void CityLanternPost(Vector3 at,int seed,float height=1.04f)
        {
            using var modelScope = BeginObject("City-Lantern-"+seed,at);
            Color metal=new Color(.14f,.105f,.066f,.20f);
            Color glass=new Color(.99f,.47f,.12f,.80f);
            Box(at+Vector3.up*.085f,new Vector3(.56f,.17f,.56f),CityTrim);
            Box(at+Vector3.up*(height*.49f),new Vector3(.32f,height*.82f,.32f),CityStone);
            Box(at+Vector3.up*(height-.06f),new Vector3(.52f,.14f,.52f),CityTrim);
            Vector3 p=at+Vector3.up*height;
            float w=.235f,hh=.41f;
            Box(p+Vector3.up*.035f,new Vector3(.49f,.07f,.49f),metal);
            Box(p+Vector3.up*(hh+.035f),new Vector3(.49f,.07f,.49f),metal);
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f;
                Vector3 n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),t=Vector3.Cross(Vector3.up,n);
                Vector3 v=p+n*(w-.018f),q=v+Vector3.up*.075f;
                Quad(q-t*(w-.04f),q+t*(w-.04f),q+t*(w-.04f)+Vector3.up*.32f,
                    q-t*(w-.04f)+Vector3.up*.32f,Tint(glass,.88f+.12f*CityHash(seed+i)),n);
                Vector3 corner=p+n*w+t*w+Vector3.up*(hh*.5f);
                Box(corner,new Vector3(.037f,hh,.037f),metal);
                Vector3 roof=p+Vector3.up*(hh+.075f)+n*.26f;
                Tri(roof-t*.26f,roof+t*.26f,p+Vector3.up*(hh+.22f),metal,Vector3.up);
            }
            Box(p+Vector3.up*(hh+.231f),new Vector3(.065f,.06f,.065f),metal);
        }

        // Two visible, mutually connected stepped western shelves: the upper
        // gallery rises above the preserved Camp/Lake hall wall. Its long
        // side is an open arcade, backed by recessed warm chambers rather
        // than a blank mass. The north ends stay clear of W waterfall inlet.
        void CityWestGallery()
        {
            Vector3 at=new Vector3(-53,5,-6);
            using var modelScope=BeginObject("City-Western-Gallery",at);
            CityDeck(at.x,at.z,24,20,at.y,410);
            CityDeck(-61,-9,17,14,-4,411);
            float front=-42.0f;
            Box(new Vector3(-50.7f,5.25f,-6),new Vector3(17f,.5f,19f),CityTrim);
            for(int i=0;i<3;i++)
            {
                float zz=-12.5f+6.5f*i;
                CityArch(new Vector3(front,5.5f,zz),Vector3.right,4.2f,7.65f,.73f,1.55f,420+i,false,false);
                // Recessed rear wall is 4.5m behind the open columns.
                Vector3 p=new Vector3(front-4.9f,5.5f,zz);
                CityWindowPanel(p,Vector3.right,3.25f,8.35f,1.85f,4.3f,442+i,true,false);
                Box(p-Vector3.right*.56f+Vector3.up*4.15f,new Vector3(.19f,8.3f,6.45f),CityDark);
                CityLanternPost(new Vector3(front+.22f,5.5f,zz+2.55f),450+i);
            }
            // Real roof terrace and broken upper cornice, perched over arches.
            Box(new Vector3(front-2.85f,14.01f,-6),new Vector3(6f,.87f,19.5f),CityTrim);
            CityWall(front-2.8f,14.43f,-6,19,1.45f,90,453);
            CityTower(new Vector3(-57.4f,5,-11),3.7f,24f,8,454,true,false);
            CityButtress(new Vector3(-47,5,3.1f),Vector3.forward,2.4f,8f,1.1f,457);
            CityWall(-67,-4,-12,7,2.1f,90,459);
        }

        // Root-overgrown gateway with explicit, shared transform for fungi.
        // Built on a small sculpted island; outline remains open to the next
        // plan. No player route or collider is created.
        void CityRootGate()
        {
            Vector3 at=new Vector3(37,-2,46);
            using var modelScope=BeginObject("City-Roots-Gateway",at);
            Vector3 n=new Vector3(-.65f,0,-.76f).normalized;
            Vector3 t=Vector3.Cross(Vector3.up,n);
            CityDeck(at.x,at.z,10,9,at.y,471);
            CityArch(at+n*.825f,n,4.2f,7.4f,.75f,1.65f,472,false,false);
            CityButtress(at+t*2.7f-n*.85f,t,1.25f,4.7f,1.0f,473);
            CityButtress(at-t*2.7f-n*.85f,-t,1.3f,5.1f,1.05f,474);
        }

        void CityGrandKeep()
        {
            // Main tower: the asymmetric shattered belfry is the landmark,
            // visible above the northern bridge from multiple rooms.
            Vector3 main=new Vector3(64,6,73);
            using var modelScope = BeginObject("City-GrandKeep",main);
            CityTower(main,6.6f,47,10,140,true,false);
            // Tapered exterior buttress masonry ties the tower to its plinth.
            for(int j=0;j<5;j++)
            {
                float a=(j+.23f)*Mathf.PI*2/5;
                Vector3 n=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var p=main+n*6.4f;
                CityButtress(p,n,2.1f,8.5f,3.1f,140+j);
            }
            CityTower(new Vector3(70,6,60),3.0f,29f,8,31,false,true);
            CityTower(new Vector3(55,6,80),2.7f,21f,8,34,false,false);
            CityTemple(54,6,59,12,8,12,8);
            // Central west landing remains clear at (45,6,66) for bridge.
            CityCourt(new Vector3(59,6,84),12,4,3,0,85);
            CityWall(69,6,83,13,4.2f,0,66);
            CityWall(74,6,70,20,5.6f,90,68);
        }

        // Southward views previously ended in mist below the room parapets.
        // Instead of another copy of the north-east citadel, this is a roofless
        // processional basilica, with a square campanile, damaged apsidal tower
        // and a tall perforated nave wall through which the cavern is visible.
        void CitySouthernBasilica()
        {
            Vector3 at=new Vector3(3,-6,-68);
            using var modelScope = BeginObject("City-Southern-Basilica",at);
            CityDeck(at.x,at.z,32,25,at.y,173);
            Box(at+Vector3.up*.35f,new Vector3(20,.7f,17),CityTrim);
            float front=7.8f;
            // Broad north-facing nave wall: three deep open archways with
            // massive piers, a true gallery and a broken central pediment.
            for(int j=0;j<=3;j++)
            {
                var pier=at+new Vector3(-9+j*6,.7f,front-.65f);
                Box(pier+Vector3.up*.4f,new Vector3(2.4f,.8f,2.4f),CityTrim);
                Box(pier+Vector3.up*6.2f,new Vector3(1.7f,12.4f,1.8f),CityVariation(CityStone,211+j));
                Box(pier+Vector3.up*11.7f,new Vector3(2.2f,.65f,2.25f),CityTrim);
                CityButtress(pier+Vector3.forward*.85f,Vector3.forward,1.4f,8.0f,1.7f,194+j);
            }
            for(int j=0;j<3;j++)
            {
                var p=at+new Vector3(-6+j*6,.72f,front);
                CityArch(p,Vector3.forward,4.35f,12.1f,.84f,1.45f,185+j,false,false);
                // Stone spandrel behind each gallery ledge; the tall arch
                // opening remains unobstructed. Only central top rail survives.
                if(j!=2)
                    Box(p+new Vector3(0,13.2f,-.65f),new Vector3(6.03f,1.1f,1.6f),CityTrim);
            }
            // Secular bell loggia: no solid wall filling this upper silhouette.
            for(int j=0;j<4;j++)
            {
                var p=at+new Vector3(-8.1f+3.4f*j,14.4f,front-.72f);
                CityPost(p,.74f,4.8f,181+j);
                if(j<3)
                    CityArch(p+new Vector3(1.7f,0,.22f),Vector3.forward,2.5f,4.65f,.24f,.78f,181+j,false,false);
            }
            Box(at+new Vector3(-3.0f,14.1f,front-.73f),new Vector3(12.1f,.60f,1.9f),CityTrim);
            Box(at+new Vector3(-3.0f,19.5f,front-.73f),new Vector3(11.9f,.65f,1.8f),CityTrim);
            // Triangular gable with an actual absent eastern fragment. The remaining stone mass rests continuously on the ledge.
            var g=at+new Vector3(-3,19.8f,front);
            Tri(g+Vector3.left*5.9f,g+Vector3.up*5.1f,g+new Vector3(1.8f,2.0f,0),CityStone,Vector3.forward);
            // Lower surviving gable fills the wedge beneath the broken roof.
            // Front/rear panels reach the upper edge of the attached cornice;
            // this is a closed volumetric wall, not a floating roof fragment.
            Tri(g+Vector3.left*5.9f,g+new Vector3(1.8f,0,0),g+new Vector3(1.8f,2.0f,0),CityStone,Vector3.forward);
            Tri(g+Vector3.left*5.9f+Vector3.back*1.6f,g+new Vector3(1.8f,0,-1.6f),g+new Vector3(1.8f,2.0f,-1.6f),CityMortar,Vector3.back);
            Quad(g+new Vector3(1.8f,0,0),g+new Vector3(1.8f,2.0f,0),g+new Vector3(1.8f,2.0f,-1.6f),g+new Vector3(1.8f,0,-1.6f),CityTrim,Vector3.right);
            Tri(g+Vector3.left*5.9f+Vector3.back*1.6f,g+Vector3.up*5.1f+Vector3.back*1.6f,g+new Vector3(1.8f,2.0f,-1.6f),CityMortar,Vector3.back);
            Quad(g+Vector3.left*5.9f,g+Vector3.up*5.1f,g+Vector3.up*5.1f+Vector3.back*1.6f,g+Vector3.left*5.9f+Vector3.back*1.6f,CityTrim,Vector3.up);
            Quad(g+Vector3.up*5.1f,g+new Vector3(1.8f,2.0f,0),g+new Vector3(1.8f,2.0f,-1.6f),g+Vector3.up*5.1f+Vector3.back*1.6f,CityTrim,Vector3.up);
            // Lower remnants of longitudinal walls ground the structure and
            // show the empty nave beyond the north gallery.
            CityWall(at.x-9,at.y+.7f,at.z-1,15,7,90,177);
            CityWall(at.x+9,at.y+.7f,at.z-1,15,5,90,181);
            CityWall(at.x,at.y+.7f,at.z-8,17,8,0,191);
            // Two deliberately unlike towers. Broad square stone shaft is
            // a distinct silhouette from the cylindrical northern main keep.
            Vector3 square=at+new Vector3(-11,0,-6);
            Box(square+Vector3.up*9.5f,new Vector3(5.8f,19,5.8f),CityStone);
            for(int k=0;k<3;k++)
            {
                Box(square+Vector3.up*(1.0f+k*6),new Vector3(6.1f,.48f,6.1f),CityTrim);
                foreach(Vector3 face in new[]{Vector3.forward,Vector3.right,Vector3.left,Vector3.back})
                    CityArch(square+face*2.92f+Vector3.up*(2.5f+k*5.4f),face,1.55f,3.8f,.23f,.10f,204+k,true,true);
            }
            Box(square+Vector3.up*19.25f,new Vector3(6.35f,.72f,6.35f),CityTrim);
            for(int j=0;j<4;j++)
            {
                float a=j*Mathf.PI*.5f+Mathf.PI*.25f;
                Vector3 p=square+new Vector3(Mathf.Cos(a)*3.45f,19.62f,Mathf.Sin(a)*3.45f);
                CityPost(p,.83f,6.7f,210+j);
                if(j==1)continue; // one broken upper arch
                float b=a+Mathf.PI*.5f;
                Vector3 q=square+new Vector3(Mathf.Cos(b)*3.45f,19.62f,Mathf.Sin(b)*3.45f);
                Vector3 n=(p+q)*.5f-square;n.y=0;n.Normalize();
                CityArch((p+q)*.5f+n*.04f,n,4.0f,6.60f,.43f,.85f,210+j,false,false);
            }
            // Broken crown without a suspended roof.
            CityWall(square.x,square.y+26.2f,square.z+2.42f,5.4f,2.1f,0,213);
            CityTower(at+new Vector3(11,0,-5),2.85f,23f,8,192,true,false);
        }

        // Separate south-west procession gateway seen from the camp.
        // Open arches are not a solid screen; the low broken stair-side wall
        // and tapering terrace keep the larger city visible behind it.
        void CitySouthwestGate()
        {
            Vector3 at=new Vector3(-46,-5,-59);
            using var modelScope = BeginObject("City-Southwest-Gateway",at);
            CityDeck(at.x,at.z,19,18,at.y,241);
            Vector3 n=new Vector3(.66f,0,.75f).normalized;
            Vector3 t=Vector3.Cross(Vector3.up,n);
            for(int k=0;k<3;k++)
            {
                Vector3 p=at+t*((k-1)*6.1f);
                CityPost(p,1.45f,12.7f,238+k);
                CityButtress(p+n*.62f,n,1.1f,8.8f,1.5f,249+k);
            }
            CityArch(at-t*3.05f+n*.75f,n,4.7f,12.6f,.68f,1.55f,244,false,false);
            CityArch(at+t*3.05f+n*.75f,n,4.7f,12.6f,.68f,1.55f,245,false,false);
            var ridge=at+Vector3.up*13.4f;
            Quad(ridge-t*6.5f+n*.8f,ridge+t*6.5f+n*.8f,ridge+t*6.5f+n*.8f+Vector3.up*.7f,ridge-t*6.5f+n*.8f+Vector3.up*.7f,CityTrim,n);
            Box(ridge+Vector3.up*.5f,new Vector3(1.1f,1.0f,1.1f),CityTrim);
            CityTower(at-t*5.0f-n*4.8f,2.2f,16.0f,6,250,true,false);
            CityWall(at.x-5,at.y,at.z-6,9,3.1f,0,251);
        }

        void CityButtress(Vector3 at,Vector3 normal,float width,float height,float protrusion,int seed)
        {
            Vector3 side=Vector3.Cross(Vector3.up,normal).normalized;
            Vector3 P(float x,float y,float d)=>at+side*x+Vector3.up*y+normal*d;
            float w=width*.5f;
            Vector3 a=P(-w,0,0),b=P(w,0,0),c=P(w,0,protrusion),d=P(-w,0,protrusion);
            Vector3 e=P(-w,height,0),f=P(w,height,0),g=P(w,height*.58f,protrusion*.28f),h=P(-w,height*.58f,protrusion*.28f);
            Color colour=CityVariation(CityStone,seed);
            Quad(a,e,h,d,colour,-side);
            Quad(b,c,g,f,colour,side);
            Quad(d,h,g,c,CityTrim,normal);
            Quad(h,e,f,g,Tint(colour,1.1f),Vector3.up);
        }

        void CityTemple(float x,float top,float z,float width,float depth,float height,int seed)
        {
            using var modelScope = BeginObject("City-Temple-"+seed,new Vector3(x,top,z));
            Vector3 at=new Vector3(x,top,z);
            int bays=width>14?5:3;
            float span=width/bays;
            float spring=height*.38f;
            // Roof and rear structure are physically supported by a raised
            // foundation, columns and buttresses. Broken front-open arcades.
            Box(at+Vector3.up*.28f,new Vector3(width+.65f,.56f,depth+.60f),CityTrim);
            Box(at+new Vector3(0,height*.35f,depth*.34f),new Vector3(width*.90f,height*.70f,depth*.29f),CityMortar);
            float front=-depth*.5f;
            for(int j=0;j<=bays;j++)
            {
                Vector3 p=at+new Vector3(-width*.5f+span*j,.56f,front);
                CityPost(p,span*.28f,spring,seed+j);
                if(j<bays)
                {
                    Vector3 centre=p+Vector3.right*span*.5f;
                    CityArch(centre,Vector3.back,span*.69f,height*.55f,span*.11f,.65f,seed+j+5,false,false);
                    // Wall above each opening, with an asymmetrically missing bay.
                    if((seed+j)%5!=1)
                    {
                        var b=centre+Vector3.up*(height*.62f) + Vector3.forward*.14f;
                        Box(b,new Vector3(span+.02f,height*.14f,.52f),CityVariation(CityStone,seed+j));
                    }
                }
            }
            // Triangle gables and actual sloped roofing. NW temple deliberately
            // has roof sectors missing and leaves grounded ruined wall edges.
            float y=height*.68f;
            float ridge=height*.88f;
            int segments=6;
            for(int j=0;j<segments;j++)
            {
                if((j+seed)%5==0|| (seed==1&&j==2)) continue;
                float a=-width*.5f+width*j/segments,b=-width*.5f+width*(j+1)/segments;
                Vector3 A=at+new Vector3(a,y,-depth*.51f),B=at+new Vector3(b,y,-depth*.51f);
                Vector3 C=at+new Vector3(b,ridge,0),D=at+new Vector3(a,ridge,0);
                Quad(A,B,C,D,CityRoof,Vector3.up);
                Quad(D,C,at+new Vector3(b,y,depth*.51f),at+new Vector3(a,y,depth*.51f),Tint(CityRoof,.84f),Vector3.up);
            }
            foreach(float sign in new[]{-1f,1f})
            {
                Vector3 p=at+Vector3.right*sign*width*.5f;
                Tri(p+new Vector3(0,y,-depth*.5f),p+new Vector3(0,y,depth*.5f),p+Vector3.up*ridge,CityStone,Vector3.right*sign);
                CityButtress(p+Vector3.up*.55f,Vector3.right*sign,1.6f,spring+1.6f,1.1f,seed);
                // Side wall lower foundation and two tapered slabs.
                Box(p+new Vector3(0,spring*.44f,depth*.27f),new Vector3(.65f,spring*.88f,depth*.39f),CityVariation(CityStone,seed+(int)sign));
            }
        }

        // Open gallery with real column spacing and deep pointed arch
        // cut-outs. Visually broken parapet sections at the ends.
        void CityCourt(Vector3 at,float width,float depth,int bays,float yaw,int seed)
        {
            using var modelScope = BeginObject("City-Court-"+seed,at);
            Vector3 forward=CityDir(yaw);
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            float span=width/bays,h=4.8f+(seed%4)*.43f;
            for(int row=0;row<2;row++)
            {
                for(int j=0;j<=bays;j++)
                {
                    var p=at+right*(-width*.5f+span*j)+forward*(depth*(row-.5f));
                    if((seed+j+row)%9==0&&j!=0&&j!=bays)continue;
                    CityPost(p,Mathf.Min(.95f,span*.35f),h,seed+j+row*18);
                }
                for(int j=0;j<bays;j++)
                {
                    if((seed+j+row)%7==0 ||
                        ((seed+j+row)%9==0&&j!=0&&j!=bays) ||
                        ((seed+j+1+row)%9==0&&j+1!=0&&j+1!=bays))continue;
                    var p=at+right*(-width*.5f+span*(j+.5f))+forward*(depth*(row-.5f));
                    CityArch(p,row==0?-forward:forward,span*.68f,h-.12f,.25f,.44f,seed+j+10*row,false,false);
                    var a=p+right*(-span*.46f)+Vector3.up*h;
                    var b=p+right*(span*.46f)+Vector3.up*h;
                    Quad(a,b,b+Vector3.up*.52f,a+Vector3.up*.52f,CityTrim,row==0?-forward:forward);
                }
            }
        }

        void CityWall(float x,float y,float z,float width,float height,float yaw,int seed)
        {
            using var modelScope = BeginObject("City-Wall-"+seed,new Vector3(x,y,z));
            Vector3 forward=CityDir(yaw),right=Vector3.Cross(Vector3.up,forward);
            Vector3 at=new Vector3(x,y,z);
            int bays=Mathf.Max(3,Mathf.RoundToInt(width/3.2f));float span=width/bays;
            Vector3 P(float s,float h,float d)=>at+right*s+Vector3.up*h+forward*d;
            for(int i=0;i<bays;i++)
            {
                float x0=-width*.5f+span*i,x1=x0+span;
                float h=height*(.73f+.22f*CityHash(seed+i));
                if((i+seed)%8==0)h*=.44f;
                Color c=CityVariation(CityStone,seed+i);
                Quad(P(x0,0,-.48f),P(x1,0,-.48f),P(x1,h,-.48f),P(x0,h,-.48f),c,-forward);
                Quad(P(x0,0,.48f),P(x1,0,.48f),P(x1,h,.48f),P(x0,h,.48f),Tint(c,.80f),forward);
                Quad(P(x0,h,-.48f),P(x1,h,-.48f),P(x1,h,.48f),P(x0,h,.48f),CityTrim,Vector3.up);
                Quad(P(x0,0,-.48f),P(x0,0,.48f),P(x0,h,.48f),P(x0,h,-.48f),c,-right);
                Quad(P(x1,0,-.48f),P(x1,0,.48f),P(x1,h,.48f),P(x1,h,-.48f),c,right);
                if((seed+i)%3!=0)
                {
                    Vector3 v=P((x0+x1)*.5f,h+.33f,0);
                    Box(v,new Vector3(.8f,.66f,.8f),CityStone);
                }
            }
        }

        void CityHouse(Vector3 at,float width,float depth,float height,int seed,bool ruined,bool distant=false)
        {
            using var modelScope = BeginObject("City-House-"+seed,at);
            // Medieval narrow dwelling: projecting plinth, distinct roof,
            // actual gabled ends, recessed windows and occasional chimney.
            float body=height*.72f;
            Box(at+Vector3.up*.27f,new Vector3(width+1,.54f,depth+1),CityTrim);
            Box(at+Vector3.up*(body*.5f+.54f),new Vector3(width,body,depth),CityVariation(CityStone,seed));
            Vector3 wall=at+new Vector3(0,body+.54f,0);
            float cap=height-body;
            for(int j=0;j<2;j++)
            {
                float sign=j==0?-1:1;
                Tri(wall+new Vector3(-width*.5f,0,sign*depth*.5f),wall+new Vector3(width*.5f,0,sign*depth*.5f),wall+new Vector3(0,cap,sign*depth*.5f),CityStone,Vector3.forward*sign);
                Vector3 roofLeft=wall+new Vector3(sign*(width*.5f+.15f),-.08f,-depth*.54f);
                Vector3 roofRight=wall+new Vector3(sign*(width*.5f+.15f),-.08f,depth*.54f);
                Vector3 ridgeA=wall+new Vector3(0,cap,-depth*.54f);
                Vector3 ridgeB=wall+new Vector3(0,cap,depth*.54f);
                if(!ruined||j==0)Quad(roofLeft,roofRight,ridgeB,ridgeA,CityVariation(CityRoof,seed+j),Vector3.up);
                else
                {
                    Quad(roofLeft,Vector3.Lerp(roofLeft,roofRight,.43f),Vector3.Lerp(ridgeA,ridgeB,.57f),ridgeA,CityRoof,Vector3.up);
                }
            }
            // Front and side arches are individually set back as small dark
            // pockets; their warm liveness is deliberately sparse.
            for(int j=0;j<(distant?1:2);j++)
            {
                float dx=(j==0?-.24f:.24f)*width;
                CityArch(at+new Vector3(dx,.7f,-depth*.5f-.025f),Vector3.back,Mathf.Min(.90f,width*.22f),Mathf.Min(2.5f,height*.29f),.12f,.10f,seed+j,true,(seed+j)%5==0);
                if(!distant) CityArch(at+new Vector3(dx,body*.58f,-depth*.5f-.026f),Vector3.back,Mathf.Min(.78f,width*.20f),Mathf.Min(1.60f,height*.23f),.11f,.10f,seed+j+9,true,(seed+j)%7==0);
            }
            var side=at+new Vector3(width*.5f+.028f,body*.38f,0);
            if(!distant) CityArch(side,Vector3.right,.85f,Mathf.Min(2.1f,height*.26f),.11f,.075f,seed+97,true,seed%8==0);
            if(!ruined)
                Box(wall+new Vector3(-width*.27f,cap*.74f,depth*.24f),new Vector3(.74f,cap*1.2f,.74f),CityMortar);
        }

        void CityDistrict(Vector3 at,float width,float depth,int seed,int variant)
        {
            using var modelScope = BeginObject("City-District-"+seed,at);
            if(Protected(at,Mathf.Max(width,depth)*.5f+3)) return;
            CityDeck(at.x,at.z,width,depth,at.y,seed);
            float w=width*.21f,d=depth*.28f,towerR=Mathf.Clamp(width*.105f,1.9f,3.8f);
            bool distant=variant>=4;
            CityTower(at+new Vector3(width*.28f,0,depth*.23f),towerR,16+(variant%4)*4.3f,
                variant%3==0?10:8,seed+3,variant%3==1,variant%3==0,distant);
            // Distinct silhouettes: civic palaces, staggered narrow townhouses
            // and shattered upper galleries, not a row of identical boxes.
            if(variant%3==0)
            {
                if(distant) CityHorizonHall(at+new Vector3(-width*.15f,0,-depth*.12f),width*.43f,depth*.51f,12+variant*.8f,seed);
                else CityTemple(at.x-width*.15f,at.y,at.z-depth*.12f,width*.43f,depth*.51f,12+variant*.8f,seed);
                CityTower(at+new Vector3(-width*.31f,0,depth*.22f),towerR*.7f,10+variant*1.3f,6,seed+81,true,false,distant);
            }
            else if(variant%3==1)
            {
                CityHouse(at+new Vector3(-width*.25f,0,-depth*.24f),w*1.16f,d,10+(variant%3)*2.0f,seed+11,true,distant);
                if(!distant) CityCourt(at+new Vector3(-width*.20f,0,depth*.15f),width*.43f,d*.68f,3,90,seed+29);
                CityHouse(at+new Vector3(-width*.02f,0,-depth*.28f),w,d*.84f,7+(variant%4)*1.6f,seed+12,false,distant);
            }
            else
            {
                float plinth=4.2f;
                Box(at+new Vector3(-width*.17f,plinth*.5f,0),new Vector3(width*.43f,plinth,depth*.64f),CityStone);
                if(distant) CityHorizonHall(at+new Vector3(-width*.17f,plinth,0),width*.39f,depth*.49f,13+variant*.7f,seed);
                else CityTemple(at.x-width*.17f,at.y+plinth,at.z,width*.39f,depth*.49f,13+variant*.7f,seed);
                CityWall(at.x-width*.13f,at.y+plinth,at.z+depth*.30f,width*.38f,3.2f,0,seed+32);
            }
            CityHouse(at+new Vector3(width*.12f,0,-depth*.22f),w*.82f,d*.77f,8+variant%4,seed+21,variant%2==0,distant);
            if(!distant)
                CityHouse(at+new Vector3(-width*.28f,0,depth*.28f),w,d*.84f,8+(variant%3)*1.9f,seed+22,variant%3==2);
            CityWall(at.x,at.y,at.z+depth*.45f,width*.70f,2.3f+variant%3,0,seed+32);
        }

        void CityHorizonHall(Vector3 at,float width,float depth,float height,int seed)
        {
            using var modelScope = BeginObject("City-HorizonHall-"+seed,at);
            // Stepped silhouette with one recessed monumental vault on the
            // lake-facing side. Distant geometry does not spend triangles on
            // tiny columns or roof shingles behind the skyline.
            float lower=height*.64f;
            Box(at+Vector3.up*(lower*.5f),new Vector3(width,lower,depth),CityVariation(CityStone,seed,.3f));
            Box(at+Vector3.up*(lower-.25f),new Vector3(width*1.07f,.5f,depth*1.05f),CityTrim);
            Box(at+Vector3.up*((lower+height)*.5f),new Vector3(width*.70f,height-lower,depth*.65f),CityMortar);
            float sign=at.z>0?-1f:1f;
            Vector3 n=Vector3.forward*sign;
            CityArch(at+n*(depth*.5f+.026f)+Vector3.up*.3f,n,width*.31f,lower*.84f,.48f,.05f,seed,true,true);
            CityWall(at.x,at.y+lower,at.z+n.z*depth*.45f,width*.87f,1.9f,0,seed+17);
        }

        void CityHorizon(Vector3 at,float width,float depth,int seed)
        {
            at.y=Mathf.Max(SurfaceY(at.x,at.z)+2.0f,LakeY+2f);
            using var modelScope = BeginObject("City-Horizon-"+seed,at);
            CityDeck(at.x,at.z,width,depth,at.y,seed);
            // Architectural mass rises from the shelf and disappears into mist.
            // Use low-sided distant profiles and no micro-detailed openings.
            CityTower(at+new Vector3(-width*.28f,0,depth*.14f),4.8f,35+seed%9,8,seed,true,false,true);
            CityTower(at+new Vector3(width*.27f,0,-depth*.22f),3.9f,44+seed%7,8,seed+7,false,true,true);
            CityHorizonHall(at+Vector3.forward,width*.40f,depth*.58f,18+seed%6,seed);
            CityWall(at.x,at.y,at.z+depth*.40f,width*.75f,9f,0,seed+8);
        }

        void CityLowRuin(Vector3 at,float width,float depth,int seed)
        {
            using var modelScope = BeginObject("City-LowRuin-"+seed,at);
            // Half-sunken masonry and a submerged lower foundation. No plane
            // or object stands above water unsupported.
            CityDeck(at.x,at.z,width,depth,at.y,seed);
            CityCourt(at+new Vector3(0,0,-depth*.09f),width*.70f,depth*.38f,4,0,seed+1);
            CityWall(at.x,at.y,at.z+depth*.36f,width*.82f,4.4f,0,seed+4);
            CityCylinder(at+new Vector3(width*.33f,0,depth*.12f),1.35f,1.10f,4.2f,7,CityMortar,seed+12);
            CityCylinder(at+new Vector3(-width*.34f,0,-depth*.27f),1.6f,1.33f,3.5f,7,CityMortar,seed+19);
        }
    }
}