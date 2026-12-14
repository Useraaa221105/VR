using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const string PilotAssets = "DungeonRedesign/ReferenceGrotto/";
            const float PilotMasonry = .128f;
            const float PilotFungus = .93f;
            bool _referencePilot; internal bool HasReferencePilot => _referencePilot;
            Vector3 _pilotShore;
            Texture2D _pilotWall, _pilotWallNormal, _pilotWallArm, _pilotFloor, _pilotFloorNormal, _pilotFloorArm, _pilotRock;

            bool _compositionStudy;
            internal bool CompositionStudy => _compositionStudy;

            void DressAtlasComposition()
            {
                Vector3 P(float x,float y,float z)=>_pilotShore+new Vector3(x,y,z);
                Color damp=new Color(.80f,.87f,.84f), aged=new Color(.65f,.79f,.76f);
                Color stone=new Color(.24f,.30f,.27f);
                Vector3 S(float x,float y,float z)=>new Vector3(x,y,z);
                // A foreground frame, built outside the existing terrace and corridor.
                CaveScan(P(-9.55f,-2.8f,4.35f),S(6.0f,5.8f,6.6f),52,stone);
                CaveScan(P(-11.5f,1.7f,6.7f),S(7.0f,4.25f,7.1f),140,stone*.76f);
                CaveScan(P(10.8f,-2.8f,8.8f),S(7.8f,5.0f,8.6f),-33,stone);

                CaveScan(P(-10.75f,5.9f,9.5f),S(10.2f,8.35f,10.0f),-16,stone*.87f);
                GrottoModel("wall_cracked",P(-7.8f,-1.48f,5.1f),S(3.05f,4.19f,1.25f),38,aged,PilotMasonry);
                // Hand-placed arcade: separate voussoirs sourced from the broken limestone model.
                // The arch spring line and supporting piers share the same footing.
                void Arcade(float x,float z,float bottom,float yaw,float scale)
                {
                    var rotation=Quaternion.Euler(0,yaw,0);
                    Vector3 Q(float u,float y,float v)=>P(x,bottom,z)+rotation*S(u*scale,y*scale,v*scale);
                    foreach(int sign in new[]{-1,1}){
                        GrottoModel("pillar",Q(sign*2.33f,0,0),S(1.04f,3.03f,1.38f)*scale,yaw,damp,PilotMasonry);
                        CaveScan(Q(sign*2.38f,-1.67f,.13f),S(3.7f,2.06f,5.4f)*scale,yaw+sign*20,stone);
                    }
                    for(int n=0;n<13;n++){
                        float a=(n+.50f)*Mathf.PI/13f;
                        var pos=Q(Mathf.Cos(a)*2.32f,2.7f+Mathf.Sin(a)*2.30f-.32f,0);
                        var shade=Color.Lerp(aged,damp,.44f+.26f*Mathf.Sin(n*2.31f));
                        GrottoModel("floor_tile_small_broken_A",pos,S(.68f,.74f,1.32f)*scale,
                            yaw,shade,PilotMasonry,a*Mathf.Rad2Deg-90);
                    }
                }
                Arcade(-5.7f,6.0f,-1.65f,-32,1.42f);
                Arcade(-9.1f,14.2f,-1.14f,-29,1.26f);
                Arcade(-13.35f,23.9f,-.40f,-26,1.21f);
                Arcade(-17.85f,32.5f,.65f,-23,1.13f);
                CaveScan(P(-10.25f,-3.2f,17.6f),S(11.0f,2.50f,14.2f),-30,stone);
                CaveScan(P(-17.55f,-3.1f,27.1f),S(11.4f,3.6f,13.2f),54,stone);
                // Lower masonry shelf joins the bank to the water, without crossing the walking route.
                GrottoModel("wall_cracked",P(-5.04f,-1.84f,3.65f),S(3.0f,1.72f,.82f),-29,aged,PilotMasonry);
                GrottoModel("wall_cracked",P(-6.94f,-1.86f,6.85f),S(4.0f,2.25f,1.00f),-39,aged,PilotMasonry);
                // Source rock spans the falls; the water starts behind its edge.
                CaveScan(P(9.12f,9.62f,28.25f),S(8.25f,3.82f,5.3f),34,stone);
                CaveScan(P(13.75f,6.65f,30.6f),S(9.13f,4.25f,6.2f),-59,stone);
                CaveScan(P(-2.45f,-5.5f,47.6f),S(14.4f,19.9f,11.2f),-76,stone*.86f);
                CaveScan(P(6.7f,-7.4f,55),S(17.4f,22.9f,14.1f),82,stone*.90f);
                // The gap toward the far wall preserves a separate, backlit depth plane.
                CaveScan(P(-1.6f,-4.8f,41.6f),S(14.8f,8.7f,8.65f),41,stone);
                CaveScan(P(2.7f,-4.6f,47.8f),S(15.4f,12.5f,9.8f),-16,stone*.83f);
                Arcade(-.72f,43.65f,2.48f,-12,1.03f);
                Arcade(2.9f,46.25f,3.65f,-14,.93f);
                GrottoModel("wall_cracked",P(5.4f,4.42f,47.1f),S(4.9f,3.34f,1.21f),-22,aged,PilotMasonry);
                CaveScan(P(6.2f,-3.0f,28.77f),S(5.96f,4.12f,7.23f),41,stone);
                // A second, elevated aquifer behind the arcade, not a blank backdrop.
                CaveScan(P(-18.9f,-3.7f,35),S(14.9f,10.5f,9.2f),44,stone*.90f);
                CaveScan(P(-21.2f,4.0f,39.4f),S(15.1f,6.7f,8.4f),98,stone*.78f);
                GrottoModel("wall_archedwindow_open",P(-17.2f,4.85f,35),S(5.9f,5.6f,1.7f),24,aged,PilotMasonry);
                GrottoModel("wall_archedwindow_open",P(-22.5f,5.15f,39),S(6.1f,6.15f,1.77f),24,aged,PilotMasonry);
                // Warm focal points, small and standing on masonry (not a blanket tint).
                void Candle(float x,float y,float z)
                {
                    GrottoModel("pillar",P(x,y-.58f,z),S(.39f,1.42f,.39f),0,aged,PilotMasonry);
                    var a=P(x-.075f,y+.82f,z);var b=P(x+.075f,y+.82f,z);
                    var c=P(x+.046f,y+1.03f,z);var d=P(x-.046f,y+1.03f,z);
                    var fire=new Color(1.0f,.69f,.19f);
                    CaveWater(a,b,c,d,fire,AtlasEmber);
                    var at=P(x,y,z);Vector3 turn(Vector3 p)=>at+Quaternion.Euler(0,90,0)*(p-at);
                    CaveWater(turn(a),turn(b),turn(c),turn(d),fire,AtlasEmber);
                }
                Candle(-4.55f,-.34f,2.85f);
                Candle(-5.39f,-.98f,10.65f);
                Candle(-9.68f,-.58f,18.22f);
                Candle(-16.20f,5.12f,34.6f);
                Candle(-.95f,2.61f,42.15f);

                // Fungi in clusters on damp ledges, large caps only beyond the route.
                void F(string name,float x,float y,float z,float h,float w,float yaw,float hue){
                    GrottoModel(name,P(x,y,z),S(w,h,w*.91f),yaw,new Color(hue,.88f,0),PilotFungus);
                }
                F("fungus_inkcap",-5.2f,.17f,2.58f,.68f,.51f,11,.23f);
                F("fungus_inkcap",-5.7f,.12f,2.90f,1.20f,1.00f,47,.38f);
                F("fungus_inkcap",-5.91f,.02f,2.31f,.45f,.49f,-11,.37f);
                F("fungus_bolete",10.25f,.63f,10.98f,4.15f,4.36f,-32,.48f);
                F("fungus_inkcap",8.55f,.20f,9.98f,1.75f,1.38f,41,.31f);
                F("fungus_inkcap",8.35f,.03f,9.10f,1.25f,.89f,64,.48f);
                F("fungus_inkcap",4.74f,.58f,27.97f,1.05f,.93f,-22,.45f);
                F("fungus_inkcap",5.62f,.78f,27.82f,1.57f,1.35f,33,.40f);
                F("fungus_inkcap",6.04f,.77f,28.30f,.88f,.63f,3,.38f);
                F("fungus_bolete",-15.8f,4.82f,38.0f,7.41f,8.47f,81,.36f);
                F("fungus_bolete",-26.1f,2.5f,45.8f,9.01f,10.1f,-27,.40f);
            }

            internal bool PrepareGrotto()
            {
#if UNITY_EDITOR
                // Matched Play Mode reference captures, on the isolated QA profile only.
                if(UnityEditor.SessionState.GetBool("Podz.IsolatedEditorProfile",false) &&
                   UnityEditor.SessionState.GetBool("Podz.ArtReferenceControl",false)) return false;
#endif
                if(Rooms.Length<=4) return false;
                _pilotWall=Resources.Load<Texture2D>(PilotAssets+"wall_albedo");
                _pilotWallNormal=Resources.Load<Texture2D>(PilotAssets+"wall_normal");
                _pilotWallArm=Resources.Load<Texture2D>(PilotAssets+"wall_arm");
                _pilotFloor=Resources.Load<Texture2D>(PilotAssets+"floor_albedo");
                _pilotFloorNormal=Resources.Load<Texture2D>(PilotAssets+"floor_normal");
                _pilotFloorArm=Resources.Load<Texture2D>(PilotAssets+"floor_arm");
                _pilotRock=Resources.Load<Texture2D>(PilotAssets+"rock_albedo");
                _pilotShore=new Vector3(Rooms[4].center.x,0,Rooms[4].max.z);
                _referencePilot=_pilotWall!=null && _pilotWallNormal!=null && _pilotWallArm!=null &&
                    _pilotFloor!=null && _pilotFloorNormal!=null && _pilotFloorArm!=null && _pilotRock!=null &&
                    Resources.Load<GameObject>(PilotAssets+"pillar")!=null &&
                    Resources.Load<GameObject>(PilotAssets+"wall_doorway_sides")!=null &&
                    Resources.Load<GameObject>(PilotAssets+"fungus_inkcap")!=null;
                _compositionStudy=_referencePilot;
                return _referencePilot;
            }

            void BindReferenceGrotto(MeshRenderer renderer)
            {
                if(!_referencePilot) return;
                var props=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(props);
                props.SetVector("_GrottoShore",_world.TransformPoint(_pilotShore));
                props.SetTexture("_GrottoWall",_pilotWall);
                props.SetTexture("_GrottoWallNormal",_pilotWallNormal);
                props.SetTexture("_GrottoWallArm",_pilotWallArm);
                props.SetTexture("_GrottoFloor",_pilotFloor);
                props.SetTexture("_GrottoFloorNormal",_pilotFloorNormal);
                props.SetTexture("_GrottoFloorArm",_pilotFloorArm);
                props.SetTexture("_GrottoRock",_pilotRock);
                props.SetFloat("_GrottoActive",1);
                props.SetFloat("_OpenFirstFloor",OpenFirstFloor?1:0);
                if(OpenFirstFloor)props.SetVectorArray("_WholeCaveLanterns",_wholeCaveLanterns);
                if(_hasCampFire){var p=_world.TransformPoint(_campFire);props.SetVector("_OpenCaveCamp",new Vector4(p.x,p.y,p.z,1));}
                props.SetFloat("_CompositionStudy",_compositionStudy?1:0);
                renderer.SetPropertyBlock(props);
            }

            // Draw source FBX meshes with world-projected materials. Do not instantiate any asset scripts,
            // colliders or prefab components, and amortize the decorations into the existing mesh cells.

            // Oversized ruin fronts are scenery, not a second doorway. Leave a
            // sightline and the full width of the existing stair approach clear.
            bool RuinFrontBlocksDoor(string id, Vector3 bottom, Vector3 size, float yaw)
            {
                if(_level!=2 || (id!="wall_cracked" && id!="wall_archedwindow_open" && id!="wall_doorway_sides"))return false;
                if(!_descentDoor.HasValue || bottom.y>_descentDoor.Value.y+3.2f || bottom.y+size.y<_descentDoor.Value.y-.2f)return false;
                var axis=Vector3.ProjectOnPlane(_descentDirection,Vector3.up).normalized;
                if(axis.sqrMagnitude<.9f)return false;
                var right=Vector3.Cross(Vector3.up,axis);
                var shape=Quaternion.Euler(0,yaw,0);
                var x=shape*Vector3.right;var z=shape*Vector3.forward;
                float HalfOn(Vector3 v)=>.5f*(Mathf.Abs(Vector3.Dot(x,v))*size.x+Mathf.Abs(Vector3.Dot(z,v))*size.z);
                var offset=bottom-_descentDoor.Value;
                float front=Vector3.Dot(offset,axis);
                return Mathf.Abs(Vector3.Dot(offset,right)) < 2.05f+HalfOn(right) &&
                       front+HalfOn(axis) > -4.65f && front-HalfOn(axis) < 3.9f;
            }

            bool GrottoModel(string id,Vector3 bottom,Vector3 size,float yaw,Color shade,float role,float roll=0)
            {
                if(RuinFrontBlocksDoor(id,bottom,size,yaw))return false;
                var key=PilotAssets+id;
                if(!Models.TryGetValue(key,out var model)) Models[key]=model=Resources.Load<GameObject>(key);
                if(model==null)return false;
                if (_authoredProps!=null) return true;
                var filters=model.GetComponentsInChildren<MeshFilter>(true);
                var inv=model.transform.worldToLocalMatrix;
                var bounds=new Bounds(); bool first=true;
                foreach(var filter in filters)
                {
                    var mesh=filter.sharedMesh;
                    if(mesh==null || !mesh.isReadable)continue;
                    var matrix=inv*filter.transform.localToWorldMatrix;
                    var b=mesh.bounds;
                    for(int i=0;i<8;i++)
                    {
                        var p=matrix.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,
                            new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                        if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
                    }
                }
                if(first || bounds.size.y<.01f) return false;
                var scale=new Vector3(size.x/Mathf.Max(.01f,bounds.size.x),size.y/bounds.size.y,
                    size.z/Mathf.Max(.01f,bounds.size.z));
                var pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                var rot=Quaternion.Euler(0,yaw,0);
                var pivotPoint=bottom+Vector3.up*(size.y*.5f);
                var outMatrix=Matrix4x4.Translate(pivotPoint)*Matrix4x4.Rotate(rot*Quaternion.Euler(0,0,roll))*Matrix4x4.Translate(Vector3.down*size.y*.5f)*Matrix4x4.Scale(scale)*Matrix4x4.Translate(-pivot);
                BeginProp();
                foreach(var filter in filters)
                {
                    var mesh=filter.sharedMesh;
                    if(mesh==null || !mesh.isReadable)continue;
                    var matrix=outMatrix*inv*filter.transform.localToWorldMatrix;
                    var norm=matrix.inverse.transpose;
                    var p=mesh.vertices;var n=mesh.normals;var colors=new Color[p.Length];
                    for(int j=0;j<p.Length;j++)
                    {
                        var w=p[j]=matrix.MultiplyPoint3x4(p[j]);
                        if(j<n.Length)n[j]=norm.MultiplyVector(n[j]).normalized;
                        var h=Mathf.Clamp01((w.y-bottom.y)/size.y);
                        if(role==RuinGarden)
                        {
                            // Kenney's low-resolution kit uses a palette per face. Re-tint
                            // in the existing batch instead of retaining extra materials.
                            var pigment=shade;
                            if(id=="tree_detailed") pigment=h<.38f?new Color(.32f,.16f,.067f):
                                Color.Lerp(new Color(.12f,.235f,.043f),shade,Mathf.Clamp01((h-.39f)*1.64f));
                            else if(id=="flower_yellowB") pigment=h<.64f?new Color(.20f,.34f,.052f):shade;
                            else if(id=="stall-red")
                                pigment=h<.65f?new Color(.34f,.18f,.085f):Color.Lerp(shade,new Color(.98f,.73f,.38f),.29f);
                            else pigment=Color.Lerp(new Color(.095f,.20f,.057f),shade,h);
                            pigment.a=role;colors[j]=pigment;
                            continue;
                        }
                        colors[j]=role==PilotFungus
                            ? new Color(shade.r,shade.g,h,role)
                            : new Color(shade.r,shade.g,shade.b,role);
                    }
                    var index=mesh.triangles;
                    bool hasNormals=n.Length==p.Length;
                    for(int j=0;j+2<index.Length;j+=3)
                    {
                        int a=index[j],b=index[j+1],c=index[j+2];
                        CaveTriangle(p[a],p[b],p[c],hasNormals?n[a]:Vector3.zero,hasNormals?n[b]:Vector3.zero,
                            hasNormals?n[c]:Vector3.zero,colors[a],colors[b],colors[c]);
                    }
                }
                EndProp(id,bottom);
                return true;
            }

            internal void DressReferenceGrotto(RedesignView view)
            {
                var shore=Rooms[4]; float side=shore.extents.x;
                Vector3 P(float x,float y,float z)=>_pilotShore+new Vector3(x,y,z);
                var wall=new Color(.78f,.90f,.88f);
                var dark=new Color(.58f,.76f,.74f);
                if(_compositionStudy) DressAtlasComposition(); else {
                // The original flooded corridor is the viewing lane. Uprights frame it from
                // the existing banks, not from the floor or the entrance through-axis.
                GrottoModel("pillar",P(-side-1.20f,-1.12f,-.60f),new Vector3(1.90f,4.7f,1.68f),-13,wall,PilotMasonry);
                GrottoModel("pillar",P(side+2.3f,-1.09f,3.6f),new Vector3(1.56f,3.65f,1.44f),23,dark,PilotMasonry);
                GrottoModel("wall_cracked",P(-side-2.93f,-1.28f,1.17f),new Vector3(3.25f,4.0f,.83f),32,dark,PilotMasonry);
                GrottoModel("wall_doorway_sides",P(-5.55f,-1.60f,10.80f),new Vector3(6.85f,6.42f,2.18f),-14,wall,PilotMasonry);
                GrottoModel("wall_cracked",P(-9.28f,-1.62f,11.94f),new Vector3(2.8f,4.56f,1.36f),-24,dark,PilotMasonry);
                GrottoModel("pillar",P(-.98f,-1.61f,14.7f),new Vector3(1.20f,3.40f,1.25f),9,dark,PilotMasonry);

                GrottoModel("wall_archedwindow_open",P(-10.5f,-1.72f,21.2f),new Vector3(5.0f,5.40f,1.60f),-20,dark,PilotMasonry);
                GrottoModel("floor_tile_small_broken_A",P(-side-.17f,-.94f,1.05f),new Vector3(2.25f,.54f,1.96f),-12,wall,PilotMasonry);
                GrottoModel("floor_tile_small_broken_A",P(side+.11f,-1.22f,2.1f),new Vector3(2.30f,.71f,2.54f),21,dark,PilotMasonry);
                // Weathered rock scan: varied forms anchor the masonry and articulate the lake bank.
                CaveScan(P(-side-1.60f,-1.87f,3.76f),new Vector3(4.15f,2.3f,5.2f),64,new Color(.32f,.38f,.26f));
                CaveScan(P(side+2.55f,-1.87f,2.98f),new Vector3(4.6f,2.25f,3.2f),-14,new Color(.33f,.40f,.29f));
                CaveScan(P(-10.2f,-2.35f,10.42f),new Vector3(5.27f,4.5f,5.4f),28,new Color(.31f,.34f,.23f));
                CaveScan(P(13.6f,-3.4f,31.7f),new Vector3(7.35f,10.3f,6.45f),-81,new Color(.23f,.34f,.34f));
                CaveScan(P(20.6f,-3.1f,30.6f),new Vector3(8.2f,12.6f,8.4f),72,new Color(.20f,.33f,.32f));
                CaveScan(P(-20.9f,-3.1f,20.7f),new Vector3(9.0f,12.3f,7.1f),28,new Color(.20f,.33f,.32f));


                void Mushroom(string id,float x,float y,float z,float height,float width,float yaw,float hue,float intensity)
                {
                    GrottoModel(id,P(x,y,z),new Vector3(width,height,width*.91f),yaw,new Color(hue,intensity,0),PilotFungus);
                }
                // Sheltered clusters with scale hierarchy, sunk into the existing water-facing banks.
                Mushroom("fungus_inkcap",-side-.19f,-.42f,1.85f,1.23f,.92f,38,.18f,.68f);
                Mushroom("fungus_inkcap",-side+.07f,-.56f,2.54f,.79f,.60f,11,.48f,.55f);
                Mushroom("fungus_inkcap",-side+.11f,-.57f,1.10f,.56f,.47f,-28,.25f,.71f);
                Mushroom("fungus_inkcap",side+.12f,-.78f,3.05f,1.14f,.74f,-74,.55f,.82f);
                Mushroom("fungus_inkcap",side+.78f,-.60f,3.42f,.62f,.49f,18,.20f,.56f);
                Mushroom("fungus_inkcap",-7.65f,-1.30f,12.9f,2.30f,1.65f,-34,.81f,.56f);
                Mushroom("fungus_inkcap",-8.74f,-1.29f,13.2f,1.19f,1.0f,64,.52f,.53f);
                Mushroom("fungus_inkcap",-7.02f,-1.30f,11.57f,.62f,.49f,-59,.22f,.77f);
                // Silhouettes deliberately not placed in front of the arch's opening.
                Mushroom("fungus_bolete",-9.2f,-1.38f,23.8f,13.1f,8.2f,25,.44f,.54f);
                Mushroom("fungus_bolete",-15.1f,-1.41f,25.5f,10.0f,6.35f,97,.77f,.66f);
                Mushroom("fungus_inkcap",13.6f,-.88f,17.77f,7.8f,5.3f,-61,.20f,.52f);
                Mushroom("fungus_bolete",17.4f,-1.49f,22.1f,5.0f,3.3f,125,.53f,.60f);

                Mushroom("fungus_inkcap",-side-.86f,.36f,3.14f,.65f,.58f,-47,.67f,.71f);
                Mushroom("fungus_inkcap",-side-1.09f,.52f,3.64f,.54f,.47f,75,.46f,.61f);
                Mushroom("fungus_inkcap",side+.54f,-.70f,4.55f,.77f,.66f,15,.16f,.72f);
                }
                var mistShader=Resources.Load<Shader>(PilotAssets+"GrottoSpray");
                if(mistShader!=null && mistShader.isSupported)
                {
                    var mat=new Material(mistShader){name="Reference grotto - shared spray"};
                    view.OwnedMaterials.Add(mat);
                    var burst = new GameObject("Reference grotto - fog and drops at cascade");
                    burst.SetActive(false);
                    burst.transform.SetParent(_host,false);
                    burst.transform.localPosition=_compositionStudy?P(8.0f,-1.04f,20.0f):P(8.4f,-1.14f,22.8f);
                    burst.transform.localRotation=Quaternion.Euler(-90,0,0);
                    var ps=burst.AddComponent<ParticleSystem>();
                    var main=ps.main;
                    main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.55f,1.13f);
                    main.startSpeed=new ParticleSystem.MinMaxCurve(.32f,2.95f);
                    main.startSize=new ParticleSystem.MinMaxCurve(.07f,_compositionStudy?1.23f:.89f);
                    main.startColor=new ParticleSystem.MinMaxGradient(new Color(.39f,.84f,.73f,.43f),new Color(.64f,.90f,.85f,.53f));
                    main.gravityModifier=.20f;main.maxParticles=44;
                    var emission=ps.emission;emission.rateOverTime=33;
                    var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;
                    shape.radius=_compositionStudy?1.89f:1.37f;shape.angle=37;
                    var tint=ps.colorOverLifetime;tint.enabled=true;
                    var gradient=new Gradient();
                    gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                        new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.91f,.22f),
                            new GradientAlphaKey(.67f,.54f),new GradientAlphaKey(0,1)});
                    tint.color=new ParticleSystem.MinMaxGradient(gradient);
                    var render=ps.GetComponent<ParticleSystemRenderer>();
                    render.renderMode=ParticleSystemRenderMode.Billboard;render.sharedMaterial=mat;
                    render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    render.receiveShadows=false;
                    burst.SetActive(true);ps.Play();
                }

                var clip=Resources.Load<AudioClip>("PodzDungeonAudio/UpperCaveWaterMono");
                if(clip!=null)
                {
                    var water=new GameObject("Reference grotto - distant cascade sound");
                    water.transform.SetParent(_host,false);
                    water.transform.localPosition=P(8.7f,-.45f,22.55f);
                    var source=water.AddComponent<AudioSource>();
                    source.clip=clip;source.loop=true;source.playOnAwake=false;
                    source.spatialBlend=1; source.rolloffMode=AudioRolloffMode.Linear;
                    source.minDistance=4f;source.maxDistance=43f;
                    source.volume=.23f;source.dopplerLevel=0;source.priority=215;
                    source.Play();
                }
            }
        }
    }
}
