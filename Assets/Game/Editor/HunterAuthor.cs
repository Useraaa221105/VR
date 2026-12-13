using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorTools
{
    static class HunterAuthor
    {
        const string Folder="Assets/Game/Resources/Hunter";
        static Mesh clothShape, armorShape;
        static Material coat,shade,hide,edge,metal,skin,boot;
        static Transform Node(string name,Transform parent,Vector3 position)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=position;return t;
        }
        static Material Surface(string name,Color color)
        {
            var p=Folder+"/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);
            if(m!=null)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color,name=name};
            m.SetFloat("_Smoothness",.17f);AssetDatabase.CreateAsset(m,p);return m;
        }
        static Mesh Form(string name,float[] rings,int sides)
        {
            var path=Folder+"/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh!=null)return mesh;
            var vertices=new List<Vector3>();var indices=new List<int>();
            for(int y=0;y<rings.Length;y++)for(int x=0;x<sides;x++){
                float a=x*2*Mathf.PI/sides;
                vertices.Add(new Vector3(Mathf.Sin(a)*rings[y],-.5f+y/(float)(rings.Length-1),Mathf.Cos(a)*rings[y]));
                if(y==0)continue;
                int a0=(y-1)*sides+x,b0=(y-1)*sides+(x+1)%sides;
                indices.AddRange(new[]{a0,b0,a0+sides,b0,b0+sides,a0+sides});
            }
            mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Transform Part(string name,Transform parent,Vector3 position,Vector3 scale,Material material,Vector3 angles=default,bool angular=false)
        {
            var part=Node(name,parent,position);part.localScale=scale;part.localRotation=Quaternion.Euler(angles);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=angular?armorShape:clothShape;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;return part;
        }
        public static void Build()
        {
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Game/Resources","Hunter");
            clothShape=Form("RoundedPanel",new[]{.001f,.42f,.5f,.5f,.42f,.001f},10);
            armorShape=Form("LeatherPanel",new[]{.01f,.43f,.50f,.47f,.40f,.01f},8);
            coat=Surface("HuntingCoat",new Color(.22f,.33f,.27f));
            shade=Surface("Wool",new Color(.19f,.24f,.22f));
            hide=Surface("Leather",new Color(.26f,.13f,.073f));
            edge=Surface("LeatherTrim",new Color(.48f,.25f,.113f));
            metal=Surface("DarkBrass",new Color(.64f,.43f,.21f));
            skin=Surface("Skin",new Color(.67f,.44f,.31f));
            boot=Surface("CharcoalBoot",new Color(.115f,.080f,.066f));
            var root=new GameObject("HunterAvatar");
            try
            {
                var a=root.AddComponent<HunterAvatar>();
                a.waist=Node("Таз",root.transform,Vector3.up*.88f);
                Part("Кожаная куртка — подол",a.waist,Vector3.zero,new Vector3(.43f,.34f,.29f),coat);
                Part("Пояс",a.waist,new Vector3(0,.10f,0),new Vector3(.46f,.135f,.32f),hide,default,true);
                Part("Пряжка",a.waist,new Vector3(0,.11f,.164f),new Vector3(.095f,.089f,.036f),metal,default,true);
                a.midriff=Node("Сочленение куртки",root.transform,Vector3.up*1.08f);
                Part("Подкладка куртки",a.midriff,Vector3.zero,new Vector3(.385f,.39f,.277f),coat);
                a.chest=Node("Грудь и плечевой пояс",root.transform,Vector3.up*1.3f);
                Part("Стёганый охотничий жилет",a.chest,new Vector3(0,-.013f,0),new Vector3(.51f,.54f,.31f),coat);
                Part("Кожаная нагрудная накладка",a.chest,new Vector3(0,-.055f,.107f),new Vector3(.34f,.32f,.16f),hide,default,true);
                Part("Застёжка",a.chest,new Vector3(0,.045f,.186f),new Vector3(.07f,.16f,.027f),metal);
                for(int side=-1;side<=1;side+=2)
                {
                    Part("Наплечник",a.chest,new Vector3(side*.207f,.117f,0),new Vector3(.24f,.22f,.30f),hide,new Vector3(0,0,side*-22),true);
                    for(int strap=0;strap<3;strap++)
                    {
                        float y=.105f-.11f*strap;
                        Part("Лямка на груди",a.chest,new Vector3(side*(.15f-.009f*strap),y,.142f),new Vector3(.062f,.176f,.027f),edge,new Vector3(-14,0,-side*10),true);
                    }
                }
                a.neck=Node("Шея",root.transform,new Vector3(0,1.52f,0));
                Part("Высокий воротник",a.neck,Vector3.zero,new Vector3(.154f,.21f,.164f),hide);
                a.head=Node("Голова",root.transform,new Vector3(0,1.61f,0));
                Part("Кожаный капюшон",a.head,new Vector3(0,.012f,-.025f),new Vector3(.278f,.34f,.263f),shade);
                Part("Лицо",a.head,new Vector3(0,-.014f,.061f),new Vector3(.178f,.24f,.154f),skin);
                Part("Нос",a.head,new Vector3(0,-.012f,.126f),new Vector3(.049f,.077f,.051f),skin,new Vector3(8,0,0));
                Part("Подбородок",a.head,new Vector3(0,-.095f,.083f),new Vector3(.166f,.11f,.133f),hide);
                for(int side=-1;side<=1;side+=2)
                    Part("Глаз",a.head,new Vector3(.038f*side,.026f,.134f),new Vector3(.026f,.018f,.011f),boot);
                a.left=Arm(root.transform,-1);a.right=Arm(root.transform,1);
                a.leftLeg=BootedLeg(root.transform,-1);a.rightLeg=BootedLeg(root.transform,1);

                a.sockets=new HunterAvatar.Socket[5];
                var poses=new[]{new Vector3(-.315f,.03f,.025f),new Vector3(-.15f,-.41f,-.11f),new Vector3(.315f,.03f,.028f),new Vector3(.03f,-.002f,-.24f),new Vector3(.425f,-.12f,-.245f)};
                var titles=new[]{"Лопатка — слева","Сачок — слева за поясом","Тесак — справа","Молоток — пояс сзади","Щит — за спиной"};
                for(int i=0;i<5;i++){
                    var t=Node(titles[i],i==1||i==4?a.chest:a.waist,poses[i]);
                    t.localRotation=i==4?Quaternion.Euler(0,145,0):i==1?Quaternion.Euler(-54,285,-15):Quaternion.Euler(90,0,0);
                    a.sockets[i]=new HunterAvatar.Socket{tool=(ToolType)i,mount=t};
                    Part("Кожаная петля",t,new Vector3(0,0,.026f),new Vector3(.095f,.065f,.115f),hide,default,true);
                }
                a.packMount=Node("Рюкзак — крепление",a.chest,new Vector3(-.018f,-.02f,-.255f));
                a.packVisual=Node("Модель рюкзака",a.packMount,Vector3.zero);
                Part("Сумка с откидным клапаном",a.packVisual,Vector3.zero,new Vector3(.30f,.35f,.22f),hide);
                Part("Клапан",a.packVisual,new Vector3(0,.134f,-.025f),new Vector3(.32f,.093f,.203f),edge);
                Part("Горловина",a.packVisual,new Vector3(0,.151f,0),new Vector3(.244f,.048f,.148f),boot);
                for(int i=-1;i<=1;i+=2){
                    Part("Ремешок турпохода",a.packVisual,new Vector3(i*.093f,-.015f,-.107f),new Vector3(.031f,.235f,.034f),edge);
                    Part("Пряжка рюкзака",a.packVisual,new Vector3(i*.093f,.03f,-.128f),new Vector3(.045f,.058f,.025f),metal,default,true);
                }
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/HunterAvatar.prefab");
                AssetDatabase.SaveAssets();
            }
            finally{Object.DestroyImmediate(root);}
        }

        static HunterAvatar.Hand Arm(Transform root,int side)
        {
            string key=side<0?"Левая":"Правая";
            var arm=new HunterAvatar.Hand();
            arm.upper=Node(key+" — плечо",root,new Vector3(side*.28f,1.25f,0));
            Part("Рукав",arm.upper,new Vector3(0,.025f,0),new Vector3(.140f,.34f,.154f),coat);
            arm.elbow=Node(key+" — локоть",root,new Vector3(side*.31f,1.14f,0));
            Part("Сгиб рукава",arm.elbow,Vector3.zero,new Vector3(.120f,.147f,.129f),shade);
            arm.lower=Node(key+" — предплечье",root,new Vector3(side*.35f,1.03f,0));
            Part("Рукав с локтем",arm.lower,new Vector3(0,-.025f,0),new Vector3(.117f,.32f,.126f),shade);
            Part("Наруч",arm.lower,new Vector3(0,.046f,.008f),new Vector3(.123f,.22f,.134f),hide,default,true);
            Part("Окантовка наруча",arm.lower,new Vector3(0,.123f,0),new Vector3(.126f,.053f,.133f),edge);
            arm.wrist=Node(key+" кисть",root,new Vector3(side*.39f,.94f,.035f));
            arm.palm=Node("Ладонь",arm.wrist,Vector3.zero);
            Part("Кожаная перчатка",arm.palm,new Vector3(0,0,.012f),new Vector3(.086f,.055f,.094f),hide);
            Part("Защита костяшек",arm.palm,new Vector3(0,.024f,.024f),new Vector3(.069f,.022f,.066f),edge,default,true);
            arm.fingerBones=new Transform[15];
            float[] length={.030f,.033f,.037f,.034f,.028f};
            for(int finger=0;finger<5;finger++){
                var thumb=finger==0;
                var parent=arm.palm;
                for(int i=0;i<(thumb?2:3);i++){
                    var start=i==0?new Vector3(side*(thumb?-.043f:-.025f+(finger-1)*.018f),thumb?-.006f:0,thumb?.013f:.047f):Vector3.forward*(length[finger]+.001f);
                    var joint=Node("Палец "+(finger+1)+" сустав "+(i+1),parent,start);
                    if(thumb && i==0)joint.localRotation=Quaternion.Euler(0,side*-44,-side*22);
                    arm.fingerBones[finger*3+i]=joint;parent=joint;
                    float thickness=(thumb?.024f:.017f)*(1-.14f*i);
                    Part("Фаланга",joint,Vector3.forward*length[finger]*.45f,
                        new Vector3(thickness,length[finger]*1.18f,thickness),i==0?hide:edge,new Vector3(90,0,0));
                }
            }
            return arm;
        }

        static HunterAvatar.Leg BootedLeg(Transform root,int side)
        {
            string key=side<0?"Левая":"Правая";
            var leg=new HunterAvatar.Leg();
            leg.upper=Node(key+" — бедро",root,new Vector3(side*.115f,.66f,0));
            Part("Штаны",leg.upper,Vector3.zero,new Vector3(.20f,.49f,.203f),shade);
            leg.knee=Node(key+" колено",root,new Vector3(side*.132f,.43f,.095f));
            Part("Коленный сгиб",leg.knee,Vector3.zero,new Vector3(.152f,.171f,.166f),shade);
            leg.lower=Node(key+" — голень",root,new Vector3(side*.14f,.36f,.04f));
            Part("Штанина",leg.lower,Vector3.zero,new Vector3(.147f,.49f,.155f),shade);
            Part("Голенище сапога",leg.lower,new Vector3(0,.075f,0),new Vector3(.16f,.31f,.172f),boot);
            Part("Ремень сапога",leg.lower,new Vector3(0,.144f,0),new Vector3(.167f,.072f,.174f),edge);
            leg.foot=Node(key+" стопа",root,new Vector3(side*.135f,.075f,.065f));
            Part("Сапог",leg.foot,new Vector3(0,-.018f,.068f),new Vector3(.176f,.145f,.303f),boot,default,true);
            Part("Подошва",leg.foot,new Vector3(0,-.058f,.072f),new Vector3(.184f,.058f,.308f),hide,default,true);
            return leg;
        }
    }
}

