using System.Collections.Generic;
using UnityEngine;

public partial class MonsterPreviewGallery
{
    Transform MUnderside;
    readonly List<Transform> mKnees=new List<Transform>(),mGrips=new List<Transform>();
    Transform mTender;
    Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

    // Every stroke is part of the one chest, not a second fake-mimic asset.
    void BuildMimic()
    {
        mKnees.Clear();mGrips.Clear();
        var oak=new[]{Mat("66472E"),Mat("805436"),Mat("886146"),Mat("533325"),Mat("95714B")};
        Material edge=Mat("443325"),etch=Mat("AD8C64"),iron=Mat("514C48",.54f),worn=Mat("858079",.51f),rust=Mat("614439",.27f),dark=Mat("211A14");
        Material shale=Mat("655648"),shell=Mat("806E58"),shellDark=Mat("534337"),bone=Mat("AE9677"),membrane=Mat("594035"),raw=Mat("755447"),lichen=Mat("727944");
        Mesh plank=MBox("Hand adzed wood",.055f), metal=MBox("Soft hammer edges",.11f);
        Part(body,"Oak wall assembly",plank,V(0,.29f,0),V(1.43f,.55f,.95f),edge);
        for(int i=0;i<5;i++)
        {
            float y=.080f+i*.108f;
            for(int side=-1;side<=1;side+=2)
            {
                Part(body,"Face plank",plank,V(0,y,side*.476f),V(1.46f,.104f,.044f),oak[(i+(side>0?0:2))%5],V(0,0,(i%3-1)*.34f));
                Part(body,"End grain wall",plank,V(side*.708f,y,0),V(.057f,.104f,.916f),oak[(i+(side>0?1:3))%5]);
                for(int s=0;s<3;s++)
                {
                    float f=Mathf.Sin((i+1)*29+s*93+side*7);
                    float px=s*.42f-.41f+f*.08f;
                    MTube(body,"Raised wood grain",new[]{V(px,y+.015f,side*.501f),V(px+.13f,y+.016f+.007f*f,side*.502f),V(px+.21f,y+.012f,side*.501f)},new[]{.001f,.0026f,.001f},4,(i+s)%3==0?etch:edge);
                }
            }
        }
        Part(body,"Foot plank",plank,V(0,.046f,0),V(1.51f,.094f,1.016f),oak[3]); 
        Part(body,"Hardened rim",plank,V(0,.559f,0),V(1.52f,.074f,1.033f),oak[3]);
        for(int side=-1;side<=1;side+=2)
        {
            for(int end=-1;end<=1;end+=2)
            {
                Part(body,"Riveted body strap",metal,V(side*.47f,.28f,end*.511f),V(.088f,.545f,.029f),iron);
                Part(body,"Thin polished lip",metal,V(side*.47f+.044f,.28f,end*.526f),V(.007f,.519f,.010f),rust);
                for(int i=0;i<4;i++) MStud(body,V(side*.47f,.088f+.128f*i,end*.535f),.032f,i%3==0?rust:worn);
            }
            Part(body,"Hinge block",metal,V(side*.47f,.526f,-.535f),V(.12f,.10f,.047f),iron);
            for(int z=-1;z<=1;z+=2)
            {
                Part(body,"Corner reinforcement",metal,V(side*.744f,.081f,z*.476f),V(.033f,.105f,.088f),iron);
                Part(body,"Corner iron foot",metal,V(side*.71f,.031f,z*.445f),V(.111f,.064f,.14f),iron);
            }
        }
        Part(body,"Forged lock escutcheon",metal,V(0,.388f,.534f),V(.204f,.195f,.042f),iron,V(0,0,1.4f));
        Part(body,"Keyway head",metal,V(0,.414f,.560f),V(.051f,.048f,.009f),dark,V(0,0,45));
        Part(body,"Keyway notch",metal,V(.001f,.385f,.561f),V(.023f,.047f,.012f),dark);
        foreach(float x in new[]{-.073f,.073f}) foreach(float y in new[]{.331f,.447f})MStud(body,V(x,y,.556f),.025f,worn);
        jaw=Joint(body,"Mimic rear hinge",V(0,.602f,-.518f));
        // X width, Y dome rise, Z from rear hinge to front.
        Vector3[] crown=new Vector3[11];
        for(int i=0;i<crown.Length;i++)
        {
            float a=Mathf.PI*i/(crown.Length-1);
            crown[i]=V(0,.295f*Mathf.Sin(a),.515f*(1-Mathf.Cos(a)));
        }
        for(int i=0;i+1<crown.Length;i++)
        {
            var a=crown[i];var b=crown[i+1];var d=b-a;
            Part(jaw,"Arced oak lid plank",plank,(a+b)*.5f,V(1.49f,.077f,d.magnitude+.016f),oak[(i+2)%oak.Length],V(Mathf.Atan2(-d.y,d.z)*Mathf.Rad2Deg,0,0));
            for(int s=-1;s<=1;s+=2)
            {
                MTube(jaw,"Curved forged hinge strap",new[]{V(s*.473f,a.y+.050f,a.z),V(s*.473f,(a.y+b.y)*.5f+.052f,(a.z+b.z)*.5f),V(s*.473f,b.y+.05f,b.z)},new[]{.036f,.037f,.034f},8, i==0||i==9?rust:iron,.37f);
                if(i%2==0)MStud(jaw,V(s*.473f,(a.y+b.y)*.5f+.070f,(a.z+b.z)*.5f),.037f,i%4==0?rust:worn);
            }
        }
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*.743f;
            var fan=new List<Vector3>{V(x,0,0)};var tris=new List<int>();
            for(int j=0;j<crown.Length;j++)fan.Add(V(x,crown[j].y,crown[j].z));
            for(int j=2;j<fan.Count-1;j++){tris.Add(0);tris.Add(s>0?j:j+1);tris.Add(s>0?j+1:j);}
            var mesh=new Mesh{name="Lid end cap",vertices=fan.ToArray(),triangles=tris.ToArray()};mesh.RecalculateNormals();
            Part(jaw,"Curved end of lid",mesh,V(0,0,0),Vector3.one,oak[2]);
            for(int j=0;j+1<crown.Length;j++)
            {
                var a=crown[j];var b=crown[j+1];
                MTube(jaw,"Nailed edge strip",new[]{V(x,a.y+.03f,a.z),V(x,b.y+.03f,b.z)},new[]{.024f,.024f},6,iMat(j,iron,rust));
            }
        }
        Part(jaw,"Base frame of lid",plank,V(0,-.015f,.515f),V(1.54f,.063f,1.039f),edge);
        Part(jaw,"Front lid frame",metal,V(0,.006f,1.036f),V(1.51f,.046f,.024f),iron);
        Part(jaw,"Outside hasp",metal,V(0,.047f,1.044f),V(.107f,.179f,.031f),iron,V(-6,0,2));
        MStud(jaw,V(0,.100f,1.067f),.039f,rust);
        MStud(jaw,V(0,.021f,1.067f),.036f,worn);
        // Organic hinge inside the oak, revealed only as the lid is lifted.
        Part(body,"Lower mouth socket",plank,V(0,.588f,.037f),V(1.31f,.054f,.865f),membrane);
        Part(jaw,"Upper flesh behind teeth",plank,V(0,-.040f,.553f),V(1.34f,.047f,.872f),membrane);
        for(int j=0;j<21;j++)
        {
            float x=-.604f+j*.059f, slope=Mathf.Sin(j*7.7f);
            float l=.030f+.021f*(slope*.5f+.5f);
            MTube(jaw,"Upper root fang",new[]{V(x,-.036f,.973f),V(x+.006f,-.055f,1.001f),V(x+.009f,-.047f-l,.978f)},new[]{.022f,.015f,.002f},6,bone);
            if(j%2==0)MTube(body,"Lower root fang",new[]{V(x,.599f,.446f),V(x+.004f,.617f,.469f),V(x+.011f,.616f+l*.76f,.443f)},new[]{.019f,.012f,.002f},6,shell);
        }
        for(int j=0;j<14;j++)
        {
            float x=-.54f+j*.085f;
            MTube(jaw,"Fibrous cavity folds",new[]{V(x,-.034f,.17f),V(x+.032f,-.063f,.37f),V(x-.017f,-.059f,.62f),V(x+.033f,-.031f,.86f)},new[]{.008f,.017f,.012f,.002f},6,j%4==0?raw:membrane);
        }
        for(int j=0;j<17;j++)
        {
            float x= (j%2==0?1:-1)*(.59f+Mathf.Sin(j*13.9f)*.10f), y=.48f+Mathf.Sin(j*4.9f)*.045f;
            Part(body,"Lichen chip",plank,V(x,y,.505f),V(.037f+(j%3)*.008f,.010f+(j%4)*.005f,.017f),lichen,V(0,0,j*69));
        }
        MUnderside=Joint(body,"Folded limbs",V(0,0,0));
        for(int side=-1;side<=1;side+=2)for(int leg=0;leg<3;leg++)
        {
            float z=.32f-leg*.323f, d=leg==1?.02f:leg==0?.23f:-.23f;
            var hip=Joint(MUnderside,side<0&&leg==0?"Graspable left front leg":"Walking coxa",V(side*.58f,.158f,z));
            limbs.Add(hip);if(side<0&&leg==0)mTender=hip;
            var knee=Joint(hip,"Crab knee hinge",V(side*(leg==1?.44f:.36f),.136f,d*.42f));mKnees.Add(knee);
            MCoxa(hip,knee.localPosition,shell,shale,shellDark);
            MCoxa(knee,V(side*.203f,-.51f,d*.66f),leg==0&&side<0?bone:shell,shale,shellDark);
            for(int j=0;j<3;j++)
            {
                float f=(j+1)*.22f;Vector3 tip=V(side*.203f,-.51f,d*.66f);
                Part(knee,"Segment scar",plank,tip*f+V(side*.017f,.013f,.01f),V(.038f,.035f,.023f),j==1?bone:shellDark,V(j*13,0,side*(15+j*11)));
            }
        }
        for(int side=-1;side<=1;side+=2)
        {
            var arm=Joint(MUnderside,"Pincer shoulder",V(side*.431f,.192f,.391f));limbs.Add(arm);
            MCoxa(arm,V(side*.25f,.055f,.30f),shell,shale,shellDark);
            var fixedFinger=Joint(arm,"Crusher claw shell",V(side*.26f,.050f,.32f));
            MTube(fixedFinger,"Serrated outer crusher",new[]{V(0,0,0),V(side*.053f,.007f,.173f),V(side*.042f,-.034f,.31f),V(-side*.107f,-.067f,.416f),V(-side*.160f,-.096f,.415f)},new[]{.101f,.135f,.105f,.085f,.006f},10,shell,.76f);
            var digit=Joint(fixedFinger,"Moving claw digit",V(-side*.024f,-.009f,.099f));mGrips.Add(digit);
            MTube(digit,"Hooking inner pincer",new[]{V(0,0,0),V(-side*.111f,-.014f,.092f),V(-side*.137f,-.062f,.205f),V(-side*.054f,-.077f,.328f)},new[]{.074f,.082f,.064f,.004f},9,bone,.68f);
            for(int i=0;i<5;i++)
            {
                float a=i*.041f;
                MTube(fixedFinger,"Chip on claw edge",new[]{V(-side*.036f,-.03f,.13f+a),V(-side*.090f,-.016f,.157f+a)},new[]{.023f,.004f},5,i%2==0?bone:shale);
            }
        }
    }
    Material iMat(int i,Material a,Material b)=>i%4==0?b:a;
    void MStud(Transform p,Vector3 c,float d,Material mat)
    {
        var n=Part(p,"Forged dome rivet",Spike,c,V(d,d*.41f,d),mat,V(90,0,0));
        if(c.z<0)n.Rotate(0,0,180);
    }
    void MCoxa(Transform p,Vector3 b,Material shell,Material shale,Material dark)
    {
        float l=b.magnitude;
        MTube(p,"Articulation tendon",new[]{Vector3.zero,b*.40f,b*.76f,b},new[]{.061f,.09f,.055f,.038f},9,dark,.84f);
        var a=b*.12f+V(0,.013f,0); var end=b*(b.y<-.3f?1.03f:.93f);
        MTube(p,"Irregular chitin guard",new[]{a,b*.28f+V(0,.028f,.018f),b*.61f+V(0,.015f,-.013f),end},new[]{l*.146f,l*.242f,l*.203f,l*.061f},9,shell,.67f);
        MTube(p,"Straddling chitin lip",new[]{b*.66f+V(0,.019f,0),b*.75f+V(0,.020f,0),b*.86f},new[]{l*.163f,l*.178f,l*.077f},8,shale,.56f);
    }
    Mesh MBox(string name,float inset)
    {
        var p=new List<Vector3>(); var t=new List<int>();
        // Rounded rectangular bevel rings; good hard silhouettes and chamfered highlights.
        for(int iy=0;iy<4;iy++)
        {
            float y=iy==0?-.5f:iy==1?-.5f+inset:iy==2?.5f-inset:.5f;
            float e=(iy==0||iy==3)?.5f-inset:.5f, c=e-inset;
            p.AddRange(new[]{V(-c,y,e),V(c,y,e),V(e,y,c),V(e,y,-c),V(c,y,-e),V(-c,y,-e),V(-e,y,-c),V(-e,y,c)});
        }
        for(int y=0;y<3;y++)for(int j=0;j<8;j++)
        {
            int a=y*8+j,b=y*8+(j+1)%8;
            t.Add(a);t.Add(b);t.Add(a+8);t.Add(b);t.Add(b+8);t.Add(a+8);
        }
        for(int j=1;j<7;j++){t.Add(0);t.Add(j+1);t.Add(j);t.Add(24);t.Add(24+j);t.Add(25+j);}
        var mesh=new Mesh{name=name,vertices=p.ToArray(),triangles=t.ToArray()};mesh.RecalculateNormals();return mesh;
    }
    void MTube(Transform p,string name,Vector3[] points,float[] w,int count,Material mat,float flatten=1)
    {
        var verts=new List<Vector3>();var inds=new List<int>();
        for(int i=0;i<points.Length;i++)
        {
            Vector3 axis=(points[Mathf.Min(points.Length-1,i+1)]-points[Mathf.Max(0,i-1)]).normalized;
            Vector3 x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            Vector3 y=Vector3.Cross(axis,x).normalized;
            for(int k=0;k<count;k++)
            {
                float t=2*Mathf.PI*k/count;
                float crack=1+.082f*Mathf.Sin(i*2.7f+k*2.43f);
                verts.Add(points[i]+(x*Mathf.Cos(t)+y*Mathf.Sin(t)*flatten)*w[i]*crack);
            }
        }
        for(int i=0;i+1<points.Length;i++)for(int k=0;k<count;k++)
        {
            int a=i*count+k,b=i*count+(k+1)%count;
            inds.Add(a);inds.Add(b);inds.Add(a+count);inds.Add(b);inds.Add(b+count);inds.Add(a+count);
        }
        int e=(points.Length-1)*count;
        for(int k=1;k+1<count;k++){inds.Add(0);inds.Add(k+1);inds.Add(k);inds.Add(e);inds.Add(e+k);inds.Add(e+k+1);}
        var m=new Mesh{name=name,vertices=verts.ToArray(),triangles=inds.ToArray()};m.RecalculateNormals();
        Part(p,name,m,Vector3.zero,Vector3.one,mat);
    }
}
