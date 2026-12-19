using System.Collections.Generic;
using UnityEngine;

// Independent visual study. No game state, colliders, packages or imported models.
public partial class MonsterPreviewGallery
{
    Transform DThroat, DWingL, DWingR;
    sealed class DBuffer
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Vector2 ua,Vector2 ub,Vector2 uc)
        {
            int k=v.Count; v.Add(a);v.Add(b);v.Add(c);uv.Add(ua);uv.Add(ub);uv.Add(uc);
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0) {t.Add(k);t.Add(k+1);t.Add(k+2);}
            else {t.Add(k);t.Add(k+2);t.Add(k+1);}
        }
    }
    readonly Dictionary<string,Material> DMaterials=new Dictionary<string,Material>();
    readonly Dictionary<int,Texture2D> DTextures=new Dictionary<int,Texture2D>();
    static Vector3 DV(float x,float y,float z)=>new Vector3(x,y,z);
    static Vector4 DS(float x,float y,float z,float r)=>new Vector4(x,y,z,r);
    static Vector3 DPoint(Vector4 x)=>new Vector3(x.x,x.y,x.z);
    static float DJ(int i)=>Mathf.Repeat(Mathf.Sin(i*81.927f+23.4f)*2095.291f,1);
    Material DM(string key,int pattern)
    {
        if(DMaterials.TryGetValue(key,out var old)) return old;
        var m=new Material(Mat(key));m.name="Red Dragon • "+key;
        m.SetFloat("_Smoothness",pattern==2?.27f:.13f);
        if(!DTextures.TryGetValue(pattern,out var tex))
        {
            const int w=128; tex=new Texture2D(w,w,TextureFormat.RGBA32,true);
            tex.name=pattern==0?"Oxblood mineral scale":"Grounded hide and wing patina";
            tex.wrapMode=TextureWrapMode.Repeat; tex.filterMode=FilterMode.Bilinear;
            var px=new Color32[w*w];
            for(int y=0;y<w;y++)for(int x=0;x<w;x++)
            {
                float u=x/(float)w,v=y/(float)w;
                float coarse=Mathf.PerlinNoise(u*8.3f+12.4f,v*8.3f+21.4f);
                float mid=Mathf.PerlinNoise(u*28.5f+6.6f,v*25.7f+31.7f);
                float fine=DJ(3+x+y*w);
                float vein=Mathf.Abs(Mathf.Sin((u*5.7f+.46f*Mathf.Sin(v*21)+.52f*coarse)*6.28318f));
                float line=pattern==1 ? Mathf.Pow(vein,15)*24 : pattern==2?Mathf.Pow(vein,12)*13:Mathf.Pow(vein,27)*44;
                float c=108+68*coarse+31*mid+21*fine-line;
                if(pattern==0 && mid>.565f && coarse<.46f) px[x+y*w]=new Color32((byte)c,(byte)(c*.96f),(byte)(c*.87f),255);
                else px[x+y*w]=new Color32((byte)c,(byte)c,(byte)c,255);
            }
            tex.SetPixels32(px);tex.Apply(true,true); DTextures.Add(pattern,tex);
        }
        m.mainTexture=tex;DMaterials.Add(key,m);return m;
    }
    Mesh DMesh(string name,DBuffer b)
    {
        var mesh=new Mesh{name=name,vertices=b.v.ToArray(),triangles=b.t.ToArray(),uv=b.uv.ToArray()};
        mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    void DSend(Transform p,string name,DBuffer b,Material m)
    {
        if(b.t.Count==0)return;
        Part(p,name,DMesh(name,b),Vector3.zero,Vector3.one,m);
    }
    // A cross-section tube with elliptic rings sampled along a sculpted path.
    // The right axis is projected into the local section so bent arteries preserve volume.
    void DFrame(Vector3 tangent,out Vector3 side,out Vector3 up)
    {
        Vector3 basis=Mathf.Abs(Vector3.Dot(tangent,Vector3.right))>.93f?Vector3.forward:Vector3.right;
        side=(basis-tangent*Vector3.Dot(basis,tangent)).normalized;
        up=Vector3.Cross(tangent,side).normalized;
    }
    void DForm(Transform parent,string name,Material mat,Vector3[] c,float[] x,float[] y,int n,float squareness=1,float textureRepeat=2f,float rock=.025f)
    {
        var v=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
        for(int i=0;i<c.Length;i++)
        {
            Vector3 tangent=(c[Mathf.Min(c.Length-1,i+1)]-c[Mathf.Max(0,i-1)]).normalized;
            DFrame(tangent,out var side,out var up);
            for(int j=0;j<=n;j++)
            {
                float a=j*6.2831853f/n, s=Mathf.Cos(a), t=Mathf.Sin(a);
                s=Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),squareness);t=Mathf.Sign(t)*Mathf.Pow(Mathf.Abs(t),squareness);
                float r=1+rock*(DJ(i*131+j%n*7)*2-1);
                v.Add(c[i]+side*(s*x[i]*r)+up*(t*y[i]*r));uv.Add(new Vector2(j/(float)n*textureRepeat,(float)i/(c.Length-1)*textureRepeat));
            }
        }
        for(int i=0;i<c.Length-1;i++)for(int j=0;j<n;j++)
        {
            int a=i*(n+1)+j, b=a+n+1;
            ix.Add(a);ix.Add(a+1);ix.Add(b+1);ix.Add(a);ix.Add(b+1);ix.Add(b);
        }
        int end=v.Count; v.Add(c[0]);uv.Add(Vector2.zero);v.Add(c[c.Length-1]);uv.Add(Vector2.one);
        int startOfEnd=(c.Length-1)*(n+1);
        for(int j=0;j<n;j++){ix.Add(end);ix.Add(j+1);ix.Add(j);ix.Add(end+1);ix.Add(startOfEnd+j);ix.Add(startOfEnd+j+1);}
        var mesh=new Mesh{name=name,vertices=v.ToArray(),triangles=ix.ToArray(),uv=uv.ToArray()};
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        Part(parent,name,mesh,Vector3.zero,Vector3.one,mat);
    }
    void DT(Transform p,string name,Material m,float ratio,params Vector4[] profile)
    {
        var c=new Vector3[profile.Length];var x=new float[profile.Length];var y=new float[profile.Length];
        for(int i=0;i<profile.Length;i++){c[i]=DPoint(profile[i]);x[i]=profile[i].w;y[i]=x[i]*ratio;}
        DForm(p,name,m,c,x,y,12,.87f,2,.035f);
    }
    // An individually faceted overlapping plate. Rounded stone is avoided; the ridge, base
    // and trailing chipped tip are separate, with the claw-like edge widening above its base.
    void DScute(DBuffer mesh,Vector3 c,Vector3 n,Vector3 direction,float length,float width,float height,int seed)
    {
        Vector3 a=Vector3.ProjectOnPlane(direction,n).normalized;
        if(a.sqrMagnitude<.0001f) a=Vector3.ProjectOnPlane(Vector3.forward,n).normalized;
        Vector3 b=Vector3.Cross(a,n).normalized;
        float variance=(DJ(seed)-.5f)*.16f;
        Vector3 p0=c-a*(length*.54f)+b*(width*.20f);
        Vector3 p1=c-a*(length*.26f)+b*(width*.55f);
        Vector3 p2=c+a*(length*.12f)+b*(width*(.43f+variance))+n*(height*.19f);
        Vector3 p3=c+a*(length*(.63f+variance))+b*(width*variance)+n*(height*.64f);
        Vector3 p4=c+a*(length*.19f)-b*(width*(.47f-variance))+n*(height*.26f);
        Vector3 p5=c-a*(length*.21f)-b*(width*.49f);
        Vector3 p6=c-a*(length*.52f)-b*(width*.21f);
        Vector3 ridge=c+a*(length*.05f)+n*height+b*(width*.08f);
        Vector3[] border={p0,p1,p2,p3,p4,p5,p6};
        Vector2[] uv={new Vector2(.27f,.10f),new Vector2(.84f,.16f),new Vector2(.95f,.50f),new Vector2(.5f,.95f),new Vector2(.08f,.63f),new Vector2(.19f,.20f),new Vector2(.37f,.09f)};
        for(int i=0;i<7;i++)
        {
            int k=(i+1)%7;
            mesh.Face(ridge,border[i],border[k],n,new Vector2(.53f,.56f),uv[i],uv[k]);
            // The dark rim is closed against the underlying body surface.
            var sink=border[k]-n*(height*.48f);
            mesh.Face(border[i],sink,border[k],(border[i]+border[k])*.5f-c,uv[i],uv[k]*.8f,uv[k]);
        }
    }
    void DBands(Transform p,string label,Material[] palette,Vector3[] centers,float[] widths,float[] heights,int around,float min,float max,float ls,float hs,Vector3 direction,int seed,bool stagger=true)
    {
        var batches=new DBuffer[palette.Length];for(int i=0;i<batches.Length;i++)batches[i]=new DBuffer();
        for(int i=0;i<centers.Length;i++)
        {
            Vector3 forward=(centers[Mathf.Min(centers.Length-1,i+1)]-centers[Mathf.Max(0,i-1)]).normalized;
            DFrame(forward,out var side,out var up);
            float step=(max-min)/Mathf.Max(1,around-1);
            for(int j=0;j<around;j++)
            {
                float s=min+(j+(stagger?(i%2==0?-.18f:.18f):0))*step+(DJ(seed+37*i+63*j)-.5f)*step*.21f;
                float co=Mathf.Cos(s),si=Mathf.Sin(s);
                Vector3 n=(side*(co/Mathf.Max(.035f,widths[i]))+up*(si/Mathf.Max(.035f,heights[i]))).normalized;
                Vector3 point=centers[i]+side*(co*widths[i]*.964f)+up*(si*heights[i]*.964f);
                float w=(widths[i]+heights[i])*.5f*(around>2?Mathf.Abs(step):.9f)*1.13f;
                float l=ls*(.71f+.29f*DJ(seed+63*i+5*j));
                int tone=Mathf.Min(palette.Length-1,Mathf.FloorToInt(DJ(seed+111*i+31*j)*(palette.Length+.55f)));
                DScute(batches[tone],point,n,direction,l,w,hs*(.75f+.26f*DJ(seed+29*i+73*j)),seed+i*54+j*39);
            }
        }
        for(int i=0;i<palette.Length;i++) DSend(p,label+" • "+(i+1),batches[i],palette[i]);
    }
    void DWeb(Transform p,string label,Vector3 top,Vector3 a,Vector3 b,float s,Material membrane,int seed)
    {
        const int steps=12,cross=12;
        var mesh=new DBuffer();Vector3 side=Vector3.Cross(a-top,b-top).normalized;
        var points=new Vector3[steps+1,cross+1];
        for(int j=0;j<=steps;j++)for(int i=0;i<=cross;i++)
        {
            float u=i/(float)cross,t=j/(float)steps;
            float scallop=Mathf.Sin(Mathf.PI*u);
            float notch=(Mathf.Pow(Mathf.Max(0,Mathf.Sin((u*5.3f+.08f*seed)*Mathf.PI*2)),8)+.38f*DJ(seed*17+i))*scallop;
            float radius=t*(1-.23f*scallop-.16f*notch);
            var fan=Vector3.Lerp(a,b,u)-top;
            points[j,i]=top+fan*radius+side*(s*.105f*scallop*t+.029f*Mathf.Sin(u*27+j*.5f)*t*scallop);
        }
        for(int j=0;j<steps;j++)for(int i=0;i<cross;i++)
        {
            float q=(i+.5f)/cross;
            if(j==steps-1 && i>0 && i<cross-1 && DJ(seed*317+i*87)>.62f)continue;
            if(j>=steps-3 && i>1 && i<cross-2 && (i+seed)%7==3 && (seed+j)%3!=0)continue;
            var p0=points[j,i];var p1=points[j+1,i];var p2=points[j+1,i+1];var p3=points[j,i+1];
            var uv0=new Vector2((i/(float)cross)*1.15f,j/(float)steps);var uv1=new Vector2(uv0.x,(j+1f)/steps);
            var uv2=new Vector2(((i+1f)/cross)*1.15f,uv1.y);var uv3=new Vector2(uv2.x,uv0.y);
            mesh.Face(p0,p1,p2,side,uv0,uv1,uv2);mesh.Face(p0,p2,p3,side,uv0,uv2,uv3);
            // Back face has its own normals; no transparent double sided shader required.
            Vector3 d=side*.011f;
            mesh.Face(p0-d,p1-d,p2-d,-side,uv0,uv1,uv2);mesh.Face(p0-d,p2-d,p3-d,-side,uv0,uv2,uv3);
        }
        DSend(p,label,mesh,membrane);
    }
    void BuildDragon()
    {
        var hide=DM("7F3E36",1);var charcoal=DM("4B302F",1);var rib=DM("6B4E42",1);var horn=DM("A89073",2);
        var throat=DM("A1927B",2);var throatDeep=DM("7E6D57",2);var reverse=DM("E6CB9D",2);
        var lava=DM("B24438",0);var red=DM("90312C",0);var smoke=DM("682925",0);var redRust=DM("C15442",0);
        var lid=DM("4F332C",1);var oral=Mat("21141A");var mouth=Mat("61383C");var iris=Mat("D28033",0,.45f);var pupil=Mat("211618");
        var reds=new[]{smoke,red,red,lava,redRust};var bones=new[]{throatDeep,throat,throat,throatDeep};
        var c=new[]{DV(0,.70f,-1.30f),DV(0,.88f,-1.15f),DV(0,1.00f,-.89f),DV(0,1.00f,-.58f),DV(0,1.02f,-.23f),DV(0,1.08f,.13f),DV(0,1.14f,.46f),DV(0,1.18f,.73f),DV(0,1.27f,.91f),DV(0,1.34f,.99f)};
        var w=new[]{.15f,.36f,.56f,.62f,.66f,.68f,.65f,.52f,.36f,.13f};
        var h=new[]{.19f,.38f,.46f,.54f,.56f,.64f,.68f,.64f,.48f,.23f};
        DForm(body,"Continuous hindquarters, rib cage and sternum",hide,c,w,h,28,.84f,4,.028f);
        DBands(body,"Layered oxblood back plates",reds,c,w,h,11,-.22f,3.37f,.40f,.10f,Vector3.back,17);
        DBands(body,"Overlapping sternum segments",bones,c,w,h,6,3.73f,5.75f,.30f,.045f,Vector3.back,219);
        tail=Joint(body,"Ground-weighted tapering tail",DV(0,.82f,-1.03f));
        var tc=new[]{DV(0,0,.14f),DV(0,-.045f,-.14f),DV(.014f,-.14f,-.41f),DV(.032f,-.27f,-.67f),DV(.07f,-.42f,-.93f),DV(.146f,-.56f,-1.16f),DV(.23f,-.63f,-1.39f),DV(.34f,-.665f,-1.64f),DV(.48f,-.68f,-1.91f),DV(.65f,-.70f,-2.16f),DV(.78f,-.70f,-2.34f)};
        var tw=new[]{.40f,.39f,.35f,.31f,.26f,.214f,.18f,.14f,.096f,.041f,.004f};
        var th=new[]{.32f,.32f,.29f,.253f,.223f,.19f,.155f,.119f,.079f,.026f,.003f};
        DForm(tail,"Connected grounded muscular tail",charcoal,tc,tw,th,22,.86f,4,.03f);
        DBands(tail,"Tail shingles",reds,tc,tw,th,7,3.37f,6.14f,.31f,.079f,Vector3.back,53);
        DBands(tail,"Tail belly folds",bones,tc,tw,th,5,.24f,2.95f,.23f,.028f,Vector3.back,675);
        head=Joint(body,"Retracting S-curve neck with head",DV(0,1.24f,.56f));
        var nc=new[]{DV(0,-.20f,-.30f),DV(0,-.10f,.02f),DV(0,.078f,.25f),DV(0,.27f,.407f),DV(0,.46f,.50f),DV(0,.65f,.60f),DV(0,.80f,.76f),DV(0,.87f,.88f)};
        var nw=new[]{.43f,.47f,.44f,.385f,.317f,.265f,.243f,.21f};
        var nh=new[]{.41f,.447f,.405f,.36f,.30f,.25f,.213f,.19f};
        DForm(head,"Bent neck core",hide,nc,nw,nh,24,.82f,3,.035f);
        DBands(head,"Ragged mane of rust scutes",reds,nc,nw,nh,10,.02f,3.14f,.30f,.082f,Vector3.down+Vector3.back,205);
        DThroat=Joint(head,"Expanding ivory throat",DV(0,.255f,.43f));
        var vc=new[]{DV(0,-.33f,-.21f),DV(0,-.25f,.015f),DV(0,-.13f,.164f),DV(0,.04f,.252f),DV(0,.235f,.294f),DV(0,.42f,.34f),DV(0,.575f,.40f)};
        var vw=new[]{.365f,.332f,.284f,.243f,.200f,.177f,.164f};
        var vh=new[]{.24f,.238f,.19f,.149f,.107f,.091f,.091f};
        DForm(DThroat,"Breath sac under ribbed throat",throat,vc,vw,vh,18,.89f,3,.03f);
        DBands(DThroat,"Weathered throat armour",bones,vc,vw,vh,5,3.28f,6.05f,.221f,.042f,Vector3.down,529);
        var weak=new DBuffer();
        DScute(weak,DV(0,.389f,.423f),DV(0,-.37f,.93f).normalized,Vector3.up+.16f*Vector3.forward,.353f,.206f,.081f,6);
        DSend(DThroat,"Single reversed pale weak scute",weak,reverse);
        Transform skull=Joint(head,"Rectangular horned skull",DV(0,.799f,.76f));
        var upper=new[]{DV(0,-.055f,-.24f),DV(0,.015f,-.07f),DV(0,.043f,.10f),DV(0,.018f,.255f),DV(0,-.028f,.40f),DV(0,-.063f,.53f),DV(0,-.101f,.61f)};
        var ux=new[]{.16f,.264f,.263f,.216f,.203f,.177f,.156f};var uy=new[]{.148f,.218f,.177f,.119f,.10f,.084f,.075f};
        DForm(skull,"Broad chiseled maxilla",lid,upper,ux,uy,24,.56f,2.4f,.02f);
        DBands(skull,"Forehead angled ridges",reds,upper,ux,uy,7,.055f,3.09f,.20f,.065f,Vector3.back,181);
        DT(skull,"Upper dark mouth vault",oral,.47f,DS(0,-.14f,.01f,.184f),DS(0,-.135f,.26f,.175f),DS(0,-.139f,.49f,.142f),DS(0,-.146f,.61f,.127f));
        jaw=Joint(skull,"Load-bearing hinged lower jaw",DV(0,-.133f,.025f));
        var jc=new[]{DV(0,-.025f,-.13f),DV(0,-.059f,-.04f),DV(0,-.077f,.15f),DV(0,-.08f,.33f),DV(0,-.061f,.51f),DV(0,-.054f,.581f)};
        var jw=new[]{.192f,.235f,.209f,.176f,.156f,.134f};var jh=new[]{.085f,.097f,.088f,.063f,.056f,.044f};
        DForm(jaw,"Heavy pale dentary",throatDeep,jc,jw,jh,22,.60f,2.2f,.027f);
        DT(jaw,"Tongue",mouth,.38f,DS(0,.008f,.13f,.105f),DS(0,.014f,.28f,.101f),DS(0,.007f,.40f,.067f),DS(0,-.001f,.45f,.008f));
        var extra=new DBuffer();
        for(int s=-1;s<=1;s+=2)
        {
            var a=new[]{DV(s*.179f,-.029f,.11f),DV(s*.220f,.045f,-.018f),DV(s*.244f,.145f,-.057f),DV(s*.276f,.255f,-.133f),DV(s*.32f,.34f,-.249f),DV(s*.365f,.383f,-.414f),DV(s*.404f,.355f,-.591f),DV(s*.447f,.30f,-.708f),DV(s*.463f,.308f,-.816f),DV(s*.467f,.368f,-.896f)};
            var hw=new[]{.086f,.112f,.126f,.113f,.100f,.086f,.065f,.050f,.028f,.002f};
            var hh=new[]{.07f,.105f,.117f,.124f,.116f,.087f,.068f,.048f,.025f,.002f};
            DForm(skull,"Layered rear-swept bone horn",horn,a,hw,hh,14,.86f,2.7f,.08f);
            DBands(skull,"Horn growth striations",new[]{throatDeep,horn,horn},a,hw,hh,7,0,6.1f,.10f,.027f,Vector3.back,161+s*23);
            DT(skull,"Jagged cheek flange",red,.42f,DS(s*.224f,-.068f,.225f,.055f),DS(s*.253f,-.025f,.064f,.102f),DS(s*.298f,-.012f,-.065f,.084f),DS(s*.417f,-.051f,-.23f,.005f));
            DT(skull,"Brow ledge",redRust,.58f,DS(s*.165f,.056f,.32f,.056f),DS(s*.208f,.092f,.237f,.08f),DS(s*.237f,.114f,.124f,.071f),DS(s*.288f,.108f,.026f,.008f));
            // An almost buried ellipsoidal cross section holds the tiny, directional reptile eye.
            DT(skull,"Orbital recess",oral,.61f,DS(s*.19f,.016f,.262f,.025f),DS(s*.223f,.040f,.199f,.070f),DS(s*.237f,.054f,.131f,.042f),DS(s*.225f,.061f,.10f,.005f));
            DT(skull,"Amber iris",iris,.60f,DS(s*.250f,.039f,.218f,.011f),DS(s*.259f,.054f,.182f,.032f),DS(s*.255f,.061f,.148f,.010f));
            DT(skull,"Vertical mesmer slit",pupil,.49f,DS(s*.276f,.071f,.187f,.003f),DS(s*.279f,.052f,.187f,.008f),DS(s*.272f,.035f,.188f,.002f));
            DT(skull,"Nostril",oral,.54f,DS(s*.148f,-.022f,.59f,.007f),DS(s*.188f,-.017f,.535f,.026f),DS(s*.189f,-.009f,.50f,.012f));
            for(int j=0;j<4;j++) DScute(extra,DV(s*(.19f+j*.018f),-.094f+j*.041f,.006f-j*.038f),DV(s,.23f,.04f).normalized,DV(s*.31f,-.42f,-1),.29f-j*.031f,.090f,.041f,126+42*j+s*81);
            var teeth=new DBuffer();var lowerTeeth=new DBuffer();
            for(int j=0;j<10;j++)
            {
                float f=j/9f,z=.116f+f*.466f,x=s*(.210f-.063f*f);
                DTooth(teeth,DV(x,-.139f,z),DV(x*1.018f,-.180f-(j%3==0?.028f:0),z-.013f),.021f-.007f*f);
                DTooth(lowerTeeth,DV(x*.93f,-.051f,z-.013f),DV(x*.98f,-.016f+(j%4==0?.012f:0),z+.003f),.016f-.005f*f);
            }
            DSend(skull,"Upper individual chipped fangs",teeth,horn);
            DSend(jaw,"Lower offset row of teeth",lowerTeeth,reverse);
        }
        DSend(skull,"Rearward cheek spikes",extra,red);
        // Keep limb order [front left, front right, hind left, hind right] for stance and gait.
        for(int k=0;k<4;k++) DLeg((k&1)==0?-1:1,k<2,hide,charcoal,throatDeep,horn,reds);
        DWingL=DWing(-1,rib,charcoal,horn,reds);
        DWingR=DWing(1,rib,charcoal,horn,reds); limbs.Add(DWingL); limbs.Add(DWingR);
    }
    void DTooth(DBuffer b,Vector3 a,Vector3 z,float r)
    {
        Vector3 d=(z-a).normalized;DFrame(d,out var side,out var up);
        Vector3 k=a+(z-a)*.49f;var tip=z;
        for(int x=0;x<5;x++)
        {
            float s=x*6.283185f/5,t=(x+1)*6.283185f/5;
            Vector3 n=side*Mathf.Cos((s+t)*.5f)+up*Mathf.Sin((s+t)*.5f);
            Vector3 p=side*Mathf.Cos(s)+up*Mathf.Sin(s),q=side*Mathf.Cos(t)+up*Mathf.Sin(t);
            b.Face(a+p*r,a+q*r,k+q*(r*.69f),n,Vector2.zero,Vector2.right,Vector2.one);
            b.Face(a+p*r,k+q*(r*.69f),k+p*(r*.69f),n,Vector2.zero,Vector2.one,Vector2.up);
            b.Face(k+p*(r*.69f),k+q*(r*.69f),tip,n,Vector2.zero,Vector2.right,Vector2.up);
        }
    }
    void DLeg(int s,bool front,Material hide,Material charcoal,Material tan,Material horn,Material[] reds)
    {
        Transform p=Joint(body,front?"Foreleg scapula":"Hind leg haunch",DV(s*(front?.485f:.503f),front?1.208f:1.04f,front?.556f:-.832f));limbs.Add(p);
        var c=front?
            new[]{DV(-s*.105f,.232f,-.115f),DV(s*.046f,.054f,-.037f),DV(s*.24f,-.183f,-.114f),DV(s*.267f,-.377f,-.191f),DV(s*.237f,-.549f,-.086f),DV(s*.197f,-.733f,.025f),DV(s*.175f,-.903f,.094f),DV(s*.172f,-1.04f,.097f),DV(s*.176f,-1.116f,.126f)}:
            new[]{DV(-s*.147f,.157f,-.15f),DV(s*.038f,.099f,-.053f),DV(s*.237f,-.062f,.077f),DV(s*.283f,-.254f,.123f),DV(s*.250f,-.449f,.074f),DV(s*.174f,-.604f,-.125f),DV(s*.157f,-.758f,-.185f),DV(s*.167f,-.893f,-.111f),DV(s*.178f,-.953f,-.042f)};
        var w=front?new[]{.19f,.282f,.299f,.253f,.214f,.176f,.143f,.125f,.118f}:
                    new[]{.238f,.326f,.351f,.295f,.225f,.169f,.134f,.136f,.138f};
        var h=front?new[]{.22f,.329f,.336f,.293f,.254f,.190f,.156f,.134f,.112f}:
                    new[]{.258f,.364f,.407f,.329f,.238f,.193f,.148f,.139f,.127f};
        DForm(p,"Connected shoulder, calf and ankle",hide,c,w,h,21,.83f,3.4f,.045f);
        DBands(p,front?"Shoulder and forearm mail":"Oxblood haunch scutes",reds,c,w,h,8,s<0?1.34f:-1.45f,s<0?4.96f:1.72f,.28f,.088f,Vector3.down+.18f*Vector3.back,337+s+(front?20:4));
        Vector3 end=c[c.Length-1];
        DT(p,"Weight-bearing flattened pad",charcoal,.57f,DS(end.x,end.y-.002f,end.z-.115f,.135f),DS(end.x,end.y-.014f,end.z+.004f,.207f),DS(end.x,end.y-.036f,end.z+.181f,.213f),DS(end.x,end.y-.043f,end.z+.285f,.161f));
        var claws=new DBuffer();
        for(int j=0;j<4;j++)
        {
            float f=j-1.5f,toeX=end.x+f*.100f,toeZ=end.z+.31f-.047f*Mathf.Abs(f);
            DT(p,"Three-segment grounded toe",tan,.74f,DS(end.x+f*.083f,end.y-.025f,toeZ-.19f,.055f),DS(toeX,end.y-.043f,toeZ-.085f,.066f),DS(toeX+f*.027f,end.y-.048f,toeZ,.050f),DS(toeX+f*.039f,end.y-.048f,toeZ+.064f,.034f));
            DTooth(claws,DV(toeX+f*.024f,end.y-.011f,toeZ+.038f),DV(toeX+f*.047f,end.y-.080f,toeZ+.185f),.036f);
        }
        DSend(p,"Hooked mineral talons",claws,horn);
    }
    Transform DWing(int s,Material rib,Material charcoal,Material horn,Material[] reds)
    {
        var wing=Joint(body,s<0?"Port wing resting hinge":"Starboard wing resting hinge",DV(s*.465f,1.45f,.23f));
        Vector3 w0=DV(0,0,0),w1=DV(s*.22f,.19f,-.145f),elbow=DV(s*.36f,.47f,-.28f),w2=DV(s*.59f,.97f,-.36f),pin=DV(s*.625f,1.182f,-.455f);
        DT(wing,"Heavy shoulder tendon",charcoal,.8f,DS(w0.x,w0.y,w0.z,.195f),DS(w1.x,w1.y,w1.z,.159f),DS(elbow.x,elbow.y,elbow.z,.123f),DS(w2.x,w2.y,w2.z,.090f),DS(pin.x,pin.y,pin.z,.107f));
        var digits=new[]{
            DV(s*1.06f,-.25f,-2.285f),DV(s*.90f,-.62f,-2.02f),DV(s*.752f,-.80f,-1.67f),DV(s*.51f,-.84f,-1.26f),DV(s*.23f,-.79f,-.935f),
            DV(s*.15f,-.38f,-.55f)
        };
        var leath=new[]{DM("762F34",1),DM("6A2D31",1),DM("89423D",1),DM("573032",1),DM("6F3435",1)};
        for(int i=0;i<digits.Length-1;i++) DWeb(wing,"Scalloped torn wing patagium "+(i+1),pin,digits[i],digits[i+1],s,leath[i],111+i+13*s);
        for(int i=0;i<digits.Length;i++)
        {
            var d=digits[i];Vector3 a=Vector3.Lerp(pin,d,.33f)+DV(s*.084f,.094f,.008f),b=Vector3.Lerp(pin,d,.66f)+DV(s*.096f,.005f,.016f);
            DT(wing,"Long tapered phalanges",i==0?charcoal:rib,.83f,DS(pin.x,pin.y,pin.z,.081f-i*.004f),DS(a.x,a.y,a.z,.059f-i*.004f),DS(b.x,b.y,b.z,.041f-i*.003f),DS(d.x,d.y,d.z,.004f));
        }
        DT(wing,"Hooked shoulder thumb",horn,.80f,DS(pin.x,pin.y-.007f,pin.z+.018f,.073f),DS(pin.x+s*.065f,pin.y+.036f,pin.z+.070f,.071f),DS(pin.x+s*.084f,pin.y+.029f,pin.z+.152f,.054f),DS(pin.x+s*.057f,pin.y-.027f,pin.z+.216f,.023f),DS(pin.x+s*.036f,pin.y-.075f,pin.z+.218f,.003f));
        var p=new DBuffer();
        DScute(p,w0+DV(s*.024f,.112f,0),DV(s*.2f,.93f,.12f).normalized,Vector3.back,.30f,.26f,.092f,723+s);
        DScute(p,elbow+DV(s*.017f,.041f,.048f),DV(s*.54f,.49f,.67f).normalized,Vector3.down,.24f,.211f,.06f,752+s);
        DScute(p,pin+DV(s*.004f,.033f,.021f),DV(s*.25f,.87f,.23f).normalized,Vector3.back,.219f,.184f,.058f,796+s);
        DSend(wing,"Armoured wing hinges",p,reds[2]);
        return wing;
    }
}
