using System;
using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Reconstruct only the cropped donor neck below a verified closed cross-section.
    // Every existing face/jaw/hair vertex above the cut keeps its position, normal, UV and skin weighting.
    internal static class HunterNeckGeometry
    {
        const float Cut = -.064f;
        static BoneWeight Skin(float chest)
        {
            chest=Mathf.Clamp01(chest);
            return chest<.5f?new BoneWeight{boneIndex0=0,boneIndex1=1,weight0=1-chest,weight1=chest}:
                new BoneWeight{boneIndex0=1,boneIndex1=0,weight0=chest,weight1=1-chest};
        }
        static float Chest(BoneWeight w) => (w.boneIndex0==1?w.weight0:0)+(w.boneIndex1==1?w.weight1:0)+(w.boneIndex2==1?w.weight2:0)+(w.boneIndex3==1?w.weight3:0);
        public static Mesh Clean(Mesh source,out NeckData data)
        {
            data=null;
            // Exact donor variant audited at y=-.064: closed 47-edge neck ring and independent 26-edge jaw ring; only neck is cut.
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
                // The original mesh has two disjoint cross-section loops here: throat and chin.
                // Classify the actual below-plane polygon by its Z range; never remove a chin triangle.
                float loZ=float.PositiveInfinity,hiZ=float.NegativeInfinity;bool anyBelow=false;
                void Include(Vector3 p){loZ=Mathf.Min(loZ,p.z);hiZ=Mathf.Max(hiZ,p.z);}
                for(int j=0;j<3;j++)
                {
                    var a=pv[index[i+j]];var b=pv[index[i+(j+1)%3]];
                    if(a.y<Cut){anyBelow=true;Include(a);}
                    if((a.y<Cut)!=(b.y<Cut))Include(Vector3.Lerp(a,b,(Cut-a.y)/(b.y-a.y)));
                }
                if(!anyBelow||loZ>.060f){triangles.Add(index[i]);triangles.Add(index[i+1]);triangles.Add(index[i+2]);continue;}
                if(hiZ>=.062f)return UnityEngine.Object.Instantiate(source);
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
            if(boundary.Count!=47)return UnityEngine.Object.Instantiate(source);
            // Weld only geometric topology for validation; preserve UV-seam variants in the actual mesh.
            var graph=new Dictionary<Vector3Int,HashSet<Vector3Int>>();
            Vector3Int Key(int i){var v=points[i];return new Vector3Int(Mathf.RoundToInt(v.x*100000f),Mathf.RoundToInt(v.y*100000f),Mathf.RoundToInt(v.z*100000f));}
            void Link(Vector3Int a,Vector3Int b){if(!graph.TryGetValue(a,out var set))graph[a]=set=new HashSet<Vector3Int>();set.Add(b);}
            foreach(var edge in boundary){var a=Key(edge.a);var b=Key(edge.b);Link(a,b);Link(b,a);}
            foreach(var kv in graph)if(kv.Value.Count!=2)return UnityEngine.Object.Instantiate(source);
            // Preserve a smooth orientation around the exact cut. The neck below will be a separate lightweight
            // mesh with the same skin material and exactly matching skinned boundary, never an overlapping patch.
            const float centerZ=.008f;
            for(int i=0;i<points.Count;i++)if(points[i].y<-.052f&&points[i].y>=Cut&&Mathf.Abs(points[i].x)<.056f&&points[i].z<.0615f)
            {
                var p=points[i];var radial=new Vector3(p.x/.046f,0,(p.z-centerZ)/.041f).normalized;
                float w=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.052f,Cut,p.y));if(radial.sqrMagnitude>.5f)normals[i]=Vector3.Lerp(normals[i],radial,w*.78f).normalized;
            }
            var topPoints=new List<Vector3>();var topNormals=new List<Vector3>();var topUV=new List<Vector2>();var topTangent=new List<Vector4>();var topWeights=new List<BoneWeight>();var edgeList=new List<int>();var topMap=new Dictionary<int,int>();
            int Top(int original){if(topMap.TryGetValue(original,out var existing))return existing;int n=topPoints.Count;topMap[original]=n;topPoints.Add(points[original]);topNormals.Add(normals[original]);topUV.Add(uvs[original]);topTangent.Add(tangents[original]);topWeights.Add(weights[original]);return n;}
            foreach(var e in boundary){edgeList.Add(Top(e.a));edgeList.Add(Top(e.b));}
            data=new NeckData{positions=topPoints.ToArray(),normals=topNormals.ToArray(),uv=topUV.ToArray(),tangents=topTangent.ToArray(),weights=topWeights.ToArray(),edges=edgeList.ToArray(),bindposes=source.bindposes};
            // Remove unused original vertices below the cut so no old cropped shirt fragments remain in the new geometry.
            var remap=new int[points.Count];for(int i=0;i<remap.Length;i++)remap[i]=-1;var p2=new List<Vector3>();var n2=new List<Vector3>();var u2=new List<Vector2>();var t2=new List<Vector4>();var w2=new List<BoneWeight>();
            for(int k=0;k<triangles.Count;k++)
            {
                int old=triangles[k];if(remap[old]<0){remap[old]=p2.Count;p2.Add(points[old]);n2.Add(normals[old]);u2.Add(uvs[old]);t2.Add(tangents[old]);w2.Add(weights[old]);}
                triangles[k]=remap[old];
            }
            var mesh=new Mesh{name="Hunter continuous trimmed neck with matched skin"};mesh.SetVertices(p2);mesh.SetNormals(n2);mesh.SetUVs(0,u2);mesh.SetTangents(t2);mesh.bindposes=source.bindposes;mesh.boneWeights=w2.ToArray();mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
        internal sealed class NeckData
        {
            public Vector3[] positions,normals;public Vector2[] uv;public Vector4[] tangents;public BoneWeight[] weights;public Matrix4x4[] bindposes;public int[] edges;
        }
        // A short, fixed-topology curve with real skinned top points. No collider, camera or tracking transforms.
        internal sealed class LiveNeck : IDisposable
        {
            const int Rings=7;
            readonly SkinnedMeshRenderer face;readonly NeckData data;readonly Transform head,chest;
            readonly GameObject obj;readonly Mesh mesh;readonly Vector3[] points,normals,topWorld,topWorldNormals;readonly Vector4[] tangents;readonly int count;
            readonly float[] chestWeights;
            public int VertexCount=>points.Length;
            public LiveNeck(SkinnedMeshRenderer face,NeckData data,Transform head,Transform chest)
            {
                this.face=face;this.data=data;this.head=head;this.chest=chest;count=data.positions.Length;
                chestWeights=new float[count];for(int i=0;i<count;i++)chestWeights[i]=Chest(data.weights[i]);
                obj=new GameObject("Hunter continuous articulated neck");obj.layer=face.gameObject.layer;obj.transform.SetParent(face.transform,false);
                mesh=new Mesh{name="Hunter neck fitted live curved rings"};mesh.MarkDynamic();points=new Vector3[count*Rings+1];normals=new Vector3[points.Length];tangents=new Vector4[points.Length];topWorld=new Vector3[count];topWorldNormals=new Vector3[count];
                var uv=new Vector2[points.Length];Vector2 centerUV=Vector2.zero;for(int i=0;i<count;i++)centerUV+=data.uv[i];centerUV/=count;
                for(int r=0;r<Rings;r++)for(int i=0;i<count;i++){int j=r*count+i;uv[j]=data.uv[i];tangents[j]=data.tangents[i];}uv[points.Length-1]=centerUV;tangents[points.Length-1]=new Vector4(1,0,0,1);
                var tris=new List<int>(data.edges.Length*Rings*3);for(int e=0;e<data.edges.Length;e+=2)
                {
                    int a=data.edges[e],b=data.edges[e+1];for(int r=0;r<Rings-1;r++){int p=r*count+a,q=r*count+b,c=(r+1)*count+a,d=(r+1)*count+b;tris.AddRange(new[]{q,p,c,q,c,d});}tris.AddRange(new[]{(Rings-1)*count+b,(Rings-1)*count+a,points.Length-1});
                }
                mesh.vertices=points;mesh.normals=normals;mesh.uv=uv;mesh.tangents=tangents;mesh.SetTriangles(tris,0);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;var r0=obj.AddComponent<MeshRenderer>();r0.sharedMaterial=face.sharedMaterial;r0.shadowCastingMode=face.shadowCastingMode;r0.receiveShadows=face.receiveShadows;
                Update();
            }
            static Vector3 Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float u=1-t;return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}
            static Vector3 Direction(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float u=1-t;return (3*u*u*(b-a)+6*u*t*(c-b)+3*t*t*(d-c)).normalized;}
            public void Update()
            {
                if(face==null||head==null||chest==null||obj==null)return;
                // The exact same two-bone skin matrices used by the head renderer. Both meshes meet point-for-point.
                var m0=head.localToWorldMatrix*data.bindposes[0];var m1=chest.localToWorldMatrix*data.bindposes[1];
                var center=Vector3.zero;for(int i=0;i<count;i++)
                {
                    float w=chestWeights[i];topWorld[i]=m0.MultiplyPoint3x4(data.positions[i])*(1-w)+m1.MultiplyPoint3x4(data.positions[i])*w;
                    topWorldNormals[i]=(m0.MultiplyVector(data.normals[i])*(1-w)+m1.MultiplyVector(data.normals[i])*w).normalized;center+=topWorld[i];
                }center/=count;
                // Under the existing collar, not the sternum origin. Chest rests deliberately behind the HMD;
                // a curved, oriented section prevents linear skin interpolation from producing a flat wedge.
                var bottom=chest.TransformPoint(new Vector3(0,.077f,.075f));var headDown=-head.up;var chestDown=-chest.up;float length=Vector3.Distance(center,bottom);
                float reach=Mathf.Clamp(length*.26f,.025f,.045f);var controlA=center+headDown*reach;var controlB=bottom-chestDown*reach;
                // Cache the unchanged transforms once per pose instead of querying native Transform for every vertex.
                var headRotation=head.rotation;var chestRotation=chest.rotation;
                var invHead=Quaternion.Inverse(headRotation);var local=obj.transform;
                var worldToLocal=local.worldToLocalMatrix;var invLocalRotation=Quaternion.Inverse(local.rotation);
                for(int ring=0;ring<Rings;ring++)
                {
                    float t=(float)ring/(Rings-1);var c=Curve(center,controlA,controlB,bottom,t);var dir=Direction(center,controlA,controlB,bottom,t);if(dir.sqrMagnitude<.5f)dir=Vector3.Lerp(headDown,chestDown,t).normalized;
                    var basis=Quaternion.Slerp(headRotation,chestRotation,t*t);var frame=Quaternion.FromToRotation(-(basis*Vector3.up),dir)*basis;
                    var sx=1+.13f*t*t;var sz=1+.08f*t*t;
                    for(int i=0;i<count;i++)
                    {
                        int j=ring*count+i;Vector3 v,n;
                        if(ring==0){v=topWorld[i];n=topWorldNormals[i];}
                        else
                        {
                            var offset=invHead*(topWorld[i]-center);offset=new Vector3(offset.x*sx,offset.y*(1-t),offset.z*sz);var radial=frame*offset;
                            v=c+radial;var no=(radial-dir*Vector3.Dot(radial,dir)).normalized;var previous=frame*(invHead*topWorldNormals[i]);n=Vector3.Lerp(previous,no,Mathf.SmoothStep(0,1,t)*.65f).normalized;
                        }
                        points[j]=worldToLocal.MultiplyPoint3x4(v);normals[j]=(invLocalRotation*n).normalized;
                        float skinW=chestWeights[i];var sourceT=(Vector3)data.tangents[i];var worldT=ring==0?(m0.MultiplyVector(sourceT)*(1-skinW)+m1.MultiplyVector(sourceT)*skinW):frame*sourceT;worldT=Vector3.ProjectOnPlane(worldT,n).normalized;if(worldT.sqrMagnitude<.5f)worldT=Vector3.Cross(dir,n).normalized;var tt=invLocalRotation*worldT;tangents[j]=new Vector4(tt.x,tt.y,tt.z,data.tangents[i].w);
                    }
                }
                points[points.Length-1]=worldToLocal.MultiplyPoint3x4(bottom);normals[normals.Length-1]=(invLocalRotation*chestDown).normalized;
                mesh.vertices=points;mesh.normals=normals;mesh.tangents=tangents;mesh.RecalculateBounds();
            }
            public void Dispose(){if(obj!=null)UnityEngine.Object.Destroy(obj);if(mesh!=null)UnityEngine.Object.Destroy(mesh);}
        }
    }
}
