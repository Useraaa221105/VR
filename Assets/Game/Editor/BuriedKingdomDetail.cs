using UnityEngine;
using UnityEditor;
using System.Linq;
namespace Podz.EditorTools
{
    public static partial class BuriedKingdomAuthoring
    {
        static void RestoreCityDetail(Transform root, Material stone, Material pale, Material wood)
        {
            var slate=Palette("Slate",new Color(.25f,.32f,.39f));
            var ash=Palette("Ash",new Color(.32f,.30f,.28f));
            var glow=Palette("CoalLight",new Color(1,.48f,.12f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor",new Color(2.5f,.69f,.16f));
            EditorUtility.SetDirty(glow);
            int id=0;
            foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t.name=="Разрушенный дом").ToArray())
            {
                var house=t.Cast<Transform>().First(child=>child.name.Contains("улицы")||child.name.Contains("квартала"));
                var g=Node("Крыло дома и остатки мастерской",house,Vector3.zero);
                int floors=id%3==0?3:2;
                for(int level=0;level<floors;level++){
                    float y=level*2.32f;
                    for(int side=-1;side<=1;side+=2){
                        float x=side*1.82f;
                        Cube("Простенок",g,new Vector3(x,y+.95f,.91f),new Vector3(.32f,1.90f,1.40f),stone,false);
                        Cube("Подоконная кладка",g,new Vector3(x,y+.32f,-.43f),new Vector3(.39f,.64f,1.35f),pale,false);
                        Cube("Переплёт",g,new Vector3(x,y+1.18f,-.45f),new Vector3(.13f,1.2f,.09f),wood,false);
                    }
                    for(int j=0;j<4;j++)
                        Cube("Лаги",g,new Vector3(-1.33f+j*.82f,y+2.1f,.1f),new Vector3(.15f,.17f,2.8f),wood,false);
                }
                for(int j=0;j<7-id%3;j++){
                    var roof=Cube("Сланец обрушенной кровли",g,new Vector3(-1.65f+j*.46f,floors*2.32f+.3f,.72f),new Vector3(.44f,.14f,1.86f),slate,false);
                    roof.transform.localRotation=Quaternion.Euler(-25,0,0);
                }
                Cube("Дымовая труба",g,new Vector3(1.18f,floors*2.32f+.37f,.94f),new Vector3(.49f,1.63f,.56f),ash,false);
                Cube("Жаровня",g,new Vector3(-1.08f,.54f,-1.84f),new Vector3(.50f,.20f,.43f),wood,false);
                for(int j=0;j<3;j++)Cube("Угли",g,new Vector3(-1.22f+j*.13f,.69f,-1.84f),new Vector3(.10f,.13f,.17f),glow,false);
                BakeVisuals(g,"HousingWing"+id++);
            }
            var layout=root.GetComponent<DragonArenaLayout>();
            id=0;
            foreach(var perch in layout.Perches){
                var g=Node("Кольцевая башня с проломами",perch,Vector3.zero);
                for(int row=0;row<11;row++) for(int j=0;j<12;j++){
                    float a=(j+(row%2)*.5f)*30*Mathf.Deg2Rad;
                    if(row<6 && Mathf.Abs(Mathf.Sin(a))<.34f && Mathf.Cos(a)>.4f)continue;
                    float radius=row>=9?2.06f:1.82f;
                    var block=Cube("Кладка башни",g,new Vector3(radius*Mathf.Sin(a),-5.44f+row*.49f,radius*Mathf.Cos(a)),new Vector3(radius*.51f,.48f,.44f),row%4==0?pale:stone,false);
                    block.transform.localRotation=Quaternion.Euler(0,a*Mathf.Rad2Deg,0);
                }
                BakeVisuals(g,"RoundTower"+id++);
            }
            id=0;
            foreach(var cover in root.GetComponentsInChildren<FireCover>()){
                var visual=cover.GetComponentInChildren<MeshCollider>().transform;
                visual.GetComponent<MeshRenderer>().enabled=false;
                var g=Node("Разбитая опора городской арки",visual,Vector3.zero);
                for(int row=0;row<9;row++){
                    float radius=Mathf.Lerp(1.29f,.65f,row/8f);
                    for(int j=0;j<8;j++){
                        if(row>6 && (j+id)%8==2)continue;
                        float a=(j+(row%2)*.5f)*Mathf.PI/4;
                        var stonework=Cube("Камень опоры",g,new Vector3(radius*.82f*Mathf.Sin(a),.20f+row*.40f,radius*.74f*Mathf.Cos(a)),new Vector3(radius*.75f,.40f,radius*.51f),row%3==0?pale:stone,false);
                        stonework.transform.localRotation=Quaternion.Euler(0,a*Mathf.Rad2Deg,0);
                    }
                }
                Cube("Сломанная капитель",g,new Vector3(.08f,3.56f,0),new Vector3(1.28f,.30f,1.04f),id%2==0?ash:pale,false);
                if(id%2==1)for(int tier=0;tier<4;tier++) Cube("Остаток примыкающей стены",g,new Vector3(.72f,.21f+tier*.41f,.19f),new Vector3(.94f-tier*.09f,.40f,.75f),stone,false);
                g.localRotation=Quaternion.Euler(0,33*id,0);
                BakeVisuals(g,"BrokenPier"+id++);
            }
            var rim=Node("Дальний уступ и сталактиты",root,Vector3.zero);
            for(int i=0;i<74;i++){
                float a=i*Mathf.PI*2/74;
                float n=Pattern(i,4,71);
                var rock=Cube("Скальный пласт",rim,new Vector3(29*Mathf.Sin(a),1+n,33*Mathf.Cos(a)-3),new Vector3(5+n,5+n*6,5+n*3),n>.55f?slate:ash,false);
                rock.transform.localRotation=Quaternion.Euler(13+n*23,a*Mathf.Rad2Deg,17*n);
                if(i%5==0){
                    var tooth=Cube("Скол свода",rim,new Vector3(21*Mathf.Sin(a),16+n*4,23*Mathf.Cos(a)-3),new Vector3(1+n,5+n*4,1.2f),slate,false);
                    tooth.transform.localRotation=Quaternion.Euler(8,30*i,12);
                }
            }
            BakeVisuals(rim,"DistantCliffs");
            foreach(var lamp in root.GetComponentsInChildren<Light>()){if(lamp.type==LightType.Directional){lamp.color=new Color(.91f,.94f,1f);lamp.intensity=1.32f;lamp.transform.localRotation=Quaternion.Euler(43,155,0);}}
            var wear=Node("Сколы и заплаты в мостовой",root,Vector3.zero);
            for(int i=0;i<95;i++){
                float x=33*(Pattern(i,1,5)-.5f),z=33*(Pattern(i,2,6)-.5f);
                var patch=Cube("Кромка скола",wear,new Vector3(x,.032f,z),new Vector3(.18f+.39f*Pattern(i,3,8),.006f,.043f),ash,false);
                patch.transform.localRotation=Quaternion.Euler(0,37*i,0);
            }
            BakeVisuals(wear,"PavingWear");
        }
    }
}

