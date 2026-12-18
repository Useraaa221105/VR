using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const float AtlasStone=.816f, AtlasPaving=.823f, AtlasEmber=.838f;
            MaterialPropertyBlock _atlas;


            Vector3 _atlasHall;
            Vector3 AtlasFloorOrigin(int number)
            {
                if(number==2 && Rooms.Length>6) return Rooms[6].center;
                if(number==3){
                    foreach(Transform node in _world){
                        if(node.name=="Decor_"+RoomTypes.Names[3][3])
                            return _world.InverseTransformPoint(node.position);
                    }
                }
                return number==4?new Vector3(0,0,9):C;
            }

            internal void AtlasInteriors(int floor)
            {
                if(_atlas==null||floor<2)return;
                if(floor==4){
                    // Scorched colonnade outside the interactive arena; the dragon,
                    // cover pillars and landing points retain their original geometry.
                    var ink=new Color(.75f,.50f,.35f);
                    for(int s=-1;s<=1;s+=2){
                        var baseAt=new Vector3(s*18.9f,-1.75f,-14.8f);
                        CaveScan(baseAt+new Vector3(s*1.15f,-3.6f,1.77f),
                            new Vector3(8.6f,4.1f,7.75f),s*24,new Color(.28f,.22f,.18f));
                        GrottoModel("pillar",baseAt,new Vector3(2.5f,9.75f,2.6f),s*21,ink,AtlasStone);
                        GrottoModel("wall_archedwindow_open",new Vector3(s*22.35f,-1.65f,-10.3f),
                            new Vector3(7.1f,9.45f,2.06f),s*-27,ink,AtlasStone);
                        GrottoModel("wall_cracked",new Vector3(s*25.7f,-1.77f,12.9f),
                            new Vector3(5.9f,6.65f,1.93f),s*18,ink*.80f,AtlasStone);
                    }
                    return;
                }

                Bounds r=Rooms[0];float best=float.PositiveInfinity;
                foreach(var candidate in Rooms){
                    float distance=(candidate.center-_atlasHall).sqrMagnitude;
                    if(distance<best){best=distance;r=candidate;}
                }
                if(floor==3 && best>1.25f) return;
                bool fort=floor==3;
                float wide=fort?r.extents.x-.20f:3.72f, longSide=fort?r.extents.z-.19f:3.55f;
                float spring=fort?4.76f:3.12f, rise=fort?1.76f:2.08f;
                var stone=fort?new Color(.35f,.47f,.60f):new Color(.65f,.59f,.39f);
                Vector3 P(float x,float y,float z)=>r.center+new Vector3(x,y,z);
                Vector3 Arc(float a,float z)=>P(-Mathf.Cos(a)*wide,spring+Mathf.Sin(a)*rise,z);
                void Panel(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color tint)
                {
                    var normal=Vector3.Cross(c-a,d-a).normalized;
                    var color=new Color(tint.r,tint.g,tint.b,AtlasStone);
                    CaveTriangle(a,c,d,normal,normal,normal,color,color,color);
                    CaveTriangle(a,d,e,normal,normal,normal,color,color,color);
                }
                // Rebuild the missing roofs as chamber geometry and leave a rift
                // on the ruin side. Highest game-space feature in either room remains below.
                const int sectors=22;
                for(int i=0;i<sectors;i++){
                    float a=i*Mathf.PI/sectors,b=(i+1)*Mathf.PI/sectors;
                    for(int j=0;j<8;j++){
                        if(!fort&&i>=7&&i<=10&&j>=2&&j<=4) continue;
                        if(fort&&i>=9&&i<=11&&j>=4&&j<=5) continue;
                        float z0=Mathf.Lerp(-longSide,longSide,j/8f),z1=Mathf.Lerp(-longSide,longSide,(j+1)/8f);
                        var tint=stone*(.85f+.13f*Mathf.Sin((i*17+j*8)*.25f));
                        Panel(Arc(a,z0),Arc(a,z1),Arc(b,z1),Arc(b,z0),tint);
                    }
                }
                foreach(float side in new[]{-1f,1f}){
                    for(int i=0;i<sectors;i++){
                        float a=i*Mathf.PI/sectors,b=(i+1)*Mathf.PI/sectors;
                        var p=Arc(a,side*longSide);var q=Arc(b,side*longSide);
                        var pa=p+(p-P(0,spring,side*longSide)).normalized*.36f;
                        var qa=q+(q-P(0,spring,side*longSide)).normalized*.36f;
                        Panel(p,q,qa,pa,stone*1.32f);
                    }
                }
                if(!fort){
                    // Ivy is carried by two vault piers, never sprayed over the path.
                    NatureIvy(this,P(-3.64f,3.08f,-3.39f),1.82f,new Color(.30f,.32f,.12f),new Color(.50f,.55f,.21f),44);
                    NatureIvy(this,P(3.58f,3.09f,3.51f),2.05f,new Color(.28f,.33f,.13f),new Color(.43f,.49f,.18f),26);
                }
                foreach(float depth in new[]{-.71f,.02f,.72f}){
                    if(!fort && Mathf.Abs(depth)<.10f) continue;
                    float z=longSide*depth;
                    for(int i=0;i<sectors;i++){
                        float a=i*Mathf.PI/sectors, b=(i+1)*Mathf.PI/sectors;
                        var v0=Arc(a,z)-Vector3.up*.14f;var v1=Arc(b,z)-Vector3.up*.14f;
                        var half=Vector3.forward*(fort?.26f:.34f);
                        Panel(v0-half,v0+half,v1+half,v1-half,stone*1.23f);
                    }
                }
            }

            internal void SetAtlas(int floor)
            {
                Texture2D Load(string name)=>Resources.Load<Texture2D>(PilotAssets+name);
                var wall=Load("wall_albedo");var paving=Load("floor_albedo");
                if(wall==null||paving==null)return;
                _atlas=new MaterialPropertyBlock();
                _atlas.SetFloat("_AtlasFloor",floor);
                // Fortress cells are generated at runtime. Bind this layer on the same
                // property block as the fine paving/stone maps, once per floor build.
                if (floor == 3 && _material != null && _material.GetTexture("_StoneWeather") is Texture weather)
                {
                    _atlas.SetTexture("_StoneWeather", weather);
                    _atlas.SetFloat("_StoneWeatherStrength", _material.GetFloat("_StoneWeatherStrength"));
                }
                _atlas.SetVector("_AtlasOrigin",_world.TransformPoint(C));
                _atlasHall=AtlasFloorOrigin(floor);
                _atlas.SetVector("_AtlasHall",_world.TransformPoint(_atlasHall));
                _atlas.SetTexture("_GrottoWall",wall);
                _atlas.SetTexture("_GrottoFloor",paving);
                var wallNormal=Load("wall_normal");var floorNormal=Load("floor_normal");var rock=Load("rock_albedo");
                if(wallNormal!=null)_atlas.SetTexture("_GrottoWallNormal",wallNormal);
                if(floorNormal!=null)_atlas.SetTexture("_GrottoFloorNormal",floorNormal);
                if(rock!=null)_atlas.SetTexture("_GrottoRock",rock);
                Vector3 Site(float x,float y,float z)=>_world.TransformPoint(new Vector3(x,y,z));
                var r=Rooms.Length>4?Rooms[4]:Rooms[0];
                Vector3 a=Site(r.center.x-3.65f,2.6f,r.center.z+3.8f);
                Vector3 b=Site(r.center.x+4.7f,2.15f,r.center.z+7.7f);
                Vector3 c=Site(Eye.x+2.5f,2.4f,Eye.z+4);
                if(floor==2){a=Site(_atlasHall.x-1.6f,5.8f,_atlasHall.z-.6f);b=Site(C.x+6.6f,8.4f,Max.z+25);c=Site(Eye.x-3,3,Eye.z+3.8f);}
                if(floor==3){a=Site(C.x-7,3.1f,Max.z+6);b=Site(C.x+4,7.7f,Max.z+21);c=Site(Eye.x+3,2.4f,Eye.z+3.4f);}
                if(floor==4){a=Site(-13,.7f,24);b=Site(13,-2.6f,30);c=Site(-8,2f,-13);}
                _atlas.SetVector("_AtlasA",a);_atlas.SetVector("_AtlasB",b);_atlas.SetVector("_AtlasC",c);
            }

            internal void AddAtlasAccentLights(int floor)
            {
                if (WorldLighting.TryMountAccents(floor, _host, _atlasHall, Rooms)) return;
                // At most three local, unshadowed accent lights per floor;
                // no global light objects, billboards or new render targets.
                void Lamp(string label, Vector3 position,Color color,float radius,float strength)
                {
                    var light=Prim.PointLight(_host,position,color,radius,strength);
                    light.name=label;
                    light.shadows=LightShadows.None;
                }
                if(floor==2){
                    Lamp("Ruin opening – warm daylight",_atlasHall+new Vector3(-2,4.35f,1.4f),
                        new Color(1f,.77f,.43f),9.2f,2.1f);
                    if(Rooms.Length==8)Lamp("Well opening – filtered light",Rooms[4].center+new Vector3(3.1f,4.8f,1.6f),
                        new Color(.83f,.92f,.65f),9.1f,1.35f);
                } else if(floor==3){
                    Lamp("Knight hall – cold opening",_atlasHall+new Vector3(-1.3f,4.46f,3.8f),
                        new Color(.60f,.76f,1f),9.5f,1.38f);
                    Lamp("Knight hall – lanterns",_atlasHall+new Vector3(3.1f,2.28f,-1.7f),
                        new Color(1f,.53f,.195f),7f,1.26f);
                } else if(floor==4){
                    Lamp("Ash city – west embers",new Vector3(-8.2f,1.11f,7.8f),
                        new Color(1f,.43f,.19f),12f,1.65f);
                    Lamp("Ash city – east embers",new Vector3(9.4f,1.33f,13.2f),
                        new Color(1f,.51f,.28f),11f,1.55f);
                    Lamp("Ash city – cool roof opening",new Vector3(.3f,9f,-3.9f),
                        new Color(.71f,.79f,.96f),20f,1.12f);
                }
            }

            void BindAtlas(MeshRenderer renderer)
            {
                if(_atlas==null)return;
                renderer.SetPropertyBlock(_atlas);
            }

            bool AtlasOriginal(MeshFilter filter, MeshRenderer render, int floor, RedesignView view)
            {
                if(_atlas==null) return false;
                var name=filter.name;
                var parent=filter.transform.parent;
                bool room=parent!=null&&(parent.name.StartsWith("Room_")||parent.name.StartsWith("FortressRoom_")||
                    parent.name.StartsWith("Corridor_")||parent.name.StartsWith("FortressPassage_")||parent.name.StartsWith("F2_Room_")||
                    (floor==2&&parent.name.StartsWith("RuinsRoom_")));
                if(floor==2&&room&&(name=="BroadGroundLeaves"||name=="SmallOchreFlowers"||name=="IrregularMossPatch"||
                    name=="ThickAttachedTreeRoot"||name=="GroundRootBranch")&&
                    filter.GetComponent<Collider>()==null)
                { view.Hidden.Add(render);return true; }
                // The old drain stems protrude through the new carved jambs.
                // They belong to the doorway, never to an interactive snare.
                if(floor==2&&parent!=null&&parent.name=="OldMasonryArch"&&
                    (name=="ClimbingVine"||name=="VineLeaves")&&filter.GetComponent<Collider>()==null)
                {view.Hidden.Add(render);return true;}
                bool paving=floor==2&&(name=="BrokenPavingOverSoftEarth"||name=="EarthAndStoneFoundation"||name=="PassagePaving");
                paving|=(floor==3&&room||floor==4)&&name=="Floor"&&filter.GetComponent<Collider>()!=null;
                paving |= floor==4 && parent!=null && (parent.name=="Брусчатка площади"||parent.name=="Камень мостовой") && (name=="Limestone"||name=="BlueMortar");
                if(floor==4 && UsesAtlasKingdom && parent!=null)
                    paving |= (parent.name=="Центральная площадь 36 м" && name=="Основание") ||
                              (parent.name=="Заброшенная улица" && name=="Дорога");
                bool outerColumn=floor==4&&parent!=null&&(parent.name=="MassiveWallColumn"||parent.name=="Кольцевая башня с проломами") && filter.GetComponent<Collider>()==null;
                outerColumn|=floor==2&&room&&name=="WeatheredStoneColumn"&&filter.GetComponent<Collider>()==null;
                if(floor==4 && UsesAtlasKingdom && parent!=null && !paving &&
                   (name=="Limestone" || name=="Basalt" || name=="BrokenStone" || name=="BlueMortar" ||
                    name=="Slate" || name=="DustyMasonry" || name=="Ash") &&
                   (parent.name=="Разбитая опора городской арки" || parent.name=="Руины башни насеста" ||
                    parent.name=="Дома входной улицы" || parent.name=="Руины жилого квартала" ||
                    parent.name=="Крыло дома и остатки мастерской") && filter.GetComponent<Collider>()==null)
                    outerColumn=true;
                if(!paving&&!outerColumn) return false;
                var mesh=filter.sharedMesh;
                if(mesh==null||!mesh.isReadable)return false;
                var m=_world.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var nmat=m.inverse.transpose;
                var p=mesh.vertices;var n=mesh.normals;var idx=mesh.triangles;
                if(idx.Length<3)return false;
                for(int i=0;i<p.Length;i++)p[i]=m.MultiplyPoint3x4(p[i]);
                for(int i=0;i<n.Length;i++)n[i]=nmat.MultiplyVector(n[i]).normalized;
                var ink=floor==2?new Color(.80f,.73f,.62f,AtlasPaving):floor==3?
                    new Color(.49f,.57f,.68f,AtlasPaving):new Color(.76f,.56f,.44f,AtlasPaving);
                if(outerColumn) ink=floor==2?new Color(.69f,.65f,.48f,AtlasStone):new Color(.53f,.46f,.44f,AtlasStone);
                if(floor==4&&paving&&name=="BlueMortar")ink=new Color(.26f,.22f,.19f,AtlasPaving);
                if(floor==4 && UsesAtlasKingdom && paving && (name=="Основание" || name=="Дорога"))
                    ink=new Color(.16f,.128f,.133f,AtlasPaving);
                if(floor==4 && UsesAtlasKingdom && outerColumn &&
                   (name=="Basalt" || name=="BlueMortar" || name=="Ash"))
                    ink=new Color(.276f,.224f,.214f,AtlasStone);
                bool haveN=n.Length==p.Length;
                for(int i=0;i+2<idx.Length;i+=3){
                    int a=idx[i],b=idx[i+1],c=idx[i+2];
                    CaveTriangle(p[a],p[b],p[c],haveN?n[a]:Vector3.zero,haveN?n[b]:Vector3.zero,haveN?n[c]:Vector3.zero,ink,ink,ink);
                }
                view.Hidden.Add(render);
                return true;
            }

            internal void FarEmbers(Vector3 foot,Vector3 n,Vector3 tangent,float scale)
            {
                var fire=new Color(.88f,.30f,.060f);
                for(int j=0;j<5;j++){
                    float x=(j-2)*.40f*scale;
                    var p=foot+tangent*x;
                    float h=(1.31f+.66f*Mathf.Sin(j*1.8f+1f))*scale;
                    var top=p+Vector3.up*h+tangent*.24f*scale;
                    var late=Vector3.Lerp(p,top,.55f)+n*.15f;
                    float w=(.15f+.052f*(j%2))*scale;
                    CaveWater(p-tangent*w,p+tangent*w,late+tangent*w*.21f,top,fire,AtlasEmber);
                    CaveWater(p-n*w,top,late+n*w*.33f,p+n*w,new Color(.77f,.21f,.066f),AtlasEmber);
                }
            }

            void FortressWaterfront()
            {
                var ink = new Color(.66f,.72f,.82f);
                float axis = Mathf.Lerp(C.x,Eye.x,.48f);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        var foot = new Vector3(axis+side*(9.4f+5.6f*j),-2.2f,Max.z+10.7f+1.84f*j);
                        GrottoModel("wall_doorway_sides",foot,new Vector3(5.57f,6.85f,2.35f),side*-18,ink,AtlasStone);
                        CaptureFortPiece("Арка у рва", foot);
                    }
                    var ember = new Vector3(axis+side*4.8f,.20f,Max.z+11.15f);
                    FarEmbers(ember,Vector3.forward,Vector3.right,.28f);
                    CaptureFortPiece("Огонь у моста", ember);
                }
            }

            internal void AtlasDistrict(int floor)
            {
                if(_atlas==null)return;
                if (floor != 3 || !HasAuthoredKnightHall()) AtlasInteriors(floor);
                var arch="wall_doorway_sides";
                var pier="pillar";
                var fragment="wall_cracked";
                var r=Rooms.Length>4?Rooms[4]:Rooms[0];
                var x=r.center.x;var z=r.max.z;
                if(floor==1&&HasReferencePilot&&!CompositionStudy){
                    // Recessed shore lights and the surviving resort of the flooded viaduct.
                    var ink=new Color(.54f,.74f,.69f);
                    GrottoModel(arch,new Vector3(x-13.4f,-2.25f,z+29.6f),new Vector3(6.86f,5.18f,1.58f),-11,ink,AtlasStone);
                    GrottoModel(arch,new Vector3(x-20.1f,-2.2f,z+31.1f),new Vector3(6.65f,5.0f,1.58f),-11,ink,AtlasStone);
                    CaveScan(new Vector3(x-20.5f,-4.2f,z+31.5f),new Vector3(14,3.8f,5.6f),-11,new Color(.23f,.33f,.30f));
                }
                if(floor==2){
                    // Stepped cloister ruins at the side of the terrace, tangent to the existing route.
                    var ink=new Color(.72f,.71f,.50f);
                    for(int i=0;i<3;i++){
                        var at=new Vector3(x-12.8f-i*4.4f,-2.9f-i*.71f,z+5.7f+i*5.37f);
                        GrottoModel(arch,at,new Vector3(5.43f,5.29f+i*.79f,1.66f),41,ink,AtlasStone);
                        CaveScan(at+new Vector3(0,-2f,.36f),new Vector3(7.1f,2.7f,6),41,new Color(.36f,.41f,.25f));
                    }
                    GrottoModel(pier,new Vector3(x+9,-2.15f,z+6.39f),new Vector3(1.17f,4.28f,1.24f),-14,ink,AtlasStone);
                    GrottoModel(fragment,new Vector3(x+11,-2.18f,z+5.8f),new Vector3(3.4f,3.35f,1.61f),23,ink,AtlasStone);
                }
                if (floor == 3 && _panorama == null) FortressWaterfront();
                if(floor==4){
                    // Broken atrium framing the palace and heat below (strictly outside the arena).
                    var ink=new Color(.82f,.51f,.39f);
                    for(int side=-1;side<=1;side+=2){
                        GrottoModel(arch,new Vector3(side*14.6f,-2.18f,29.1f),new Vector3(8.9f,7.6f,2.63f),side*-18,ink,AtlasStone);
                        GrottoModel(fragment,new Vector3(side*19.65f,-2.38f,33.2f),new Vector3(5.4f,5.14f,2.05f),side*13,ink,AtlasStone);
                        for(int j=0;j<3;j++)FarEmbers(new Vector3(side*(11.2f+j*4.39f),-.2f+j*.16f,25.6f+j*4.52f),Vector3.forward,Vector3.right,.28f+j*.11f);
                    }
                }
            }
        }
    }
}
