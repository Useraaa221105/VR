using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class MonsterPreviewGallery
{
    Texture2D WearTex()
    {
        const int n=512;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,true);
        var colors=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++)
        {
            float u=x/(float)n,v=y/(float)n;
            float ax=3f+Mathf.Cos(u*2*Mathf.PI),ay=3f+Mathf.Sin(u*2*Mathf.PI),bx=2f+Mathf.Cos(v*2*Mathf.PI),by=2f+Mathf.Sin(v*2*Mathf.PI);
            float coarse=(Mathf.PerlinNoise(ax*2+bx*.8f,ay*2+by*.8f)+Mathf.PerlinNoise(ax*4+by*2,ay*4+bx*2))*.5f;
            float fine=Mathf.PerlinNoise(ax*16+by*7,ay*16+bx*7);
            float scratches=Mathf.Pow(Mathf.Max(0,Mathf.Sin((u+v*2)*2*Mathf.PI*9)),16)*Mathf.PerlinNoise(ax*4+bx*.3f,ay*5+by*.3f);
            byte lum=(byte)Mathf.Clamp(Mathf.RoundToInt(215+(coarse-.5f)*72+(fine-.5f)*27+scratches*23),0,255);
            float du=u-.38f, dv=v-.63f;
            float knot=Mathf.Exp(-16*du*du-78*dv*dv);
            float grain=(v+.019f*Mathf.Sin(2*Mathf.PI*u)+.009f*Mathf.Sin(4*Mathf.PI*u)+.067f*knot*Mathf.Sin(2*Mathf.PI*(v-.63f)))*2*Mathf.PI;
            float split=Mathf.Pow(Mathf.Max(0,Mathf.Sin(grain*17+.45f*Mathf.Sin(2*Mathf.PI*u))),10);
            float curl=Mathf.Sin(grain*8+1.15f*Mathf.Sin(2*Mathf.PI*u)+knot*.9f);
            float fleck=Mathf.Clamp01((coarse*.65f+fine*.35f-.47f)*5);
            byte wood=(byte)Mathf.Clamp(Mathf.RoundToInt(207-68*split+17*curl+24*(coarse-.5f)+12*(fine-.5f)),80,251);
            byte oxide=(byte)Mathf.RoundToInt(255*fleck);
            colors[y*n+x]=new Color32(lum,wood,oxide,(byte)(255*fine));
        }
        tex.SetPixels32(colors);tex.Apply(true,true);tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Bilinear;
        return tex;
    }
    void Pack(HashSet<Transform> anchors)
    {
        var pools=new Dictionary<Transform,List<MeshFilter>>();
        var source=body.GetComponentsInChildren<MeshFilter>(true);
        modelsRenderers=0;modelTriangles=0;
        foreach(var f in source)
        {
            if(f.sharedMesh==null) continue;
            var draw=f.GetComponent<MeshRenderer>();
            if(draw==null||!draw.enabled) continue;
            if(!f.sharedMesh.isReadable)
            {
                modelsRenderers++;
                for(int j=0;j<f.sharedMesh.subMeshCount;j++)modelTriangles+=(int)(f.sharedMesh.GetIndexCount(j)/3);
                continue;
            }
            Transform anchor=f.transform; while(anchor!=body&&!anchors.Contains(anchor)) anchor=anchor.parent;
            if(!pools.TryGetValue(anchor,out var list)){list=new List<MeshFilter>();pools.Add(anchor,list);}
            list.Add(f);
        }
        foreach(var pool in pools)
        {
            var owner=pool.Key;
            // Keep the approved shoe wear/UV seed in the formerly batched knee space.
            bool movedAnchor = (index==0 && owner.name=="Armored foot") ||
                (index==3 && (owner.name=="B_LeftFoot" || owner.name=="B_RightFoot"));
            Matrix4x4 atlasBasis = movedAnchor ? owner.parent.worldToLocalMatrix * owner.localToWorldMatrix : Matrix4x4.identity;
            var verts=new List<Vector3>(); var norms=new List<Vector3>(); var coords=new List<Vector2>(); var properties=new List<Vector2>(); var profiles=new List<Vector2>();
            var colors=new List<Color>(); var tris=new List<int>(); var disabled=new List<MeshRenderer>();
            foreach(var f in pool.Value)
            {
                var old=f.sharedMesh; var render=f.GetComponent<MeshRenderer>(); var mats=render.sharedMaterials;
                if(old.subMeshCount!=1 || mats.Length==0 || mats[0]==null)
                {
                    modelsRenderers++;
                    for(int j=0;j<old.subMeshCount;j++)modelTriangles+=(int)(old.GetIndexCount(j)/3);
                    continue;
                }
                var surface=mats[0]; var points=old.vertices; var n=old.normals; var sourceColor=old.colors;
                var t=owner.worldToLocalMatrix*f.transform.localToWorldMatrix; var normal=t.inverse.transpose;
                Color col=surface.HasProperty("_BaseColor")?surface.GetColor("_BaseColor"):surface.HasProperty("_Color")?surface.color:Color.gray;
                float metal=surface.HasProperty("_Metallic")?surface.GetFloat("_Metallic"):0;
                float smooth=surface.HasProperty("_Smoothness")?surface.GetFloat("_Smoothness"):.17f;
                string piece=f.name.ToLowerInvariant();
                bool mimicWood=index==2&&(piece.Contains("plank")||piece.Contains("end grain")||piece.Contains("oak wall")||piece.Contains("curved end")||piece.Contains("hardened rim")||piece.Contains("base frame of lid"));
                bool mimicIron=index==2&&metal>.23f;
                bool dragonScale=index==1&&piece.Contains("scale")&&!piece.Contains("weak");
                int offs=verts.Count;
                for(int i=0;i<points.Length;i++)
                {
                    Vector3 p=t.MultiplyPoint3x4(points[i]); Vector3 no=n.Length==points.Length?normal.MultiplyVector(n[i]).normalized:Vector3.up;
                    verts.Add(p); norms.Add(no);
                    var shadingPoint=movedAnchor?atlasBasis.MultiplyPoint3x4(p):p;
                    float ux=shadingPoint.x*.7f+shadingPoint.z*.51f, uy=shadingPoint.y*.75f+shadingPoint.z*.28f;
                    if(index==1){ux*=.72f;uy*=.68f;}
                    if(mimicWood)
                    {
                        bool end=piece.Contains("end grain")||piece.Contains("curved end");
                        ux=(end?p.z:p.x)*.69f+.31f;
                        uy=(piece.Contains("arced")?p.z*.69f+p.y*.47f:p.y*.64f+p.z*.059f) + .71f;
                    }
                    profiles.Add(new Vector2(mimicWood?1:mimicIron?2:dragonScale?3:0, mimicWood?.16f:0));
                    coords.Add(new Vector2(ux,uy)); properties.Add(new Vector2(Mathf.Min(metal,.64f),Mathf.Min(smooth,.43f)));
                    float age=.91f+.10f*Mathf.PerlinNoise(3.1f+shadingPoint.x*4.2f+shadingPoint.z*2,6.2f+shadingPoint.y*5.2f-shadingPoint.z);
                    colors.Add((sourceColor.Length==points.Length?col*sourceColor[i]:col)*age);
                }
                var ids=old.GetTriangles(0);
                if(t.determinant<0)
                    for(int j=0;j+2<ids.Length;j+=3){tris.Add(offs+ids[j]);tris.Add(offs+ids[j+2]);tris.Add(offs+ids[j+1]);}
                else foreach(int k in ids) tris.Add(offs+k);
                disabled.Add(render);
            }
            if(verts.Count==0)continue;
            modelTriangles+=tris.Count/3;
            if(!compact||packed==null){modelsRenderers+=disabled.Count;continue;}
            var mesh=new Mesh{name="Weathered "+owner.name,indexFormat=verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetColors(colors);
            mesh.SetUVs(0,coords);mesh.SetUVs(1,properties);mesh.SetUVs(2,profiles);mesh.SetTriangles(tris,0,true);
            var n1=Joint(owner,"Batched surface",Vector3.zero);
            n1.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            n1.gameObject.AddComponent<MeshRenderer>().sharedMaterial=packed;
            foreach(var o in disabled)o.enabled=false;
            merged.Add(mesh);
            modelsRenderers++;
        }
        Debug.Log($"PODZ_MODEL_BUDGET {index} triangles={modelTriangles} meshes={modelsRenderers} original_parts={source.Length}");
    }
}