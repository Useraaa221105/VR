using UnityEngine;

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        // The F1 exterior lake and its tributaries are visual meshes only.
        // No physics, additional GameObjects, or room water systems.
        void BuildWater()
        {
            Color deep = new Color(.075f,.257f,.294f,.65f);
            Color emerald = new Color(.097f,.396f,.385f,.65f);
            Color shore = new Color(.21f,.54f,.49f,.65f);
            Color stream = new Color(.19f,.49f,.49f,.65f);
            Color falls = new Color(.36f,.72f,.73f,.70f);
            Color foam = new Color(.64f,.83f,.77f,.80f);
            Color rock = new Color(.27f,.34f,.33f,.10f);
            Color wetStone = new Color(.19f,.29f,.30f,.10f);
            Color moss = new Color(.25f,.40f,.25f,.10f);
            Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

            // The broad sheet extends UNDER the rising continuous basin rim.
            // Depth-dependent hue stays emerald in shallow areas; deep water
            // has cooler, darker pigments and shader-driven reflection streaks.
            const int angles=128, rings=26;
            Vector3[,] lakeGrid=new Vector3[rings+1,angles];
            for(int j=0;j<=rings;j++)
            for(int i=0;i<angles;i++)
            {
                float a=i*Mathf.PI*2f/angles;
                float r=j/(float)rings;
                float radius=277f+6f*Mathf.Sin(3*a+.4f)+4f*Mathf.Cos(7*a-1.6f);
                float y=LakeY+.014f*Mathf.Sin(a*11f+j*1.6f)*Mathf.Sin(r*Mathf.PI);
                lakeGrid[j,i]=new Vector3(Mathf.Cos(a)*radius*r,y,Mathf.Sin(a)*radius*r);
            }
                Vector2[] islands={new Vector2(31,60),new Vector2(83,-29),new Vector2(-34,-43),new Vector2(-57,27),
                    new Vector2(18,90),new Vector2(-77,-15),new Vector2(117,33),new Vector2(-118,-67),new Vector2(66,108)};
            const int sectors=8;
            for(int sector=0;sector<sectors;sector++)
            {
                float sectorAngle=(sector+.5f)*Mathf.PI*2f/sectors;
                using(BeginObject("Lake_Sector_"+(sector+1).ToString("00"),P(Mathf.Cos(sectorAngle)*118f,LakeY,Mathf.Sin(sectorAngle)*118f)))
                {
            for(int j=0;j<rings;j++)
            for(int i=sector*angles/sectors;i<(sector+1)*angles/sectors;i++)
            {
                int k=(i+1)%angles;
                Vector3 a=lakeGrid[j,i],b=lakeGrid[j+1,i],c=lakeGrid[j+1,k],d=lakeGrid[j,k];
                Vector3 centre=(a+b+c+d)*.25f;
                float chance=.5f+.18f*Mathf.Sin(centre.x*.047f+centre.z*.062f)+.12f*Mathf.Sin(centre.x*.13f-centre.z*.11f);
                float depth=LakeY-SurfaceY(centre.x,centre.z);
                float shallows=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,20f,depth));
                                float bank=0f;

                for(int v=0;v<islands.Length;v++)
                {
                    float d2=(new Vector2(centre.x,centre.z)-islands[v]).sqrMagnitude;
                    bank=Mathf.Max(bank,Mathf.Exp(-d2/190f)*.65f);
                }
                // Narrow aqueduct shadow and deep water under massive foundations.
                float underBridge=Mathf.SmoothStep(0f,1f,1f-Mathf.Abs(centre.z-10f)/9f)*
                    Mathf.SmoothStep(0f,1f,1f-Mathf.Abs(centre.x-77f)/29f);
                Color col=Color.Lerp(Color.Lerp(deep,emerald,chance),shore,Mathf.Max(shallows*.80f,bank));
                col=Color.Lerp(col,deep,underBridge*.8f);
                col.a=.65f;
                if(j==0) Tri(a,b,c,col,Vector3.up);
                else Quad(a,b,c,d,col,Vector3.up);
            }

                }
            }

            // Dark, half-drowned natural islands with submerged roots in the true
            // bed. Small weathered ruined feet are optional; no decorative collider.
            void Islet(float x,float z,float w,float d,float height,int id)
            {
                float top=LakeY+height;
                float bottom=SurfaceY(x,z)-4f;
                float h=top-bottom;
                                if(h<1f)return;
                using(BeginObject("Lake_Islet_"+id,P(x,bottom,z)))
                {
                Rock(P(x,bottom+h*.5f,z),P(w,h,d),rock,id);
                Rock(P(x-w*.25f,bottom+h*.39f,z+d*.19f),P(w*.67f,h*.78f,d*.77f),wetStone,id+31);
                Rock(P(x+w*.29f,LakeY-.50f,z-d*.22f),P(w*.50f,3.8f,d*.54f),wetStone,id+63);
                Rock(P(x-w*.12f,top-.5f,z+d*.1f),P(w*.62f,1.3f,d*.67f),moss,id+87);
                // Sparse broken shoreline glints on the actual lake surface.
                // The inner patches are naturally hidden by the submerged rock,
                // others sit near the uneven boundary, not a luminous full ring.
                for(int j=0;j<20;j++)
                {
                    float a=j*2.399963f+id;
                    float r=.30f+.18f*(.5f+.5f*Mathf.Sin(j*1.73f+id));
                    Vector3 c=P(x+Mathf.Cos(a)*w*r,LakeY+.07f,z+Mathf.Sin(a)*d*r);
                    Vector3 tangent=P(-Mathf.Sin(a),0,Mathf.Cos(a))*(.16f+.34f*(.5f+.5f*Mathf.Sin(j*1.7f)));
                    Vector3 outward=P(Mathf.Cos(a),0,Mathf.Sin(a))*.08f;
                    Color gleam=Tint(foam,.44f+.19f*Mathf.Sin(j*2.8f+id));
                    Quad(c-tangent,c+outward,c+tangent,c-outward,gleam,Vector3.up);
                }
                if(id%2==0)
                {
                    Box(P(x+w*.1f,top+.25f,z-d*.1f),P(2.7f,1.4f,2.1f),new Color(.31f,.37f,.34f,.2f));
                    Box(P(x+w*.1f,top+1.1f,z-d*.1f),P(1.7f,1.4f,1.6f),new Color(.32f,.38f,.34f,.2f));
                }
            }
                }
            Islet( 31f, 60f, 15f, 17f, 1.6f,18);
            Islet( 83f,-29f, 20f, 17f, 3.2f,23);
            Islet(-34f,-43f, 15f, 20f, 2.4f,26);
            Islet(-57f, 27f, 16f, 14f, 1.8f,33);
            Islet( 18f, 90f, 18f, 12f, 2.6f,42);
            Islet(-77f,-15f, 18f, 19f, 3.4f,47);
            Islet(117f, 33f, 30f, 22f, 3.8f,50);
            Islet(-118f,-67f, 26f, 24f, 4.1f,54);
            Islet( 66f,108f, 25f, 29f, 2.7f,57);

            // Broken elongated foam bands sit on the receiving water, never across
            // the suspended waterfall face. Orient ellipse with flow direction.
            // Tapered shapes and intermittent hues avoid thick painted white rings.
            void Impact(Vector3 p,Vector3 heading,float width,float stretch,int seed,int ringsCount)
            {
                heading.y=0f;heading.Normalize();
                Vector3 right=Vector3.Cross(Vector3.up,heading);
                Vector3 centre=p+Vector3.up*.067f;
                const int wedges=36;
                for(int ring=0;ring<ringsCount;ring++)
                {
                    float r=width*(.32f+ring*.34f);
                    for(int i=0;i<wedges;i++)
                    {
                        if((i+seed+ring*3)%8==0||(i*3+seed)%13==0)continue;
                        float a=i*Mathf.PI*2f/wedges, b=(i+1)*Mathf.PI*2f/wedges;
                        float band=.07f+width*.015f+.10f*(.5f+.5f*Mathf.Sin(i*2.6f+seed));
                        Vector3 Point(float t,float radius)=>centre+right*(Mathf.Cos(t)*radius)+heading*(Mathf.Sin(t)*radius*stretch);
                        Color col=Tint(foam,.74f+.18f*Mathf.Sin(i*.89f+ring*2f+seed));col.a=.80f;
                        Quad(Point(a,r),Point(b,r),Point(b,r+band),Point(a,r+band),col,Vector3.up);
                    }
                }
                // Little advected patches have an irregular pointed outline.
                for(int i=0;i<22;i++)
                {
                    float a=i*2.39996f+seed;
                    float r=width*(.18f+((i*37)%11)*.064f);
                    Vector3 at=centre+right*(Mathf.Cos(a)*r)+heading*(Mathf.Sin(a)*r*stretch);
                    Vector3 side=right*(.12f+width*.055f);
                    Vector3 along=heading*(.13f+width*.13f*(.5f+.5f*Mathf.Sin(i)));
                    Color c=Tint(foam,.74f+.23f*Mathf.Sin(i*2.3f+seed));c.a=.80f;
                    Quad(at-side,at+along*.7f,at+side*.65f,at-along,c,Vector3.up);
                }
            }

            // One watertight wedge body per continuous cascade, generated from
            // exactly the same profile nodes as the sheet. It extends vertically
            // to below the basin bed: no hanging thin cliffs or disconnected lips.
            // Wet rock behind the stream is set back from the moving water.
            void ChannelBed(Vector3[] nodes,float[] widths,Vector3 heading,int seed)
            {
                Vector3 right=Vector3.Cross(Vector3.up,heading);
                int n=nodes.Length;
                const int across=8;
                var top=new Vector3[n,across+1];
                var bottoms=new Vector3[n,2];
                var ribs=new Vector3[n,2];
                float totalBed=10000f;
                for(int i=0;i<n;i++)totalBed=Mathf.Min(totalBed,SurfaceY(nodes[i].x,nodes[i].z)-4f);
                for(int i=0;i<n;i++)
                {
                    float span=widths[i]*1.43f+1.08f;
                    for(int k=0;k<=across;k++)
                    {
                        float q=k/(float)across*2f-1f;
                        float edge=1f+.055f*Mathf.Sin(i*.29f+k*.62f+seed)+.12f*Mathf.Pow(Mathf.Abs(q),3f)*Mathf.Sin(i*.37f+k*1.1f+seed);
                        // Central wet channel recessed; shoulders rise and taper.
                        float rise=Mathf.Pow(Mathf.Abs(q),3.0f)*(.45f+widths[i]*.16f);
                        top[i,k]=nodes[i]-heading*(.46f+.58f*Mathf.Pow(Mathf.Abs(q),3f)*Mathf.Sin(i*.21f+k+seed))+right*(q*span*edge)+Vector3.up*(-.40f+rise);
                    }
                    for(int k=0;k<2;k++)
                    {
                        bottoms[i,k]=top[i,k==0?0:across]+right*((k==0?-1f:1f)*2.6f)-heading*2.1f;
                        bottoms[i,k].y=totalBed;
                        // Broad irregular intermediate stratum breaks the
                        // cliff's long planar extrusion into natural shoulders.
                        float sign=k==0?-1f:1f;
                        ribs[i,k]=Vector3.Lerp(top[i,k==0?0:across],bottoms[i,k],.48f);
                        ribs[i,k]+=right*(sign*(1.9f+.8f*Mathf.Sin(i*.18f+seed+k*1.9f)))-
                            heading*(1.6f+.70f*Mathf.Sin(i*.24f+seed+k));
                    }
                }
                for(int i=0;i<n-1;i++)
                {
                    for(int k=0;k<across;k++)
                    {
                        Color c=Tint(Mathf.Abs(k-across*.5f)<2.5f?wetStone:rock,.88f+.10f*Mathf.Sin(i*.5f+k*.9f+seed));
                        Quad(top[i,k],top[i+1,k],top[i+1,k+1],top[i,k+1],c,Vector3.up+heading*.5f);
                    }
                    Quad(top[i,0],ribs[i,0],ribs[i+1,0],top[i+1,0],Tint(rock,.92f),-right);
                    Quad(ribs[i,0],bottoms[i,0],bottoms[i+1,0],ribs[i+1,0],Tint(rock,.80f),-right);
                    Quad(top[i,across],top[i+1,across],ribs[i+1,1],ribs[i,1],Tint(rock,.96f),right);
                    Quad(ribs[i,1],ribs[i+1,1],bottoms[i+1,1],bottoms[i,1],Tint(rock,.84f),right);
                    Quad(bottoms[i,0],bottoms[i,1],bottoms[i+1,1],bottoms[i+1,0],rock,Vector3.down);
                }
                for(int end=0;end<n;end+=n-1)
                {
                    Tri(top[end,0],ribs[end,0],bottoms[end,0],rock,end==0?-heading:heading);
                    Tri(top[end,across],bottoms[end,1],ribs[end,1],rock,end==0?-heading:heading);
                    for(int k=0;k<across;k++)
                    {
                        Vector3 a=Vector3.Lerp(bottoms[end,0],bottoms[end,1],k/(float)across);
                        Vector3 b=Vector3.Lerp(bottoms[end,0],bottoms[end,1],(k+1)/(float)across);
                        Quad(top[end,k],top[end,k+1],b,a,rock,end==0?-heading:heading);
                    }
                }
                // Two broader rocky buttresses support the back and source cleft.
                // Their forward points end upstream of the first curtain.
                Vector3 src=nodes[0];
                float high=src.y+widths[0]*.85f;
                float h=high-totalBed;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 mass=src-heading*(4f+widths[0]*.7f)+right*(sign*(widths[0]+2f));
                    mass.y=totalBed+h*.5f;
                    Rock(mass,P(7f+widths[0]*2.2f,h,7f+widths[0]*2.2f),Tint(rock,sign<0?.90f:1.04f),seed+sign+41);
                }
            }

            // Continuous, corrugated curved sheet. Densify long segments so the
            // falling face is neither a two-triangle strip nor a series of
            // separately lit strips. Width changes and ripples are deterministic.
            void Sheet(Vector3[] nodes,float[] widths,Vector3 heading,int seed,Color tone,bool bed)
            {
                heading.y=0f;
                heading.Normalize();
                Vector3 right=Vector3.Cross(Vector3.up,heading);
                var points=new System.Collections.Generic.List<Vector3>();
                var span=new System.Collections.Generic.List<float>();
                for(int i=0;i<nodes.Length-1;i++)
                {
                    int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(nodes[i],nodes[i+1])/1.10f));
                    for(int j=0;j<steps;j++)
                    {
                        float t=j/(float)steps;
                        points.Add(Vector3.Lerp(nodes[i],nodes[i+1],t));
                        span.Add(Mathf.Lerp(widths[i],widths[i+1],t));
                    }
                }
                points.Add(nodes[nodes.Length-1]);span.Add(widths[widths.Length-1]);
                if(bed)ChannelBed(points.ToArray(),span.ToArray(),heading,seed);
                const int cols=12;
                Vector3[,] v=new Vector3[points.Count,cols+1];
                for(int i=0;i<points.Count;i++)
                {
                    Vector3 tangent=points[Mathf.Min(points.Count-1,i+1)]-points[Mathf.Max(0,i-1)];
                    float incline=Mathf.Clamp01(-tangent.normalized.y);
                    for(int k=0;k<=cols;k++)
                    {
                        float q=k/(float)cols*2f-1f;
                        float edge=1f+.075f*Mathf.Sin(i*.27f+k*.82f+seed)+.045f*Mathf.Sin(i*.61f+k*.55f+seed);
                        float ridge=Mathf.Sin(k*1.95f+i*.19f+seed)*.10f+Mathf.Sin(k*.92f-i*.09f)*.055f;
                        Vector3 n=points[i]+right*(q*span[i]*edge)+heading*(ridge*incline);
                        n.y+=ridge*.18f*(1f-incline);
                        v[i,k]=n;
                    }
                }
                for(int i=0;i<points.Count-1;i++)
                {
                    Vector3 tangent=(points[i+1]-points[i]).normalized;
                    float incline=Mathf.Clamp01(-tangent.y);
                    Vector3 hint=Vector3.Lerp(Vector3.up,heading,incline).normalized;
                    for(int k=0;k<cols;k++)
                    {
                        float q=(k+.5f)/cols*2f-1f;
                        // Colour streaks along the flow; green edge water
                        // and silvery turquoise streaks at the aerated core.
                        float ribbon=.85f+.14f*Mathf.Sin(k*1.87f+seed+i*.065f);
                        Color c=Color.Lerp(stream,tone,Mathf.SmoothStep(.50f,1f,incline));
                        c=Tint(c,ribbon*(.92f+.08f*(1f-Mathf.Abs(q))));
                        c.a=bed?.70f:.65f;
                        Vector3 l0=v[i,k],l1=v[i+1,k],r0=v[i,k+1],r1=v[i+1,k+1];
                        // Unequal ribbons with narrow channels of exposed wet
                        // stone. Slits continue through the terraces, eliminating
                        // the identical uninterrupted tabletop-like blue width.
                        if(bed&&widths[0]>1.20f)
                        {
                            float gap0=.28f+.17f*Mathf.Sin(i*.27f+seed+k*.83f);
                            float gap1=.28f+.17f*Mathf.Sin((i+1)*.27f+seed+k*.83f);
                                                        bool big=widths[0]>3f;
                            int cutA=widths[0]>2f?3+(seed%2):6;
                            int cutB=big?7:widths[0]>2f?9:99;
                            int cutC=big?10:99;
                            if(k==cutA||k==cutB||k==cutC){l0=Vector3.Lerp(l0,r0,gap0);l1=Vector3.Lerp(l1,r1,gap1);}
                            if(k==cutA-1||k==cutB-1||k==cutC-1){r0=Vector3.Lerp(r0,l0,gap0);r1=Vector3.Lerp(r1,l1,gap1);}
                        }
                        Quad(l0,l1,r1,r0,c,hint);
                    }
                }
            }

            // Small low-volume spray shells in the actual 3D impact area. The
            // material's .76 spray role uses porous coverage rather than opaque
            // cards; silhouettes have shallow lobes and real stereo parallax.
            void Spray(Vector3 foot,Vector3 heading,float w,int seed)
            {
                Vector3 right=Vector3.Cross(Vector3.up,heading);
                const int spokes=10;
                for(int cloud=0;cloud<3;cloud++)
                {
                    float lateral=(cloud-1)*w*.67f;
                    Vector3 centre=foot+right*lateral+heading*(w*.20f+.15f);
                    float radius=w*(cloud==1?.86f:.65f);
                    float h=Mathf.Max(.30f,w*(cloud==1?.52f:.39f));
                    Color mist=Tint(new Color(.37f,.59f,.61f,.76f),.86f+.12f*Mathf.Sin(seed+cloud));
                    Vector3 Point(int ring,int k)
                    {
                        float a=k*Mathf.PI*2f/spokes;
                        float t=ring==0?0f:ring==1?.65f:1.28f;
                        float irregular=1f+.10f*Mathf.Sin(k*2.7f+ring+seed);
                        return centre+(right*Mathf.Cos(a)+heading*Mathf.Sin(a)*.67f)*(radius*Mathf.Cos(t)*irregular)+Vector3.up*(.08f+h*Mathf.Sin(t));
                    }
                    for(int i=0;i<spokes;i++)
                    {
                        int k=(i+1)%spokes;
                        Quad(Point(0,i),Point(0,k),Point(1,k),Point(1,i),mist,Vector3.up+right*Mathf.Cos(i*Mathf.PI*2f/spokes));
                        Quad(Point(1,i),Point(1,k),Point(2,k),Point(2,i),mist,Vector3.up);
                        Tri(Point(2,i),Point(2,k),centre+Vector3.up*(h+.08f),mist,Vector3.up);
                    }
                }
            }
            // Distances are measured from the exact lip. A negative x starts
            // upstream, in a real upper channel (2–5m long). y is absolute
            // height; z is an offset across the local flow, so the water
            // changes direction from shelf to shelf instead of falling in a row.
            void Cascade(string name,Vector3 lip,Vector3 heading,float[] widths,Vector3[] profile,int[] impacts,int seed,Color tone,bool far)
            {
                heading.y=0f;heading.Normalize();
                Vector3 right=Vector3.Cross(Vector3.up,heading);
                Vector3[] nodes=new Vector3[profile.Length];
                using(BeginObject(name,lip))
                {
                    for(int i=0;i<profile.Length;i++)
                        nodes[i]=P(lip.x,profile[i].y,lip.z)+heading*profile[i].x+right*profile[i].z;
                    // Upper channel and falling sheets belong to one coherent
                    // model. The wet bed is closed all the way to solid basin.
                    Sheet(nodes,widths,heading,seed,tone,true);
                    // The natural inlet ends in a dark, narrow crevice under a
                    // low rock lintel, rather than an exposed rectangular cut.
                    if(profile[0].x<0f)
                    {
                        Vector3 source=nodes[0]-heading*.85f;
                        float width=widths[0];
                        Rock(source+Vector3.up*(.83f+width*.15f),P(width*2.7f+1.6f,1.8f+width*.38f,2.4f+width*.7f),Tint(wetStone,.66f),seed+231);
                        for(int sign=-1;sign<=1;sign+=2)
                            Rock(source+right*(sign*(width+.5f))-Vector3.up*.35f,P(1.7f+width*.6f,2.3f+width*.35f,3.8f+width*.45f),wetStone,seed+241+sign);
                    }
                    // Feet are irregular patches plus short, expanding ripples;
                    // distant cascades omit spray shells and intermediate rings.
                    if(!far)
                    for(int k=0;k<impacts.Length;k++)
                    {
                        int i=impacts[k];float half=widths[i];
                        Impact(nodes[i],heading,half*.89f,.40f,seed+7+k,2);
                    }
                    Vector3 foot=nodes[nodes.Length-1];
                    float w=widths[widths.Length-1];
                    if(!far)
                    {
                        Impact(foot,heading,w*1.16f,.78f,seed+11,3);
                        Spray(foot,heading,w*.62f,seed+18);
                        // Irregular whitewater belt 0.6–1.2m deep, spread
                        // across the actual entry, with small gaps between wisps.
                        for(int k=0;k<19;k++)
                        {
                            float t=(k+.5f)/19f*2f-1f;
                            Vector3 pos=foot+right*(t*w)+heading*(.34f+.24f*Mathf.Sin(k*1.7f+seed))+Vector3.up*.045f;
                            Vector3 a=right*(w*.045f+.05f), b=heading*(.28f+.24f*(.5f+.5f*Mathf.Sin(k*2.6f)));
                            if((k+seed)%7!=0) Quad(pos-a-b*.5f,pos+a-b*.7f,pos+a*.7f+b,pos-a*.52f+b*.62f,Tint(foam,.73f+.12f*Mathf.Sin(k+seed)),Vector3.up);
                        }
                    }
                }
            }

            // East masonry aqueduct water: separate editable span aligned with
            // existing bridge bed x97 to 65, z10, y16. The fall starts at x65.
            using(BeginObject("Aqueduct_Upper_Stream",P(81f,16f,10f)))
            Sheet(new[]{P(96.8f,16f,10f),P(85f,16f,10f),P(74f,16f,10f),P(65f,16f,10f)},
                new[]{1.04f,1.08f,1.10f,1.10f},Vector3.left,1,falls,false);
            Cascade("Cascade_East_Aqueduct",P(65f,16f,10f),Vector3.left,
                new[]{1.10f,1.17f,1.30f,1.55f,1.60f,1.52f,1.60f,1.81f,1.95f,1.83f,1.80f,2.05f,2.28f},
                new[]{P(0,16,0),P(.55f,14.95f,.03f),P(2.4f,7.3f,.24f),P(3.2f,5.1f,.45f),
                    P(6.6f,5.02f,.60f),P(7.05f,4.2f,.75f),P(8.7f,-3.7f,.9f),P(9.8f,-5.7f,.95f),
                    P(12.45f,-5.82f,.7f),P(13.05f,-6.8f,.58f),P(14.55f,-10.9f,.46f),P(16.65f,-16f,.1f),P(18f,LakeY+.016f,0)},
                new[]{3,7},7,falls,false);

            // Main N: a massive connected spring, 27.5m drop from lip, width
            // approx 8–11m. Its asymmetric three-stage course occupies the same
            // original geographic location but has two distinct sideways turns.
            Cascade("Cascade_North_Grand_Falls",P(-20f,9.5f,57f),Vector3.back,
                new[]{3.95f,4.18f,4.30f,4.15f,4.42f,4.80f,5.05f,4.60f,4.44f,4.68f,5.1f,4.74f,4.65f,4.91f,5.45f},
                new[]{P(-4.2f,9.62f,-.5f),P(-1.6f,9.57f,-.2f),P(0,9.5f,0),P(.72f,7.95f,.16f),P(2.6f,2.2f,.50f),
                    P(4.3f,-.6f,1.1f),P(8.7f,-.73f,2.15f),P(10.2f,-1.7f,2.4f),P(12.1f,-5.7f,2.55f),P(13.4f,-8.6f,2.36f),
                    P(17.5f,-8.73f,1.6f),P(18.5f,-9.6f,1.25f),P(20.3f,-13.7f,.42f),P(23f,-16.3f,-.35f),P(26f,LakeY+.016f,-.7f)},
                new[]{5,9},91,new Color(.43f,.77f,.76f,.70f),false);

            // West: a slender stepped creek beside the western gallery; a
            // pronounced long middle pool differs from the main waterfall.
            Cascade("Cascade_West_Gallery_Creek",P(-48f,5f,10f),Vector3.right,
                new[]{.88f,1.01f,1.12f,1.12f,1.29f,1.25f,1.18f,1.40f,1.35f,1.33f,1.72f},
                new[]{P(-3.2f,5.1f,-.35f),P(0,5,0),P(.75f,3.85f,.2f),P(2.9f,-3.1f,.8f),
                    P(6.6f,-3.21f,1.25f),P(7.2f,-4.1f,1.3f),P(9.1f,-10.05f,1.35f),
                    P(12.5f,-10.2f,.6f),P(13.15f,-11f,.3f),P(14.5f,-15.0f,.0f),P(16,LakeY+.016f,-.2f)},
                new[]{3,6},43,new Color(.29f,.61f,.65f,.70f),false);
            // South: short broad spill from a low perched pool, with a steep
            // offset ribbon followed by a shallower sloping final reach.
            Cascade("Cascade_South_Overflow",P(12f,6f,-51f),Vector3.forward,
                new[]{1.25f,1.42f,1.50f,1.56f,1.74f,1.56f,1.42f,1.58f,1.70f,1.65f,1.86f},
                new[]{P(-3.8f,6.12f,.25f),P(0,6,0),P(1.1f,4.7f,-.35f),P(4.8f,-2.1f,-1.45f),
                    P(7.4f,-2.28f,-1.9f),P(8.45f,-3.26f,-1.65f),P(10.2f,-9.3f,-.7f),P(12.6f,-9.48f,.1f),
                    P(14.3f,-11.6f,.66f),P(16.9f,-15.3f,.85f),P(19,LakeY+.016f,.9f)},
                new[]{3,6},57,new Color(.38f,.72f,.72f,.70f),false);
            // Southwest: small side stream with staggered narrow shoulders.
            Cascade("Cascade_SW_Split_Rivulet",P(-67f,5f,-44f),P(.81f,0f,.59f),
                new[]{.64f,.82f,.94f,1.09f,1.18f,1.07f,1.0f,1.22f,1.32f,1.45f},
                new[]{P(-2.8f,5.15f,-.25f),P(0,5,0),P(1.2f,3.4f,.3f),P(4.6f,-3.6f,1.1f),P(7.6f,-3.8f,1.5f),
                    P(8.7f,-4.9f,1.1f),P(11.9f,-11.2f,-.2f),P(14.5f,-11.4f,-.65f),P(16.25f,-14.5f,-.9f),P(18,LakeY+.016f,-1.2f)},
                new[]{3,6},69,new Color(.32f,.65f,.67f,.70f),false);
            // Far streams are slender high-contrast shapes, no splash shells,
            // no tiny foam geometry below a pixel. Different upper ridge curves.
            Cascade("Cascade_Distant_NW",P(-108f,8f,86f),P(.72f,0f,-.69f),
                new[]{1.28f,1.44f,1.60f,1.48f,1.58f,1.62f,1.48f,1.62f,1.87f,1.92f,1.85f},
                new[]{P(-4.5f,8.2f,.25f),P(0,8,0),P(4.3f,-.7f,1.6f),P(8.5f,-.9f,2.7f),P(11.4f,-7.1f,1.2f),
                    P(15.1f,-7.2f,.2f),P(18.4f,-8.2f,-.9f),P(20.5f,-12.1f,-1.4f),P(24.1f,-12.3f,-1.5f),P(27.5f,-16.6f,-.75f),P(29,LakeY+.016f,-.4f)},
                new[]{2,4,7},141,new Color(.39f,.68f,.70f,.70f),true);
            Cascade("Cascade_Distant_SE",P(124f,10f,-78f),P(-.75f,0f,.66f),
                new[]{1.0f,1.25f,1.38f,1.52f,1.27f,1.58f,1.45f,1.66f,1.85f,1.91f},
                new[]{P(-4.3f,10.15f,-.45f),P(0,10,0),P(5.1f,.9f,-1.5f),P(10.5f,.7f,-2.75f),P(14.4f,-8.0f,-1.9f),
                    P(19f,-8.18f,-.55f),P(22.7f,-9.3f,.5f),P(25.5f,-14.4f,1.65f),P(28.6f,-16.2f,2.1f),P(31,LakeY+.016f,2.2f)},
                new[]{2,4},151,new Color(.38f,.70f,.73f,.70f),true);
            Debug.Log("[F1 exterior water] Eight independent lake sectors, nine submerged-root islands, seven non-identical editable waterfalls; no gameplay water or physics.");
        }
    }
}