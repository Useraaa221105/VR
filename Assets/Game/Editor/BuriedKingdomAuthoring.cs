using System.IO;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    public static partial class BuriedKingdomAuthoring
    {
        const string Folder = "Assets/Game/Dungeon/Floor04_DragonLair/Environment/BuriedKingdom";
        const string CatalogPath = "Assets/_Project/Configs/Original/Floor_4.asset";
        const string CoverPath = "Assets/Game/Dungeon/Floor04_DragonLair/Environment/FireCover_Floor4_Generated/FireCover.prefab";

        public static void Author()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var catalog = AssetDatabase.LoadAssetAtPath<DungeonPrefabCatalog>(CatalogPath);
            var cover = AssetDatabase.LoadAssetAtPath<GameObject>(CoverPath);
            if (catalog == null || catalog.Floor != 4 || cover == null) throw new System.InvalidOperationException("Не найдены каталог 4 и укрытие.");
            var stone = Palette("Limestone", new Color(.38f,.44f,.54f));
            var dark = Palette("Basalt", new Color(.19f,.22f,.28f));
            var tiles = Palette("Flagstones", new Color(.27f,.31f,.36f));
            var pale = Palette("BrokenStone", new Color(.50f,.53f,.56f));
            var wood = Palette("CharredWood", new Color(.11f,.072f,.05f));
            var root = new GameObject("Погребённое королевство");
            try
            {
                var block = root.AddComponent<DungeonBlock>();
                block.Floor = 4;
                block.SourceKey = "BuriedKingdom36";
                block.Footprint = new Bounds(new Vector3(0,6,-3.5f),new Vector3(36,12,43));
                block.PlacementSearchZone = new Bounds(Vector3.up,new Vector3(15,2,16));
                var layout = root.AddComponent<DragonArenaLayout>();

                var square = Node("Центральная площадь 36 м", root.transform, Vector3.zero);
                Cube("Основание", square, new Vector3(0,-.18f,0),new Vector3(36,.36f,36),tiles);
                for(int i=0;i<8;i++)
                {
                    Cube("Полоса брусчатки",square,new Vector3(0,.004f,-14+4*i), new Vector3(28,.009f,.09f),dark,false);
                    Cube("Поперечный шов",square,new Vector3(-14+4*i,.004f,0), new Vector3(.09f,.009f,28),dark,false);
                }
                var cave = Node("Пещера и ограждение",root.transform,Vector3.zero);
                Cube("Север",cave,new Vector3(0,6,18.2f),new Vector3(36.8f,12,.4f),dark);
                foreach(int side in new[]{-1,1})
                {
                    Cube("Боковая стена",cave,new Vector3(18.2f*side,6,0),new Vector3(.4f,12,36.4f),dark);
                    Cube("Стена у входа",cave,new Vector3(11f*side,6,-18.2f),new Vector3(14.4f,12,.4f),dark);
                    for(int i=0;i<4;i++)
                    {
                        var rock=Cube("Нависающий камень",cave,new Vector3(17.6f*side,9.6f,-13+i*8.2f),new Vector3(1.9f,3.8f,4),stone,false);
                        rock.transform.localRotation=Quaternion.Euler(0,0,side*(i%2==0?17:29));
                    }
                }

                var street=Node("Заброшенная улица",root.transform,new Vector3(0,0,-21.5f));
                Cube("Дорога",street,new Vector3(0,-.18f,0),new Vector3(16,.36f,7f),tiles);
                Cube("Завал входного спуска",street,new Vector3(0,2.1f,-3.6f),new Vector3(16,4.2f,.45f),dark);
                foreach(int side in new[]{-1,1})
                {
                    Cube("Граница улицы",street,new Vector3(8.2f*side,2.4f,0),new Vector3(.45f,4.8f,7),dark);
                    Ruin(street,new Vector3(side*5.10f,0,0),side,stone,pale,wood);
                }
                var ruins=Node("Руины и остатки башен",root.transform,Vector3.zero);
                foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1})
                {
                    var house=Ruin(ruins,new Vector3(x*15,0,z*14.45f),x,stone,pale,wood);
                    house.localRotation=Quaternion.Euler(0,z==-1?180:0,0);
                    Cube("Остаток сторожевой башни",ruins,new Vector3(x*16.6f,3.2f,z*16.55f),new Vector3(2.2f,6.4f,2.2f),stone);
                }

                var covers=Node("Четыре каменных укрытия",root.transform,Vector3.zero);
                foreach(int x in new[]{-1,1}) foreach(int z in new[]{-1,1})
                {
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(cover,covers);
                    instance.transform.localPosition=new Vector3(x*10,0,z*7.1f);
                }
                var perches=Node("Три насеста",root.transform,Vector3.zero);
                var perchPoints=new[]{new Vector3(-11.2f,5.7f,0),new Vector3(11.2f,5.7f,0),new Vector3(0,5.7f,11.2f)};
                layout.Perches=new Transform[3];
                for(int i=0;i<3;i++)
                {
                    var foot=perchPoints[i];
                    var ledge=Node("Насест "+(i+1),perches,foot);
                    var toward=new Vector3(-foot.x,0,-foot.z);
                    ledge.localRotation=Quaternion.LookRotation(toward,Vector3.up);
                    Cube("Площадка",ledge,new Vector3(0,-.30f,0),new Vector3(4.8f,.60f,4.2f),pale);
                    Cube("Каменная опора",ledge,new Vector3(0,-3.15f,-.65f),new Vector3(2.1f,5.1f,2.0f),stone);
                    layout.Perches[i]=ledge;
                }
                var points=Node("Метки игрового маршрута",root.transform,Vector3.zero);
                layout.Entrance=Node("Вход игрока",points,new Vector3(0,0,-22.5f));
                layout.VictoryPortal=Node("Портал после победы",points,new Vector3(0,0,16.0f));
                layout.Ground=new[]{
                    Node("Дракон и центр посадки",points,new Vector3(0,0,-1)),
                    Node("Посадка справа",points,new Vector3(1.8f,0,3.8f)),
                    Node("Посадка слева",points,new Vector3(-1.8f,0,3.8f))};
                var lights=Node("Освещение и следы огня",root.transform,Vector3.zero);
                var lamp=Node("Мягкий свет пещеры",lights,new Vector3(0,10,-3)).gameObject.AddComponent<Light>();
                lamp.type=LightType.Directional;
                lamp.transform.localRotation=Quaternion.Euler(50,-30,0);
                lamp.color=new Color(.93f,.95f,1f);
                lamp.intensity=1.15f;
                lamp.shadows=LightShadows.None;
                for(int i=0;i<7;i++)
                {
                    float side=i%2==0?1:-1;
                    var scorch=Cube("След огня",lights,new Vector3(side*(5.5f+i*.5f),.016f,-11+3.5f*i),
                        new Vector3(.8f+i*.12f,.012f,1.5f),wood,false);
                    scorch.transform.localRotation=Quaternion.Euler(0,i*31,0);
                }
                DressCity(root.transform, cave, square, street, ruins, perches, stone, dark, pale, wood);
                RestoreCityDetail(root.transform,stone,pale,wood);
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/BuriedKingdom.prefab");
                if(prefab==null)throw new System.InvalidOperationException("Не удалось сохранить город.");
                catalog.Blocks=new[]{prefab};
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                Debug.Log("DRAGON08_AUTHORED covers=4 perches=3 arena=36x36");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Material Palette(string name, Color color)
        {
            var path=Folder+"/"+name+".mat";
            var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(existing!=null)
            {
                existing.SetColor("_BaseColor",color);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new System.InvalidOperationException("Не найден URP Lit.");
            var material=new Material(shader){name=name};
            material.SetColor("_BaseColor",color);
            material.SetFloat("_Smoothness",.08f);
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static Transform Ruin(Transform parent, Vector3 at, int side, Material stone, Material pale, Material wood)
        {
            var root=Node("Разрушенный дом",parent,at);
            Cube("Дальний фасад",root,new Vector3(0,1.65f,1.32f),new Vector3(3.15f,3.3f,.43f),stone);
            Cube("Целая стена",root,new Vector3(side*1.4f,1.20f,0),new Vector3(.42f,2.4f,3.12f),stone);
            Cube("Обломок стены",root,new Vector3(-side*1.4f,.76f,.44f),new Vector3(.42f,1.52f,1.85f),pale);
            var beam=Cube("Обгоревшая балка",root,new Vector3(.17f,1.45f,-.3f),new Vector3(.17f,3.4f,.2f),wood,false);
            beam.transform.localRotation=Quaternion.Euler(29,0,37*side);
            for(int i=0;i<3;i++)
            {
                var chunk=Cube("Обломок фасада",root,new Vector3(-.8f+i*.72f,.24f,-.85f),
                    new Vector3(.45f,.46f,.54f),pale,false);
                chunk.transform.localRotation=Quaternion.Euler(11+i*9,i*27,17*side);
            }
            return root;
        }

        static Transform Node(string name,Transform parent,Vector3 position)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);t.localPosition=position;
            return t;
        }

        static GameObject Cube(string name,Transform parent,Vector3 at,Vector3 size,Material material,bool collider=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;
            var t=go.transform;t.SetParent(parent,false);t.localPosition=at;t.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=material;
            if(!collider)Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}



