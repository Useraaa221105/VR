using System.Collections.Generic;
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

            bool GrottoModel(string id,Vector3 bottom,Vector3 size,float yaw,Color shade,float role,float roll=0,bool interiorExtra=false)
            {
                if(RuinFrontBlocksDoor(id,bottom,size,yaw))return false;
                var key=PilotAssets+id;
                if(!Models.TryGetValue(key,out var model)) Models[key]=model=Resources.Load<GameObject>(key);
                if(model==null)return false;
                if (_authoredProps!=null && !interiorExtra) return true;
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
                            if(interiorExtra && (id=="fungus_bolete" || id=="fungus_inkcap"))
                                pigment=Color.Lerp(new Color(.72f,.60f,.39f),shade,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,.74f,h)));
                            else if(id=="tree_detailed") pigment=h<.38f?new Color(.32f,.16f,.067f):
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


            // Per-decoration-pass immutable source buffers plus reusable, fully overwritten
            // transformed buffers. Never mutate the imported mesh or the source snapshots.
            sealed class F1RoomPlantGeometry
            {
                internal readonly Vector3[] SourcePositions, SourceNormals, Positions, Normals;
                internal readonly Color[] SourceColors, Colors;
                internal readonly int[] Indices;
                internal readonly Vector2[] UV;
                internal bool Valid => SourcePositions.Length == SourceNormals.Length &&
                    SourcePositions.Length == SourceColors.Length;

                internal F1RoomPlantGeometry(Mesh mesh)
                {
                    SourcePositions = mesh.vertices;
                    SourceNormals = mesh.normals;
                    SourceColors = mesh.colors;
                    Indices = mesh.triangles;
                    UV = mesh.uv;
                    Positions = new Vector3[SourcePositions.Length];
                    Normals = new Vector3[SourceNormals.Length];
                    Colors = new Color[SourceColors.Length];
                }
            }

            // Small art only on the eight original walkable rooms and their existing mouths.
            // No new colliders, gameplay objects, lights, materials, model assets, or distant geometry.
            internal void DressFirstFloorInteriors(RedesignView view, FloorLayout layout)
            {
                if (_level != 1 || Rooms.Length != 8 || layout == null || !OpenFirstFloor || _captureProps) return;
                var hits = new RaycastHit[24];
                var masonry = new Color(.86f,.79f,.67f);
                var lichen = new Color(.28f,.36f,.18f);
                var fern = new Color(.29f,.37f,.18f);
                var darkFern = new Color(.18f,.28f,.125f);
                var warmCap = new Color(.76f,.30f,.115f);
                var ochreCap = new Color(.67f,.42f,.17f);
                var bark = new Color(.21f,.135f,.075f);

                bool Ground(Vector3 at, bool passage, out Vector3 p)
                {
                    p=at;
                    var origin=_world.TransformPoint(at+Vector3.up*1.35f);
                    int n=Physics.RaycastNonAlloc(origin,Vector3.down,hits,1.65f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                    if(n==hits.Length) return false;
                    float nearest=float.PositiveInfinity, obstruction=float.PositiveInfinity;
                    Vector3 ground=default;
                    for(int i=0;i<n;i++)
                    {
                        var hit=hits[i];var col=hit.collider;
                        if(col==null || !col.transform.IsChildOf(_world) || col.attachedRigidbody!=null ||
                           col.GetComponentInParent<Monster>()!=null) continue;
                        string name=col.name;
                        bool floor=name=="CaveStoneFloor" || name=="PassageFloor" || name=="PassageConnectedFloor";
                        if(!floor) { obstruction=Mathf.Min(obstruction,hit.distance);continue; }
                        if(hit.normal.y<.55f) continue;
                        if(passage ? name=="CaveStoneFloor" : name!="CaveStoneFloor") continue;
                        if(hit.distance<nearest){nearest=hit.distance;ground=hit.point;}
                    }
                    // If a real blocker occupies the spot, skip; never bury the prop in a rock or new doorway.
                    if(float.IsPositiveInfinity(nearest) || obstruction<nearest-.045f) return false;
                    p=_world.InverseTransformPoint(ground)+Vector3.up*.015f;
                    return Mathf.Abs(p.y-at.y)<.5f;
                }

                bool NearMouth(Vector3 p,float radius)
                {
                    foreach(var mouth in layout.Mouths)
                    {
                        Vector3 c=_world.InverseTransformPoint(mouth.Center);
                        Vector3 outward=_world.InverseTransformDirection(mouth.Outward);
                        var d=p-c;d.y=0;
                        if(Mathf.Abs(Vector3.Dot(d,outward))<.95f+radius &&
                            Mathf.Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,outward)))<1.53f+radius) return true;
                    }
                    if(layout.TransitionForward.sqrMagnitude>.5f)
                    {
                        var c=_world.InverseTransformPoint(layout.TransitionEntrance);
                        var f=_world.InverseTransformDirection(layout.TransitionForward);
                        var d=p-c;d.y=0;
                        if(Mathf.Abs(Vector3.Dot(d,f))<3.0f+radius &&
                           Mathf.Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,f)))<2.1f+radius)return true;
                    }
                    return false;
                }

                int added=0;
                bool NewGladeRoom(int index)=>index==1||index==2||index==3||index==5;
                void Prop(string id,Vector3 p,Vector3 size,float yaw,Color c,float role)
                {
                    if(GrottoModel(id,p,size,yaw,c,role,interiorExtra:true))added++;
                }
                void GroundProp(string id,Vector3 at,Vector3 size,float yaw,Color color,float role,bool passage=false)
                {
                    float reach=Mathf.Max(size.x,size.z)*.58f;
                    if(!passage && NearMouth(at,reach))return;
                    if(Ground(at,passage,out var p))Prop(id,p,size,yaw,color,role);
                }

                // Reuse the already-baked standalone F1 foliage prefabs as
                // source meshes. Render them in the current room's established
                // batch/lighting, no extra physics, materials or runtime copies.
                var roomPlantMeshes=new System.Collections.Generic.Dictionary<string,Mesh>();int culledLeafBacks=0;
                var roomPlantGeometry=new System.Collections.Generic.Dictionary<Mesh,F1RoomPlantGeometry>();
                bool KitPlant(F1PassageFoliage.Kind kind,int variant,Vector3 p,Quaternion rotation,float scale)
                {
                    if(scale<=.01f)return false;
                    string name=F1PassageFoliage.AssetName(kind,variant);
                    if(!roomPlantMeshes.TryGetValue(name,out var mesh))
                    {
                        var prefab=Resources.Load<GameObject>("DungeonRedesign/F1PassageKit/Foliage/"+name);
                        var mf=prefab!=null?prefab.GetComponentInChildren<MeshFilter>(true):null;
                        mesh=mf!=null?mf.sharedMesh:null;
                        roomPlantMeshes[name]=mesh;
                    }
                    if(mesh==null||!mesh.isReadable)return false;
                    if(!roomPlantGeometry.TryGetValue(mesh,out var geometry))
                    {
                        geometry=new F1RoomPlantGeometry(mesh);
                        roomPlantGeometry.Add(mesh,geometry);
                    }
                    if(!geometry.Valid)return false;
                    var pts=geometry.Positions;var normal=geometry.Normals;var pigment=geometry.Colors;
                    var indices=geometry.Indices;var uv=geometry.UV;
                    BeginProp();
                    for(int i=0;i<pts.Length;i++){
                        pts[i]=p+rotation*(geometry.SourcePositions[i]*scale);normal[i]=rotation*geometry.SourceNormals[i];
                        // Room shader uses RuinGarden, not passage material role.
                        var c=geometry.SourceColors[i];float tone=c.g>c.r?.48f:.64f;c.r*=tone;c.g*=tone;c.b*=tone;c.a=RuinGarden;pigment[i]=c;
                    }
                    for(int k=0;k+2<indices.Length;k+=3)
                    {
                        int a=indices[k],b=indices[k+1],c=indices[k+2];
                        CaveTriangle(pts[a],pts[b],pts[c],normal[a],normal[b],normal[c],pigment[a],pigment[b],pigment[c]);
                        // CavernFog already renders both sides and flips the normal.
                        // Detect the near-coincident opposite leaf fan triangle by
                        // its shared UV centre, opposed normals and physical gap.
                        // Keep the front silhouette unchanged; no stem is removed.
                        if(k+5<indices.Length && uv.Length==pts.Length &&
                           (uv[a]-new Vector2(.5f,.43f)).sqrMagnitude<.0000001f)
                        {
                            int d=indices[k+3],e=indices[k+4],f=indices[k+5];
                            if((uv[d]-uv[a]).sqrMagnitude<.0000001f &&
                                Vector3.Dot(normal[a],normal[d])<-.95f &&
                                Vector3.Distance(pts[a],pts[d])<.004f &&
                                (uv[b]-uv[f]).sqrMagnitude<.0000001f &&
                                (uv[c]-uv[e]).sqrMagnitude<.0000001f &&
                                Vector3.Distance(pts[b],pts[f])<.004f &&
                                Vector3.Distance(pts[c],pts[e])<.004f){k+=3;culledLeafBacks++;}
                        }
                    }
                    EndProp(name,p);
                    added++;return true;
                }
                bool KitGround(F1PassageFoliage.Kind kind,int variant,Vector3 at,float scale,int seed,float clearance)
                {
                    if(NearMouth(at,clearance)||!Ground(at,false,out var p))return false;
                    foreach(var well in HealPickup.All)
                    {
                        if(well==null||!well.transform.IsChildOf(_world))continue;
                        var wp=_world.InverseTransformPoint(well.transform.position);wp.y=p.y;
                        if((wp-p).sqrMagnitude<(1.10f+clearance)*(1.10f+clearance))return false;
                    }
                    foreach(var d in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                        if(!Ground(at+d*clearance,false,out var q)||Mathf.Abs(q.y-p.y)>.12f)return false;
                    return KitPlant(kind,variant,p-Vector3.up*.003f,Quaternion.Euler(0,seed*71f,0),scale);
                }

                // Reuses a rounded small existing fungus mesh. Distinct from the gameplay mushroom:
                // no legs, no AI, never walkable obstruction, ordinary caps kept below ~16 cm.
                void Colony(Vector3 at,float scale,int seed,bool cyan=false,bool passage=false)
                {
                    if(passage || !KitGround(F1PassageFoliage.Kind.Moss,seed%3,at,Mathf.Clamp(scale,.65f,1.20f),seed,.23f))return;
                    int count=cyan?2:3;
                    for(int j=0;j<count;j++)
                    {
                        float a=(seed*1.77f+j*2.39f);
                        var p=at+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(j==0?.025f:.15f*scale);
                        float h=(j==0?.142f:j==1?.102f:.072f)*scale;
                        float width=h*(cyan?.94f:.87f);
                        var c=cyan?new Color(.12f,.46f,0):((seed+j)%3==0?ochreCap:warmCap);
                        GroundProp(cyan||j==2?"fungus_inkcap":"fungus_bolete",p,
                            new Vector3(width,h,width*.92f),seed*31+j*49,c,cyan?PilotFungus:RuinGarden,passage);
                    }
                }
                void Leaves(Vector3 at,float size,int seed) { KitGround(seed%2==0?F1PassageFoliage.Kind.Fern:F1PassageFoliage.Kind.BushSmall,seed%3,at,Mathf.Clamp(size/.40f,.60f,1.25f),seed,size*.48f); }

                // Existing low-poly tapered roots rendered into the same opaque foliage batch.
                void RootSection(Vector3 a,Vector3 b,float ra,float rb,Color c)
                {
                    var n=(b-a).normalized;
                    if(n.sqrMagnitude<.5f)return;
                    var u=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized;
                    var v=Vector3.Cross(n,u);
                    const int sides=5;
                    Vector3 R(int i) {float k=i*2*Mathf.PI/sides;return u*Mathf.Cos(k)+v*Mathf.Sin(k);}
                    for(int j=0;j<sides;j++)
                    {
                        var d=R(j);var e=R(j+1);
                        CaveWater(a+d*ra,a+e*ra,b+e*rb,b+d*rb,c*(j%3==0?.85f:1f),RuinGarden);
                    }
                }
                void RootPatch(Vector3 at,Vector3 toward,int seed)
                {
                    if(NearMouth(at,.30f)||!Ground(at,false,out var a))return;
                    var side=Vector3.Cross(Vector3.up,toward);
                    var b=a+toward*.24f+side*(.06f*Mathf.Sin(seed))+Vector3.up*.030f;
                    var c=a+toward*.52f-side*.075f+Vector3.up*.015f;
                    if(!Ground(c,false,out var end) || NearMouth(end,.10f))return;
                    RootSection(a+Vector3.up*.020f,b,.033f,.027f,bark);
                    RootSection(b,end,.027f,.009f,bark*.86f);
                    if(Ground(b+side*.24f,false,out var branch))
                        RootSection(b,branch,.022f,.005f,bark);
                    added++;
                }
                void Rubble(Vector3 at,int seed,float scale=1)
                {
                    KitGround(seed%2==0?F1PassageFoliage.Kind.Moss:F1PassageFoliage.Kind.Fern,
                        seed%3,at,.70f*scale,seed,.24f);
                }
                void Plank(Vector3 at,float yaw,float length)
                {
                    if(NearMouth(at,.40f)||!Ground(at,false,out var p))return;
                    var along=Quaternion.Euler(0,yaw,0)*Vector3.forward*length*.5f;
                    var side=Vector3.Cross(Vector3.up,along.normalized)*.058f;
                    if(!Ground(p-along,false,out _)||!Ground(p+along,false,out _))return;
                    p+=Vector3.up*.022f;
                    var c=new Color(.29f,.17f,.075f);
                    CaveWater(p-along-side,p+along-side,p+along+side,p-along+side,c,RuinGarden);
                    // Sides are nearly flush with the floor, no volume that could appear to be a step.
                    CaveWater(p-along-side-Vector3.up*.020f,p-along-side,p+along-side,p+along-side-Vector3.up*.020f,c*.67f,RuinGarden);
                    CaveWater(p+along+side-Vector3.up*.020f,p+along+side,p-along+side,p-along+side-Vector3.up*.020f,c*.71f,RuinGarden);
                    added++;
                }


                // Organic folded leaflets, not flat triangular grass cards. Each fern is one
                // contribution to the already-existing room batch and stays in the peripheral hunt strip.
                bool FernDetail(Vector3 at,float scale,int seed)
                {
                    if(NearMouth(at,scale*.76f)||!Ground(at,false,out var baseAt))return false;
#if UNITY_EDITOR
                    var actualLeafTriangles=scale>=.58f&&F1PreparedRoomDecor.CaptureRequested?new List<Vector3>():null;
#endif
                    int fronds=scale>.53f?6:5;int leaflets=scale>.53f?7:5;
                    for(int j=0;j<fronds;j++)
                    {
                        float a=(j+.21f*Mathf.Sin(seed+j*2.7f))*Mathf.PI*2/fronds+seed*.73f;
                        var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        var side=new Vector3(-dir.z,0,dir.x);
                        float length=scale*(.78f+.16f*Mathf.Sin(seed*2.3f+j*3.1f));
                        float h=scale*(.50f+.13f*Mathf.Cos(j*2.2f+seed));
                        Vector3 Axis(float t)=>baseAt+dir*(length*t)+Vector3.up*(h*Mathf.Sin(t*2.45f))+
                            side*(.047f*scale*Mathf.Sin(t*3.2f+j));
                        var deep=new Color(.12f,.205f,.09f);
                        var fresh=new Color(.31f,.405f,.18f);
                        for(int k=1;k<=leaflets;k++)
                        {
                            float t=k/(leaflets+1f);var p=Axis(t);
                            var stalk=Axis((k-1)/(leaflets+1f));var strip=side*(.006f*scale*(1f-t*.5f));
                            CaveWater(stalk-strip,stalk+strip,p+strip,p-strip,deep,RuinGarden);
                            float w=scale*(.225f*Mathf.Sin(Mathf.PI*t)+.020f);
                            for(int s=-1;s<=1;s+=2)
                            {
                                var tip=p+side*(s*w)+dir*(w*.44f)+Vector3.up*(w*.16f-.07f*t);
                                var mid=Vector3.Lerp(p,tip,.50f)+Vector3.up*(w*.12f);
                                var shoulder=dir*(w*.215f);
                                var q=mid+shoulder;var r=mid-shoulder;
                                var pigment=Color.Lerp(deep,fresh,.35f+.55f*t+.10f*Mathf.Sin(j*2.9f+k));
                                var dark=pigment*.77f;var light=pigment*1.14f;
                                dark.a=light.a=pigment.a=RuinGarden;
                                // Folded ridge catches a warm grazing highlight; tips have varied silhouettes.
                                CaveTriangle(p,q,mid,Vector3.zero,Vector3.zero,Vector3.zero,dark,pigment,light);
                                CaveTriangle(p,mid,r,Vector3.zero,Vector3.zero,Vector3.zero,dark,light,pigment);
                                CaveTriangle(mid,q,tip,Vector3.zero,Vector3.zero,Vector3.zero,light,pigment,dark);
                                CaveTriangle(mid,tip,r,Vector3.zero,Vector3.zero,Vector3.zero,light,dark,pigment);
#if UNITY_EDITOR
                                if(actualLeafTriangles!=null){
                                    actualLeafTriangles.Add(p);actualLeafTriangles.Add(q);actualLeafTriangles.Add(mid);
                                    actualLeafTriangles.Add(p);actualLeafTriangles.Add(mid);actualLeafTriangles.Add(r);
                                    actualLeafTriangles.Add(mid);actualLeafTriangles.Add(q);actualLeafTriangles.Add(tip);
                                    actualLeafTriangles.Add(mid);actualLeafTriangles.Add(tip);actualLeafTriangles.Add(r);
                                }
#endif
                            }
                        }
                    }
#if UNITY_EDITOR
                    if(actualLeafTriangles!=null)F1PreparedGlades.RecordFern(_world,baseAt,scale,seed,actualLeafTriangles);
#endif
                    added++;return true;
                }

                void MossMat(Vector3 at,float radius,int seed)
                {
                    if(NearMouth(at,radius)||!Ground(at,false,out var p))return;
                    const int count=14;
                    var dark=new Color(.14f,.225f,.095f,RuinGarden);
                    var fresh=new Color(.24f,.32f,.145f,RuinGarden);
                    Vector3 Point(int i,float r)
                    {
                        float a=(i+.18f*Mathf.Sin(i*2.7f+seed))*Mathf.PI*2/count;
                        float size=r*(.74f+.22f*Mathf.Sin(a*4+seed)+.10f*Mathf.Cos(a*7));
                        return p+new Vector3(Mathf.Cos(a)*size,.006f+size*.009f,Mathf.Sin(a)*size*.72f);
                    }
                    for(int i=0;i<count;i++)
                    {
                        var a=Point(i,radius);var b=Point(i+1,radius);
                        if(!Ground(a,false,out _)||!Ground(b,false,out _))continue;
                        var c=Color.Lerp(dark,fresh,.54f+.31f*Mathf.Sin(i*2.4f+seed));c.a=RuinGarden;
                        // Moss itself is a world-textured surface mask; only the tiny living sprigs are geometry.
                        // Irregular tiny vertical sprigs break the flat moss edge.
                        if((i+seed)%3==0)
                        {
                            var q=Vector3.Lerp(p,a,.56f);var d=(a-p).normalized;
                            var h=Vector3.Cross(Vector3.up,d)*.020f;
                            CaveWater(q-h,q+h,q+d*.10f+Vector3.up*.052f,q-h,c,RuinGarden);
                        }
                    }
                    added++;
                }


                // Physical rock proxies can be spheres. Use the actual visible source mesh
                // for contact placement so roots, mushrooms and supplies do not float above it.
                bool VisibleRockHit(Collider rock,Vector3 origin,Vector3 direction,float distance,
                    out Vector3 point,out Vector3 normal)
                {
                    point=normal=default;
                    if(!rock.Raycast(new Ray(origin,direction),out var physical,distance) ||
                       !rock.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh==null ||
                       !filter.sharedMesh.isReadable || !rock.TryGetComponent<MeshRenderer>(out var renderer) ||
                       !renderer.enabled || view.Hidden.Contains(renderer))return false;
                    var m=filter.sharedMesh;
                    var inv=filter.transform.worldToLocalMatrix;
                    var ray=inv.MultiplyPoint3x4(origin);
                    var dir=inv.MultiplyVector(direction);
                    var vertices=m.vertices;var ids=m.triangles;
                    float best=distance;Vector3 normalLocal=default;
                    bool found=false;
                    for(int i=0;i+2<ids.Length;i+=3)
                    {
                        var a=vertices[ids[i]];var e1=vertices[ids[i+1]]-a;var e2=vertices[ids[i+2]]-a;
                        var p=Vector3.Cross(dir,e2);float det=Vector3.Dot(e1,p);
                        if(Mathf.Abs(det)<.000001f)continue;
                        float reciprocal=1f/det;var d=ray-a;
                        float u=Vector3.Dot(d,p)*reciprocal;if(u<0f||u>1f)continue;
                        var q=Vector3.Cross(d,e1);float v=Vector3.Dot(dir,q)*reciprocal;
                        if(v<0f||u+v>1f)continue;
                        float t=Vector3.Dot(e2,q)*reciprocal;
                        if(t<0f || t>=best)continue;
                        best=t;normalLocal=Vector3.Cross(e1,e2).normalized;found=true;
                    }
                    if(!found || Mathf.Abs(best-physical.distance)>.40f)return false;
                    point=origin+direction*best;
                    normal=inv.transpose.MultiplyVector(normalLocal).normalized;
                    if(Vector3.Dot(normal,direction)>0f)normal=-normal;
                    return true;
                }


                void VineOnRock(Collider rock,Bounds room,int seed)
                {
                    var c=_world.InverseTransformPoint(rock.bounds.center);
                    var toward=Vector3.ProjectOnPlane(room.center-c,Vector3.up).normalized;
                    if(toward.sqrMagnitude<.5f)return;
                    var side=Vector3.Cross(Vector3.up,toward);
                    float height=rock.bounds.size.y;
                    Vector3? last=null;int segments=0;
                    for(int t=0;t<6;t++)
                    {
                        float f=(t+.40f)/6f;
                        var origin=c+Vector3.up*((f-.5f)*height*.89f)+toward*2.2f+
                            side*(.14f*Mathf.Sin(f*5.5f+seed));
                        if(!VisibleRockHit(rock,_world.TransformPoint(origin),_world.TransformDirection(-toward),4.0f,out var point,out var hitNormal))
                        {last=null;continue;}
                        var normal=_world.InverseTransformDirection(hitNormal).normalized;
                        var p=_world.InverseTransformPoint(point)+normal*.022f;
                        if(last.HasValue)
                        {
                            RootSection(last.Value,p,.028f*(1f-f*.58f),.025f*(1f-f*.68f),bark);
                            var leafDir=side*(t%2==0?1f:-1f);
                            var tip=p+leafDir*.15f+Vector3.down*.11f+normal*.042f;
                            var mid=Vector3.Lerp(p,tip,.53f)+normal*.03f;
                            var wing=Vector3.up*.045f;
                            CaveWater(p,mid+wing,tip,mid-wing,new Color(.22f,.31f,.135f),RuinGarden);segments++;
                        }
                        last=p;
                    }
                    if(segments>0)added++;
                }

                System.Collections.Generic.List<Collider> RoomRocks(Bounds room)
                {
                    var result=new System.Collections.Generic.List<Collider>(6);
                    foreach(var rock in _world.GetComponentsInChildren<Collider>(false))
                    {
                        if(rock==null || !rock.enabled || rock.name!="NaturalFracturedRock")continue;
                        var c=_world.InverseTransformPoint(rock.bounds.center);
                        if(room.Contains(new Vector3(c.x,room.center.y,c.z)) && !NearMouth(c,.45f))
                            result.Add(rock);
                    }
                    return result;
                }
                bool RockTop(Collider rock,float dx,float dz,out Vector3 p)
                {
                    var c=rock.bounds.center;
                    var from=new Vector3(c.x+dx,rock.bounds.max.y+.30f,c.z+dz);
                    p=default;
                    if(!VisibleRockHit(rock,from,Vector3.down,rock.bounds.size.y+.5f,out var point,out var normal))return false;
                    p=_world.InverseTransformPoint(point);return normal.y>.40f;
                }
                void RockGardens(Bounds room,int roomIndex)
                {
                    int n=0,before=added,acceptedFerns=0;
                    foreach(var rock in RoomRocks(room))
                    {
                        var c=_world.InverseTransformPoint(rock.bounds.center);
                        Vector3 inward=Vector3.ProjectOnPlane(room.center-c,Vector3.up).normalized;
                        if(inward.sqrMagnitude<.5f)continue;
                        var side=Vector3.Cross(Vector3.up,inward);
                        float e=Mathf.Abs(inward.x)*rock.bounds.extents.x+Mathf.Abs(inward.z)*rock.bounds.extents.z;
                        var garden=c+inward*(e+.17f);garden.y=0f;
                        // Do not fill the central combat lanes. Roots/moss follow existing solid rock bases.
                        if(Mathf.Abs(garden.x-room.center.x)<room.extents.x*.48f &&
                           Mathf.Abs(garden.z-room.center.z)<room.extents.z*.52f)continue;
                        int seed=roomIndex*17+n*23+3;
                        float scale=roomIndex==2?.70f:roomIndex==1||roomIndex==5?.61f:roomIndex==7?.46f:.53f;
                        if(roomIndex==4)scale=.38f;
                        MossMat(garden+side*.19f,.32f+(n%2)*.08f,seed);
                        if(FernDetail(garden+side*(n%2==0?.33f:-.30f),scale,seed))acceptedFerns++;
                        if(roomIndex==2 || roomIndex==1 || roomIndex==5)
                            if(FernDetail(garden-side*.41f,scale*.72f,seed+7))acceptedFerns++;
                        if((n+roomIndex)%3==0) KitGround(F1PassageFoliage.Kind.BushSmall,(n+roomIndex)%3,garden-side*.15f,.85f,seed,.28f);
                        if(roomIndex==1 || roomIndex==2 || roomIndex==3 || (roomIndex==5&&n%2==0))
                            VineOnRock(rock,room,seed);
                        if(++n>=5)break;
                    }
                    Debug.Log($"[F1 stone gardens] room={roomIndex:00} existingRockSupports={n} detailedFerns={acceptedFerns} props={added-before}");
                }

                // Reusable low-poly bevelled, chipped blocks with the existing atlas pigment.
                // All significant volumes below are fitted to pre-existing obstacle bounds.
                void BevelBox(Vector3 center,Vector3 size,float bevel,float yaw,Color tint,float role)
                {
                    var q=Quaternion.Euler(0,yaw,0);
                    var h=size*.5f;
                    float b=Mathf.Clamp(bevel,.004f,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.72f);
                    Vector3 P(int j,int ring)
                    {
                        float inset=(ring==0||ring==3)?b*.78f:0f;
                        float x=h.x-inset,z=h.z-inset,k=Mathf.Min(b,x*.32f);
                        float y=ring==0?-h.y:ring==1?-h.y+b:ring==2?h.y-b:h.y;
                        switch(j%8)
                        {
                            case 0:return center+q*new Vector3(-x+k,y,-z);
                            case 1:return center+q*new Vector3(x-k,y,-z);
                            case 2:return center+q*new Vector3(x,y,-z+k);
                            case 3:return center+q*new Vector3(x,y,z-k);
                            case 4:return center+q*new Vector3(x-k,y,z);
                            case 5:return center+q*new Vector3(-x+k,y,z);
                            case 6:return center+q*new Vector3(-x,y,z-k);
                            default:return center+q*new Vector3(-x,y,-z+k);
                        }
                    }
                    for(int ring=0;ring<3;ring++)for(int j=0;j<8;j++)
                    {
                        float contrast=ring==2?1.10f:ring==0?.78f:.94f;
                        contrast*=.91f+.08f*Mathf.Sin(j*2.3f+center.x);
                        CaveWater(P(j,ring),P(j,ring+1),P(j+1,ring+1),P(j+1,ring),tint*contrast,role);
                    }
                    var top=center+Vector3.up*h.y;
                    var foot=center-Vector3.up*h.y;
                    var paint=tint*1.04f;paint.a=role;
                    var underside=tint*.62f;underside.a=role;
                    for(int j=0;j<8;j++)
                    {
                        CaveTriangle(top,P(j+1,3),P(j,3),Vector3.up,Vector3.up,Vector3.up,paint,paint,paint);
                        CaveTriangle(foot,P(j,0),P(j+1,0),Vector3.down,Vector3.down,Vector3.down,underside,underside,underside);
                    }
                }

                void GraveMark(Vector3 center,Vector3 normal,float scale,Color color)
                {
                    var right=Vector3.Cross(Vector3.up,normal).normalized;
                    Vector3 P(Vector2 q)=>center+(right*q.x+Vector3.up*q.y)*scale;
                    void Stroke(Vector2 a,Vector2 b,float width=.027f)
                    {
                        var d=(b-a).normalized;var side=new Vector2(-d.y,d.x)*width;
                        CaveWater(P(a-side),P(a+side),P(b+side),P(b-side),color,RuinGarden);
                    }
                    Stroke(new Vector2(0,-.25f),new Vector2(0,.27f));
                    foreach(int s in new[]{-1,1})
                    {
                        Stroke(new Vector2(0,-.04f),new Vector2(s*.18f,.12f));
                        Stroke(new Vector2(s*.18f,.12f),new Vector2(s*.10f,.24f));
                        Stroke(new Vector2(s*.10f,.24f),new Vector2(0,.17f));
                    }
                }

                void SupplyCrate(Vector3 at,float width,float depth)
                {
                    // Real metal-free wooden board box. Its base and footprint sit on a physical rock.
                    float height=.37f;
                    var wood=new Color(.29f,.172f,.082f);var trim=new Color(.13f,.073f,.032f);
                    var center=at+Vector3.up*(height*.5f);
                    BevelBox(center,new Vector3(width,height,depth),.024f,0,wood,RuinGarden);
                    for(int k=1;k<=3;k++)
                    {
                        float y=at.y+height*k/4f;
                        CaveWater(new Vector3(at.x-width*.48f,y-.007f,at.z-depth*.501f),
                            new Vector3(at.x+width*.48f,y-.007f,at.z-depth*.501f),
                            new Vector3(at.x+width*.48f,y+.007f,at.z-depth*.501f),
                            new Vector3(at.x-width*.48f,y+.007f,at.z-depth*.501f),trim,RuinGarden);
                    }
                    foreach(int s in new[]{-1,1})
                    {
                        BevelBox(center+Vector3.right*(s*width*.42f),new Vector3(.060f,height+.020f,depth+.025f),.010f,0,trim,RuinGarden);
                    }
                    // Reinforcing diagonal cross-brace on the exposed front.
                    var a=at+new Vector3(-width*.40f,.03f,-depth*.51f);
                    var b=at+new Vector3(width*.40f,height-.03f,-depth*.51f);
                    var dir=(b-a).normalized;
                    var side=Vector3.Cross(dir,Vector3.forward)*.026f;
                    CaveWater(a-side,a+side,b+side,b-side,wood*1.16f,RuinGarden);
                    ClayCup(at+new Vector3(width*.15f,height+.007f,depth*.11f));
                    CoiledRope(at+new Vector3(-width*.21f,height+.009f,depth*.12f));
                    added++;
                }

                void CanvasCamp(Bounds room)
                {
                    Transform camp=null;
                    foreach(var t in _world.GetComponentsInChildren<Transform>(false))
                        if(t.name=="AdventurerCamp" && !t.IsChildOf(_host)){camp=t;break;}
                    if(camp==null)return;
                    var center=_world.InverseTransformPoint(camp.position);
                    if(!room.Contains(new Vector3(center.x,room.center.y,center.z)))return;
                    // Lean-to, open toward the centre: back is on the real west wall, raised
                    // edge leaves normal standing/HMD clearance. No closed false-walkable tent volume.
                    float sign=center.x<room.center.x?-1f:1f;
                    float z=Mathf.Clamp(center.z,room.min.z+1.30f,room.max.z-1.30f);
                    float x=room.center.x+sign*(room.extents.x-.19f);
                    var back=new Vector3(x,0,z);
                    var outward=Vector3.right*sign;
                    var front=back-outward*1.08f;
                    if(!NearMouth(front,.90f))
                    {
                        // Require extant physical masonry in this wall strip before attaching cloth.
                        // Search along the dead edge, not the middle travel path.
                        bool wall=false;
                        foreach(float slide in new[]{0f,.65f,-.65f,1.20f,-1.20f})
                        {
                            var candidate=back+Vector3.forward*slide;
                            if(candidate.z<room.min.z+1.20f || candidate.z>room.max.z-1.20f)continue;
                            var start=candidate-outward*1.18f+Vector3.up*1.55f;
                            int n=Physics.RaycastNonAlloc(_world.TransformPoint(start),_world.TransformDirection(outward),hits,1.85f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                            for(int j=0;j<n;j++)
                                if(hits[j].collider!=null && hits[j].collider.name=="OrganicRockWalls" &&
                                   hits[j].collider.transform.IsChildOf(_world))
                                {
                                    var contact=_world.InverseTransformPoint(hits[j].point);
                                    back=new Vector3(contact.x-outward.x*.025f,0f,candidate.z);
                                    front=back-outward*1.08f;
                                    if(!NearMouth(front,.92f))wall=true;
                                    break;
                                }
                            if(wall)break;
                        }
                        if(wall)
                        {
                            Vector3 Sheet(float u,float v)
                            {
                                // Shallow sewn folds, sag between actual supports. Entire overhead
                                // front edge above 2.22m; only rear hem lowered against old wall.
                                var p=Vector3.Lerp(front,back,v);
                                p.z+=Mathf.Lerp(-1.09f,1.09f,u);
                                p.y=Mathf.Lerp(2.25f,1.67f,v)-.092f*Mathf.Sin(Mathf.PI*u)*Mathf.Sin(Mathf.PI*v)
                                    +.046f*Mathf.Sin(u*19.1f+v*1.2f)*Mathf.Sin(Mathf.PI*v);
                                return p;
                            }
                            var canvas=new Color(.31f,.24f,.125f);
                            const int uCount=20,vCount=8;
                            for(int j=0;j<uCount;j++)for(int k=0;k<vCount;k++)
                            {
                                float u=j/(float)uCount,u1=(j+1f)/uCount;
                                float v=k/(float)vCount,v1=(k+1f)/vCount;
                                var shade=Color.Lerp(canvas*.78f,canvas*1.13f,.54f+.33f*Mathf.Sin(j*2.17f+k*.55f));
                                CaveWater(Sheet(u,v),Sheet(u1,v),Sheet(u1,v1),Sheet(u,v1),shade,RuinGarden);
                            }
                            var seam=new Color(.64f,.44f,.25f);
                            foreach(float u in new[]{.02f,.49f,.98f})
                                for(int k=0;k<vCount;k++)RootSection(Sheet(u,k/(float)vCount)+Vector3.up*.008f,
                                    Sheet(u,(k+1f)/vCount)+Vector3.up*.008f,.009f,.009f,seam);
                            // The front beam spans directly over the player's overhead clearance.
                            RootSection(Sheet(0,0),Sheet(1,0),.052f,.052f,bark);
                            foreach(int s in new[]{-1,1})
                            {
                                float u=s<0?0f:1f;
                                // Cantilever braces are tied back into the existing physical wall:
                                // no freestanding uncollidable tent posts in the route.
                                var anchor=back+Vector3.forward*(s*1.09f)+Vector3.up*1.19f;
                                RootSection(anchor,Sheet(u,0),.043f,.036f,bark);
                                var rear=Sheet(u,1);
                                RootSection(rear,anchor,.029f,.029f,bark);
                                CaveWater(rear,Sheet(u,.49f),anchor+Vector3.up*.15f,anchor,
                                    canvas*.72f,RuinGarden);
                            }
                            added++;
                        }
                    }
                    // Supply boxes on an existing collidable rock; not arbitrary obstacles in camp.
                    Collider supply=null;float best=float.PositiveInfinity;
                    foreach(var rock in RoomRocks(room))
                    {
                        var p=_world.InverseTransformPoint(rock.bounds.center);
                        if(Mathf.Sign(p.x-room.center.x)!=sign)continue;
                        float distance=(new Vector2(p.x-center.x,p.z-center.z)).sqrMagnitude;
                        if(distance<best && rock.bounds.size.x>.48f && rock.bounds.size.z>.48f)
                        {best=distance;supply=rock;}
                    }
                    if(supply!=null && RockTop(supply,0,0,out var top))
                    {
                        float width=Mathf.Min(.49f,supply.bounds.size.x*.62f);
                        float depth=Mathf.Min(.41f,supply.bounds.size.z*.62f);
                        // Embed the base into the true sloped rock top; no floating box corners.
                        float y=top.y;
                        foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})
                            if(RockTop(supply,sx*width*.43f,sz*depth*.43f,out var corner))y=Mathf.Min(y,corner.y);
                        SupplyCrate(new Vector3(top.x,y-.026f,top.z),width,depth);
                    }

                    FireLog(center+new Vector3(sign*.77f,0,-1.04f),23f,.40f);
                    FireLog(center+new Vector3(sign*.96f,0,-1.11f),-16f,.34f);
                    FireLog(center+new Vector3(sign*.88f,0,-1.26f),56f,.29f);
                    // Existing two bedrolls and packs retain their original meshes; add cloth straps
                    // and a round end seam at exactly their existing noninteractive silhouettes.
                    foreach(var prop in camp.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if(prop.name!="Bedroll" && prop.name!="Pack")continue;
                        var b=prop.bounds;
                        var p=_world.InverseTransformPoint(b.center);
                        var size=b.size;
                        if(size.x<.08f || size.y<.03f || size.z<.08f)continue;
                        var leather=new Color(.25f,.135f,.06f);

                        if(prop.name=="Bedroll")
                        {
                            // A sewn, softly rounded padded mat with a distinct rolled end,
                            // matching the footprint and height of the original camping prop.
                            const float fabricRole=.893f;
                            var canvasColor=new Color(.30f,.25f,.135f,fabricRole);
                            int sections=16,sides=20;
                            Vector3 Cushion(int k,int j)
                            {
                                float t=k/(float)sections,a=j*Mathf.PI*2/sides;
                                float taper=.92f+.08f*Mathf.Sin(t*Mathf.PI);
                                float rx=Mathf.Sign(Mathf.Cos(a))*Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),.60f);
                                float ry=Mathf.Sign(Mathf.Sin(a))*Mathf.Pow(Mathf.Abs(Mathf.Sin(a)),.72f);
                                return p+new Vector3(rx*size.x*.485f*taper,ry*size.y*.43f*(1+.043f*Mathf.Sin(t*38+j*.8f)),(t-.5f)*size.z*.98f);
                            }
                            Color Cloth(int k,int j){float f=.84f+.13f*Mathf.Sin(k*.76f+j*.36f);return new Color(canvasColor.r*f,canvasColor.g*f,canvasColor.b*f,fabricRole);}
                            for(int k=0;k<sections;k++)for(int j=0;j<sides;j++)
                            {
                                var a=Cushion(k,j);var cornerB=Cushion(k,j+1);var c=Cushion(k+1,j+1);var d=Cushion(k+1,j);
                                CaveTriangle(a,d,c,Vector3.zero,Vector3.zero,Vector3.zero,Cloth(k,j),Cloth(k+1,j),Cloth(k+1,j+1));
                                CaveTriangle(a,c,cornerB,Vector3.zero,Vector3.zero,Vector3.zero,Cloth(k,j),Cloth(k+1,j+1),Cloth(k,j+1));
                            }
                            for(int sideIndex=0;sideIndex<=1;sideIndex++)for(int j=0;j<sides;j++)
                            {
                                int k=sideIndex*sections;var at=p+Vector3.forward*((sideIndex-.5f)*size.z*.98f);
                                var shade=new Color(.23f,.20f,.11f,fabricRole);
                                CaveTriangle(at,Cushion(k,j),Cushion(k,j+1),Vector3.zero,Vector3.zero,Vector3.zero,shade,shade,shade);
                            }
                            for(int k=0;k<2;k++)
                            {
                                float strapZ=p.z+(k==0?-.32f:.32f)*size.z;
                                BevelBox(new Vector3(p.x,p.y+size.y*.45f,strapZ),new Vector3(size.x*.94f,.012f,.032f),.003f,0,leather,RuinGarden);
                            }
                        }
                        else
                        {
                            // Rounded leather field satchel, flap and brass buckle, entirely
                            // within the original pack bounds.
                            BevelBox(p,size*.95f,Mathf.Min(size.x,size.z)*.16f,0,new Color(.27f,.16f,.071f),RuinGarden);
                            BevelBox(p+new Vector3(0,size.y*.21f,-size.z*.47f),new Vector3(size.x*.85f,size.y*.43f,.034f),.018f,0,new Color(.34f,.22f,.09f),RuinGarden);
                            for(int k=-1;k<=1;k+=2)
                                BevelBox(p+new Vector3(k*size.x*.25f,0,-size.z*.49f),new Vector3(.028f,size.y*.83f,.016f),.007f,0,leather,RuinGarden);
                            BevelBox(p+new Vector3(0,-size.y*.035f,-size.z*.51f),new Vector3(.053f,.041f,.014f),.006f,0,new Color(.55f,.32f,.10f),RuinGarden);
                        }
                        added++;
                    }
                }



                // Authored encounter marks remain untouched. Surround a subset with low,
                // fixed mushroom families so the original moving 23.5 cm creature is distinguishable.
                void EncounterHabitat(Bounds room,int roomIndex)
                {
                    if(roomIndex==0)return;
                    int families=0,wet=0;
                    foreach(var marker in _world.GetComponentsInChildren<MonsterSpawnPoint>(false))
                    {
                        if(marker==null || !marker.isActiveAndEnabled)continue;
                        var p=_world.InverseTransformPoint(marker.transform.position);p.y=0;
                        if(!room.Contains(new Vector3(p.x,room.center.y,p.z)))continue;
                        var outward=Vector3.ProjectOnPlane(p-room.center,Vector3.up).normalized;
                        if(outward.sqrMagnitude<.5f)outward=Vector3.right;
                        var side=Vector3.Cross(Vector3.up,outward);
                        var at=p+outward*.72f+side*(families%2==0?.18f:-.16f);
                        if(Mathf.Abs(at.x-room.center.x)>room.extents.x-.55f ||
                            Mathf.Abs(at.z-room.center.z)>room.extents.z-.55f || NearMouth(at,.50f))
                            at=p+side*.77f;
                        if(!NewGladeRoom(roomIndex) && families<(roomIndex==2?3:2) && !NearMouth(at,.50f) &&
                           Mathf.Abs(at.x-room.center.x)<room.extents.x-.42f &&
                           Mathf.Abs(at.z-room.center.z)<room.extents.z-.42f)
                        {
                            int count=roomIndex==2?9:5, made=0,seed=roomIndex*71+families*31+13;
                            var sites=new System.Collections.Generic.List<Vector3>(count);
                            for(int j=0;j<count+7 && sites.Count<count;j++)
                            {
                                float angle=(j*2.399f+seed*.41f);
                                float r=roomIndex==2?(j<2?.10f:.20f+.032f*(j%5)):(j<2?.11f:.17f+.025f*(j%4));
                                var q=at+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*r;
                                if((q-p).sqrMagnitude<.29f*.29f||NearMouth(q,.13f)||!Ground(q,false,out var ground))continue;
                                bool close=false;foreach(var site in sites)if((site-ground).sqrMagnitude<(roomIndex==2?.115f*.115f:.086f*.086f)){close=true;break;}
                                if(!close)sites.Add(ground);
                            }
                            if(sites.Count>=3)for(int j=0;j<sites.Count;j++)
                            {
                                var ground=sites[j];
                                float h=made<(roomIndex==2?4:2)?.128f+.022f*(made%4):.056f+.018f*(made%3);
                                var c=made%3==0?new Color(.49f,.24f,.105f):made%3==1?
                                    new Color(.83f,.32f,.11f):new Color(.72f,.41f,.17f);
                                float width=h*(made%2==0?1.12f:.86f);
                                if(GrottoModel(made%4==2?"fungus_inkcap":"fungus_bolete",
                                    ground-Vector3.up*.005f,new Vector3(width,h,width*.92f),seed*11+j*39,c,RuinGarden,
                                    Mathf.Sin(j*2.1f+seed)*4.5f,true)){made++;added++;}
                            }
                            if(made>=3)
                            {
                                families++;
                                // Fronds may partly cover little stems, but not the live cap: 19–25cm here.
                                FernDetail(at+side*.36f,.29f,seed+7);
                                MossMat(at-outward*.15f,.23f,seed+11);
                                Debug.Log($"[F1 encounter habitat] room={roomIndex:00} markers-family={families} decorativeCaps={made}");
                            }
                        }
                        if(wet<(roomIndex==1||roomIndex==4?3:1))
                        {
                            var q=p-outward*.45f+side*.31f;
                            if(!NearMouth(q,.22f)&&Ground(q,false,out var surface))
                            {
                                WetTrace(surface,outward,roomIndex*17+wet,roomIndex==1||roomIndex==4);
                                wet++;
                            }
                        }
                        if(families>=(roomIndex==2?3:2) && wet>=(roomIndex==1||roomIndex==4?3:1))break;
                    }
                    Debug.Log($"[F1 encounter habitat] room={roomIndex:00} families={families} wetGroundTraces={wet}");
                }

                void WetTrace(Vector3 baseAt,Vector3 along,int seed,bool puddle)
                {
                    var side=Vector3.Cross(Vector3.up,along);
                    int sectors=14;
                    Vector3 P(int j,float r)
                    {
                        float a=j*Mathf.PI*2/sectors;
                        float wrinkle=1f+.18f*Mathf.Sin(a*3+seed)+.09f*Mathf.Cos(a*5);
                        return baseAt+along*(Mathf.Cos(a)*r*1.6f*wrinkle)+side*(Mathf.Sin(a)*r*.83f*wrinkle)+Vector3.up*.003f;
                    }
                    var stain=new Color(.09f,.12f,.10f,RuinGarden);
                    var edge=new Color(.14f,.155f,.125f,RuinGarden);
                    for(int j=0;j<sectors;j++)
                    {
                        var a=P(j,.225f);var b=P(j+1,.225f);
                        if(!Ground(a,false,out _)||!Ground(b,false,out _))continue;
                        CaveTriangle(baseAt,b,a,Vector3.up,Vector3.up,Vector3.up,stain,edge,edge);
                        if(puddle)
                        {
                            var x=P(j,.112f)+Vector3.up*.004f;var y=P(j+1,.112f)+Vector3.up*.004f;
                            var c=new Color(.08f,.18f,.15f,.733f);
                            CaveTriangle(baseAt+Vector3.up*.005f,y,x,Vector3.up,Vector3.up,Vector3.up,c,c,c);
                        }
                    }
                    // No trigger, slippery effect or gameplay signal: just dull traces on worn paving.
                    added++;
                }


                // F1 vegetation pass: irregular islands rather than a carpet. Existing collision,
                // spawn markers, floor mesh, movement, and hunt scripts remain authoritative.
                void LivingFloor(Bounds room,int roomIndex)
                {
                    var random=new System.Random(76431+roomIndex*104729);
                    float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
                    var sites=new System.Collections.Generic.List<Vector3>();
                    int grassy=0, caps=0, damp=0;
                    Color C(float r,float g,float b)=>new Color(r,g,b,RuinGarden);
                    void T(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc,Vector3 normal=default)
                    { CaveTriangle(a,b,c,normal,normal,normal,ca,cb,cc); }
                    bool Spot(Vector3 at,float clearance,out Vector3 p)
                    {
                        if(Mathf.Abs(at.x-room.center.x)>room.extents.x-clearance-.16f ||
                           Mathf.Abs(at.z-room.center.z)>room.extents.z-clearance-.16f ||
                           NearMouth(at,clearance+.12f) || !Ground(at,false,out p)){p=default;return false;}
                        // Existing portal discs, healing pickups and danger markers must stay readable.
                        var worldAt=_world.TransformPoint(at);
                        bool NearPoint(Vector3 q,float r){q.y=worldAt.y;return (q-worldAt).sqrMagnitude<(r+clearance+.20f)*(r+clearance+.20f);}
                        foreach(var portal in Portal.All)
                            if(portal!=null&&portal.transform.IsChildOf(_world)&&NearPoint(portal.transform.position,portal.ActivationRadius+.18f))return false;
                        foreach(var hazard in Hazard.All)
                            if(hazard!=null&&hazard.transform.IsChildOf(_world)&&NearPoint(hazard.transform.position,hazard.Radius+.08f))return false;
                        foreach(var heal in HealPickup.All)
                            if(heal!=null&&heal.transform.IsChildOf(_world)&&NearPoint(heal.transform.position,.65f))return false;
                        // Probe all four corners so leaves never emerge from the original solid cover.
                        foreach(var d in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                            if(!Ground(at+d*clearance,false,out var q)||Mathf.Abs(q.y-p.y)>.075f)return false;
                        return true;
                    }
                    void Grass(Vector3 at,float size,int blades)
                    {
                        for(int j=0;j<blades;j++)
                        {
                            float a=R(0,Mathf.PI*2);var f=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                            var side=Vector3.Cross(Vector3.up,f);
                            var root=at+f*R(.018f,size*.53f);
                            if(!Ground(root,false,out root))continue;
                            float h=R(.47f,1f)*size, width=R(.0045f,.010f)*(size/.23f);
                            var mid=root+f*h*.27f+Vector3.up*h*.63f;
                            var tip=root+f*h*.76f+Vector3.up*h;
                            var ridge=mid+f*.014f;
                            var bot=C(.085f,.145f,.036f);
                            var leaf=Color.Lerp(C(.15f,.28f,.052f),C(.36f,.48f,.11f),R(0,1));leaf.a=RuinGarden;
                            var hi=leaf*1.14f;hi.a=RuinGarden;
                            T(root-side*width,mid-side*width*.67f,ridge,bot,leaf,hi);
                            T(root-side*width,ridge,root+side*width,bot,hi,bot);
                            T(root+side*width,ridge,mid+side*width*.67f,bot,hi,leaf);
                            T(mid-side*width*.67f,tip,ridge,leaf,hi,hi);
                            T(ridge,tip,mid+side*width*.67f,hi,hi,leaf);
                        }
                        grassy++;added++;
                    }
                    // Low-poly smooth, cream-marked wild caps use the live mushroom's visual
                    // language but have a rooted stalk, no feet, no face, no scripts or hit zones.
                    void SpottedCap(Vector3 baseAt,float h,float radius)
                    {
                        const int sides=14;float off=R(0,Mathf.PI*2), aspect=R(.82f,1.14f);
                        var stem0=C(.48f,.36f,.25f);var stem1=C(.71f,.53f,.36f);
                        var top=Color.Lerp(C(.105f,.055f,.031f),C(.37f,.082f,.042f),R(0,1f));top.a=RuinGarden;
                        var rim=C(top.r*.73f,top.g*.64f,top.b*.66f);
                        bool mimicColor=roomIndex==2 && R(0,1)<.42f;
                        // Preserve the deterministic grass sequence; replace sparse decorative caps only in glade rooms.
                        if(NewGladeRoom(roomIndex)){for(int k=0;k<8;k++){R(.28f,1.27f);R(.065f,.145f);R(.65f,1.1f);}return;}
                        if(mimicColor)
                        {
                            top=C(.070f,.045f,.023f);rim=C(.046f,.030f,.017f);
                            stem0=C(.15f,.101f,.045f);stem1=C(.27f,.19f,.082f);
                        }
                        var pale=mimicColor?C(.28f,.20f,.11f):C(.72f,.55f,.30f);
                        Vector3 Ring(int k,float y,float r)
                        {
                            float a=k*Mathf.PI*2/sides+off;
                            return baseAt+new Vector3(Mathf.Cos(a)*r*aspect,y,Mathf.Sin(a)*r);
                        }
                        for(int k=0;k<sides;k++)
                        {
                            var a=Ring(k,0,radius*.35f);var b=Ring(k+1,0,radius*.35f);
                            var c=Ring(k+1,h*.64f,radius*.29f);var d=Ring(k,h*.64f,radius*.29f);
                            T(a,d,c,stem0,stem1,stem1);T(a,c,b,stem0,stem1,stem0);
                            T(Ring(k,h*.63f,radius*.27f),Ring(k+1,h*.63f,radius*.27f),Ring(k+1,h*.60f,radius),stem1,stem1,rim,Vector3.down);
                            T(Ring(k,h*.63f,radius*.27f),Ring(k+1,h*.60f,radius),Ring(k,h*.60f,radius),stem1,rim,rim,Vector3.down);
                        }
                        // Dome surface parameterized by angle; cream speckles are conformal triangles,
                        // raised just above the cap so they cannot float independently.
                        Vector3 Cap(float a,float t,float lift=0)
                        {
                            float rad=radius*Mathf.Cos(t);
                            return baseAt+new Vector3(Mathf.Cos(a)*rad*aspect,h*.60f+h*.40f*Mathf.Sin(t)+lift,Mathf.Sin(a)*rad);
                        }
                        Vector3 N(float a,float t)=>new Vector3(Mathf.Cos(t)*Mathf.Cos(a)/aspect,Mathf.Sin(t)*radius/(h*.4f),Mathf.Cos(t)*Mathf.Sin(a)).normalized;
                        const int levels=5;
                        for(int j=0;j<levels;j++)
                            for(int k=0;k<sides;k++)
                            {
                                float x=k*Mathf.PI*2/sides+off,y=(k+1)*Mathf.PI*2/sides+off;
                                float t=j*Mathf.PI*.5f/levels,u=(j+1)*Mathf.PI*.5f/levels;
                                var a=Cap(x,t);var b=Cap(y,t);var c=Cap(y,u);var d=Cap(x,u);
                                Color ca=Color.Lerp(rim,top,Mathf.Sin(t)),cb=Color.Lerp(rim,top,Mathf.Sin(u));ca.a=cb.a=RuinGarden;
                                CaveTriangle(a,d,c,N(x,t),N(x,u),N(y,u),ca,cb,cb);
                                CaveTriangle(a,c,b,N(x,t),N(y,u),N(y,t),ca,cb,ca);
                            }
                        for(int k=0;k<8;k++)
                        {
                            float a=off+k*2.399f,t=R(.28f,1.27f),w=R(.065f,.145f),u=w*R(.65f,1.1f);
                            var center=Cap(a,t,.0025f);
                            for(int j=0;j<6;j++)
                            {
                                float x=j*Mathf.PI/3,y=(j+1)*Mathf.PI/3;
                                var p=Cap(a+Mathf.Cos(x)*w,t+Mathf.Sin(x)*u,.0025f);
                                var q=Cap(a+Mathf.Cos(y)*w,t+Mathf.Sin(y)*u,.0025f);
                                T(center,q,p,pale,pale,pale,N(a,t));
                            }
                        }
                        caps++;added++;
                    }
                    // Irregular low moss/algae hummocks and mineral wet sheen. No fake loot,
                    // enemy eyes, trigger, damage, collider or transparent overdraw.
                    void Algae(Vector3 p,float radius,float height,int seed)
                    {
                        if(KitGround(F1PassageFoliage.Kind.Moss,seed%3,p,Mathf.Clamp(radius/.22f,.55f,1.25f),seed,.18f))
                            damp++;
                    }
                    // Populate side strips, rock-adjacent islands and selected inner paving cracks.
                    // Broad central routes remain physically and visually clear; only low grass at
                    // a few inside spots, not a row of false obstacles on the hunt lanes.
                    int wanted=roomIndex==2?54:roomIndex==1||roomIndex==5?39:roomIndex==4?29:roomIndex==0||roomIndex==7?30:37;
                    for(int trial=0;trial< wanted*12 && sites.Count<wanted;trial++)
                    {
                        float x=R(-.88f,.88f),z=R(-.88f,.88f);
                        bool edge=Mathf.Abs(x)>.53f||Mathf.Abs(z)>.55f;
                        if(!edge && R(0,1)>(roomIndex==2?.65f:.19f))continue;
                        // Travellers' camp keeps the open sleeping/cooking area uncluttered.
                        if((roomIndex==0||roomIndex==6||roomIndex==7)&&!edge)continue;
                        var at=room.center+new Vector3(room.extents.x*x,0,room.extents.z*z);
                        if(!Spot(at,edge?.24f:.16f,out var p))continue;
                        bool close=false;foreach(var site in sites)if((site-p).sqrMagnitude<.31f*.31f){close=true;break;}
                        if(close)continue;
                        sites.Add(p);
                        float s=edge?R(.16f,.49f):R(.075f,.18f);
                        if(roomIndex==2&&edge)s*=1.14f;
                        if(roomIndex==4)s*=.80f;
                        Grass(p,s,edge?30:19);
                        if(edge && sites.Count%2==0 && Spot(p,.47f,out _))MossMat(p,R(.36f,.57f),roomIndex*71+trial);
                        if(edge && sites.Count%3==1 && roomIndex!=4 && Spot(p,.58f,out _))FernDetail(p,R(.44f,.73f),roomIndex*133+trial);
                        if((edge||roomIndex==2) && sites.Count% (roomIndex==2?2:4)==1)
                        {
                            int count=roomIndex==2?5:3;
                            for(int j=0;j<count;j++)
                            {
                                float a=R(0,Mathf.PI*2),r=j==0?0:R(.16f,.37f);
                                var q=p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                                if(!Spot(q,.105f,out var b))continue;
                                float h=j==0?R(.19f,.29f):R(.11f,.24f);
                                SpottedCap(b,h,h*R(.41f,.59f));
                            }
                        }
                        if(sites.Count%(roomIndex==1||roomIndex==4?2:4)==1)
                        {
                            var q=p+new Vector3(R(-.24f,.24f),0,R(-.24f,.24f));
                            if(Spot(q,.22f,out var b))Algae(b,R(.17f,.31f),edge?R(.009f,.027f):R(.006f,.016f),trial);
                        }
                    }
                    Debug.Log($"[F1 living floor] room={roomIndex:00} grass={grassy} rootedSpottedCaps={caps} algae={damp} sites={sites.Count}");
                }



                // Atlas-inspired focal compositions. New dressing is confined to the existing
                // room's solid perimeter, rock footprints and above-head surfaces.
                void AtlasRoomFocal(Bounds room,int index)
                {
                    var rocks=RoomRocks(room);
                    var rng=new System.Random(27471+index*473);
                    float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
                    var leaves=new Color(.19f,.31f,.075f);
                    var stem=new Color(.19f,.115f,.045f);
                    float role=RuinGarden;
                    bool InRoom(Vector3 p,float margin=.08f)=>Mathf.Abs(p.x-room.center.x)<room.extents.x+margin &&
                        Mathf.Abs(p.z-room.center.z)<room.extents.z+margin;

                    // The original rock renderers are masked by the authored surface, so use
                    // the actual visible atlas mesh rather than the disabled source renderer.
                    var rendered=_mountedSurface!=null?_mountedSurface.transform.Find($"Room_{index:00}/Rock and masonry"):null;
                    Vector3[] groundVertices=null;int[] groundIndices=null;
                    if(rendered!=null && rendered.TryGetComponent<MeshFilter>(out var surfaceFilter) &&
                       surfaceFilter.sharedMesh!=null && surfaceFilter.sharedMesh.isReadable)
                    {
                        groundVertices=surfaceFilter.sharedMesh.vertices;groundIndices=surfaceFilter.sharedMesh.triangles;
                        var matrix=_world.worldToLocalMatrix*surfaceFilter.transform.localToWorldMatrix;
                        for(int j=0;j<groundVertices.Length;j++)groundVertices[j]=matrix.MultiplyPoint3x4(groundVertices[j]);
                    }
                    bool VisualTop(Collider col,float dx,float dz,out Vector3 p)
                    {
                        var q=_world.InverseTransformPoint(col.bounds.center)+new Vector3(dx,0,dz);p=q;
                        if(groundVertices==null||groundIndices==null)return false;
                        float best=.12f,upper=_world.InverseTransformPoint(col.bounds.max).y+.24f;
                        for(int j=0;j+2<groundIndices.Length;j+=3)
                        {
                            var a=groundVertices[groundIndices[j]];var b=groundVertices[groundIndices[j+1]];var c=groundVertices[groundIndices[j+2]];
                            if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>upper || Mathf.Max(a.y,Mathf.Max(b.y,c.y))<best)continue;
                            if(q.x<Mathf.Min(a.x,Mathf.Min(b.x,c.x))||q.x>Mathf.Max(a.x,Mathf.Max(b.x,c.x))||
                               q.z<Mathf.Min(a.z,Mathf.Min(b.z,c.z))||q.z>Mathf.Max(a.z,Mathf.Max(b.z,c.z)))continue;
                            float det=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(det)<.00001f)continue;
                            float u=((b.z-c.z)*(q.x-c.x)+(c.x-b.x)*(q.z-c.z))/det;
                            float v=((c.z-a.z)*(q.x-c.x)+(a.x-c.x)*(q.z-c.z))/det;
                            float w=1-u-v;if(Mathf.Min(u,Mathf.Min(v,w))<-.0001f)continue;
                            var normal=Vector3.Cross(b-a,c-a).normalized;
                            if(Mathf.Abs(normal.y)<.24f)continue;
                            float y=u*a.y+v*b.y+w*c.y;
                            if(y<=upper&&y>best){best=y;p=new Vector3(q.x,y,q.z);}
                        }
                        return best>.12f;
                    }
                    if(index==3)
                    {
                        var supports=new System.Collections.Generic.List<Vector3>();
                        foreach(var rock in rocks)if(rock.bounds.size.x>.65f&&VisualTop(rock,0,0,out var a)&&!NearMouth(a,.60f))supports.Add(a);
                        int spans=0;
                        for(int a=0;a<supports.Count&&spans<1;a++)for(int b=a+1;b<supports.Count&&spans<1;b++)
                        {
                            var x=supports[a];var y=supports[b];
                            if(Mathf.Abs(x.x-y.x)>.5f||Mathf.Abs(x.z-y.z)<1.5f||Mathf.Abs(x.z-y.z)>4.8f)continue;
                            float outward=Mathf.Sign((x.x+y.x)*.5f-room.center.x);

                            // A single, irregular leaning old root, not repeated identical arches.
                            var along=(y-x).normalized;
                            var c1=x+Vector3.up*3.70f+Vector3.right*outward*.33f+along*.06f;
                            var c2=y+Vector3.up*1.85f+Vector3.right*outward*.62f-along*.85f;
                            Vector3 Branch(float t)
                            {
                                float m=1-t;
                                return m*m*m*x+3*m*m*t*c1+3*m*t*t*c2+t*t*t*y+
                                    Vector3.right*(outward*.08f*Mathf.Sin(t*11f)*Mathf.Sin(t*Mathf.PI));
                            }
                            const int segments=18,sides=12;const float barkRole=.8805f;
                            Vector3 Ring(float t,int k)
                            {
                                var tangent=(Branch(Mathf.Clamp01(t+.012f))-Branch(Mathf.Clamp01(t-.012f))).normalized;
                                var u=Vector3.Cross(tangent,Vector3.right).normalized;var v=Vector3.Cross(tangent,u).normalized;
                                float a=k*Mathf.PI*2/sides+t*.37f;
                                float r=(.24f-.12f*t+.035f*Mathf.Sin(t*8f))*(1f+.13f*Mathf.Sin(a*5+spans+t*8)+.09f*Mathf.Cos(a*3-t*6));
                                return Branch(t)+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*r;
                            }
                            Color Bark(float t,int k)
                            {
                                float f=.66f+.28f*Mathf.Sin(k*2.05f+spans)+.12f*Mathf.Sin(t*19.6f+k*.71f);
                                return new Color(.16f*f,.105f*f,.040f*f,barkRole);
                            }
                            for(int j=0;j<segments;j++)for(int k=0;k<sides;k++)
                            {
                                float t=j/(float)segments,v=(j+1f)/segments;
                                var ra=Ring(t,k);var rb=Ring(t,k+1);var rc=Ring(v,k+1);var rd=Ring(v,k);
                                CaveTriangle(ra,rb,rc,(ra-Branch(t)).normalized,(rb-Branch(t)).normalized,(rc-Branch(v)).normalized,Bark(t,k),Bark(t,k+1),Bark(v,k+1));
                                CaveTriangle(ra,rc,rd,(ra-Branch(t)).normalized,(rc-Branch(v)).normalized,(rd-Branch(v)).normalized,Bark(t,k),Bark(v,k+1),Bark(v,k));
                            }
                            // A branching strand follows the older bent root, joined at both ends.
                            for(int j=0;j<segments;j++)
                            {
                                Vector3 Strand(float t)=>Branch(t)+Vector3.right*(outward*.19f*Mathf.Sin(t*Mathf.PI))+
                                    Vector3.up*(.10f*Mathf.Sin(t*7.5f)*Mathf.Sin(t*Mathf.PI));
                                float t=j/(float)segments,v=(j+1f)/segments;
                                RootSection(Strand(t),Strand(v),.055f,.049f,new Color(.13f,.082f,.026f));
                            }
                            for(int branch=0;branch<5;branch++)
                            {
                                float at=.19f+branch*.137f;var start=Branch(at);var last=start;
                                var tangent=(Branch(Mathf.Min(1,at+.02f))-Branch(at)).normalized;
                                float length=.43f+.22f*Mathf.Sin(branch*2.2f+1.0f);
                                for(int j=1;j<=6;j++)
                                {
                                    float t=j/6f;
                                    var q=start+Vector3.down*(length*t*t)+tangent*(.27f*t)+
                                        Vector3.right*(outward*.16f*t)+Vector3.forward*(.09f*Mathf.Sin(t*3.5f+branch)*t);
                                    float ra=.062f*(1-(j-1)/6f),rb=.062f*(1-t)+.003f;
                                    RootSection(last,q,ra,rb,new Color(.14f,.088f,.033f));last=q;
                                }
                            }
                            spans++;added++;
                        }
                        Debug.Log($"[F1 atlas root arches] attached={spans}");
                    }
                    if(index==6)
                    {
                        Transform camp=null;
                        foreach(var t in _world.GetComponentsInChildren<Transform>(false))
                            if(t.name=="AdventurerCamp"&&!t.IsChildOf(_host)&&InRoom(_world.InverseTransformPoint(t.position))){camp=t;break;}
                        if(camp!=null)
                        {
                            var p=_world.InverseTransformPoint(camp.position);
                            var iron=new Color(.16f,.13f,.091f);
                            const float metalRole=.889f;
                            // Compact cooking tripod above the existing fire ring. Feet overlap
                            // the original fire stones, not an additional walkable location.
                            var apex=p+Vector3.up*1.02f;
                            for(int j=0;j<3;j++)
                            {
                                float a=j*Mathf.PI*2/3+.42f;var foot=p+new Vector3(Mathf.Cos(a)*.27f,.06f,Mathf.Sin(a)*.27f);
                                RootSection(foot,apex,.020f,.013f,iron);
                            }
                            RootSection(apex,apex-Vector3.up*.37f,.009f,.009f,iron);
                            float[] heights={.39f,.43f,.54f,.65f,.69f};
                            float[] radii={.08f,.169f,.213f,.179f,.181f};
                            Vector3 P(int i,int j){float a=j*Mathf.PI*2/20;return p+new Vector3(Mathf.Cos(a)*radii[i],heights[i],Mathf.Sin(a)*radii[i]);}
                            for(int i=0;i<4;i++)for(int j=0;j<20;j++)
                            {
                                var shade=new Color(.15f,.13f,.105f,metalRole);
                                CaveWater(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1),shade,metalRole);
                            }
                            for(int j=0;j<20;j++)
                            {
                                var a=P(4,j);var b=P(4,j+1);
                                CaveTriangle(p+Vector3.up*.663f,b,a,Vector3.up,Vector3.up,Vector3.up,
                                    new Color(.045f,.035f,.024f,metalRole),new Color(.10f,.08f,.048f,metalRole),new Color(.10f,.08f,.048f,metalRole));
                            }
                            for(int j=0;j<12;j++)
                            {
                                float a=j*Mathf.PI/12,b=(j+1)*Mathf.PI/12;
                                Vector3 H(float t)=>p+new Vector3(Mathf.Cos(t)*.18f,.66f+Mathf.Sin(t)*.20f,0);
                                RootSection(H(a),H(b),.011f,.011f,iron);
                            }
                            added++;
                        }
                    }
                    // Dark cave rock faces in selected rooms are extensions of the old
                    // physical wall, never new walkable obstacles. All samples use its real boundary.
                    MeshCollider wall=null;
                    foreach(var c in _world.GetComponentsInChildren<MeshCollider>(false))
                    {
                        if(c.name!="OrganicRockWalls"||!c.enabled)continue;
                        var t=_world.InverseTransformPoint(c.transform.position);t.y=0;
                        if((t-room.center).sqrMagnitude<.2f){wall=c;break;}
                    }
                    int cliff=0,hero=0,vines=0,lamps=0;
                    if(wall!=null)
                    {
                        int[,] sideTable={{-1,-1},{3,-1},{1,-1},{0,1},{-1,-1},{0,3},{3,-1},{-1,-1}};
                        for(int sideIndex=0;sideIndex<2;sideIndex++)
                        {
                            int side=sideTable[index,sideIndex];if(side<0)continue;
                            var f=side==0?Vector3.forward:side==1?Vector3.right:side==2?Vector3.back:Vector3.left;
                            var u=Vector3.Cross(Vector3.up,f);float reach=Mathf.Abs(f.x)>.5f?room.extents.x:room.extents.z;
                            float halfWidth=Mathf.Abs(f.x)>.5f?room.extents.z:room.extents.x;
                            // Vertical natural buttresses frame an opening rather than enclose the room.
                            for(int j=0;j<3;j++)
                            {
                                float along=(j==0?-.69f:j==1?.70f:.40f)*halfWidth;
                                float w=j==2?1.70f:2.55f;
                                if(!F1WallFace(wall,room.center,f,u,along-w*.50f,along+w*.50f,reach,out float boundary))continue;
                                var p=room.center+f*(boundary+.86f)+u*along;
                                if(NearMouth(p,w))continue;
                                if(j==2&&index!=5&&index!=3)continue;
                                float height=index==5?R(2.55f,3.55f):index==3?R(1.90f,3.05f):R(1.65f,2.55f);
                                var size=Mathf.Abs(f.x)>.5f?new Vector3(1.03f,height,w):new Vector3(w,height,1.03f);
                                float auditedYaw=R(-8,8);
                                CaveScan(p-Vector3.up*.08f,size,auditedYaw,new Color(.25f,.28f,.30f)); cliff++;
                            }
                        }
                    }
                    // Physical NaturalFracturedRock remains visible, including
                    // its exact collider. Retire only old blue fungi attached
                    // by this visual generator; selected rocks instead support
                    // asymmetric living plant combinations and open stone.
                    if(index==2||index==1||index==4||index==5)
                    {
                        int visited=0;
                        foreach(var rock in rocks)
                        {
                            float width=Mathf.Min(rock.bounds.size.x,rock.bounds.size.z);
                            if(width<.51f||!VisualTop(rock,0,0,out var top)||!InRoom(top)||NearMouth(top,width*.65f))continue;
                            int order=visited++;
                            if((order+index)%3==1)continue; // a deliberate empty rock
                            Vector3 inward=Vector3.ProjectOnPlane(room.center-top,Vector3.up).normalized;
                            if(inward.sqrMagnitude<.1f)continue;
                            float dx=rock.bounds.extents.x*(order%2==0?-.22f:.25f),dz=rock.bounds.extents.z*.14f;
                            if(VisualTop(rock,dx,dz,out var q)&&InRoom(q)&&!NearMouth(q,.30f))
                                KitPlant(order%2==0?F1PassageFoliage.Kind.Fern:F1PassageFoliage.Kind.BushSmall,
                                    order%3,q-Vector3.up*.018f,Quaternion.Euler(0,order*67+index*29,0),.78f);
                            if(order%3==0)
                                KitPlant(F1PassageFoliage.Kind.Moss,1,top-Vector3.up*.017f,Quaternion.identity,.73f);
                            if(order%2==0&&VisualTop(rock,-dx,-dz,out var edge))
                                KitPlant(F1PassageFoliage.Kind.IvyHanging,0,edge-Vector3.up*.03f,Quaternion.LookRotation(inward,Vector3.up),.45f);
                        }
                    }
                    // Plants on actual visible stonework: identify a broad top/ledge surface,
                    // attach the root to it, and run foliage down its front. Avoid open mouths.
                    Transform architecture=null;
                    foreach(var t in _host.GetComponentsInChildren<Transform>(false))
                        if(t.name==$"F1 necropolis architecture - room {index:00}"){architecture=t;break;}
                    if(architecture!=null && architecture.TryGetComponent<MeshFilter>(out var filter) &&
                       filter.sharedMesh!=null && filter.sharedMesh.isReadable)
                    {
                        var mesh=filter.sharedMesh;var v=mesh.vertices;var tri=mesh.triangles;
                        var vertexInk=mesh.colors;
                        var localLights=new System.Collections.Generic.List<Vector3>();
                        if(architecture.TryGetComponent<MeshRenderer>(out var archRender))
                        {
                            var lightBlock=new MaterialPropertyBlock();archRender.GetPropertyBlock(lightBlock);
                            var lights=lightBlock.GetVectorArray("_F1DetailLamps");
                            int count=Mathf.RoundToInt(lightBlock.GetFloat("_F1DetailLampCount"));
                            if(lights!=null)for(int k=0;k<Mathf.Min(count,lights.Length);k++)
                            {var q=lights[k];localLights.Add(_world.InverseTransformPoint(new Vector3(q.x,q.y,q.z)));}
                        }
                        var mat=_world.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                        var anchors=new System.Collections.Generic.List<Vector3>();
                        int target=index==2||index==3?20:index==6?13:10;
                        for(int j=0;j<tri.Length/3 && anchors.Count<target;j++)
                        {
                            int k=((j*7919+index*17)%(tri.Length/3))*3;
                            var a=mat.MultiplyPoint3x4(v[tri[k]]);var b=mat.MultiplyPoint3x4(v[tri[k+1]]);var c=mat.MultiplyPoint3x4(v[tri[k+2]]);
                            var normal=Vector3.Cross(b-a,c-a);if(normal.magnitude<.018f||normal.normalized.y<.55f)continue;
                            var p=(a+b+c)/3f;if(p.y<.94f||p.y>4.75f||!InRoom(p,1.2f)||NearMouth(p,.45f))continue;
                            float alpha=vertexInk.Length>tri[k]?vertexInk[tri[k]].a:0f;
                            if(alpha>.1355f&&alpha<.1395f)continue;
                            bool lampBlocked=false;
                            foreach(var light in localLights)
                                if(new Vector2(light.x-p.x,light.z-p.z).sqrMagnitude<.48f*.48f&&
                                    p.y>light.y-.35f&&p.y<light.y+1.55f){lampBlocked=true;break;}
                            if(lampBlocked)continue;
                            var lateral=Vector3.ProjectOnPlane(room.center-p,Vector3.up);
                            if(lateral.sqrMagnitude<1.3f)continue;
                            bool close=false;foreach(var old in anchors)if((old-p).sqrMagnitude<.48f*.48f){close=true;break;}
                            if(close)continue;
                            anchors.Add(p);
                            var inward=lateral.normalized;var sideways=Vector3.Cross(Vector3.up,inward);
                            if(anchors.Count%2==1)
                            {
                                bool deep=index==1||index==2||index==3||index==5;
                                int variant=(index+anchors.Count)%3;float nominal=variant==0?.68f:variant==1?1.02f:1.38f;
                                float scale=Mathf.Min(deep?.95f:.77f,Mathf.Max(.22f,(p.y-.48f)/nominal));
                                if(KitPlant(F1PassageFoliage.Kind.IvyHanging,variant,p+Vector3.up*.008f,
                                    Quaternion.LookRotation(inward,Vector3.up),scale))vines++;
                            }
                        }                        // Real masonry faces, not a random plane or a decoration
                        // detached from the wall. Each candidate is taken from
                        // the original visible stone mesh; broad overgrowth
                        // additionally requires the top and middle of the
                        // climber to have nearby stone behind the leaves.
                        var faces=new System.Collections.Generic.List<(Vector3 p,Vector3 n)>();
                        for(int j=0;j<tri.Length/3;j++)
                        {
                            int k=((j*7919+index*23)%(tri.Length/3))*3;
                            var a=mat.MultiplyPoint3x4(v[tri[k]]);
                            var b=mat.MultiplyPoint3x4(v[tri[k+1]]);
                            var c=mat.MultiplyPoint3x4(v[tri[k+2]]);
                            var nrm=Vector3.Cross(b-a,c-a);
                            if(nrm.magnitude<.075f)continue;
                            nrm.Normalize();
                            if(Mathf.Abs(nrm.y)>.37f)continue;
                            var p=(a+b+c)/3f;
                            if(!InRoom(p,.72f)||p.y<.08f||p.y>3.1f||NearMouth(p,.72f))continue;
                            Vector3 inside=Vector3.ProjectOnPlane(room.center-p,Vector3.up).normalized;
                            if(Vector3.Dot(nrm,inside)<.63f)continue;
                            // Wall stone roles only; no lamp, bark, metal or
                            // decorative glyph faces.
                            float alpha=vertexInk.Length>tri[k]?vertexInk[tri[k]].a:0f;
                            if(alpha>.1355f&&alpha<.1395f||alpha>.30f)continue;
                            bool block=false;
                            foreach(var lp in localLights)if((lp-p).sqrMagnitude<.92f*.92f){block=true;break;}
                            foreach(var well in HealPickup.All)
                            {
                                if(well==null||!well.transform.IsChildOf(_world))continue;
                                Vector3 q=_world.InverseTransformPoint(well.transform.position);q.y=p.y;
                                if((q-p).sqrMagnitude<1.6f*1.6f){block=true;break;}
                            }
                            if(block)continue;
                            faces.Add((p,nrm));
                            if(faces.Count>2400)break;
                        }
                        bool FaceContact(Vector3 p,Vector3 nrm,float allowance)
                        {
                            foreach(var face in faces)
                            {
                                Vector3 diff=face.p-p;
                                if(Mathf.Abs(Vector3.Dot(diff,nrm))>.24f||Vector3.Dot(face.n,nrm)<.65f)continue;
                                if(diff.sqrMagnitude<allowance*allowance)return true;
                            }
                            return false;
                        }
                        var covered=new System.Collections.Generic.List<Vector3>();
                        // 8 room-specific compositions; selected damp wall
                        // panels carry thick climbers, others have moss, roots,
                        // ferns and isolated low shoots with visible clean stone.
                        int[] goals={6,10,12,12,7,10,7,5};
                        int[] primary={3,1,1,0,2,3,3,2};
                        bool dense=index==1||index==2||index==3||index==5;
                        int limit=goals[index];
                        int made=0;
                        for(int pass=0;pass<2&&made<limit;pass++)
                        for(int j=0;j<faces.Count&&made<limit;j++)
                        {
                            var f=faces[j];
                            Vector3 p=f.p,nrm=Vector3.ProjectOnPlane(f.n,Vector3.up).normalized;
                            if(nrm.sqrMagnitude<.1f)continue;
                            int side=Mathf.Abs(nrm.x)>Mathf.Abs(nrm.z)?(nrm.x<0?1:3):(nrm.z<0?0:2);
                            if(pass==0&&side!=primary[index])continue;
                            if(p.y>.62f&&!dense&&made%2==0)continue;
                            bool close=false;
                            foreach(var old in covered)
                                if((old-p).sqrMagnitude<(dense?.47f:.66f)*(dense?.47f:.66f)){close=true;break;}
                            if(close)continue;
                            float s=dense?R(1.38f,1.9f):R(.92f,1.42f);
                            int variant=(index+made)%3;
                            float climb=(variant==0?.28f:variant==1?.36f:.46f)*s;
                            if(!FaceContact(p+Vector3.up*(climb*.40f),nrm,.54f)||
                               !FaceContact(p+Vector3.up*(climb*.82f),nrm,.64f))continue;
                            if(NearMouth(p+Vector3.up*climb,.70f))continue;
                            if(KitPlant(F1PassageFoliage.Kind.IvySmall,variant,p-nrm*.017f,
                                Quaternion.LookRotation(nrm,Vector3.up),s))
                            {
                                covered.Add(p);made++;vines++;
                                // Some damp patches get moss at their exact
                                // existing rock surface instead of flat plates.
                                if(made%3==0)KitPlant(F1PassageFoliage.Kind.Moss,(index+made)%3,
                                    p-nrm*.009f,Quaternion.LookRotation(Vector3.up,nrm),.85f);
                            }
                        }
                        Debug.Log($"[F1 overgrown masonry] room={index:00} attachedClimbers={made} candidates={faces.Count} style={index} target={limit}");
                        // High growth hangs from actually sampled stone tops.
                        // No horizontal suspended branch crossing an open arch.
                        if(index==3||index==5)
                        {
                            int hanging=0;
                            foreach(var x in anchors)
                            {
                                if(hanging>=3)break;
                                if(x.y<2.65f||NearMouth(x,.90f))continue;
                                var inward=Vector3.ProjectOnPlane(room.center-x,Vector3.up).normalized;
                                if(inward.sqrMagnitude<.1f||!FaceContact(x-Vector3.up*.45f,inward,.70f))continue;
                                if(KitPlant(F1PassageFoliage.Kind.IvyHanging,(index+hanging)%3,
                                    x-inward*.025f,Quaternion.LookRotation(inward,Vector3.up),.68f))hanging++;
                            }
                        }

                        // A single triangle centroid is insufficient for a lantern foot. Require
                        // actual visible stone under the centre and all four contact corners.
                        // This runs only during isolated room-prefab authoring, not per frame.
                        bool TryLanternSeat(Vector3 p,out Vector3 seat)
                        {
                            seat=p;
                            const float corner=.09f, tolerance=.065f;
                            Vector2[] contact={new(0,0),new(-corner,-corner),new(-corner,corner),
                                new(corner,-corner),new(corner,corner)};
                            float[] surface=new float[contact.Length];
                            for(int i=0;i<surface.Length;i++)surface[i]=float.NegativeInfinity;
                            for(int j=0;j+2<tri.Length;j+=3)
                            {
                                float inkRole=vertexInk.Length>tri[j]?vertexInk[tri[j]].a:0f;
                                if((inkRole>.1355f&&inkRole<.1395f)||inkRole>.30f)continue;
                                var a=mat.MultiplyPoint3x4(v[tri[j]]);
                                var b=mat.MultiplyPoint3x4(v[tri[j+1]]);
                                var c=mat.MultiplyPoint3x4(v[tri[j+2]]);
                                if(Mathf.Max(a.y,Mathf.Max(b.y,c.y))<p.y-tolerance ||
                                    Mathf.Min(a.y,Mathf.Min(b.y,c.y))>p.y+tolerance ||
                                    Mathf.Max(a.x,Mathf.Max(b.x,c.x))<p.x-corner ||
                                    Mathf.Min(a.x,Mathf.Min(b.x,c.x))>p.x+corner ||
                                    Mathf.Max(a.z,Mathf.Max(b.z,c.z))<p.z-corner ||
                                    Mathf.Min(a.z,Mathf.Min(b.z,c.z))>p.z+corner)continue;
                                var n=Vector3.Cross(b-a,c-a);
                                if(n.sqrMagnitude<1e-10f||n.normalized.y<.55f)continue;
                                float denominator=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                                if(Mathf.Abs(denominator)<1e-8f)continue;
                                for(int i=0;i<contact.Length;i++)
                                {
                                    float x=p.x+contact[i].x,z=p.z+contact[i].y;
                                    float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/denominator;
                                    float w=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/denominator;
                                    float k=1f-u-w;
                                    if(u<-.00001f||w<-.00001f||k<-.00001f)continue;
                                    float y=u*a.y+w*b.y+k*c.y;
                                    if(Mathf.Abs(y-p.y)<=tolerance)surface[i]=Mathf.Max(surface[i],y);
                                }
                            }
                            float low=float.PositiveInfinity,high=float.NegativeInfinity;
                            foreach(float y in surface)
                            {
                                if(float.IsNegativeInfinity(y))return false;
                                low=Mathf.Min(low,y);high=Mathf.Max(high,y);
                            }
                            if(high-low>.04f)return false;
                            // Base bottom = baseAt.y + .035 - .075/2, embedded by 7.5 mm
                            // in the lowest contacted surface instead of floating above it.
                            seat.y=low-.005f;
                            return true;
                        }

                        // Amber cages only on broad, actually supported visible ledges.
                        int goal=index==0?4:index==7?3:index==6?3:2;
                        foreach(var p in anchors)
                        {
                            if(lamps>=goal)break;
                            if(p.y>.1f+1.25f||p.y<.88f)continue;
                            if(!TryLanternSeat(p,out var baseAt))continue;
                            var brass=new Color(.26f,.16f,.055f);
                            BevelBox(baseAt+Vector3.up*.035f,new Vector3(.23f,.075f,.23f),.015f,0,brass,role);
                            BevelBox(baseAt+Vector3.up*.30f,new Vector3(.21f,.065f,.21f),.016f,0,brass,role);
                            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                                RootSection(baseAt+new Vector3(x*.088f,.07f,z*.088f),baseAt+new Vector3(x*.073f,.27f,z*.073f),.013f,.011f,brass);
                            var hot=new Color(.96f,.47f,.10f);
                            CaveWater(baseAt+new Vector3(-.065f,.08f,0),baseAt+new Vector3(.065f,.08f,0),baseAt+new Vector3(.05f,.26f,0),baseAt+new Vector3(-.05f,.26f,0),hot,AtlasEmber);
                            CaveWater(baseAt+new Vector3(0,.08f,-.065f),baseAt+new Vector3(0,.08f,.065f),baseAt+new Vector3(0,.26f,.05f),baseAt+new Vector3(0,.26f,-.05f),hot,AtlasEmber);
                            lamps++;added++;
                        }
                    }
                    Debug.Log($"[F1 atlas focal] room={index:00} rockButtresses={cliff} heroFungiRemoved=1 hangingIvy={vines} lanterns={lamps}");
                }

                void ClayCup(Vector3 at)
                {
                    const int sides=14;float outer=.050f,inner=.038f,height=.108f;
                    var terracotta=new Color(.63f,.31f,.14f);var glaze=new Color(.76f,.45f,.23f);
                    Vector3 Ring(int j,float y,float r)
                    {
                        float a=j*Mathf.PI*2/sides;return at+new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
                    }
                    for(int j=0;j<sides;j++)
                    {
                        CaveWater(Ring(j,0,outer*.73f),Ring(j,.023f,outer),Ring(j+1,.023f,outer),Ring(j+1,0,outer*.73f),terracotta*.85f,RuinGarden);
                        CaveWater(Ring(j,.023f,outer),Ring(j,height,outer*.94f),Ring(j+1,height,outer*.94f),Ring(j+1,.023f,outer),terracotta,RuinGarden);
                        CaveWater(Ring(j,height,outer*.94f),Ring(j,height,inner),Ring(j+1,height,inner),Ring(j+1,height,outer*.94f),glaze,RuinGarden);
                        CaveWater(Ring(j,height,inner),Ring(j,.012f,inner*.78f),Ring(j+1,.012f,inner*.78f),Ring(j+1,height,inner),
                            terracotta*.43f,RuinGarden);
                    }
                    for(int j=0;j<8;j++)
                    {
                        float a=-Mathf.PI*.5f+j*Mathf.PI/8f;
                        float b=-Mathf.PI*.5f+(j+1)*Mathf.PI/8f;
                        Vector3 H(float angle)=>at+new Vector3(.045f+.046f*Mathf.Cos(angle),.059f+.036f*Mathf.Sin(angle),0);
                        RootSection(H(a),H(b),.009f,.009f,terracotta);
                    }
                    added++;
                }
                void CoiledRope(Vector3 at)
                {
                    var tint=new Color(.36f,.25f,.12f);
                    Vector3 P(float t)
                    {
                        float r=Mathf.Lerp(.081f,.024f,t);
                        float a=t*Mathf.PI*5.2f;
                        return at+new Vector3(Mathf.Cos(a)*r,.014f+t*.012f,Mathf.Sin(a)*r*.81f);
                    }
                    for(int j=0;j<26;j++)RootSection(P(j/26f),P((j+1f)/26f),.010f,.010f,tint*(.85f+.14f*Mathf.Sin(j*2.3f)));
                    added++;
                }
                void FireLog(Vector3 at,float yaw,float length)
                {
                    if(NearMouth(at,.25f)||!Ground(at,false,out var baseAt))return;
                    var dir=Quaternion.Euler(0,yaw,0)*Vector3.forward;
                    var a=baseAt-dir*length*.5f;var b=baseAt+dir*length*.5f;
                    if(!Ground(a,false,out var p)||!Ground(b,false,out var q))return;
                    p+=Vector3.up*.033f;q+=Vector3.up*.033f;
                    RootSection(p,q,.038f,.032f,bark*.78f);
                    var side=Vector3.Cross(Vector3.up,dir);
                    var shade=new Color(.67f,.42f,.19f,RuinGarden);
                    for(int j=0;j<8;j++)
                    {
                        float x=j*Mathf.PI*.25f,y=(j+1)*Mathf.PI*.25f;
                        Vector3 R(float a)=>side*Mathf.Cos(a)+Vector3.up*Mathf.Sin(a);
                        CaveTriangle(p,p+R(x)*.038f,p+R(y)*.038f,Vector3.zero,Vector3.zero,Vector3.zero,shade,shade,shade);
                        CaveTriangle(q,q+R(y)*.032f,q+R(x)*.032f,Vector3.zero,Vector3.zero,Vector3.zero,shade,shade,shade);
                    }
                    added++;
                }
                void OldCandle(Vector3 at,float h,bool lit)
                {
                    var wax=new Color(.80f,.69f,.48f);
                    RootSection(at,at+Vector3.up*h,.023f,.019f,wax);
                    RootSection(at+Vector3.up*h,at+Vector3.up*(h+.024f),.004f,.003f,new Color(.16f,.10f,.047f));
                    if(lit)
                    {
                        var p=at+Vector3.up*(h+.023f);var ember=new Color(.96f,.55f,.15f);
                        CaveWater(p-Vector3.right*.015f,p+Vector3.right*.015f,p+Vector3.up*.053f,p+Vector3.up*.025f,ember,AtlasEmber);
                        CaveWater(p-Vector3.forward*.015f,p+Vector3.forward*.015f,p+Vector3.up*.053f,p+Vector3.up*.025f,ember,AtlasEmber);
                    }
                    added++;
                }



                // HealPickup owns its lifetime (the well is destroyed after the last heal).
                // Never place its visual in the static room batch, which would leave a false well.
                void DressHealingWell(Bounds room)
                {
                    foreach(var well in HealPickup.All)
                    {
                        if(well==null || !well.UsesAuthoredVisual || well.Kind!=HealKind.Well ||
                           !well.transform.IsChildOf(_world))continue;
                        var center=_world.InverseTransformPoint(well.transform.position);
                        if(!room.Contains(new Vector3(center.x,room.center.y,center.z)))continue;
                        var stones=new System.Collections.Generic.List<MeshRenderer>(12);
                        var frame=new System.Collections.Generic.List<MeshRenderer>(3);
                        foreach(var r in well.GetComponentsInChildren<MeshRenderer>(false))
                        {
                            if(r.name=="WellStone")stones.Add(r);
                            else if(r.name=="Post" || r.name=="Roof")frame.Add(r);
                        }
                        if(stones.Count!=12 || frame.Count!=3)continue;
                        var anchor=stones[0];
                        if(anchor==null || !anchor.TryGetComponent<MeshFilter>(out var filter) ||
                           anchor.GetComponent<MeshCollider>()!=null || anchor.GetComponent<BoxCollider>()==null)continue;
                        var sourceAnchor=filter.sharedMesh;
                        string preparedKey=PreparedF1Well.Signature(_world,well.transform,stones,frame);
                        Mesh mesh=PreparedF1Well.TryGet(preparedKey,sourceAnchor);
                        bool mountedPrepared=mesh!=null;
                        if(!mountedPrepared)
                        {
                        var old=_activeChunks;
                        var localChunks=new System.Collections.Generic.Dictionary<Vector2Int,Chunk>();
                        _activeChunks=localChunks;
                        try
                        {
                            const int sectors=14;
                            var gray=new Color(.76f,.72f,.66f);
                            Vector3 P(float angle,float radius,float height)=>center+
                                new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius);
                            void RingCourse(float low,float high,float inner,float outer,float shift,int row)
                            {
                                for(int j=0;j<sectors;j++)
                                {
                                    float a=(j+shift)*Mathf.PI*2/sectors, b=(j+1+shift)*Mathf.PI*2/sectors;
                                    float ir=inner+.005f*Mathf.Sin(j*2.7f+row);
                                    float outerRadius=outer+.012f*Mathf.Sin(j*3.2f+row);
                                    var c=gray*(.86f+.12f*Mathf.Sin(j*2.31f+row*1.7f));
                                    // Narrow recessed joints over a solid inner band, staggered masonry courses.
                                    float x=a+.013f,y=b-.013f;
                                    CaveWater(P(x,outerRadius,low),P(x,outerRadius,high),P(y,outerRadius,high),P(y,outerRadius,low),c,.1305f);
                                    CaveWater(P(y,ir,low),P(y,ir,high),P(x,ir,high),P(x,ir,low),c*.76f,.1305f);
                                    CaveWater(P(x,ir,high),P(y,ir,high),P(y,outerRadius,high),P(x,outerRadius,high),c*1.08f,.1305f);
                                    CaveWater(P(x,ir,low),P(x,ir,high),P(x,outerRadius,high),P(x,outerRadius,low),c*.71f,.1305f);
                                    CaveWater(P(y,outerRadius,low),P(y,outerRadius,high),P(y,ir,high),P(y,ir,low),c*.73f,.1305f);
                                    CaveWater(P(a,outer-.023f,low-.005f),P(a,outer-.023f,high+.005f),
                                        P(b,outer-.023f,high+.005f),P(b,outer-.023f,low-.005f),gray*.56f,.1305f);
                                }
                            }
                            RingCourse(0f,.20f,.324f,.519f,0f,0);
                            RingCourse(.205f,.403f,.324f,.519f,.5f,1);
                            RingCourse(.408f,.592f,.324f,.519f,.13f,2);
                            RingCourse(.596f,.683f,.318f,.536f,.62f,3);
                            var wood=new Color(.26f,.15f,.065f);
                            for(int s=-1;s<=1;s+=2)
                            {
                                BevelBox(center+new Vector3(s*.443f,1.04f,0),new Vector3(.092f,.84f,.095f),.018f,0,wood,RuinGarden);
                                BevelBox(center+new Vector3(s*.443f,.674f,0),new Vector3(.13f,.13f,.14f),.018f,0,wood*.75f,RuinGarden);
                                RootSection(center+new Vector3(s*.443f,1.28f,0),center+new Vector3(s*.31f,1.46f,0),
                                    .031f,.031f,wood*.86f);
                            }
                            BevelBox(center+new Vector3(0,1.50f,0),new Vector3(1.09f,.090f,.12f),.016f,0,wood*1.12f,RuinGarden);
                            RootSection(center+new Vector3(-.14f,1.45f,0),center+new Vector3(.14f,1.45f,0),
                                .061f,.061f,wood*.74f);
                            var rope=new Color(.43f,.31f,.14f);
                            for(int j=0;j<18;j++)
                            {
                                Vector3 Q(int k){float a=k*Mathf.PI/4f;return center+new Vector3(-.12f+k*.013f,
                                    1.45f+.065f*Mathf.Cos(a),.065f*Mathf.Sin(a));}
                                RootSection(Q(j),Q(j+1),.012f,.012f,rope);
                            }
                            RootSection(center+new Vector3(.115f,1.42f,0),center+new Vector3(.115f,.245f,0),.012f,.012f,rope);
                        }
                        finally {_activeChunks=old;}
                        var merged=new Chunk();
                        var matrix=anchor.transform.worldToLocalMatrix*_world.localToWorldMatrix;
                        var normalMatrix=matrix.inverse.transpose;
                        foreach(var patch in localChunks.Values)
                        {
                            foreach(var p in patch.V)merged.V.Add(matrix.MultiplyPoint3x4(p));
                            foreach(var n in patch.N)merged.N.Add(normalMatrix.MultiplyVector(n).normalized);
                            merged.C.AddRange(patch.C);
                        }
                        if(merged.V.Count==0)continue;
                        mesh=CreateVisualMesh(merged,"F1 existing heal well remastered");
#if UNITY_EDITOR
                        if(PreparedF1Well.CaptureRequested)PreparedF1Well.Bake(preparedKey,sourceAnchor,mesh);
#endif
                        }
                        filter.sharedMesh=mesh;
                        anchor.sharedMaterial=_mountedSurface!=null?_mountedSurface.Atmosphere:_material;
                        if(_mountedSurface!=null)_mountedSurface.ApplyShaderState(anchor);
                        else {BindAtlas(anchor);BindReferenceGrotto(anchor);}
                        var mpb=new MaterialPropertyBlock();anchor.GetPropertyBlock(mpb);
                        var roomWorld=_world.TransformPoint(room.center);
                        mpb.SetFloat("_F1InteriorRemaster",1f);
                        mpb.SetFloat("_F1InteriorMood",3f);
                        mpb.SetVector("_F1RemasterBounds",new Vector4(roomWorld.x,roomWorld.z,room.extents.x,room.extents.z));
                        anchor.SetPropertyBlock(mpb);
                        // Only the visually replaced pieces; not the source hitboxes, water, HP
                        // label, FaceViewer, GlowRing or HealPickup. No new GameObjects or collider edits.
                        view.Hidden.Remove(anchor);anchor.enabled=true;
                        foreach(var r in stones)if(r!=anchor){view.Hidden.Remove(r);r.enabled=false;}
                        foreach(var r in frame){view.Hidden.Remove(r);r.enabled=false;}
                        if(!mountedPrepared)view.Meshes.Add(mesh);
                        int wellTriangles=(int)mesh.GetIndexCount(0)/3;
                        view.Triangles+=wellTriangles;added++;
                        if(mountedPrepared)Debug.Log($"[Prepared F1 well] MOUNT_PASS triangles={wellTriangles}; original HealPickup lifetime and hitboxes");
                        Debug.Log($"[F1 existing well art] twelve original stone colliders retained; render-only combined mesh {wellTriangles} triangles; original HealPickup lifetime.");
                    }
                }


                void MineralDrips(Bounds room)
                {
                    // The old roof is invisible in OpenFirstFloor. Only descend from an
                    // actual visible architectural underside in room 05, never from empty sky.
                    Transform architecture=null;
                    foreach(var t in _host.GetComponentsInChildren<Transform>(false))
                        if(t.name=="F1 necropolis architecture - room 05"){architecture=t;break;}
                    if(architecture==null || !architecture.TryGetComponent<MeshFilter>(out var mf) ||
                        mf.sharedMesh==null || !mf.sharedMesh.isReadable ||
                        !architecture.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled)return;
                    var mesh=mf.sharedMesh;var verts=mesh.vertices;var inds=mesh.triangles;
                    var matrix=_world.worldToLocalMatrix*architecture.localToWorldMatrix;
                    for(int i=0;i<verts.Length;i++)verts[i]=matrix.MultiplyPoint3x4(verts[i]);
                    var bases=new System.Collections.Generic.List<Vector3>(8);
                    for(int i=0;i+2<inds.Length && bases.Count<7;i+=3)
                    {
                        var a=verts[inds[i]];var b=verts[inds[i+1]];var c=verts[inds[i+2]];
                        var n=Vector3.Cross(b-a,c-a);
                        if(n.sqrMagnitude<.008f*.008f || n.normalized.y>-.36f)continue;
                        var p=(a+b+c)/3f;
                        if(p.y<2.77f || p.y>3.74f || NearMouth(p,.30f))continue;
                        float dx=Mathf.Abs(p.x-room.center.x),dz=Mathf.Abs(p.z-room.center.z);
                        if(dx>room.extents.x+.45f || dz>room.extents.z+.45f ||
                           (dx<room.extents.x-.85f && dz<room.extents.z-.85f))continue;
                        bool close=false;foreach(var o in bases)if((o-p).sqrMagnitude<.65f*.65f){close=true;break;}
                        if(close)continue;
                        // Triangle centroid and complete root are held inside this visible surface.
                        float safe=Mathf.Min(Vector3.Cross(b-a,p-a).magnitude/Mathf.Max(.001f,(b-a).magnitude),
                            Mathf.Min(Vector3.Cross(c-b,p-b).magnitude/Mathf.Max(.001f,(c-b).magnitude),
                            Vector3.Cross(a-c,p-c).magnitude/Mathf.Max(.001f,(a-c).magnitude)));
                        if(safe<.042f)continue;
                        float radius=Mathf.Min(.145f,safe*.87f);
                        int seed=bases.Count*13+3;
                        float length=Mathf.Min(.48f+.12f*Mathf.Sin(seed),p.y-2.32f);
                        var root=p+Vector3.up*.034f;
                        var tip=p-Vector3.up*length+new Vector3(.045f*Mathf.Sin(seed),0,.032f*Mathf.Cos(seed));
                        const int sides=7;const float stoneRole=.1305f;
                        Color stone=new Color(.69f,.70f,.68f);
                        Vector3 Ring(int j,int r)
                        {
                            float t=r/3f;
                            float angle=j*Mathf.PI*2/sides+seed*.41f;
                            float w=radius*Mathf.Pow(1f-t,.66f)*(.83f+.17f*Mathf.Sin(j*2.35f+seed+r));
                            return Vector3.Lerp(root,tip,t)+new Vector3(Mathf.Cos(angle)*w,0,Mathf.Sin(angle)*w);
                        }
                        for(int row=0;row<3;row++)for(int j=0;j<sides;j++)
                        {
                            var shade=stone*(.89f+.11f*Mathf.Sin(j*2.5f+seed));
                            if(row==2)
                            {
                                shade.a=stoneRole;
                                CaveTriangle(Ring(j,row),Ring(j+1,row),tip,Vector3.zero,Vector3.zero,Vector3.zero,shade,shade,shade);
                            }
                            else CaveWater(Ring(j,row),Ring(j+1,row),Ring(j+1,row+1),Ring(j,row+1),shade,stoneRole);
                        }
                        bases.Add(p);added++;
                    }
                    Debug.Log($"[F1 stone drips] room=05 anchored={bases.Count} minimum lower tip 2.32m; actual visible arch undersides only.");
                }

                void ArchLantern(Transform arch,Vector3 toward,int seed)
                {
                    // A tiny flame silhouette and metal cage bonded to an EXISTING jamb.
                    // Never attach to a generic invisible cave wall; no realtime Light added.
                    var local=_world.InverseTransformPoint(arch.position);
                    var f=_world.InverseTransformDirection(arch.forward);
                    float face=Vector3.Dot(f,toward-local)>=0f?1f:-1f;
                    float side=seed%2==0?1f:-1f;
                    Vector3 P(float x,float y,float z)=>_world.InverseTransformPoint(
                        arch.TransformPoint(new Vector3(side*1.65f+x,1.31f+y,face*z)));
                    var bronze=new Color(.27f,.18f,.077f);
                    RootSection(P(0,.15f,.25f),P(0,.15f,.39f),.022f,.018f,bronze);
                    for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)
                    {
                        var low=P(sx*.085f,-.12f,.405f+sz*.067f);
                        var high=P(sx*.068f,.12f,.405f+sz*.055f);
                        RootSection(low,high,.012f,.012f,bronze);
                    }
                    var baseColor=bronze*.93f;
                    CaveWater(P(-.10f,-.125f,.33f),P(-.10f,-.125f,.48f),P(.10f,-.125f,.48f),P(.10f,-.125f,.33f),baseColor,RuinGarden);
                    CaveWater(P(-.085f,.13f,.34f),P(-.085f,.13f,.47f),P(.085f,.13f,.47f),P(.085f,.13f,.34f),baseColor,RuinGarden);
                    var ember=new Color(.95f,.48f,.10f);
                    CaveWater(P(-.042f,-.085f,.405f),P(.042f,-.085f,.405f),P(.021f,.056f,.405f),P(-.020f,.056f,.405f),ember,AtlasEmber);
                    CaveWater(P(.00f,-.085f,.36f),P(.00f,-.085f,.45f),P(.00f,.056f,.43f),P(.00f,.056f,.38f),ember,AtlasEmber);
                    added++;
                }

                void Group(string label,Bounds bounds,System.Action art,int mood=-1)
                {
                    // A tiny independent culling group per room/passage. It uses the mounted
                    // atlas and property block, not a new material or global environment change.
                    int old=_host.childCount;
                    CaveContinuityGroup(view,label,art);
                    if(_host.childCount<=old)return;
                    var render=_host.GetChild(_host.childCount-1).GetComponent<MeshRenderer>();
                    if(render==null)return;
                    var center=_world.TransformPoint(bounds.center);
                    var props=new MaterialPropertyBlock();
                    render.GetPropertyBlock(props);
                    props.SetFloat("_F1InteriorRemaster",1f);
                    props.SetFloat("_F1InteriorMood",mood);
                    props.SetVector("_F1RemasterBounds",new Vector4(center.x,center.z,bounds.extents.x,bounds.extents.z));
                    render.SetPropertyBlock(props);

                    // Preserve every triangle and its pigment/normal while tightening
                    // frustum culling. Four room quadrants share the exact same
                    // material and shader state; no LOD or art is sacrificed.
                    if(mood<0||!render.TryGetComponent<MeshFilter>(out var filter)||filter.sharedMesh==null)return;
                    var source=filter.sharedMesh;var vertices=source.vertices;var normals=source.normals;var colors=source.colors;
                    var indices=source.GetTriangles(0);
                    if(indices.Length<45000||normals.Length!=vertices.Length||colors.Length!=vertices.Length)return;
                    var cells=new Chunk[]{new Chunk(),new Chunk(),new Chunk(),new Chunk()};
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var mid=(vertices[indices[i]]+vertices[indices[i+1]]+vertices[indices[i+2]])/3f;
                        int quadrant=(mid.x>=bounds.center.x?1:0)+(mid.z>=bounds.center.z?2:0);
                        var cell=cells[quadrant];
                        for(int j=0;j<3;j++){int k=indices[i+j];cell.V.Add(vertices[k]);cell.N.Add(normals[k]);cell.C.Add(colors[k]);}
                    }
                    int total=0,made=0;
                    foreach(var cell in cells)
                    {
                        if(cell.V.Count==0)continue;
                        var m=CreateVisualMesh(cell,label+" / quadrant "+made);
                        MeshRenderer r;
                        if(made==0){filter.sharedMesh=m;r=render;}
                        else
                        {
                            var node=new GameObject(label+" / quadrant "+made);
                            node.transform.SetParent(_host,false);
                            node.AddComponent<MeshFilter>().sharedMesh=m;r=node.AddComponent<MeshRenderer>();
                            r.sharedMaterial=render.sharedMaterial;r.shadowCastingMode=render.shadowCastingMode;r.receiveShadows=render.receiveShadows;
                        }
                        r.SetPropertyBlock(props);view.Meshes.Add(m);
                        total+=cell.V.Count/3;made++;
                    }
                    ReleaseF1SupersededRuntimeMesh(view,source);
                    Debug.Log($"[F1 decor culling] {label}: {made} spatial quadrants, {total} original triangles preserved.");

                }


                // The authored surface masks old source props that its atlas did not bake. Reuse
                // those *exact* source meshes and transforms in this room's existing batch.
                // A future atlas that actually contains the prop is detected and not drawn twice.
                var maskedSources = new System.Collections.Generic.HashSet<Renderer>(view.Hidden);
                var sourceBlock = new MaterialPropertyBlock();
                void RestoreSourceRoomDecor(int roomIndex,Bounds room)
                {
                    if(_mountedSurface==null)return; // Fallback procedural renderer already has its own art.
                    var roomSurface=_mountedSurface.transform.Find($"Room_{roomIndex:00}/Rock and masonry");
                    var seen=new System.Collections.Generic.HashSet<Vector3Int>();
                    Vector3[] supportVertices=null;int[] supportIndices=null;
                    Vector3Int Key(Vector3 p)=>new Vector3Int(Mathf.RoundToInt(p.x*500),Mathf.RoundToInt(p.y*500),Mathf.RoundToInt(p.z*500));
                    if(roomSurface!=null && roomSurface.TryGetComponent<MeshFilter>(out var existing) &&
                       existing.sharedMesh!=null && existing.sharedMesh.isReadable)
                    {
                        var matrix=_world.worldToLocalMatrix*existing.transform.localToWorldMatrix;
                        supportVertices=existing.sharedMesh.vertices;supportIndices=existing.sharedMesh.triangles;
                        for(int j=0;j<supportVertices.Length;j++)
                        {
                            supportVertices[j]=matrix.MultiplyPoint3x4(supportVertices[j]);seen.Add(Key(supportVertices[j]));
                        }
                    }

                    // Old roots were physically attached to a ceiling that the open-cave
                    // presentation masks. Do not recover dangling fragments without an actual
                    // visible upper anchor. Compare to the real rendered (not collision) triangles.
                    bool HasVisibleRootAnchor(Vector3[] rootVertices,float top)
                    {
                        if(supportVertices==null || supportIndices==null)return false;
                        Vector3 anchor=Vector3.zero;int nearTop=0;
                        foreach(var p in rootVertices)
                            if(p.y>=top-.045f){anchor+=p;nearTop++;}
                        if(nearTop==0)return false;
                        anchor/=nearTop;
                        const float radius=.105f;
                        float maxDistance=radius*radius;

                        float EdgeDistance(Vector3 p,Vector3 a,Vector3 b)
                        {
                            var d=b-a;float den=d.sqrMagnitude;
                            if(den<.0000001f)return (p-a).sqrMagnitude;
                            return (p-a-d*Mathf.Clamp01(Vector3.Dot(p-a,d)/den)).sqrMagnitude;
                        }
                        float TriangleDistance(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
                        {
                            var ab=b-a;var ac=c-a;var n=Vector3.Cross(ab,ac);
                            float nn=n.sqrMagnitude;
                            if(nn<.00000001f)
                                return Mathf.Min(EdgeDistance(p,a,b),Mathf.Min(EdgeDistance(p,b,c),EdgeDistance(p,c,a)));
                            float signed=Vector3.Dot(p-a,n)/nn;
                            var q=p-n*signed;
                            if(Vector3.Dot(Vector3.Cross(b-a,q-a),n)>=0 &&
                               Vector3.Dot(Vector3.Cross(c-b,q-b),n)>=0 &&
                               Vector3.Dot(Vector3.Cross(a-c,q-c),n)>=0)return signed*signed*nn;
                            return Mathf.Min(EdgeDistance(p,a,b),Mathf.Min(EdgeDistance(p,b,c),EdgeDistance(p,c,a)));
                        }
                        for(int j=0;j+2<supportIndices.Length;j+=3)
                        {
                            var a=supportVertices[supportIndices[j]];
                            var b=supportVertices[supportIndices[j+1]];
                            var c=supportVertices[supportIndices[j+2]];
                            // Quick bounding-box rejection before exact face distance.
                            if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>anchor.y+radius ||
                               Mathf.Max(a.y,Mathf.Max(b.y,c.y))<anchor.y-radius ||
                               Mathf.Min(a.x,Mathf.Min(b.x,c.x))>anchor.x+radius ||
                               Mathf.Max(a.x,Mathf.Max(b.x,c.x))<anchor.x-radius ||
                               Mathf.Min(a.z,Mathf.Min(b.z,c.z))>anchor.z+radius ||
                               Mathf.Max(a.z,Mathf.Max(b.z,c.z))<anchor.z-radius)continue;
                            if(TriangleDistance(anchor,a,b,c)<=maxDistance)return true;
                        }
                        return false;
                    }


                    float RootCoverTop(Vector3[] rootVertices)
                    {
                        if(roomIndex!=3)return float.NegativeInfinity;
                        float supportTop=float.NegativeInfinity;
                        foreach(var box in _world.GetComponentsInChildren<BoxCollider>(false))
                        {
                            if(box==null || !box.enabled || box.name!="RootCoverCollision")continue;
                            var b=box.bounds;
                            var c=_world.InverseTransformPoint(b.center);
                            if(!room.Contains(new Vector3(c.x,room.center.y,c.z)))continue;
                            var inside=b;inside.Expand(.09f);
                            bool touches=false;
                            foreach(var local in rootVertices)
                            {
                                if(inside.Contains(_world.TransformPoint(local))){touches=true;break;}
                            }
                            if(touches)
                                supportTop=Mathf.Max(supportTop,_world.InverseTransformPoint(new Vector3(b.center.x,b.max.y,b.center.z)).y+.04f);
                        }
                        return supportTop;
                    }

                    int ferns=0,roots=0,beds=0,packs=0,embers=0,skippedDuplicate=0,skippedOut=0,unsupportedRoots=0,coverTrim=0;
                    // HashSet insertion/iteration order is not an authoring contract.
                    // Canonical sibling-index paths preserve stable generation ordering.
                    var orderedMaskedSources = new System.Collections.Generic.List<Renderer>(maskedSources);
                    orderedMaskedSources.Sort((a,b)=>string.CompareOrdinal(F1RoomDecorHierarchyKey(a), F1RoomDecorHierarchyKey(b)));
                    foreach(var raw in orderedMaskedSources)
                    {
                        if(raw is not MeshRenderer render || render==null || render.transform.IsChildOf(_host) ||
                           !render.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh==null ||
                           !filter.sharedMesh.isReadable)continue;
                        string id=render.name;
                        bool isFern=id=="FernFronds",isRoot=id=="AttachedNaturalRoot";
                        bool bed=id=="Bedroll",pack=id=="Pack",ember=id=="SmallCampEmber";
                        bool camp=bed||pack||ember;
                        if(!isFern&&!isRoot&&!camp)continue;
                        if(camp && roomIndex!=6)continue; if(bed||pack)continue; // upgraded within the original camp silhouettes below
                        var block=render.GetComponentInParent<DungeonBlock>();
                        if(block==null || block.Floor!=1 || block.Corridor)continue;
                        var center=_world.InverseTransformPoint(block.transform.position);
                        if((new Vector2(center.x-room.center.x,center.z-room.center.z)).sqrMagnitude>.12f)continue;
                        if(camp)
                        {
                            bool belongs=false;
                            for(var t=render.transform.parent;t!=null && t!=block.transform;t=t.parent)
                                if(t.name=="AdventurerCamp"){belongs=true;break;}
                            if(!belongs)continue;
                        }
                        var mesh=filter.sharedMesh;
                        var xf=_world.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                        var nxf=xf.inverse.transpose;
                        bool flip=xf.determinant<0;
                        var v=mesh.vertices;var normal=mesh.normals;var vertexColors=mesh.colors;
                        if(v.Length<3)continue;
                        bool outside=false;float top=float.NegativeInfinity;
                        int matches=0,samples=0,sampleStep=Mathf.Max(1,v.Length/72);
                        for(int j=0;j<v.Length;j++)
                        {
                            var p=xf.MultiplyPoint3x4(v[j]);v[j]=p;top=Mathf.Max(top,p.y);
                            // Wall-attached existing roots have a small authored masonry allowance,
                            // but never restore geometry over another room or distant scenery.
                            if(Mathf.Abs(p.x-room.center.x)>room.extents.x+.32f ||
                                Mathf.Abs(p.z-room.center.z)>room.extents.z+.32f ||
                                p.y<-.12f || p.y>(isRoot?5.95f:1.55f))outside=true;
                            if(j%sampleStep==0){samples++;if(seen.Contains(Key(p)))matches++;}
                        }
                        if(outside){skippedOut++;continue;}
                        if(samples>0 && matches>=samples*.75f){skippedDuplicate++;continue;}
                        if(isFern)
                        {
                            // Source fan-frond was a paper-like four-triangle silhouette.
                            // Keep its exact location but emit the new folded peristate fern instead.
                            float lo=float.PositiveInfinity;foreach(var point in v)lo=Mathf.Min(lo,point.y);
                            var baseAt=Vector3.zero;int baseCount=0;
                            foreach(var point in v)if(point.y<lo+.03f){baseAt+=point;baseCount++;}
                            if(baseCount>0 && FernDetail(baseAt/baseCount,.53f,roomIndex*31+ferns*17+2))ferns++;
                            continue;
                        }
                        float clipTop=float.PositiveInfinity;
                        if(isRoot && top>1.4f && !HasVisibleRootAnchor(v,top))
                        {
                            // Keep the lower part actually embedded in the existing cover, not
                            // the disconnected upper portion hanging from an invisible ceiling.
                            clipTop=RootCoverTop(v);
                            if(float.IsNegativeInfinity(clipTop)){unsupportedRoots++;continue;}
                        }
                        int emitted=0;
                        for(int j=0;j<normal.Length;j++)normal[j]=nxf.MultiplyVector(normal[j]).normalized;
                        render.GetPropertyBlock(sourceBlock);
                        var materials=render.sharedMaterials;
                        for(int sub=0;sub<mesh.subMeshCount;sub++)
                        {
                            var m=sub<materials.Length?materials[sub]:render.sharedMaterial;
                            Color tint=Color.white;
                            if(sourceBlock.HasColor("_BaseColor"))tint=sourceBlock.GetColor("_BaseColor");
                            else if(sourceBlock.HasColor("_Color"))tint=sourceBlock.GetColor("_Color");
                            else if(m!=null && m.HasProperty("_BaseColor"))tint=m.GetColor("_BaseColor");
                            else if(m!=null && m.HasProperty("_Color"))tint=m.GetColor("_Color");
                            Color glow=Color.black;
                            if(sourceBlock.HasColor("_EmissionColor"))glow=sourceBlock.GetColor("_EmissionColor");
                            else if(m!=null && m.HasProperty("_EmissionColor"))glow=m.GetColor("_EmissionColor");
                            Color ColorAt(int j)
                            {
                                Color c=vertexColors.Length==v.Length?tint*vertexColors[j]:tint;
                                // Keep original pigment dominant; a restrained lift matches the warm
                                // near-interior remaster (no neon foliage, no recolored camp gear).
                                if(isRoot)c=Color.Lerp(c,new Color(.37f,.25f,.13f),.22f);
                                else if(ember)c+=glow*.90f; else if(pack || bed)c*=.72f;
                                c.a=ember?.955f:RuinGarden;return c;
                            }
                            var indices=mesh.GetTriangles(sub);
                            for(int j=0;j+2<indices.Length;j+=3)
                            {
                                int a=indices[j],b=indices[j+1],c=indices[j+2];
                                if(v[a].y>clipTop || v[b].y>clipTop || v[c].y>clipTop)continue;
                                if(flip)(b,c)=(c,b);
                                if(CaveTriangle(v[a],v[b],v[c],normal.Length==v.Length?normal[a]:Vector3.zero,
                                    normal.Length==v.Length?normal[b]:Vector3.zero,normal.Length==v.Length?normal[c]:Vector3.zero,
                                    ColorAt(a),ColorAt(b),ColorAt(c))!=null)emitted++;
                            }
                        }
                        if(emitted==0){if(isRoot)unsupportedRoots++;continue;}
                        if(!float.IsPositiveInfinity(clipTop))coverTrim++;
                        if(isRoot)roots++;else if(bed)beds++;else if(pack)packs++;else if(ember)embers++;
                        added++;
                    }
                    Debug.Log($"[F1 restored source decor] room={roomIndex:00} fern={ferns} root={roots} bedroll={beds} pack={packs} ember={embers} alreadyBaked={skippedDuplicate} outOfRoom={skippedOut} unsupportedRoot={unsupportedRoots} coverTrim={coverTrim}");
                }


                // A room decor prefab is the only normal runtime source. Live generation is
                // allowed solely in the explicitly armed, isolated Editor authoring capture.
                bool captureRooms = F1PreparedRoomDecor.CaptureRequested;
                var preparedKey = F1RoomDecorLayoutKey(layout);
                if (captureRooms) BeginCaptureF1RoomDecor(preparedKey);
#if UNITY_EDITOR
                if(captureRooms)F1PreparedGlades.BeginFernCapture(_world);
#endif
                bool mountedRooms = !captureRooms && TryMountF1RoomDecor(view, preparedKey);
                if (!captureRooms && !mountedRooms)
                    Debug.LogError("[Prepared F1 room decor] Missing or stale assets; no random runtime decor fallback. Preserve gameplay/architecture.");
                for(int i=0;i<Rooms.Length;i++)
                {
                    var room=Rooms[i];int n=i;
                    // These are original renderer-only side effects on the real game objects,
                    // not part of an exported room decor prefab and never duplicated.
                    if(n==3) DressHealingWell(room);
                    if(n==7)
                    {
                                foreach(var r in _world.GetComponentsInChildren<MeshRenderer>(false))
                                {
                                    if(r.name!="Step_1"&&r.name!="Step_2"&&r.name!="Step_3"&&r.name!="FlatUpperPlatform")continue;
                                    if(r.transform.parent==null||r.transform.parent.name!="SavedStairVisuals")continue;
                                    // The portal platform is owned by the existing saved stair visual root, not a DungeonBlock.
                                    var lp=_world.InverseTransformPoint(r.bounds.center);
                                    if(!room.Contains(new Vector3(lp.x,room.center.y,lp.z)))continue;
                                    var mp=new MaterialPropertyBlock();r.GetPropertyBlock(mp);
                                    if(_pilotFloor!=null)mp.SetTexture("_BaseMap",_pilotFloor);
                                    mp.SetColor("_BaseColor",new Color(.72f,.68f,.59f));mp.SetFloat("_Smoothness",.17f);
                                    r.SetPropertyBlock(mp);
                                }
                    }
                    if(!captureRooms) continue;
                    int captureStart = _host.childCount;
                    Vector3 P(float x,float z)=>room.center+new Vector3(room.extents.x*x,0,room.extents.z*z);
                    var label=$"UpperCaves interior details - room {n:00}";
                    int before=added, triangles=view.Triangles;
                    Group(label,room,()=>
                    {
                        RestoreSourceRoomDecor(n,room);
                        RockGardens(room,n);
                        EncounterHabitat(room,n);
                        LivingFloor(room,n);
                        AtlasRoomFocal(room,n);
                        // Hand-selected unequal corner coordinates. All patches remain on the far
                        // edge of a room's orthogonal passage lanes; no decorative objects occupy its centre.
                        void Patch(float x,float z,float scale,int seed,bool fungal=true,bool cyan=false)
                        {
                            var p=P(x,z);
                            Leaves(p,scale,seed);
                            if(fungal && !NewGladeRoom(n))
                            {
                                var off=Quaternion.Euler(0,seed*29,0)*new Vector3(.24f,0,.12f);
                                Colony(p+off,Mathf.Clamp(scale*1.9f,.65f,1.10f),seed,cyan);
                            }
                        }
                        switch(n)
                        {
                            case 0: // starting gallery: discreet old route edge and rubble
                                Patch(-.78f,-.58f,.39f,7); Patch(.73f,.63f,.36f,11);
                                Rubble(P(.76f,-.62f),3,1.10f); Plank(P(-.70f,.66f),-22f,.48f);
                                break;
                            case 1: // wet hall: two damp clusters and roots between stones
                                Patch(-.74f,-.62f,.43f,13); Patch(.80f,.58f,.46f,23);
                                Patch(-.80f,.72f,.30f,37,false);
                                RootPatch(P(-.82f,-.44f),Vector3.forward,9);
                                RootPatch(P(.82f,.40f),Vector3.back,19);
                                break;
                            case 2: // mushroom grove: fauna-scaled, low ordinary fungal colonies
                                Patch(-.75f,-.65f,.53f,25); Patch(.73f,-.61f,.48f,32);
                                Patch(.78f,.68f,.44f,46); Patch(-.76f,.74f,.41f,53,false,false);
                                // Sparse colonies in the grove are replaced by authored mushroom glades.
                                RootPatch(P(.84f,-.45f),Vector3.forward,15);
                                break;
                            case 3: // root gallery/necropolis: old masonry reused against physical cover
                                Patch(-.80f,-.67f,.42f,14); Patch(.77f,.71f,.38f,31);
                                RootPatch(P(-.84f,-.39f),Vector3.back,17);
                                RootPatch(P(.83f,.42f),Vector3.forward,43);
                                break;
                            case 4: // narrow flooded lane: clear banks, low growth in dry extreme corners
                                Patch(-.81f,-.72f,.24f,21); Patch(.82f,.64f,.28f,34);
                                KitGround(F1PassageFoliage.Kind.Fern,1,P(-.83f,.73f),.88f,52,.35f);
                                break;
                            case 5: // stalactite hall: irregular edge growth below existing ceiling formations
                                Patch(-.75f,.63f,.47f,42); Patch(.76f,-.73f,.37f,59,false,false);
                                Patch(.78f,.61f,.32f,23,false);
                                RootPatch(P(-.85f,.42f),Vector3.back,64);
                                RootPatch(P(.83f,-.40f),Vector3.forward,29);
                                Rubble(P(-.80f,-.61f),25); MineralDrips(room);
                                break;
                            case 6: // abandoned travellers' rest: subtle planks and root growth on the edges
                                Patch(-.76f,.70f,.38f,11); Patch(.77f,-.68f,.34f,65,false);
                                Plank(P(-.73f,-.74f),19f,.56f);Plank(P(-.67f,-.69f),52f,.39f);
                                Rubble(P(.76f,.66f),87);
                                CanvasCamp(room);
                                break;
                            case 7: // descent, avoid the actual transition keepout and maintain its clear axis
                                Patch(-.80f,-.64f,.29f,36); Patch(.81f,-.63f,.32f,45,false);
                                Rubble(P(.82f,.65f),29); RootPatch(P(-.84f,-.47f),Vector3.back,41);
                                break;
                        }
                    },n);
                    CaptureF1RoomDecorGroup(n, room, captureStart);
                    Debug.Log($"[F1 interior decor] room={n:00} visual props={added-before} triangles={view.Triangles-triangles}");
                }
                if(captureRooms) FinishCaptureF1RoomDecor();
                if(mountedRooms)
                {
                    var gladeSource=Resources.Load<GameObject>(F1PreparedRoomDecor.ResourcePath(0));
                    var marker=gladeSource!=null?gladeSource.GetComponent<F1PreparedRoomDecor>():null;
                    if(marker==null || !F1PreparedGlades.Mount(_world,layout,Mushroom.RegisterHidePoint,marker.Fingerprint))
                        Debug.LogError("[Prepared F1 glades] missing/stale fixed glade layout");
                }

                // Normal runtime mounts the exact editor-captured detail meshes only.
                if(!captureRooms)
                {
                    if(!TryMountF1StaticPassageDecor(view,preparedKey))
                        Debug.LogError("[Prepared F1 passage decor] Missing/stale; no live scatter fallback.");
                    return;
                }
#if UNITY_EDITOR
                if(layout.Mouths.Count!=14)throw new System.InvalidOperationException("Expected 7 authored passage pairs");
                var stagedPassageMeshes=new Mesh[7];
                var stagedPassageBoxes=new Bounds[7];
                try
                {
                for(int i=0;i+1<layout.Mouths.Count;i+=2)
                {
                    int index=i/2;
                    var a=_world.InverseTransformPoint(layout.Mouths[i].Center);
                    var b=_world.InverseTransformPoint(layout.Mouths[i+1].Center);
                    var direction=(b-a).normalized;var side=Vector3.Cross(Vector3.up,direction);
                    var mid=(a+b)*.5f;float length=Vector3.Distance(a,b);
                    if(length<.7f || direction.sqrMagnitude<.5f)throw new System.InvalidOperationException("Invalid authored passage "+index);
                    var size=new Vector3(3.96f,0,length+.85f);
                    if(Mathf.Abs(direction.x)>.5f)size=new Vector3(length+.85f,0,3.96f);
                    int before=added,triangles=view.Triangles;
                    int passageCaptureStart=_host.childCount;
                    stagedPassageBoxes[index]=new Bounds(mid,size);
                    Group($"UpperCaves interior details - passage {index:00}",stagedPassageBoxes[index],()=>
                    {
                        // Low organic edge mats on
                        // the existing side floor; preserve a 2.0 m unobstructed central visual path.
                        float sign=index%2==0?1f:-1f;
                        var p=mid+direction*(length*.16f)+side*sign*1.21f;
                        GroundProp("plant_bushDetailed",p,new Vector3(.18f,.08f,.13f),index*53,lichen,RuinGarden,true);
                        foreach(var arch in _world.GetComponentsInChildren<Transform>(false))
                        {
                            if(arch.name!="MossyAncientArchFragment" || arch.IsChildOf(_host))continue;
                            var c=_world.InverseTransformPoint(arch.position);
                            if(Mathf.Min(Vector3.Distance(c,a),Vector3.Distance(c,b))>.62f)continue;
                            ArchLantern(arch,mid,index);break;
                        }
                    });
                    stagedPassageMeshes[index]=CaptureF1StaticPassageMesh(index,passageCaptureStart);
                    Debug.Log($"[F1 interior decor] passage={index:00} visual props={added-before} triangles={view.Triangles-triangles}");
                    if(index==6)Debug.Log($"[F1 vegetation optimization] removed redundant opposite leaf triangles={culledLeafBacks}; front silhouettes intact.");
                }
                F1PreparedPassageDecor.Bake(preparedKey,F1PreparedRoomDecor.SourceFingerprint(),_mountedSurface.Atmosphere,stagedPassageMeshes,stagedPassageBoxes);
                }
                finally
                {
                    foreach(var mesh in stagedPassageMeshes)
                        if(mesh!=null&&!UnityEditor.EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
                }
#endif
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
