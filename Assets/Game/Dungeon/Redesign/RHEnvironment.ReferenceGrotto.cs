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
                renderer.SetPropertyBlock(props);
            }

            // Draw source FBX meshes with world-projected materials. Do not instantiate any asset scripts,
            // colliders or prefab components, and amortize the decorations into the existing mesh cells.
            bool GrottoModel(string id,Vector3 bottom,Vector3 size,float yaw,Color shade,float role)
            {
                var key=PilotAssets+id;
                if(!Models.TryGetValue(key,out var model)) Models[key]=model=Resources.Load<GameObject>(key);
                if(model==null)return false;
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
                var outMatrix=Matrix4x4.TRS(bottom,rot,scale)*Matrix4x4.Translate(-pivot);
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
                return true;
            }

            internal void DressReferenceGrotto(RedesignView view)
            {
                var shore=Rooms[4]; float side=shore.extents.x;
                Vector3 P(float x,float y,float z)=>_pilotShore+new Vector3(x,y,z);
                var wall=new Color(.78f,.90f,.88f);
                var dark=new Color(.58f,.76f,.74f);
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
                var mistShader=Resources.Load<Shader>(PilotAssets+"GrottoSpray");
                if(mistShader!=null && mistShader.isSupported)
                {
                    var mat=new Material(mistShader){name="Reference grotto - shared spray"};
                    view.OwnedMaterials.Add(mat);
                    var burst = new GameObject("Reference grotto - fog and drops at cascade");
                    burst.SetActive(false);
                    burst.transform.SetParent(_host,false);
                    burst.transform.localPosition=P(8.4f,-1.14f,22.8f);
                    burst.transform.localRotation=Quaternion.Euler(-90,0,0);
                    var ps=burst.AddComponent<ParticleSystem>();
                    var main=ps.main;
                    main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.55f,1.13f);
                    main.startSpeed=new ParticleSystem.MinMaxCurve(.32f,2.95f);
                    main.startSize=new ParticleSystem.MinMaxCurve(.07f,.89f);
                    main.startColor=new ParticleSystem.MinMaxGradient(new Color(.39f,.84f,.73f,.43f),new Color(.64f,.90f,.85f,.53f));
                    main.gravityModifier=.20f;main.maxParticles=44;
                    var emission=ps.emission;emission.rateOverTime=33;
                    var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;
                    shape.radius=1.37f;shape.angle=37;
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
