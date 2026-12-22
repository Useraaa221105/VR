using System;
using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Reconstruct only the cropped donor neck below a verified closed cross-section.
    // Every existing face/jaw/hair vertex above the cut keeps its position, normal, UV and skin weighting.
    internal static class HunterNeckGeometry
    {
        const float Cut = -.095f;
        static BoneWeight Skin(float chest)
        {
            chest=Mathf.Clamp01(chest);
            return chest<.5f?new BoneWeight{boneIndex0=0,boneIndex1=1,weight0=1-chest,weight1=chest}:
                new BoneWeight{boneIndex0=1,boneIndex1=0,weight0=chest,weight1=1-chest};
        }
        static float Chest(BoneWeight w) => (w.boneIndex0==1?w.weight0:0)+(w.boneIndex1==1?w.weight1:0)+(w.boneIndex2==1?w.weight2:0)+(w.boneIndex3==1?w.weight3:0);
        public static Mesh Clean(Mesh source)
        {
            // Exact donor variant audited at y=-.095: one closed 52-edge skin ring, no cropped shirt textures.
            if(source.vertexCount!=9816||source.subMeshCount!=1||source.blendShapeCount!=0||source.bindposes.Length!=2)return UnityEngine.Object.Instantiate(source);
            var pv=source.vertices;var nv=source.normals;var uv=source.uv;var tv=source.tangents;var bw=source.boneWeights;var index=source.triangles;
            if(nv.Length!=pv.Length||uv.Length!=pv.Length||tv.Length!=pv.Length||bw.Length!=pv.Length)return UnityEngine.Object.Instantiate(source);
            var points=new List<Vector3>(pv);var normals=new List<Vector3>(nv);var uvs=new List<Vector2>(uv);var tangents=new List<Vector4>(tv);var weights=new List<BoneWeight>(bw);var triangles=new List<int>(index.Length+1000);
            var cuts=new Dictionary<ulong,int>();var boundary=new List<(int a,int b)>();
            int Insert(Vector3 p,Vector3 n,Vector2 u,Vector4 tangent,BoneWeight w){int i=points.Count;points.Add(p);normals.Add(n);uvs.Add(u);tangents.Add(tangent);weights.Add(w);return i;}
            int Cross(int a,int b)
            {
                ulong key=((ulong)(uint)Mathf.Min(a,b)<<32)|(uint)Mathf.Max(a,b);
                if(cuts.TryGetValue(key,out var found))return found;
                float t=(Cut-pv[a].y)/(pv[b].y-pv[a].y);var p=Vector3.Lerp(pv[a],pv[b],t);p.y=Cut;
                Vector3 n=Vector3.Lerp(nv[a],nv[b],t).normalized;var g=Vector4.Lerp(tv[a],tv[b],t);var tangent=((Vector3)g).normalized;
                int i=Insert(p,n,Vector2.Lerp(uv[a],uv[b],t),new Vector4(tangent.x,tangent.y,tangent.z,g.w<0?-1:1),Skin(Mathf.Lerp(Chest(bw[a]),Chest(bw[b]),t)));cuts[key]=i;return i;
            }
            var poly=new int[4];
            for(int i=0;i<index.Length;i+=3)
            {
                int n=0;
                for(int j=0;j<3;j++)
                {
                    int a=index[i+j],b=index[i+(j+1)%3];bool inside=pv[a].y>=Cut,nextInside=pv[b].y>=Cut;
                    if(inside)poly[n++]=a;
                    if(inside!=nextInside)poly[n++]=Cross(a,b);
                }
                if(n<3)continue;
                for(int j=1;j<n-1;j++){triangles.Add(poly[0]);triangles.Add(poly[j]);triangles.Add(poly[j+1]);}
                for(int j=0;j<n;j++)
                {
                    int a=poly[j],b=poly[(j+1)%n];
                    if(a>=pv.Length&&b>=pv.Length&&a!=b)boundary.Add((a,b));
                }
            }
            if(boundary.Count<45||boundary.Count>60)return UnityEngine.Object.Instantiate(source);
            // Weld only geometric topology for validation; preserve UV-seam variants in the actual mesh.
            var graph=new Dictionary<Vector3Int,HashSet<Vector3Int>>();
            Vector3Int Key(int i){var v=points[i];return new Vector3Int(Mathf.RoundToInt(v.x*100000f),Mathf.RoundToInt(v.y*100000f),Mathf.RoundToInt(v.z*100000f));}
            void Link(Vector3Int a,Vector3Int b){if(!graph.TryGetValue(a,out var set))graph[a]=set=new HashSet<Vector3Int>();set.Add(b);}
            foreach(var edge in boundary){var a=Key(edge.a);var b=Key(edge.b);Link(a,b);Link(b,a);}
            foreach(var kv in graph)if(kv.Value.Count!=2)return UnityEngine.Object.Instantiate(source);
            var low1=new Dictionary<int,int>();var low2=new Dictionary<int,int>();
            int Ring(int top,bool bottom)
            {
                var map=bottom?low2:low1;if(map.TryGetValue(top,out int found))return found;
                var p=points[top];float scale=bottom?1.13f:1.04f;var radial=new Vector3(p.x,0,p.z-.004f).normalized;
                p=new Vector3(p.x*scale,bottom?-.166f:-.127f,.004f+(p.z-.004f)*scale);
                var normal=Vector3.Lerp(normals[top],radial,bottom?.85f:.58f).normalized;
                // Continue the sampled original skin across the concealed lower neck; no new material or donor shirt color.
                int idx=Insert(p,normal,uvs[top],tangents[top],Skin(bottom?1f:.94f));map[top]=idx;return idx;
            }
            // Matched smooth side wall, skin and UV continuity at the clipped ring. Last ring is capped inside the tunic.
            var centerUV=Vector2.zero;foreach(var e in boundary)centerUV+=uvs[e.a];centerUV/=boundary.Count;
            int center=Insert(new Vector3(0,-.166f,.004f),Vector3.down,centerUV,new Vector4(1,0,0,1),Skin(1));
            foreach(var e in boundary)
            {
                int a=e.a,b=e.b,c=Ring(a,false),d=Ring(b,false),f=Ring(a,true),g=Ring(b,true);
                triangles.AddRange(new[]{b,a,c,b,c,d, d,c,f,d,f,g, g,f,center});
            }
            // Remove unused original vertices below the cut so no old cropped shirt fragments remain in the new geometry.
            var remap=new int[points.Count];for(int i=0;i<remap.Length;i++)remap[i]=-1;var p2=new List<Vector3>();var n2=new List<Vector3>();var u2=new List<Vector2>();var t2=new List<Vector4>();var w2=new List<BoneWeight>();
            for(int k=0;k<triangles.Count;k++)
            {
                int old=triangles[k];if(remap[old]<0){remap[old]=p2.Count;p2.Add(points[old]);n2.Add(normals[old]);u2.Add(uvs[old]);t2.Add(tangents[old]);w2.Add(weights[old]);}
                triangles[k]=remap[old];
            }
            // Imported donor neck had stretched triangles and their unmodified original normals. Smooth only the
            // anatomically neck-only section below y=-.080; the lips, chin, hair and jaw are above this plane.
            for(int i=0;i<p2.Count;i++)if(p2[i].y<-.080f&&p2[i].y>-.104f){var p=p2[i];float amount=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.080f,-.095f,p.y))*.75f;var radial=new Vector3(p.x,0,p.z-.004f).normalized;if(radial.sqrMagnitude>.5f)n2[i]=Vector3.Lerp(n2[i],radial,amount).normalized;}
            var mesh=new Mesh{name="Hunter continuous trimmed neck with matched skin"};mesh.SetVertices(p2);mesh.SetNormals(n2);mesh.SetUVs(0,u2);mesh.SetTangents(t2);mesh.bindposes=source.bindposes;mesh.boneWeights=w2.ToArray();mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
    }
}
