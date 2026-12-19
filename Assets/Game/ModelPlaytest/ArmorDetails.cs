using System.Collections.Generic;
using UnityEngine;

public partial class MonsterPreviewGallery
{
    // Projected in the local space of the bone, so the detail follows its plate in every pose.
    sealed class ArmorSurface
    {
        readonly List<Vector3> triangles=new List<Vector3>();
        public ArmorSurface(Transform basePart,string match)
        {
            foreach(var filter in basePart.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh=filter.sharedMesh;
                bool matches=filter.name.Contains(match) || (match=="continuous tapered cuirass" && filter.name.Contains("Continuous fluted breast volume")); if(!matches || mesh==null || !mesh.isReadable)continue;
                Matrix4x4 toBase=basePart.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var p=mesh.vertices;
                foreach(int i in mesh.triangles) triangles.Add(toBase.MultiplyPoint3x4(p[i]));
            }
        }
        public bool Depth(Vector2 p,out float z)
        {
            bool found=false;z=float.NegativeInfinity;
            for(int i=0;i<triangles.Count;i+=3)
            {
                Vector3 a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                float det=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y);
                if(Mathf.Abs(det)<.000001f)continue;
                float u=((b.y-c.y)*(p.x-c.x)+(c.x-b.x)*(p.y-c.y))/det;
                float v=((c.y-a.y)*(p.x-c.x)+(a.x-c.x)*(p.y-c.y))/det;
                if(u<-.00001f || v<-.00001f || u+v>1.00001f)continue;
                float d=u*a.z+v*b.z+(1-u-v)*c.z;
                if(d>z){z=d;found=true;}
            }
            return found;
        }
    }
    void ArmorLine(Transform anchor, ArmorSurface surface,string name,Material mat,float width,float lift,params Vector2[] path)
    {
        var verts=new List<Vector3>(); var ind=new List<int>();
        for(int i=0;i<path.Length-1;i++)
        {
            Vector2 a=path[i],b=path[i+1],d=b-a;
            if(d.sqrMagnitude<.0000001f)continue;
            Vector2 across=new Vector2(-d.y,d.x).normalized*width*.5f;
            int n=Mathf.Clamp(Mathf.CeilToInt(d.magnitude/.006f),1,18);
            int prev=-1;
            for(int j=0;j<=n;j++)
            {
                Vector2 c=Vector2.Lerp(a,b,j/(float)n),l=c-across,r=c+across;
                if(!surface.Depth(l,out float lZ)||!surface.Depth(r,out float rZ)){prev=-1;continue;}
                int k=verts.Count;
                verts.Add(new Vector3(l.x,l.y,lZ+lift)); verts.Add(new Vector3(r.x,r.y,rZ+lift));
                if(prev>=0){ind.Add(prev);ind.Add(k);ind.Add(prev+1);ind.Add(prev+1);ind.Add(k);ind.Add(k+1);}
                prev=k;
            }
        }
        if(ind.Count==0)return;
        var mesh=new Mesh{name=name,vertices=verts.ToArray(),triangles=ind.ToArray()};
        mesh.RecalculateNormals();
        Part(anchor,name,mesh,Vector3.zero,Vector3.one,mat);
    }
    void AddKnightDetail()
    {
        if(head==null || limbs.Count<4)return;
        var chest=new ArmorSurface(body,"continuous tapered cuirass");
        var dull=Mat("A9A08A",.31f);
        var dark=Mat("424A55",.27f);
        var light=Mat("B3BECB",.41f);
        var bronze=Mat("96816B",.34f);
        var center=new Vector2(0,1.382f);
        for(int k=0;k<4;k++)
        {
            var arc=new Vector2[16];
            for(int i=0;i<arc.Length;i++)
            {
                float a=(k*90+10+i*4.65f)*Mathf.Deg2Rad;
                arc[i]=center+new Vector2(.075f*Mathf.Cos(a),.088f*Mathf.Sin(a));
            }
            ArmorLine(body,chest,"Recessed broken ring",dark,.0062f,.0015f,arc);
            ArmorLine(body,chest,"Worn engraving rim",dull,.0032f,.0021f,arc);
        }
        Vector2[] star=new Vector2[9];
        for(int j=0;j<star.Length;j++)
        {
            float a=(j*45+90)*Mathf.Deg2Rad;
            float radius=j%2==0?.054f:.015f;
            star[j]=center+new Vector2(radius*Mathf.Cos(a),radius*1.14f*Mathf.Sin(a));
        }
        ArmorLine(body,chest,"Recessed keeper's mark",dark,.0084f,.0026f,star);
        ArmorLine(body,chest,"Broken-sun brass engraving",dull,.0046f,.0033f,star);
        for(int side=-1;side<=1;side+=2)
        {
            ArmorLine(body,chest,"Etched shoulder seam",dark,.0049f,.0018f,
                new Vector2(side*.067f,1.50f),new Vector2(side*.130f,1.482f),new Vector2(side*.161f,1.438f),
                new Vector2(side*.166f,1.371f),new Vector2(side*.139f,1.250f),new Vector2(side*.104f,1.193f));
            var shoulder=limbs[side<0?2:3];
            var pauldron=new ArmorSurface(shoulder,"Wing-shaped overlapping pauldron lame");
            int count=0;
            for(int i=0;i<3;i++)
            {
                Vector2 p=new Vector2(side*(.063f+.048f*i),-.044f+.008f*i);
                if(!pauldron.Depth(p,out float z))continue;
                Part(shoulder,"Round head of old brass rivet",Orb,new Vector3(p.x,p.y,z-.001f),new Vector3(.018f,.018f,.0095f),bronze);
                count++;
            }
            if(count==0)
            {
                for(int i=0;i<3;i++)
                {
                    Vector2 p=new Vector2(side*(.052f+i*.054f),.018f+i*.008f);
                    if(pauldron.Depth(p,out float z))
                       Part(shoulder,"Worn brass shoulder rivet",Orb,new Vector3(p.x,p.y,z-.001f),new Vector3(.017f,.017f,.010f),bronze);
                }
            }
        }
        ArmorLine(body,chest,"Deep diagonal impact scar",dark,.0068f,.0023f,new Vector2(-.155f,1.346f),new Vector2(-.117f,1.313f),new Vector2(-.075f,1.281f));
        ArmorLine(body,chest,"Pale lip of impact scar",light,.0028f,.0024f,new Vector2(-.148f,1.345f),new Vector2(-.111f,1.317f),new Vector2(-.076f,1.285f));
        ArmorLine(body,chest,"Faint secondary nick",light,.0028f,.0024f,new Vector2(.111f,1.250f),new Vector2(.148f,1.224f));
        var all=body.GetComponentsInChildren<MeshFilter>(true);
        int marks=0;
        foreach(var m in all)if(m.name.Contains("engraving")||m.name.Contains("impact scar")||m.name.Contains("brass"))marks++;
        Debug.Log("PODZ_ARMOR_DETAIL_READY marks="+marks);
    }
}