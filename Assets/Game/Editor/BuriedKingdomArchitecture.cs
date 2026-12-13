using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    public static partial class BuriedKingdomAuthoring
    {
        static void DressCity(Transform root, Transform cave, Transform square, Transform street,
            Transform ruins, Transform perches, Material stone, Material dark, Material pale, Material wood)
        {
            var mortar = Palette("BlueMortar", new Color(.30f, .36f, .44f));
            var tan = Palette("DustyMasonry", new Color(.44f, .43f, .39f));
            var ember = Palette("Ember", new Color(.88f, .34f, .12f));
            ember.EnableKeyword("_EMISSION");
            ember.SetColor("_EmissionColor", new Color(1.5f, .38f, .08f));
            EditorUtility.SetDirty(ember);
            var caveShell = Node("Своды большой пещеры", root, Vector3.zero);
            foreach (var r in cave.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;

            var floor = Node("Брусчатка площади", square, Vector3.zero);
            for (int row = 0; row < 24; row++)
                for (int col = 0; col < 26; col++)
                {
                    float x = -17.1f + col * 1.35f + (row % 2) * .32f;
                    float z = -17.2f + row * 1.49f;
                    float jitter = Pattern(col, row, 3);
                    var tile = Cube("Камень", floor, new Vector3(x, .006f + .007f * jitter, z),
                        new Vector3(1.31f - jitter * .08f, .022f, 1.44f - jitter * .09f),
                        jitter > .87f ? stone : mortar, false);
                    tile.transform.localRotation = Quaternion.Euler(0, 3f * (jitter - .5f), 0);
                }
            BakeVisuals(floor, "SquarePaving");
            var road = Node("Камень мостовой", street, Vector3.zero);
            for (int z=0; z<8; z++) for(int x=0; x<9; x++)
                Cube("Брусчатка", road, new Vector3((x-4)*.83f + (z%2)*.13f,.008f,-3.11f+z*.86f),
                    new Vector3(.80f,.027f,.81f), Pattern(x,z,17)>.69f ? stone : mortar,false);
            BakeVisuals(road, "RoadPaving");

            int index=0;
            foreach (var parent in new[]{street,ruins})
            {
                foreach (var foundation in parent.Cast<Transform>().Where(t=>t.name=="Разрушенный дом").ToArray())
                {
                    int variant=index++;
                    var building=Node(variant<2 ? "Дома входной улицы" : "Руины жилого квартала", foundation, Vector3.zero);
                    foreach(var r in foundation.GetComponentsInChildren<MeshRenderer>()) r.enabled=false;
                    building.localRotation=Quaternion.Euler(0,variant==0?-90:variant==1?90:0,0);
                    foreach(var collider in foundation.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
                    Townhouse(building,variant,stone,pale,mortar,tan,wood,ember);
                    BakeVisuals(building,"Townhouse"+variant);
                }
            }
            var rubble=Node("Каменные осыпи за пределами проходов",ruins,Vector3.zero);
            for (int side=-1;side<=1;side+=2)
                for(int i=0;i<19;i++)
                {
                    float v=Pattern(i,side+1,8);
                    var piece=Cube("Осыпь",rubble,new Vector3(side*(16f+v*1.4f),.18f+v*.5f,-15+i*1.66f),
                        new Vector3(.3f+v*.8f,.38f+v*.7f,.35f+v*.65f),v>.4f?pale:dark,false);
                    piece.transform.localRotation=Quaternion.Euler(24*i,31*i,15*i);
                }
            BakeVisuals(rubble,"Rubble");

            int perchIndex=0;
            foreach(var perch in perches.Cast<Transform>().ToArray())
            {
                var visual=Node("Руины башни насеста",perch,Vector3.zero);
                foreach(var renderer in perch.GetComponentsInChildren<MeshRenderer>()) renderer.enabled=false;
                Cube("Карниз насеста",visual,new Vector3(0,-.27f,0),new Vector3(4.8f,.54f,4.2f),pale,false);
                Cube("Ложемент",visual,new Vector3(0,-.66f,0),new Vector3(4.54f,.25f,4.04f),mortar,false);
                for(int r=0;r<10;r++)
                {
                    float width=2.10f+(r<2?.12f:0);
                    Cube("Камень опоры",visual,new Vector3(0,-5.41f+r*.48f,-.65f),
                        new Vector3(width,.46f,1.96f),r%3==0?stone:dark,false);
                }
                for(int s=-1;s<=1;s+=2)
                {
                    Cube("Контрфорс",visual,new Vector3(s*1.36f,-4.52f,-1.10f),new Vector3(.58f,2.25f,1.12f),stone,false);
                    Cube("Остаток зубца",visual,new Vector3(s*1.98f,.12f,-1.65f),new Vector3(.55f,.35f,.64f),stone,false);
                }
                BakeVisuals(visual,"Perch"+perchIndex++);
            }

            Cube("Дно пещеры",caveShell,new Vector3(0,-.47f,-4),new Vector3(76,.32f,76),dark,false);
            CaveFaces(caveShell, mortar, dark);
        }

        static void Townhouse(Transform root,int id,Material stone,Material trim,Material mortar,
            Material tan,Material wood,Material ember)
        {
            float w = id % 2 == 0 ? 3.4f : 3.72f;
            float h = id % 3 == 0 ? 7.45f : 5.42f;
            var masonry = id % 3 == 1 ? tan : stone;
            Cube("Каменный тыл",root,new Vector3(0,h*.5f,1.42f),new Vector3(w,h,.32f),masonry);
            Cube("Рваный бок",root,new Vector3(w*.5f-.15f,h*.38f,.24f),new Vector3(.29f,h*.76f,2.6f),masonry);
            Cube("Часть боковой стены",root,new Vector3(-w*.5f+.18f,h*.23f,.54f),new Vector3(.35f,h*.46f,1.9f),mortar);
            ColliderBox(root,"Косяк",new Vector3(-1.10f,1.5f,-1.35f),new Vector3(.83f,3f,.32f));
            ColliderBox(root,"Косяк",new Vector3(1.10f,1.5f,-1.35f),new Vector3(.83f,3f,.32f));
            int rows=Mathf.FloorToInt(h/.32f);
            for(int y=0;y<rows;y++) for(int x=0;x<8;x++)
            {
                float px=(x+.5f)*w/8f-w*.5f;
                float py=.16f+y*.32f;
                bool door = py<1.56f && Mathf.Abs(px)<.66f;
                bool arch = py>=1.56f && py<2.04f && px*px+(py-1.50f)*(py-1.50f)<.65f*.65f;
                bool window = (Mathf.Abs(px+.78f)<.36f || Mathf.Abs(px-.78f)<.36f) &&
                    (py>3.15f&&py<4.44f || py>5.42f&&py<6.75f);
                float noise=Pattern(x,y,id);
                if(door||arch||window||y>rows-6&&noise<.36f || y>rows-10&&id%2==1&&x<2)continue;
                float offset=y%2==0?0:(x==0||x==7?0:.045f);
                Cube("Кладка фасада",root,new Vector3(px+offset,py,-1.35f-(noise-.5f)*.045f),
                    new Vector3(w/8f-.022f,.299f,.34f),noise>.82f?trim:noise<.17f?mortar:masonry,false);
            }
            for(int a=0;a<=8;a++)
            {
                float rad=a*Mathf.PI/8f;
                var voussoir=Cube("Клин дверной арки",root,new Vector3(Mathf.Cos(rad)*.73f,1.49f+Mathf.Sin(rad)*.67f,-1.54f),
                    new Vector3(.24f,.28f,.23f),trim,false);
                voussoir.transform.localRotation=Quaternion.Euler(0,0,a*22.5f);
            }
            foreach(float x in new[]{-.78f,.78f})
            {
                for(float level=3.08f;level<h-.80f;level+=2.3f)
                {
                    Cube("Каменный подоконник",root,new Vector3(x,level,-1.54f),new Vector3(.89f,.15f,.4f),trim,false);
                    Cube("Обломок рамы",root,new Vector3(x-.28f,level+.52f,-1.42f),new Vector3(.073f,1.02f,.10f),wood,false);
                }
            }
            for(int beam=0;beam<5;beam++)
            {
                float x=(beam-2)*.52f;
                var rafter=Cube("Балки сорванной крыши",root,new Vector3(x,h-.12f,.48f),new Vector3(.16f,.18f,1.3f+Pattern(beam,id,3)),
                    wood,false);
                rafter.transform.localRotation=Quaternion.Euler((beam%2==0?1:-1)*(5+id*3),0,0);
                if((beam+id)%3!=0)
                {
                    var tile=Cube("Остатки кровли",root,new Vector3(x,h+.12f,.90f),new Vector3(.53f,.10f,1.17f),mortar,false);
                    tile.transform.localRotation=Quaternion.Euler(-18,0,0);
                }
            }
            if(id%2==0)
            {
                Cube("Обломок балкона",root,new Vector3(.79f,3.0f,-1.62f),new Vector3(1.36f,.14f,.77f),wood,false);
                Cube("Остаток перил",root,new Vector3(1.28f,3.43f,-1.92f),new Vector3(.1f,.76f,.10f),wood,false);
            }
            var plank=Cube("Упавшая ставня",root,new Vector3(-.90f,.22f,-1.40f),new Vector3(.52f,.10f,.82f),wood,false);
            plank.transform.localRotation=Quaternion.Euler(28,17,0);
            Cube("Брошенный ящик",root,new Vector3(1.06f,.28f,-1.56f),new Vector3(.52f,.56f,.46f),wood,false);
            var pottery=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pottery.name="Покинутая посуда";
            pottery.transform.SetParent(root,false);
            pottery.transform.localPosition=new Vector3(1.06f,.34f,-1.91f);
            pottery.transform.localScale=new Vector3(.28f,.12f,.28f);
            pottery.GetComponent<Renderer>().sharedMaterial=tan;
            Object.DestroyImmediate(pottery.GetComponent<Collider>());
            if(id<2||id==4)
            {
                Cube("Жаровня у двери",root,new Vector3(-1.03f,1.78f,-1.58f),new Vector3(.26f,.29f,.29f),wood,false);
                Cube("Тлеющие угли",root,new Vector3(-1.03f,1.94f,-1.60f),new Vector3(.18f,.045f,.20f),ember,false);
            }
        }

        static void CaveFaces(Transform root,Material stone,Material shadow)
        {
            const int facets=22;
            const int bands=5;
            var ring=new Vector3[bands+1,facets+1];
            for(int y=0;y<=bands;y++)for(int i=0;i<=facets;i++)
            {
                float angle=i*2*Mathf.PI/facets;
                float shift=Pattern(i%facets,y,42);
                float radius=32f-3.05f*y+3.75f*shift;
                ring[y,i]=new Vector3(Mathf.Cos(angle)*radius, -2.5f+y*7f+2f*shift,
                    Mathf.Sin(angle)*(radius+2f)-3f);
            }
            var vertices=new List<Vector3>();
            var bright=new List<int>();
            var dark=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c,List<int> tris)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),new Vector3(0,8,-3)-(a+b+c)/3f)<0)
                    (b,c)=(c,b);
                tris.Add(vertices.Count);
                tris.Add(vertices.Count+1);
                tris.Add(vertices.Count+2);
                vertices.Add(a);vertices.Add(b);vertices.Add(c);
            }
            for(int y=0;y<bands;y++)for(int i=0;i<facets;i++)
            {
                Face(ring[y,i],ring[y+1,i],ring[y,i+1],Pattern(i,y,73)>.38f?bright:dark);
                Face(ring[y,i+1],ring[y+1,i],ring[y+1,i+1],Pattern(i,y,47)>.50f?bright:dark);
            }
            for(int i=0;i<facets;i++) Face(ring[bands,i],new Vector3(0,35,-3),ring[bands,i+1],dark);
            var mesh=new Mesh { name="Скальные своды" };
            mesh.SetVertices(vertices);mesh.subMeshCount=2;
            mesh.SetTriangles(bright,0);mesh.SetTriangles(dark,1);mesh.RecalculateNormals();mesh.RecalculateBounds();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh(mesh,"Cavern");
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{stone,shadow};
        }

        static void ColliderBox(Transform parent,string name,Vector3 position,Vector3 size)
        {
            Node(name,parent,position).gameObject.AddComponent<BoxCollider>().size=size;
        }

        static void BakeVisuals(Transform root,string name)
        {
            var filters=root.GetComponentsInChildren<MeshFilter>();
            var groups=filters.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial).ToArray();
            for(int i=0;i<groups.Length;i++)
            {
                var piece=Node(groups[i].Key.name,root,Vector3.zero);
                var instances=groups[i].Select(f=>new CombineInstance
                {
                    mesh=f.sharedMesh,
                    transform=root.worldToLocalMatrix*f.transform.localToWorldMatrix
                }).ToArray();
                var mesh=new Mesh { name=name+i };
                mesh.CombineMeshes(instances,true,true);
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh(mesh,name+i);
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial=groups[i].Key;
            }
            foreach(var filter in filters)
            {
                if(filter.TryGetComponent<Collider>(out _))
                {
                    Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(filter);
                }
                else Object.DestroyImmediate(filter.gameObject);
            }
        }

        static Mesh SaveMesh(Mesh mesh,string name)
        {
            var path=Folder+"/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing==null)
            {
                AssetDatabase.CreateAsset(mesh,path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh,existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static float Pattern(int x,int y,int seed)
        {
            uint hash=unchecked((uint)(x*73856093 ^ y*19349663 ^ seed*83492791));
            hash^=hash>>13;
            hash=unchecked(hash*1274126177u);
            return (hash&1023u)/1023f;
        }
    }
}


