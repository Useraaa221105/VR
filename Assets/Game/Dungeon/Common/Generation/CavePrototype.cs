using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Podz {
    /// <summary>Одна показательная пещера «Зал луж». Не подключена к генератору этажей до одобрения.</summary>
    public static class CavePrototype {
        static Material _rock;
        public static Material Rock {
            get {
                if(_rock!=null)return _rock;
                _rock=new Material(Shader.Find("Universal Render Pipeline/Lit"));_rock.name="WetGreyCaveRock";
                const int n=512;var tex=new Texture2D(n,n,TextureFormat.RGB24,true);tex.name="CaveStoneAlbedo";
                for(int y=0;y<n;y++)for(int x=0;x<n;x++) {
                    float a=Mathf.PerlinNoise(x*.018f,y*.026f),b=Mathf.PerlinNoise(x*.065f+13,y*.075f),c=Mathf.PerlinNoise(x*.19f,y*.19f);
                    float seam=Mathf.Abs(Mathf.PerlinNoise(x*.033f+5,y*.033f)-.48f);float v=.29f+a*.3f+b*.16f+c*.1f-Mathf.Clamp01((.022f-seam)/.022f)*.16f;
                    tex.SetPixel(x,y,new Color(v*.98f,v,v*1.02f));

                }
                tex.wrapMode=TextureWrapMode.Repeat;tex.Apply();
                _rock.SetColor("_BaseColor",new Color(.60f,.62f,.63f));_rock.SetTexture("_BaseMap",tex);_rock.SetFloat("_Smoothness",.36f);return _rock;
            }
        }
        public static GameObject MeshObject(string name,Transform root,List<Vector3> vs,List<int> ts,Material mat,bool collider,bool wall=false) {
            var mesh=new Mesh{name=name};mesh.SetVertices(vs);mesh.SetTriangles(ts,0);var uv=new List<Vector2>();
            foreach(var v in vs)uv.Add(wall?new Vector2((Mathf.Atan2(v.z,v.x)+Mathf.PI)*2.8f,v.y*.5f):new Vector2(v.x*.38f,v.z*.38f));
            mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();var go=new GameObject(name);go.transform.SetParent(root,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;if(collider)go.AddComponent<MeshCollider>().sharedMesh=mesh;if(Application.isPlaying)go.AddComponent<ArchitectureMeshOwner>().Mesh=mesh;return go;
        }
        public static GameObject Boulder(Transform root,Vector3 p,Vector3 size,int seed) {
            var g=Prim.Sphere("NaturalFracturedRock",root,p,size,Color.white);var mf=g.GetComponent<MeshFilter>();var mesh=Object.Instantiate(mf.sharedMesh);var vs=mesh.vertices;
            for(int i=0;i<vs.Length;i++){var v=vs[i];float n=Mathf.PerlinNoise(v.x*4+seed,v.z*4+v.y*3+seed*.7f);vs[i]=v*(.85f+n*.32f);}
            mesh.vertices=vs;mesh.RecalculateNormals();mf.sharedMesh=mesh;g.GetComponent<Renderer>().sharedMaterial=Rock;g.GetComponent<Renderer>().SetPropertyBlock(null);g.AddComponent<SphereCollider>();if(Application.isPlaying)g.AddComponent<ArchitectureMeshOwner>().Mesh=mesh;return g;
        }
        public static void MossPatch(Transform root,Vector3 p,Vector3 normal,int seed) {
            const int n=18;var vs=new List<Vector3>{Vector3.zero};var ts=new List<int>();for(int i=0;i<n;i++){float a=i*Mathf.PI*2/n,r=.68f*(1+.18f*Mathf.Sin(i*1.9f+seed));vs.Add(new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r*.45f,0));}for(int i=0;i<n;i++)ts.AddRange(new[]{0,i+1,(i+1)%n+1});
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.SetColor("_BaseColor",new Color(.18f,.33f,.16f));m.SetFloat("_Smoothness",.26f);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(.015f,.055f,.025f));var g=MeshObject("SubtleWallMoss",root,vs,ts,m,false);g.transform.localPosition=p;g.transform.localRotation=Quaternion.LookRotation(normal);if(Application.isPlaying)g.GetComponent<ArchitectureMeshOwner>().RuntimeMaterial=m;
            for(int i=0;i<5;i++){float a=i*2.4f;var leaf=Prim.Sphere("MossSmallLeaves",g.transform,new Vector3(Mathf.Cos(a)*.16f,Mathf.Sin(a)*.07f,.008f),new Vector3(.095f,.045f,.025f),new Color(.22f,.38f,.18f));}
        }
        public static void Stalactite(Transform root,Vector3 p,float length,int seed) {
            const int sides=9;var vs=new List<Vector3>();var ts=new List<int>();
            for(int k=0;k<4;k++)for(int j=0;j<sides;j++){float a=j*Mathf.PI*2/sides;float r=(1-k/3f)*(.2f+length*.13f)*(1+.14f*Mathf.Sin(j*3+seed));vs.Add(p+new Vector3(Mathf.Cos(a)*r,-k*length/3f,Mathf.Sin(a)*r));}
            for(int k=0;k<3;k++)for(int j=0;j<sides;j++){int a=k*sides+j,b=k*sides+(j+1)%sides;ts.AddRange(new[]{a,b,a+sides,b,b+sides,a+sides});}
            MeshObject("StoneStalactite",root,vs,ts,Rock,false);
        }
        public static void Pool(Transform root,Vector3 p,float rx,float rz,int seed) {
            const int n=40;var vs=new List<Vector3>{p};var ts=new List<int>();
            for(int j=0;j<n;j++){float a=j*Mathf.PI*2/n,r=1+.12f*Mathf.Sin(a*3+seed)+.045f*Mathf.Cos(a*5+seed);vs.Add(p+new Vector3(Mathf.Cos(a)*rx*r,0,Mathf.Sin(a)*rz*r));}
            for(int j=0;j<n;j++)ts.AddRange(new[]{0,(j+1)%n+1,j+1});
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name="ShallowCaveWater";mat.SetColor("_BaseColor",new Color(.19f,.37f,.39f));mat.SetFloat("_Smoothness",.48f);mat.SetFloat("_Metallic",0);mat.SetFloat("_EnvironmentReflections",0);mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",new Color(.025f,.065f,.07f));
            var water=MeshObject("IrregularShallowPool",root,vs,ts,mat,false);if(Application.isPlaying)water.GetComponent<ArchitectureMeshOwner>().RuntimeMaterial=mat;
            // Каменные края пологие; центральная полоса ходьбы остаётся свободной.
            for(int j=0;j<5;j++){float a=(j*.9f+seed);Boulder(root,p+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz),new Vector3(.28f,.12f,.24f),seed+j);}
        }
        public static void Mushroom(Transform root,Vector3 p,float h,float cap,int variation) {
            Prim.Cyl("MushroomStem",root,p+Vector3.up*h*.48f,new Vector3(h*.13f,h*.94f,h*.13f),new Color(.46f,.49f,.4f));
            var g=Prim.Sphere("MushroomDomeCap",root,p+Vector3.up*h,new Vector3(cap,cap*.42f,cap*.9f),variation%2==0?new Color(.26f,.43f,.37f):new Color(.4f,.45f,.32f));
            Prim.SetEmission(g.GetComponent<Renderer>(),new Color(.06f,.2f,.15f));
            Prim.Sphere("MushroomPaleGills",root,p+Vector3.up*(h-.035f),new Vector3(cap*.86f,.045f,cap*.78f),new Color(.36f,.5f,.42f));
            for(int j=0;j<6;j++){float a=j*Mathf.PI*2/6;Prim.Sphere("CapNaturalSpot",root,p+new Vector3(Mathf.Sin(a)*cap*.27f,h+cap*.13f,Mathf.Cos(a)*cap*.24f),new Vector3(cap*.085f,.025f,cap*.07f),new Color(.53f,.62f,.48f));}
        }
    }
}
