using System.Collections.Generic;
using UnityEngine;

// Shared render geometry for the basilisk gallery and fitted game rig; no gameplay contacts.
public partial class MonsterPreviewGallery
{
    readonly Dictionary<int,Texture2D> BTextures=new Dictionary<int,Texture2D>();
    readonly Dictionary<string,Material> BMaterials=new Dictionary<string,Material>();
    sealed class BB
    {
        public readonly List<Vector3> V=new List<Vector3>();
        public readonly List<Vector2> U=new List<Vector2>();
        public readonly List<int> I=new List<int>();
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Vector2 u,Vector2 v,Vector2 w)
        {
            int k=V.Count; V.Add(a);V.Add(b);V.Add(c);U.Add(u);U.Add(v);U.Add(w);
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0){I.Add(k);I.Add(k+1);I.Add(k+2);}
            else{I.Add(k);I.Add(k+2);I.Add(k+1);}
        }
    }
    static Vector3 BV(float x,float y,float z)=>new Vector3(x,y,z);
    static Vector4 BP(float x,float y,float z,float r)=>new Vector4(x,y,z,r);
    static Vector3 BXYZ(Vector4 v)=>new Vector3(v.x,v.y,v.z);
    static float BJ(int i)=>Mathf.Repeat(Mathf.Sin(i*81.927f+23.4f)*2095.291f,1);
    void BF(Vector3 d,out Vector3 side,out Vector3 up)
    {
        Vector3 basis=Mathf.Abs(Vector3.Dot(d,Vector3.right))>.96f?Vector3.forward:Vector3.right;
        side=(basis-d*Vector3.Dot(basis,d)).normalized;
        up=Vector3.Cross(d,side).normalized;
    }
    Material BM(string rgb,int pattern)
    {
        if(BMaterials.TryGetValue(rgb,out var mat))return mat;
        mat=new Material(Mat(rgb)){name="Basilisk / "+rgb};mat.SetFloat("_Smoothness",pattern==2?.27f:.15f);
        if(!BTextures.TryGetValue(pattern,out var tex))
        {
            int w=128; tex=new Texture2D(w,w,TextureFormat.RGBA32,true);
            tex.name=pattern==0?"Basilisk painted flight feather":pattern==1?"Basilisk mottled serpent integument":"Basilisk keratin etching";
            tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Bilinear;
            var px=new Color32[w*w];
            for(int y=0;y<w;y++)for(int x=0;x<w;x++){
                float u=x/(float)w,v=y/(float)w;
                float coarse=Mathf.PerlinNoise(u*8.6f+12.4f,v*8.3f+21.4f);
                float mid=Mathf.PerlinNoise(u*29.5f+6.6f,v*25.7f+31.7f);
                float grain=BJ(3+x+y*w);float c;
                if(pattern==0){
                    float vein=Mathf.Abs(Mathf.Sin((v*18.6f-Mathf.Abs(u-.50f)*9.4f+.19f*coarse)*6.28318f));
                    float quill=Mathf.Exp(-Mathf.Pow((u-.50f)*49,2));
                    c=191+coat(coarse,mid,grain)-24*Mathf.Pow(vein,15)+27*quill-14*Mathf.Abs(u-.5f);
                } else if(pattern==1){
                    float m=Mathf.Abs(Mathf.Sin((v*6.7f+.31f*Mathf.Sin(u*17)+.45f*coarse)*6.28318f));
                    c=174+coat(coarse,mid,grain)-24*Mathf.Pow(m,17);
                }else{c=186+coat(coarse,mid,grain)-13*Mathf.Pow(Mathf.Abs(Mathf.Sin((u*11.4f+.45f*coarse)*6.28318f)),15);}
                byte l=(byte)Mathf.Clamp(c,0,255);px[x+y*w]=new Color32(l,l,l,255);
            }
            tex.SetPixels32(px);tex.Apply(true,true);BTextures.Add(pattern,tex);
        }
        mat.mainTexture=tex;BMaterials.Add(rgb,mat);return mat;
    }
    static float coat(float a,float b,float c)=>56*(a-.5f)+32*(b-.5f)+17*(c-.5f);
    void BSend(Transform p,string name,BB b,Material m)
    {
        if(b.V.Count==0)return;
        var mesh=new Mesh{name=name,vertices=b.V.ToArray(),triangles=b.I.ToArray(),uv=b.U.ToArray()};
        mesh.RecalculateNormals();mesh.RecalculateBounds();Part(p,name,mesh,Vector3.zero,Vector3.one,m);
    }
    void BContour(Transform p,string name,Material mat,Vector3[] c,float[] x,float[] y,int ring,float shape=.89f,float repeat=2f)
    {
        var v=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
        for(int i=0;i<c.Length;i++)
        {
            var tangent=(c[Mathf.Min(c.Length-1,i+1)]-c[Mathf.Max(0,i-1)]).normalized;
            BF(tangent,out var side,out var up);
            for(int j=0;j<=ring;j++)
            {
                float a=j*6.2831853f/ring,co=Mathf.Cos(a),si=Mathf.Sin(a);
                float r=.985f+.03f*BJ(347+119*i+29*(j%ring));
                v.Add(c[i]+side*(r*x[i]*Mathf.Sign(co)*Mathf.Pow(Mathf.Abs(co),shape))+up*(r*y[i]*Mathf.Sign(si)*Mathf.Pow(Mathf.Abs(si),shape)));
                uv.Add(new Vector2(j/(float)ring*repeat,i/(float)(c.Length-1)*repeat));
            }
        }
        for(int i=0;i<c.Length-1;i++)for(int j=0;j<ring;j++){
            int a=i*(ring+1)+j,b=a+ring+1;
            ix.Add(a);ix.Add(a+1);ix.Add(b+1);ix.Add(a);ix.Add(b+1);ix.Add(b);
        }
        int cap=v.Count;v.Add(c[0]);uv.Add(Vector2.zero);v.Add(c[c.Length-1]);uv.Add(Vector2.one);
        int e=(c.Length-1)*(ring+1);
        for(int j=0;j<ring;j++){ix.Add(cap);ix.Add(j+1);ix.Add(j);ix.Add(cap+1);ix.Add(e+j);ix.Add(e+j+1);}
        var mesh=new Mesh{name=name,vertices=v.ToArray(),triangles=ix.ToArray(),uv=uv.ToArray()};
        mesh.RecalculateNormals();mesh.RecalculateBounds();Part(p,name,mesh,Vector3.zero,Vector3.one,mat);
    }
    void BSub(Transform p,string name,Material m,float ratio,params Vector4[] profile)
    {
        var c=new Vector3[profile.Length];var x=new float[profile.Length];var y=new float[profile.Length];
        for(int j=0;j<profile.Length;j++){c[j]=BXYZ(profile[j]);x[j]=profile[j].w;y[j]=x[j]*ratio;}
        BContour(p,name,m,c,x,y,14,.74f);
    }
    void BFeather(BB b,Vector3 c,Vector3 n,Vector3 d,float len,float wid,float bend,int seed)
    {
        d=d.normalized;n=Vector3.ProjectOnPlane(n,d).normalized;
        if(n.sqrMagnitude<.01f){var guess=Mathf.Abs(d.y)>.85f?Vector3.forward:Vector3.up;n=Vector3.ProjectOnPlane(guess,d).normalized;}
        Vector3 rt=Vector3.Cross(d,n).normalized;
        Vector3[] spine=new Vector3[7],left=new Vector3[7],right=new Vector3[7];
        float skew=(BJ(seed)-.45f)*.16f;float[] widths={.22f,.90f,1,.92f,.65f,.34f,.015f};
        for(int j=0;j<7;j++){
            float t=j/6f;
            Vector3 line=c+d*(len*t)+n*(bend*Mathf.Sin(t*2.7f)+t*t*.020f)+rt*(skew*t*t*len);
            float wr=wid*.5f*widths[j];
            spine[j]=line+n*(wr*(.29f-.19f*t));
            left[j]=line+rt*(wr*(1.07f-.23f*t)) - n*(wr*.12f);
            right[j]=line-rt*(wr*(.94f-.12f*t)) - n*(wr*.17f);
        }
        for(int j=0;j<6;j++){
            float t=j/6f,u=(j+1)/6f;
            Vector2 s0=new Vector2(.5f,t),s1=new Vector2(.5f,u),l0=new Vector2(.07f,t),l1=new Vector2(.07f,u),r0=new Vector2(.92f,t),r1=new Vector2(.92f,u);
            b.Face(spine[j],left[j],left[j+1],n,s0,l0,l1);b.Face(spine[j],left[j+1],spine[j+1],n,s0,l1,s1);
            b.Face(spine[j],spine[j+1],right[j+1],n,s0,s1,r1);b.Face(spine[j],right[j+1],right[j],n,s0,r1,r0);
            b.Face(left[j]-.003f*n,right[j]-.003f*n,right[j+1]-.003f*n,-n,l0,r0,r1);
            b.Face(left[j]-.003f*n,right[j+1]-.003f*n,left[j+1]-.003f*n,-n,l0,r1,l1);
        }
    }
    BB[] BBatches(int n){var b=new BB[n];for(int i=0;i<n;i++)b[i]=new BB();return b;}
    int BPick(int value,int total)=>Mathf.Clamp(Mathf.FloorToInt(total*BJ(value)),0,total-1);
    void BFlush(Transform parent,string label,BB[] b,Material[] c)
    {for(int i=0;i<b.Length;i++) BSend(parent,label+" "+(i+1),b[i],c[i]);}
    void BScale(BB b,Vector3 p,Vector3 n,Vector3 axis,float length,float width,float height,int seed)
    {
        Vector3 f=Vector3.ProjectOnPlane(axis,n).normalized;
        if(f.sqrMagnitude<.1f)return;
        Vector3 r=Vector3.Cross(f,n).normalized;
        float a=(BJ(seed)-.5f)*.13f;
        Vector3[] edge={
            p-f*length*.55f+r*width*.26f,p-f*length*.32f+r*width*.47f,
            p+f*length*.17f+r*width*.43f+n*height*.22f,p+f*length*(.55f+a)+r*(width*a)+n*height*.39f,
            p+f*length*.17f-r*width*.44f+n*height*.22f,p-f*length*.31f-r*width*.48f,p-f*length*.56f-r*width*.22f
        };
        Vector2[] uv={new Vector2(.12f,.09f),new Vector2(.05f,.29f),new Vector2(.13f,.64f),new Vector2(.49f,.95f),new Vector2(.90f,.64f),new Vector2(.95f,.29f),new Vector2(.86f,.09f)};
        var crest=p+f*length*.11f+n*height;
        for(int i=0;i<edge.Length;i++){
            int j=(i+1)%edge.Length;
            b.Face(crest,edge[i],edge[j],n,new Vector2(.50f,.53f),uv[i],uv[j]);
        }
    }
    void BScaleRows(Transform p,string name,Material[] colors,Vector3[] c,float[] x,float[] y,int ring,float angle0,float span,float lengthGain,float thick,int seed)
    {
        var b=BBatches(colors.Length);
        for(int i=1;i<c.Length-1;i++)
        {
            var d=(c[i+1]-c[i-1]).normalized; BF(d,out var r,out var u);
            for(int j=0;j<ring;j++)
            {
                float a=angle0+span*(j+.22f+(i%2)*.49f)/ring;
                float co=Mathf.Cos(a),si=Mathf.Sin(a);
                Vector3 n=(r*(co/Mathf.Max(.014f,x[i]))+u*(si/Mathf.Max(.014f,y[i]))).normalized;
                Vector3 q=c[i]+r*(x[i]*co*.988f)+u*(y[i]*si*.988f);
                float len=(c[i+1]-c[i-1]).magnitude*.56f*lengthGain;
                float wid=(x[i]+y[i])*.5f*span/ring*1.14f;
                BScale(b[BPick(seed+17*i+31*j,colors.Length)],q,n,d,len,wid,thick*(.7f+.5f*BJ(i*19+j*7+seed)),seed+i*173+j*13);
            }
        }
        BFlush(p,name,b,colors);
    }
    void BResample(Vector3[] raw,float[] rx,float[] ry,int slices,out Vector3[] c,out float[] x,out float[] y)
    {
        int n=(raw.Length-1)*slices+1;c=new Vector3[n];x=new float[n];y=new float[n];
        for(int i=0;i<n;i++){
            int k=Mathf.Min(raw.Length-2,i/slices);float t=i/(float)slices-k;
            var a=raw[Mathf.Max(0,k-1)];var b=raw[k];var q=raw[k+1];var d=raw[Mathf.Min(raw.Length-1,k+2)];
            float t2=t*t,t3=t2*t;
            c[i]=.5f*(2*b+(-a+q)*t+(2*a-5*b+4*q-d)*t2+(-a+3*b-3*q+d)*t3);
            x[i]=Mathf.Lerp(rx[k],rx[k+1],t);y[i]=Mathf.Lerp(ry[k],ry[k+1],t);
            c[i].y=Mathf.Max(c[i].y,y[i]*.90f+.004f);
        }
    }
    void BuildBasilisk()
    {
        var charcoal=BM("4F3A2D",1);var skin=BM("6E5B42",1);var hoof=BM("2D2B23",2);var nail=BM("605747",2);
        var gold=BM("BA8F55",1);var honey=BM("DBAD76",1);var shade=BM("9A7045",1);var pale=BM("B49C75",0);
        var flight=new[]{BM("46382F",0),BM("6F4D38",0),BM("80553C",0),BM("956A4C",0),BM("A9815D",0)};
        var down=new[]{BM("684939",0),BM("8B6449",0),BM("A07852",0),BM("805C47",0),BM("B1956A",0)};
        var crest=new[]{BM("883E35",0),BM("A44E3B",0),BM("9A4839",0),BM("652F29",0)};
        var snake=new[]{BM("4C5B42",1),BM("354630",1),BM("696D43",1),BM("28372B",1),BM("53613F",1)};
        var amber=new[]{gold,honey,gold,shade};
        var mouth=Mat("462A29");var black=Mat("221D18");var eye=Mat("D28C47",0,.45f);var glint=Mat("EFCB8B",0,.5f);
        var cc=new[]{BV(0,.64f,-.89f),BV(0,.78f,-.70f),BV(0,.93f,-.47f),BV(0,1.01f,-.23f),BV(0,1.02f,.06f),BV(0,1.04f,.28f),BV(0,1.10f,.45f),BV(0,1.21f,.54f)};
        var cx=new[]{.14f,.29f,.42f,.48f,.466f,.415f,.33f,.205f};var cy=new[]{.14f,.25f,.37f,.431f,.451f,.431f,.371f,.246f};
        BContour(body,"Connected raptor keel and haunch",charcoal,cc,cx,cy,26,.84f,4);
        var feather=BBatches(flight.Length); var covert=BBatches(down.Length);
        for(int s=-1;s<=1;s+=2)
        {
            for(int i=0;i<4;i++)for(int j=0;j<11;j++){
                float k=j/10f;
                Vector3 p=BV(s*(.29f+i*.052f-.105f*k*k),1.27f-i*.145f-.17f*k,.38f-k*.877f+i*.046f);
                p.x+=s*.026f*BJ(212+i*37+j*4);
                Vector3 n=BV(s*(.62f+i*.14f),.77f-.212f*i,.12f).normalized;
                Vector3 dir=BV(s*(.105f+.035f*i),-.22f-.13f*i,-1f-.02f*k);
                float len=.285f+.17f*k+i*.024f;
                BFeather(feather[BPick(i*91+j*11+27+s*4,flight.Length)],p,n,dir,len,.119f+.032f*k,.038f+.032f*k,29+i*391+j*59+s*32);
            }
            for(int i=0;i<6;i++)for(int j=0;j<7;j++){
                float a=j/6f*1.62f-.33f;
                Vector3 p=BV(s*(.076f+.373f*Mathf.Sin(a)),1.28f-i*.101f,.07f+.36f*Mathf.Cos(a)-i*.037f);
                Vector3 n=BV(s*(.1f+.81f*Mathf.Sin(a)),.26f-.089f*i,.58f+.23f*Mathf.Cos(a)).normalized;
                BFeather(covert[BPick(i*73+j*41+s*8,down.Length)],p,n,BV(s*(.16f+.042f*j),-.79f,-.41f-.045f*j),.18f+.036f*BJ(i*19+j*55+98),.115f,.028f,i*332+j*47+s*14);
            }
        }
        for(int i=0;i<5;i++)for(int j=-3;j<=3;j++){
            float f=i/4f;
            Vector3 p=BV(j*.090f,1.435f-.142f*f-.027f*Mathf.Abs(j),-.097f-f*.55f);
            BFeather(feather[BPick(i*57+j*9+89,flight.Length)],p,BV(j*.10f,.91f,-.22f),BV(j*.10f,-.075f,-1),.403f-.073f*f,.118f,.065f,i*42+j*71+114);
        }
        BFlush(body,"Layered closed dark remiges",feather,flight);BFlush(body,"Mottled copper breast coverts",covert,down);
        tail=Joint(body,"Grounded serpentine coil",BV(0,.67f,-.635f));
        var tc=new[]{BV(0,.08f,.16f),BV(0,-.045f,-.09f),BV(.03f,-.214f,-.355f),BV(.13f,-.337f,-.625f),BV(.42f,-.395f,-.855f),BV(.748f,-.421f,-1.035f),BV(.885f,-.444f,-1.35f),BV(.79f,-.479f,-1.633f),BV(.49f,-.493f,-1.72f),BV(.136f,-.503f,-1.595f),BV(-.225f,-.493f,-1.43f),BV(-.515f,-.475f,-1.51f),BV(-.56f,-.423f,-1.777f),BV(-.445f,-.312f,-1.997f),BV(-.19f,-.247f,-2.116f),BV(.079f,-.263f,-2.14f),BV(.301f,-.323f,-2.073f)};
        var tx=new[]{.287f,.311f,.302f,.282f,.255f,.228f,.201f,.175f,.155f,.139f,.126f,.107f,.090f,.066f,.047f,.024f,.002f};
        var ty=new[]{.272f,.279f,.26f,.246f,.232f,.220f,.202f,.183f,.159f,.146f,.128f,.105f,.083f,.059f,.040f,.020f,.002f};
        // Resampling uses ground height in absolute coordinates; tail data are relative to its .67m pivot.
        for(int i=0;i<tc.Length;i++)tc[i].y+=.67f;
        BResample(tc,tx,ty,3,out var tc2,out var tx2,out var ty2);
        for(int i=0;i<tc2.Length;i++)tc2[i].y-=.67f;
        BContour(tail,"Unbroken S-curve scaled tail",skin,tc2,tx2,ty2,24,.94f,6);
        BScaleRows(tail,"Offset rows of small keeled snake scales",snake,tc2,tx2,ty2,19,0,6.28318f,1.23f,.017f,483);
        head=Joint(body,"Serpentine neck pivot",BV(0,1.07f,.257f));
        var nc=new[]{BV(0,-.16f,-.045f),BV(0,-.02f,.141f),BV(0,.145f,.226f),BV(0,.311f,.22f),BV(0,.478f,.161f),BV(0,.638f,.125f),BV(0,.788f,.169f),BV(0,.913f,.273f),BV(0,.966f,.40f)};
        var nx=new[]{.315f,.292f,.252f,.220f,.188f,.162f,.149f,.157f,.155f};var ny=new[]{.332f,.288f,.249f,.219f,.198f,.171f,.149f,.151f,.135f};
        BContour(head,"Heavy sinuous neck",charcoal,nc,nx,ny,24,.90f,4);
        var f2=BBatches(down.Length);var th=BBatches(amber.Length);
        for(int i=1;i<nc.Length;i++)
        {
            Vector3 d=(nc[Mathf.Min(nc.Length-1,i+1)]-nc[i-1]).normalized;BF(d,out var si,out var up);
            for(int j=0;j<13;j++){
                float a=-.21f+(j+.1f*(i%2))*3.56f/12;
                Vector3 n=(si*Mathf.Cos(a)+up*Mathf.Sin(a)).normalized;
                Vector3 q=nc[i]+si*(nx[i]*Mathf.Cos(a)*.985f)+up*(ny[i]*Mathf.Sin(a)*.985f);
                BFeather(f2[BPick(i*79+j*13+129,down.Length)],q,n,BV(n.x*.30f,-.91f,-.36f),.198f+(nc.Length-i)*.011f,.073f+(nc.Length-i)*.006f,.031f,112+i*82+j*47);
            }
        }
        var yc=new[]{BV(0,.035f,.294f),BV(0,.131f,.381f),BV(0,.229f,.399f),BV(0,.328f,.392f),BV(0,.427f,.368f),BV(0,.52f,.327f),BV(0,.612f,.297f),BV(0,.703f,.291f),BV(0,.794f,.328f),BV(0,.888f,.399f),BV(0,.951f,.477f)};
        var yx=new[]{.133f,.146f,.148f,.139f,.127f,.114f,.101f,.086f,.083f,.085f,.08f};
        var yy=new[]{.105f,.111f,.103f,.080f,.074f,.067f,.058f,.044f,.054f,.062f,.077f};
        BContour(head,"Exposed amber swallow channel",gold,yc,yx,yy,17,.91f,2);
        for(int i=0;i<yc.Length;i++)for(int j=0;j<5;j++){
            float side=(j-2.0f)*.45f+((i%2)-.5f)*.22f;
            Vector3 p=yc[i]+BV(yx[i]*side*.98f,0,yy[i]*Mathf.Sqrt(Mathf.Clamp01(1-side*side))*.95f);
            BScale(th[BPick(i*107+j*37+111,amber.Length)],p,BV(side*.66f,-.10f,1).normalized,Vector3.down,.110f,yx[i]*.56f,.018f,i*53+j*43);
        }
        BFlush(head,"Overlapping gray neck hackles",f2,down);
        BFlush(head,"Amber keeled throat scutes",th,amber);
        Transform skull=Joint(head,"Raptor head",BV(0,.952f,.392f));
        var hc=new[]{BV(0,-.064f,-.213f),BV(0,-.014f,-.116f),BV(0,.002f,.003f),BV(0,-.018f,.119f),BV(0,-.049f,.220f),BV(0,-.085f,.297f)};
        var hx=new[]{.103f,.163f,.177f,.152f,.111f,.076f};var hy=new[]{.126f,.168f,.171f,.130f,.087f,.052f};
        BContour(skull,"Sloped avian cranium",skin,hc,hx,hy,21,.73f,2);
        BSub(skull,"Carbon keratin hooked maxilla",hoof,.83f,BP(0,-.067f,.226f,.10f),BP(0,-.074f,.315f,.087f),BP(0,-.108f,.399f,.072f),BP(0,-.161f,.44f,.047f),BP(0,-.220f,.433f,.020f),BP(0,-.242f,.416f,.002f));
        BSub(skull,"Raised beak ridge",nail,.47f,BP(0,-.019f,.273f,.046f),BP(0,-.024f,.318f,.038f),BP(0,-.054f,.38f,.026f),BP(0,-.1f,.426f,.012f),BP(0,-.155f,.446f,.002f));
        BSub(skull,"Upper dark palate",black,.29f,BP(0,-.139f,.089f,.092f),BP(0,-.145f,.186f,.099f),BP(0,-.151f,.293f,.079f),BP(0,-.18f,.388f,.043f));
        jaw=Joint(skull,"Hinged lower keratin beak",BV(0,-.117f,.074f));
        BSub(jaw,"Narrow lower mandible",nail,.59f,BP(0,-.021f,-.059f,.112f),BP(0,-.032f,.037f,.111f),BP(0,-.066f,.134f,.090f),BP(0,-.074f,.223f,.065f),BP(0,-.082f,.296f,.035f),BP(0,-.084f,.350f,.002f));
        BSub(jaw,"Tongue in gape",mouth,.20f,BP(0,-.005f,-.014f,.081f),BP(0,-.03f,.085f,.073f),BP(0,-.048f,.170f,.045f),BP(0,-.062f,.253f,.009f));
        var cf=BBatches(crest.Length);var cheeks=BBatches(down.Length);
        for(int s=-1;s<=1;s+=2)
        {
            BSub(skull,"Sunken orbit",black,.76f,BP(s*.153f,-.010f,.124f,.034f),BP(s*.174f,.016f,.076f,.063f),BP(s*.161f,.026f,.018f,.049f),BP(s*.148f,.027f,-.028f,.006f));
            BSub(skull,"Golden predatory iris",eye,.88f,BP(s*.20f,.016f,.091f,.005f),BP(s*.198f,.024f,.066f,.029f),BP(s*.196f,.025f,.036f,.011f));
            BSub(skull,"Pinpoint pupil",black,.63f,BP(s*.224f,.030f,.069f,.003f),BP(s*.227f,.020f,.069f,.009f),BP(s*.223f,.008f,.070f,.003f));
            BSub(skull,"Iris glint",glint,.94f,BP(s*.227f,.024f,.074f,.003f),BP(s*.233f,.026f,.075f,.005f),BP(s*.229f,.028f,.074f,.002f));
            BSub(skull,"Rigid orbital ridge",skin,.58f,BP(s*.143f,.015f,.155f,.02f),BP(s*.165f,.049f,.10f,.051f),BP(s*.179f,.073f,.032f,.041f),BP(s*.164f,.088f,-.03f,.015f));
            BSub(skull,"Nostril in beak root",black,.48f,BP(s*.074f,-.045f,.288f,.004f),BP(s*.091f,-.040f,.271f,.019f),BP(s*.099f,-.036f,.25f,.008f));
            for(int i=0;i<4;i++)for(int j=0;j<5;j++){
                float u=j/4f;
                Vector3 p=BV(s*(.114f+.051f*Mathf.Sin(2.4f*u)+.003f*i),-.083f+i*.043f+.040f*u,.164f-u*.222f-.016f*i);
                Vector3 n=BV(s*.98f,-.16f+.16f*i,.21f).normalized;
                BFeather(cheeks[BPick(i*77+j*34+428+s*12,down.Length)],p,n,BV(s*.40f,-.25f-i*.040f,-.98f),.136f+.072f*u,.060f,.026f,i*66+j*14+s*7);
            }
            for(int j=0;j<7;j++){
                float f=j/6f;
                Vector3 p=BV(s*(.017f+.088f*f),.098f+.043f*Mathf.Sin(2.5f*f),.208f-.295f*f);
                BFeather(cf[BPick(j*31+91+s*19,crest.Length)],p,BV(s*.36f,1,.18f),BV(s*(.07f+.54f*f),.52f-.17f*f,-.87f),.128f+.176f*Mathf.Sin(f*1.72f),.054f+.022f*f,.035f+f*.02f,j*52+s*47+712);
            }
        }
        BFlush(skull,"Pale facial masking feathers",cheeks,down);
        BFlush(skull,"Low rust crest with swept jagged quills",cf,crest);
        BLeg(-1,skin,hoof,nail,pale,down,snake);
        BLeg(1,skin,hoof,nail,pale,down,snake);
    }
    void BLeg(int side,Material skin,Material claws,Material horn,Material pale,Material[] plumage,Material[] scales)
    {
        var pivot=Joint(body,side<0?"B_LeftHip":"B_RightHip",BV(side*.288f,.957f,.034f));limbs.Add(pivot);
        var h=new[]{BV(-side*.076f,.105f,-.065f),BV(side*.018f,.010f,-.056f),BV(side*.105f,-.15f,-.118f),BV(side*.123f,-.286f,-.153f),BV(side*.131f,-.415f,-.209f)};
        var x=new[]{.154f,.166f,.154f,.128f,.096f};var y=new[]{.186f,.176f,.169f,.141f,.112f};
        BContour(pivot,"Avian haunch and tibiotarsus",skin,h,x,y,18);
        var gait=BBatches(plumage.Length);
        for(int j=0;j<9;j++)for(int k=0;k<4;k++){
            float a=j*6.283185f/9;Vector3 n=BV(Mathf.Cos(a),0,Mathf.Sin(a));
            Vector3 p=BV(side*(.045f+.022f*k)+.118f*n.x,-.039f-k*.074f,-.116f+.123f*n.z);
            BFeather(gait[BPick(j*72+k*41+12,plumage.Length)],p,n,BV(side*.22f,-.86f,-.37f),.14f+.048f*BJ(j*59+k*14),.080f,.023f,j*36+k*52+side*7);
        }
        BFlush(pivot,"Layered thigh feather skirts",gait,plumage);
        var knee=Joint(pivot,side<0?"B_LeftKnee":"B_RightKnee",h[h.Length-1]);
        var shin=new[]{BV(0,.066f,-.028f),BV(side*.013f,-.027f,.005f),BV(side*.018f,-.118f,.038f),BV(side*.029f,-.209f,.091f),BV(side*.042f,-.291f,.150f),BV(side*.047f,-.362f,.205f),BV(side*.051f,-.418f,.271f),BV(side*.055f,-.475f,.35f)};
        var sx=new[]{.092f,.099f,.089f,.074f,.064f,.066f,.075f,.087f};var sy=new[]{.104f,.105f,.091f,.080f,.063f,.060f,.075f,.068f};
        BContour(knee,"Angled bare hock and ankle",pale,shin,sx,sy,19,.78f,2.4f);
        BScaleRows(knee,"Overlapped leg scutes",scales,shin,sx,sy,12,0,6.28318f,1.31f,.011f,337+side);
        var foot=Joint(knee,side<0?"B_LeftFoot":"B_RightFoot",shin[shin.Length-1]);
        Vector3 ankle=Vector3.zero;
        for(int i=-1;i<=1;i++)
        {
            float a=i*.128f, z=ankle.z+.258f-.033f*Mathf.Abs(i);
            BSub(foot,"Grounded four-jointed forward digit",pale,.76f,
                BP(ankle.x+a*.29f,ankle.y-.003f,ankle.z-.032f,.045f),
                BP(ankle.x+a*.68f,ankle.y-.012f,ankle.z+.073f,.050f),
                BP(ankle.x+a,ankle.y-.022f,z-.091f,.044f),
                BP(ankle.x+a*1.14f,ankle.y-.035f,z-.027f,.036f),
                BP(ankle.x+a*1.19f,ankle.y-.038f,z+.028f,.028f));
            BSub(foot,"Hooked forward talon",claws,.88f,
                BP(ankle.x+a*1.14f,ankle.y-.026f,z-.011f,.032f),
                BP(ankle.x+a*1.18f,ankle.y-.002f,z+.046f,.031f),
                BP(ankle.x+a*1.22f,ankle.y-.015f,z+.095f,.023f),
                BP(ankle.x+a*1.22f,ankle.y-.052f,z+.126f,.015f),
                BP(ankle.x+a*1.21f,ankle.y-.066f,z+.124f,.002f));
            BSub(foot,"Patinated talon cutting ridge",horn,.49f,
                BP(ankle.x+a*1.18f,ankle.y+.023f,z+.023f,.015f),
                BP(ankle.x+a*1.2f,ankle.y+.021f,z+.059f,.013f),
                BP(ankle.x+a*1.22f,ankle.y-.005f,z+.091f,.003f));
            for(int q=0;q<4;q++){
                float v=q/4f,pz=Mathf.Lerp(ankle.z+.035f,z+.006f,v);float px=ankle.x+a*Mathf.Lerp(.51f,1.17f,v);
                var b=new BB();
                BScale(b,BV(px,ankle.y+.016f-.030f*v,pz),Vector3.up,Vector3.forward,.054f,.059f,.013f,q*43+side*11+i*63);
                BSend(foot,"Toe segment worn scales",b,pale);
            }
        }
        BSub(foot,"Rear hallux gripping the floor",pale,.79f,BP(ankle.x-side*.029f,ankle.y-.003f,ankle.z+.043f,.044f),BP(ankle.x-side*.096f,ankle.y-.019f,ankle.z-.063f,.041f),BP(ankle.x-side*.126f,ankle.y-.025f,ankle.z-.119f,.028f));
        BSub(foot,"Hallux hook",claws,.92f,BP(ankle.x-side*.127f,ankle.y-.024f,ankle.z-.109f,.029f),BP(ankle.x-side*.156f,ankle.y-.009f,ankle.z-.155f,.023f),BP(ankle.x-side*.167f,ankle.y-.063f,ankle.z-.184f,.003f));
    }
}

// Render-only two-bone gait for the live, fitted basilisk. Uses world-space support
// anchors for the authored talons; no transforms that own gameplay contacts are touched.
internal sealed class BasiliskGroundedWalk
{
    internal static readonly Vector3 Sole = new Vector3(0f, -.066f, .162f);
    readonly Transform _model;
    readonly Leg[] _legs;
    readonly RaycastHit[] _floorHits = new RaycastHit[16];
    Vector3 _previous;
    int _swing = -1, _next;
    float _travel, _phase;
    bool _warmed, _settling, _stepped, _pivot;
    Contact _from, _to;
    const float MaxSlope = .68f;

    struct Contact
    {
        public Vector3 point;
        public Quaternion rotation;
    }

    sealed class Leg
    {
        public Transform hip, hock, foot;
        public Vector3 restSole, upper, lower;
        public Quaternion hipBasis, hockBasis, footBasis;
        public Contact planted;
    }

    internal BasiliskGroundedWalk(Transform model, Transform leftHip, Transform rightHip)
    {
        _model = model;
        _legs = new[] { Make(leftHip, "B_Left"), Make(rightHip, "B_Right") };
        _previous = model.position;
    }

    Leg Make(Transform hip, string prefix)
    {
        var hock = hip != null ? hip.Find(prefix + "Knee") : null;
        var foot = hock != null ? hock.Find(prefix + "Foot") : null;
        if (foot == null) throw new System.InvalidOperationException("Missing basilisk visual hock/talon pivot: " + prefix);
        var inv = Quaternion.Inverse(_model.rotation);
        return new Leg {
            hip = hip, hock = hock, foot = foot,
            restSole = _model.InverseTransformPoint(foot.TransformPoint(Sole)),
            upper = _model.InverseTransformVector(hock.position - hip.position),
            lower = _model.InverseTransformVector(foot.position - hock.position),
            hipBasis = inv * hip.rotation, hockBasis = inv * hock.rotation, footBasis = inv * foot.rotation,
        };
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    Vector3 RestPoint(Leg leg) => _model.TransformPoint(leg.restSole);
    Quaternion RestRotation(Leg leg) => _model.rotation * leg.footBasis;

    // F2 floor or positioned static slope. Exclude our own body, enemies, player, triggers
    // and rigid loot. A missing support is not a request to modify the floor or monster root.
    bool Ground(Leg leg, Vector3 near, out Contact result)
    {
        result = default;
        var origin = new Vector3(near.x, _model.position.y + .26f, near.z);
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, _floorHits, .53f, ~0,
            QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var hit = _floorHits[i];
            var c = hit.collider;
            if (c == null || c.attachedRigidbody != null || hit.normal.y < MaxSlope || hit.distance >= closest ||
                c.transform.IsChildOf(_model.parent) ||
                c.GetComponentInParent<Podz.Monster>() != null || c.GetComponentInParent<Podz.PlayerRig>() != null)
                continue;
            closest = hit.distance;
            result.point = hit.point + Vector3.up * .003f;
            result.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * RestRotation(leg);
        }
        // If the buffer filled, an unreported closer surface could exist, so don't manufacture a contact.
        return n < _floorHits.Length && closest < float.PositiveInfinity;
    }

    Contact Neutral(Leg leg)
    {
        var rest = RestPoint(leg);
        return Ground(leg, rest, out Contact c) ? c : new Contact { point = rest, rotation = RestRotation(leg) };
    }

    void Reset()
    {
        _swing = -1;
        _next = 0;
        _phase = _travel = 0f;
        _settling = _stepped = _pivot = false;
        foreach (var l in _legs)
        {
            l.planted = Neutral(l);
            Pose(l, l.planted);
        }
        _warmed = true;
    }

    void Pose(Leg leg, Contact contact)
    {
        // The modeled ankle-to-sole offset stays fixed when its bone keeps the foot flat.
        var ankle = contact.point - contact.rotation * Vector3.Scale(Sole, leg.foot.lossyScale);
        var h = leg.hip.position;
        var requested = ankle - h;
        if (requested.sqrMagnitude < 1e-8f) return;
        var upper = _model.TransformVector(leg.upper);
        var lower = _model.TransformVector(leg.lower);
        float a = upper.magnitude, b = lower.magnitude;
        if (a < .05f || b < .05f) return;
        float len = Mathf.Clamp(requested.magnitude, Mathf.Abs(a - b) + .002f, a + b - .002f);
        var axis = requested.normalized;
        // The authored hock points back relative to the hip-to-talon line.
        var fold = Vector3.ProjectOnPlane(upper, axis);
        if (fold.sqrMagnitude < 1e-6f) fold = Vector3.ProjectOnPlane(-_model.forward, axis);
        if (fold.sqrMagnitude < 1e-6f) return;
        float along = (a * a - b * b + len * len) / (2f * len);
        float rise = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        var knee = h + axis * along + fold.normalized * rise;
        leg.hip.rotation = Quaternion.FromToRotation(upper, knee - h) * _model.rotation * leg.hipBasis;
        leg.hock.rotation = Quaternion.FromToRotation(lower, h + axis * len - leg.hock.position) *
            _model.rotation * leg.hockBasis;
        leg.foot.rotation = contact.rotation;
    }

    bool StartStep(bool turning, Vector3 direction, float span)
    {
        var l = _legs[_next];
        var rest = RestPoint(l);
        // Keep a bounded, ordinary step. At a platform lip shorten the step rather than
        // floating a foot over a missing surface. The other talon remains planted.
        bool valid = false;
        float lead = turning ? 0f : span * .63f;
        for (int i = 0; i < 4; i++)
        {
            var at = rest + direction * (lead * (1f - i / 3f));
            var h = l.hip.position;
            if (Flat(at - h).sqrMagnitude > span * span) continue;
            if (!Ground(l, at, out _to)) continue;
            if ((at - _legs[1 - _next].planted.point).sqrMagnitude < .15f * .15f) continue;
            valid = true;
            break;
        }
        if (!valid) return false;
        _from = l.planted;
        _swing = _next;
        _phase = 0f;
        _settling = _pivot = turning;
        _stepped = true;
        return true;
    }

    void FinishStep()
    {
        _legs[_swing].planted = _to;
        _next = 1 - _swing;
        _phase = _travel = 0f;
        _swing = -1;
        _settling = _pivot = false;
    }

    internal void SettleBeforeSleeping(float dt)
    {
        if (_swing >= 0) Update(false, dt);
    }

    internal void Update(bool locomotion, float dt)
    {
        if (dt <= 0f) return;
        var root = _model.position;
        var offset = root - _previous;
        _previous = root;
        float dist = Flat(offset).magnitude;
        if (!_warmed || dist > .45f || Mathf.Abs(offset.y) > .27f) Reset();

        float scale = Mathf.Max(.20f, Mathf.Abs(_model.lossyScale.y));
        float span = .85f * scale;
        bool advancing = locomotion && dist > dt * .044f && dist < .45f;
        if (advancing) _travel += dist;
        if (_swing < 0 && advancing && (!_stepped || _travel >= span * .13f))
            StartStep(false, Flat(offset).normalized, span);
        else if (_swing < 0 && !advancing && locomotion &&
            Quaternion.Angle(_legs[_next].planted.rotation, RestRotation(_legs[_next])) >= 25f)
            StartStep(true, Vector3.zero, span);
        else if (_swing < 0 && !advancing && !locomotion)
            _stepped = false;

        if (_swing >= 0)
        {
            var leg = _legs[_swing];
            if (!_settling && !advancing)
            {
                // A windup, turn or obstacle stops root translation. Lower the one
                // airborne foot beneath itself; never walk in place or lift the support.
                var sol = leg.foot.TransformPoint(Sole);
                _from = new Contact { point = sol, rotation = leg.foot.rotation };
                _to = Ground(leg, sol, out Contact landing) ? landing : Neutral(leg);
                _phase = 0f;
                _settling = true;
            }
            _phase = Mathf.Min(1f, _phase + (_settling ? dt / .145f : dist / (span * .37f)));
            float ease = Mathf.SmoothStep(0f, 1f, _phase);
            var airborne = new Contact {
                point = Vector3.Lerp(_from.point, _to.point, ease),
                rotation = Quaternion.Slerp(_from.rotation, _to.rotation, ease),
            };
            if (!_settling || _pivot)
                airborne.point.y += Mathf.Sin(_phase * Mathf.PI) * ((_pivot ? .066f : .145f) * scale);
            Pose(_legs[1 - _swing], _legs[1 - _swing].planted);
            Pose(leg, airborne);
            if (_phase >= 1f) FinishStep();
            return;
        }
        foreach (var leg in _legs) Pose(leg, leg.planted);
    }
}
