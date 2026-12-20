using UnityEngine;
using System.Collections.Generic;

public partial class MonsterPreviewGallery
{
    static Vector3 K(float x,float y,float z) => new Vector3(x,y,z);

    // Ring: Y, horizontal radius, depth radius, forward offset. Broad curves, short bevels and real ridges.
    Mesh KLoft(string label, float[][] r, int sides=12, float curve=.76f, float angle=0f)
    {
        var v=new List<Vector3>(r.Length*sides+2); var uv=new List<Vector2>(); var tris=new List<int>();
        for(int j=0;j<r.Length;j++) for(int i=0;i<sides;i++)
        {
            float t=(i+angle)*Mathf.PI*2/sides;
            float x=Mathf.Cos(t), z=Mathf.Sin(t);
            v.Add(K(Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),curve)*r[j][1],r[j][0],
                    Mathf.Sign(z)*Mathf.Pow(Mathf.Abs(z),curve)*r[j][2]+r[j][3]));
            uv.Add(new Vector2(i/(float)sides,j/(float)(r.Length-1)));
        }
        for(int j=0;j<r.Length-1;j++) for(int i=0;i<sides;i++)
        {
            int a=j*sides+i,b=j*sides+(i+1)%sides,c=b+sides,d=a+sides;
            tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(b);
        }
        int bottom=v.Count; v.Add(K(0,r[0][0],r[0][3])); uv.Add(Vector2.one*.5f);
        int top=v.Count; v.Add(K(0,r[r.Length-1][0],r[r.Length-1][3])); uv.Add(Vector2.one*.5f);
        for(int i=0;i<sides;i++)
        {
            int n=(i+1)%sides, q=(r.Length-1)*sides;
            tris.Add(bottom); tris.Add(i); tris.Add(n);
            tris.Add(top); tris.Add(q+n); tris.Add(q+i);
        }
        var m=new Mesh {name=label,vertices=v.ToArray(),uv=uv.ToArray(),triangles=tris.ToArray()};
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }
    static float[] KR(float y,float rx,float rz,float z=0)=>new []{y,rx,rz,z};
    Transform KPlate(Transform target,string label,Vector3 position,Material mat,float[][] rings,int sides=12,float curve=.76f,float angle=0f)
        => Part(target,label,KLoft(label,rings,sides,curve,angle),position,Vector3.one,mat);
    void KStud(Transform target,Vector3 p,float w,Material mat)
        => Part(target,"Peened rivet",KLoft("Peened rivet head",new []{KR(-.32f,.38f,.38f),KR(-.1f,.49f,.49f),KR(.16f,.44f,.44f),KR(.27f,.25f,.25f)},8,1f),
            p,K(w,w,w),mat,K(90,0,0));
    void KStrip(Transform parent,string label,Vector3[] points,float radius,Material mat)
    {
        for(int i=0;i+1<points.Length;i++) Limb(parent,label,points[i],points[i+1],radius,mat);
    }
    // Solid folded steel polygon. A raised face center produces planes without spherical caps.
    void KShell(Transform parent,string label,Material mat,Vector3 peak,float thickness,params Vector3[] source)
    {
        var p=(Vector3[])source.Clone();
        if (Vector3.Cross(p[1]-p[0],p[2]-p[0]).z<0) System.Array.Reverse(p);
        var v=new List<Vector3>(); var t=new List<int>();
        void Tri(Vector3 a,Vector3 b,Vector3 c) { t.Add(v.Count); v.Add(a); t.Add(v.Count); v.Add(b); t.Add(v.Count); v.Add(c); }
        var depth=K(0,0,thickness);
        for(int i=0;i<p.Length;i++){
            int n=(i+1)%p.Length;
            Tri(peak,p[i],p[n]); Tri(peak-depth,p[n]-depth,p[i]-depth);
            Tri(p[i],p[i]-depth,p[n]-depth); Tri(p[i],p[n]-depth,p[n]);
        }
        var m=new Mesh {name=label,vertices=v.ToArray(),triangles=t.ToArray()};
        m.RecalculateNormals(); m.RecalculateBounds();
        Part(parent,label,m,Vector3.zero,Vector3.one,mat);
    }
    void KPlume(Transform pivot)
    {
        var red=Mat("8B393A",.03f); var crimson=Mat("B35449",.02f); var shadow=Mat("522C36",.04f);
        KPlate(pivot,"Recessed crest comb",K(0,.438f,-.062f),Mat("747B88",.45f),
            new[]{KR(-.02f,.032f,.037f),KR(.01f,.042f,.051f),KR(.023f,.031f,.033f)},8,.68f);
        var knots=new []{K(0,.451f,-.075f),K(0,.553f,-.114f),K(-.020f,.584f,-.203f),
                 K(-.054f,.548f,-.317f),K(-.099f,.473f,-.405f),K(-.135f,.350f,-.465f),
                 K(-.178f,.204f,-.493f),K(-.241f,.095f,-.478f),K(-.267f,.053f,-.437f)};
        var width=new []{.027f,.051f,.059f,.062f,.068f,.061f,.047f,.026f,.001f};
        for(int strand=-3;strand<=3;strand++)
        {
            var v=new List<Vector3>(); var t=new List<int>(); int n=5;
            for(int j=0;j<knots.Length;j++){
                var tangent=(knots[Mathf.Min(j+1,knots.Length-1)]-knots[Mathf.Max(j-1,0)]).normalized;
                var side=Vector3.Cross(tangent,Vector3.forward).normalized;
                if(side.sqrMagnitude<.1f) side=Vector3.right;
                if(Vector3.Dot(side,Vector3.right)<0) side=-side;
                var normal=Vector3.Cross(tangent,side).normalized;
                float r=width[j];
                var center=knots[j]+side*(r*strand*.31f)+normal*(.009f*Mathf.Cos(strand*1.21f))+
                    K(0,(j/8f)*(strand*.006f),Mathf.Abs(strand)*.002f);
                for(int i=0;i<n;i++){
                    var a=i*Mathf.PI*2/n;
                    v.Add(center+side*(Mathf.Cos(a)*r*(strand==0?.69f:.29f))+normal*(Mathf.Sin(a)*r*(strand==0?.59f:.34f)));
                }
            }
            for(int j=0;j<knots.Length-1;j++) for(int i=0;i<n;i++){
                int a=j*n+i,b=j*n+(i+1)%n,c=b+n,d=a+n;
                t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d);
            }
            var m=new Mesh {name="Sweeping rust-red crest",vertices=v.ToArray(),triangles=t.ToArray()};
            m.RecalculateNormals(); m.RecalculateBounds();
            Part(pivot,"Flowing horsehair crest",m,Vector3.zero,Vector3.one,strand==0?shadow:strand%3==0?crimson:red);
        }
    }

    void BuildArmor()
    {
        var gaitAnkles = new Transform[2];
        var steel=Mat("8C9FB0",.45f); var lead=Mat("526578",.43f); var edge=Mat("BBC8CF",.54f);
        var tempered=Mat("6C8299",.49f); var black=Mat("202631",.08f); var mail=Mat("424A58",.28f);
        var suede=Mat("513D45"); var khaki=Mat("5A4247"); var fold=Mat("44333C"); var linen=Mat("775956");
        var leather=Mat("292326"); var strap=Mat("51423D"); var bronze=Mat("A58A6E",.42f);
        var blade=Mat("C5CDD2",.58f); var bladeShade=Mat("7F92A2",.51f);
        // Steel takes the silhouette, not the arming garment or individual ornaments.
        KPlate(body,"Black arming garment recessed under the harness",K(0,0,-.013f),black,new[]{KR(.812f,.177f,.106f),KR(.939f,.211f,.131f),KR(1.158f,.188f,.14f),KR(1.386f,.264f,.16f),KR(1.522f,.289f,.154f),KR(1.607f,.141f,.107f)},12,.72f,.5f);
        KPlate(body,"One continuous tapered cuirass forging",K(0,0,-.005f),steel,new[]{KR(1.026f,.177f,.113f),KR(1.079f,.188f,.144f),KR(1.264f,.224f,.184f),KR(1.428f,.276f,.185f),KR(1.526f,.314f,.16f),KR(1.58f,.26f,.13f),KR(1.621f,.117f,.098f)},14,.66f,.5f);
        KShell(body,"Continuous fluted breast volume",steel,K(0,1.444f,.243f),.148f,
            K(-.177f,1.068f,.093f),K(.177f,1.068f,.093f),K(.232f,1.307f,.118f),K(.296f,1.512f,.09f),K(.249f,1.565f,.093f),K(.121f,1.594f,.108f),K(0,1.559f,.172f),K(-.121f,1.594f,.108f),K(-.249f,1.565f,.093f),K(-.296f,1.512f,.09f),K(-.232f,1.307f,.118f));
        KPlate(body,"Lapped high standing gorget",K(0,0,-.007f),lead,new[]{KR(1.57f,.157f,.120f),KR(1.604f,.136f,.133f),KR(1.666f,.121f,.107f),KR(1.691f,.104f,.088f)},10,.69f);
        for(int j=0;j<4;j++)
        {
            float y=1.096f-j*.065f, w=.185f+j*.050f, d=.151f+j*.018f;
            KPlate(body,"Flared overlapping enclosed waist lame",K(0,y,-.007f),j%2==0?steel:lead,new[]{KR(-.07f,w+.030f,d),KR(-.046f,w+.064f,d+.027f),KR(.027f,w,d)},12,.58f,.5f);
            KShell(body,"Pointed rolled front skirt edge",j%2==0?lead:steel,K(0,y-.02f,d+.035f),.055f,
               K(-w,y-.040f,d*.68f),K(-w*.26f,y-.069f,d+.007f),K(0,y-.085f,d+.021f),K(w*.26f,y-.069f,d+.007f),K(w,y-.04f,d*.68f),K(w*.71f,y+.005f,d*.79f),K(0,y+.024f,d+.012f),K(-w*.71f,y+.005f,d*.79f));
        }
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*.20f;
            KShell(body,"Split pointed tasset under skirt",tempered,K(x,.762f,.205f),.055f,
              K(x-.16f,.853f,.168f),K(x-.125f,.701f,.163f),K(x-.052f,.624f,.145f),K(x+.070f,.626f,.147f),
              K(x+.139f,.723f,.161f),K(x+.154f,.844f,.164f),K(x+.087f,.887f,.190f),K(x-.088f,.896f,.190f));
            for(int j=0;j<2;j++) KStud(body,K(x+(j-.5f)*.159f,.837f,.206f),.012f,bronze);
        }
        // Separate hip / knee pivots. Fabric hangs on thighs; steel flutes and couters stay with the bone they protect.
        for(int s=-1;s<=1;s+=2)
        {
            var hip=Joint(body,s<0?"K_LeftHip":"K_RightHip",K(s*.137f,.954f,0)); limbs.Add(hip);
            hip.localRotation=Quaternion.Euler(s<0?-3:4,0,s*4);
            KPlate(hip,"Tapered upper cuisse",K(0,0,0),lead,new[]{KR(-.437f,.078f,.080f),KR(-.341f,.097f,.092f),KR(-.136f,.113f,.124f,.006f),KR(-.021f,.118f,.112f),KR(.039f,.094f,.085f)},10,.66f,.5f);
            KShell(hip,"Folded lower thigh plate",steel,K(0,-.265f,.141f),.078f,
              K(-.099f,-.200f,.070f),K(-.071f,-.356f,.079f),K(0,-.429f,.107f),K(.071f,-.356f,.079f),K(.099f,-.200f,.070f),K(.057f,-.155f,.1f),K(-.057f,-.155f,.1f));
            var knee=Joint(hip,s<0?"K_LeftKnee":"K_RightKnee",K(0,-.419f,.018f));
            KShell(knee,"Angular pinched poleyn",steel,K(0,.01f,.152f),.095f,
               K(-.105f,.013f,.064f),K(-.039f,-.098f,.094f),K(.044f,-.097f,.090f),K(.108f,.018f,.062f),K(.070f,.075f,.090f),K(-.073f,.072f,.090f));
            KShell(knee,"Narrow swept side wing of the knee",lead,K(s*.104f,.01f,.093f),.072f,
               K(s*.056f,-.069f,.059f),K(s*.137f,-.042f,.049f),K(s*.165f,.056f,.038f),K(s*.103f,.068f,.043f),K(s*.068f,.036f,.077f));
            KPlate(knee,"Long tapered steel greave",K(0,0,-.005f),steel,new[]{KR(-.434f,.058f,.067f),KR(-.386f,.066f,.071f),KR(-.298f,.073f,.078f),KR(-.178f,.093f,.092f),KR(-.106f,.081f,.077f),KR(-.075f,.067f,.061f)},10,.64f);
            KShell(knee,"Full-height folded greave flute",lead,K(0,-.259f,.109f),.066f,
              K(-.041f,-.413f,.054f),K(0,-.434f,.073f),K(.041f,-.414f,.053f),K(.062f,-.117f,.064f),K(0,-.078f,.086f),K(-.062f,-.117f,.064f));
            var foot=Joint(knee,"Armored foot",K(0,-.414f,0));
            gaitAnkles[s<0?0:1]=foot;
            foot.localRotation=Quaternion.Euler(0,s*9,0);
            KPlate(foot,"Leather insole and cupped heel",K(0,0,.060f),leather,new[]{KR(-.076f,.083f,.138f,.016f),KR(-.057f,.094f,.160f,.018f),KR(.022f,.084f,.126f),KR(.052f,.068f,.091f,-.029f)},14,.63f,.5f);
            for(int i=0;i<6;i++) 
            {
                float k=i*.033f,w=.09f-i*.004f,h=.054f-i*.008f;
                KPlate(foot,"Articulated sabaton toe plate",K(0,-.016f,.023f+k),i%2==0?steel:lead,new[]{KR(-.043f,w,.030f),KR(h*.32f,w,.036f),KR(h,w*.63f,.026f,-.008f)},10,.64f,.5f);
            }
        }
        for(int s=-1;s<=1;s+=2)
        {
            var arm=Joint(body,s<0?"K_LeftShoulder":"K_RightShoulder",K(s*.293f,1.505f,0)); limbs.Add(arm);
            arm.localRotation=Quaternion.Euler(s<0?-5:-9,0,s*11);
            KPlate(arm,"Interior shoulder and black shoulder gusset",K(s*.086f,-.05f,-.018f),lead,new[]{KR(-.146f,.134f,.119f),KR(-.073f,.177f,.160f),KR(.018f,.202f,.147f),KR(.073f,.154f,.107f),KR(.104f,.107f,.087f)},10,.68f,.5f);
            KShell(arm,"Broad folded and swept shoulder plate",steel,K(s*.130f,.081f,.154f),.270f,
                K(s*-.12f,.119f,.054f),K(s*.011f,.175f,.071f),K(s*.168f,.132f,.052f),K(s*.298f,.093f,.006f),K(s*.296f,-.003f,.025f),
                K(s*.221f,-.076f,.10f),K(s*.066f,-.096f,.137f),K(s*-.069f,-.070f,.126f));
            for(int j=0;j<3;j++)
            {
                float y=-.083f-j*.056f, x=.215f-j*.031f;
                KShell(arm,"Wing-shaped overlapping pauldron lame",j==0?tempered:j%2==0?lead:steel,K(s*.119f,y,.154f),.196f-j*.018f,
                   K(s*-.064f,y+.038f,.093f),K(s*.090f,y+.044f,.137f),K(s*x,y+.032f,.076f),K(s*(x+.035f),y-.041f,.029f),K(s*.103f,y-.054f,.110f),K(s*-.056f,y-.048f,.104f));
            }
            KPlate(arm,"Slim upper-arm rerebrace",K(s*.058f,0,-.007f),lead,new[]{KR(-.303f,.069f,.063f),KR(-.252f,.075f,.077f),KR(-.14f,.077f,.088f),KR(-.066f,.070f,.081f)},10,.68f,.5f);
            var elbow=Joint(arm,s<0?"K_LeftElbow":"K_RightElbow",K(s*.056f,-.307f,.015f));
            elbow.localRotation=Quaternion.Euler(s<0?-9:-27,0,0);
            KPlate(elbow,"Beneath recessed elbow flex plate",K(0,0,0),black,new[]{KR(-.069f,.058f,.053f),KR(-.023f,.070f,.066f),KR(.039f,.065f,.061f)},10);
            KShell(elbow,"Folded angular couter",steel,K(s*.019f,.007f,.094f),.079f,
                K(-.082f,.043f,.038f),K(-.066f,-.061f,.063f),K(.062f,-.069f,.057f),K(.09f,.037f,.043f),K(s*.02f,.078f,.053f));
            KPlate(elbow,"Sharply tapered full-length vambrace",K(0,0,-.005f),steel,new[]{KR(-.321f,.050f,.050f),KR(-.287f,.056f,.054f),KR(-.179f,.073f,.067f),KR(-.100f,.082f,.088f),KR(-.061f,.070f,.069f)},9,.66f,.5f);
            KShell(elbow,"Vambrace front fold",lead,K(0,-.153f,.098f),.052f,
              K(-.047f,-.295f,.05f),K(.045f,-.295f,.051f),K(.063f,-.085f,.06f),K(0,-.056f,.078f),K(-.063f,-.085f,.06f));
            var hand=Joint(elbow,s<0?"K_LeftGauntlet":"K_RightGauntlet",K(0,-.323f,.015f));
            KPlate(hand,"Leather fingers and fitted articulated steel gauntlet",K(0,0,0),black,new[]{KR(-.078f,.044f,.054f,.012f),KR(-.044f,.059f,.066f,.013f),KR(.038f,.062f,.063f),KR(.053f,.059f,.055f)},12,.58f,.5f);
            for(int i=0;i<4;i++) Part(hand,"Overlapping knuckle scale",Box,K((i-1.5f)*.027f,-.037f,.068f),K(.025f,.048f,.017f),i%2==0?steel:lead,K(13,0,0));
            KShell(hand,"Pointed lapped gauntlet cuff",steel,K(0,.039f,.072f),.116f,
                K(-.058f,-.039f,.047f),K(.060f,-.040f,.045f),K(.058f,.079f,.053f),K(0,.094f,.062f),K(-.056f,.075f,.053f));
            if(s>0)
            {
                weapon=Joint(hand,"K_SwordGrip",K(0,-.011f,.057f));
                weapon.localRotation=Quaternion.Euler(132,0,-14);
                KPlate(weapon,"Wire-wrapped oval grip",K(0,0,0),leather,new[]{KR(-.101f,.029f,.028f),KR(-.085f,.034f,.033f),KR(.070f,.035f,.033f),KR(.091f,.029f,.028f)},10,.93f);
                for(int i=0;i<7;i++) KPlate(weapon,"Braided grip collar",K(0,-.077f+i*.021f,0),strap,new[]{KR(-.007f,.035f,.035f),KR(.006f,.034f,.033f)},8);
                KPlate(weapon,"Wheel pommel",K(0,-.131f,0),lead,new[]{KR(-.041f,.029f,.019f),KR(-.03f,.062f,.024f),KR(.008f,.061f,.027f),KR(.037f,.038f,.025f)},12,.78f);
                KStrip(weapon,"Wrought swept crossguard",new []{K(-.181f,.074f,0),K(-.111f,.126f,0),K(0,.132f,0),K(.114f,.125f,0),K(.179f,.073f,0)},.054f,lead);
                KPlate(weapon,"Hand-and-a-half sword diamond blade",K(0,0,0),blade,new[]{KR(.133f,.063f,.027f),KR(.194f,.055f,.025f),KR(.756f,.041f,.019f),KR(.916f,.023f,.012f),KR(1.043f,.002f,.002f)},4,1f);
                KStrip(weapon,"Long narrow fuller",new[]{K(0,.211f,.026f),K(0,.544f,.021f),K(0,.817f,.016f)},.014f,bladeShade);
            }
        }
        head=Joint(body,"K_RemovableVisoredBascinet",K(0,1.682f,-.013f));
        KPlate(head,"Recessed black neck",K(0,0,-.013f),black,new[]{KR(-.061f,.101f,.081f),KR(.067f,.137f,.106f),KR(.196f,.132f,.087f)},10,.86f);
        KPlate(head,"Taller ridged back of the helmet",K(0,0,-.047f),steel,new[]{KR(.035f,.09f,.10f),KR(.084f,.126f,.123f),KR(.256f,.138f,.125f),KR(.348f,.115f,.112f,-.007f),KR(.436f,.069f,.077f,-.018f),KR(.462f,.010f,.029f,-.026f)},12,.80f);
        KShell(head,"Shadow inside the narrow eye slot",black,K(0,.240f,.124f),.053f,
            K(-.125f,.268f,.072f),K(-.119f,.204f,.088f),K(-.052f,.197f,.126f),K(.052f,.197f,.126f),K(.119f,.204f,.088f),K(.125f,.268f,.072f),K(0,.279f,.114f));
        KShell(head,"Pointed severe upper brow and crest",steel,K(0,.317f,.147f),.172f,
            K(-.129f,.267f,.054f),K(-.064f,.254f,.115f),K(0,.235f,.166f),K(.064f,.254f,.115f),K(.129f,.267f,.054f),K(.123f,.365f,.015f),K(.069f,.431f,.002f),K(0,.494f,-.001f),K(-.069f,.431f,.002f),K(-.123f,.365f,.015f));
        KShell(head,"Lower visor folded like a blank blade",lead,K(0,.157f,.185f),.142f,
            K(-.129f,.216f,.072f),K(-.083f,.097f,.087f),K(0,.052f,.110f),K(.083f,.097f,.087f),K(.129f,.216f,.072f),K(.066f,.203f,.121f),K(0,.194f,.161f),K(-.066f,.203f,.121f));
        KShell(head,"Central swept crest edge",edge,K(0,.396f,.098f),.047f,
            K(-.012f,.312f,.127f),K(0,.304f,.141f),K(.014f,.317f,.125f),K(.009f,.447f,.040f),K(0,.492f,.001f),K(-.009f,.448f,.041f));
        for(int s=-1;s<=1;s+=2)
        {
            KShell(head,"Slim side hinge reinforcement",lead,K(s*.129f,.185f,.061f),.062f,
                K(s*.123f,.113f,.032f),K(s*.144f,.165f,.019f),K(s*.146f,.263f,.019f),K(s*.117f,.272f,.049f),K(s*.108f,.183f,.078f));
            KStud(head,K(s*.133f,.220f,.063f),.015f,bronze);
        }
        KPlume(head);
        // Index 0/1 hips and 2/3 shoulders stay unchanged. Ankles must remain Pack anchors.
        limbs.AddRange(gaitAnkles);
        // Barely-visible abrasion traces on the dull chest forging, not decorative marks.
        Part(body,"Worn diagonal nick",Box,K(-.040f,1.377f,.217f),K(.030f,.0027f,.003f),edge,K(0,0,38f));
        Part(body,"Fainter short abrasion",Box,K(.039f,1.464f,.220f),K(.021f,.0023f,.003f),lead,K(0,0,-26f));
    }
}

