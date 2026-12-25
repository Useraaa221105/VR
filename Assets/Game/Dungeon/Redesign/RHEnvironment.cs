using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal static RedesignView Install(Transform world,FloorLayout layout,int floor,Vector3 eye)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-podz-redesign-control")>=0) return null;
            var host=new GameObject("Redesign — walkable foreground and cavern skyline");
            host.transform.SetParent(world,false);
            var view=host.AddComponent<RedesignView>();
            Backdrop b=null;
            try {
                b=new Backdrop(world,host.transform,layout,floor,eye);
                if (!b.Ready) { UnityEngine.Object.Destroy(host); return null; }
                b.SetAtlas(floor);
                if (floor==1) b.PrepareGrotto();
                b.PrepareAuthoredProps();
                bool mountedSurface=b.TryMountSurface(view);
                if (floor == 1 && b.HasCompactF1Surface)
                {
                    // The new exterior must be ready before retiring old physical
                    // decor or committing the compact mask. On any failure, use
                    // the original procedural generation and the original obstacles.
                    if (b.ValidateCompactF1Rocks()) b.InstallF1Exterior(view);
                    if (!b.HasF1Exterior)
                    {
                        Debug.LogWarning("[F1 compact] validation or exterior unavailable; using procedural scenery.");
                        b.DiscardF1CompactMount(view);
                        mountedSurface=false;
                    }
                }
                if(floor==1 && !mountedSurface) b.DiscardF1CompactMount(view);
                if(floor==1) b.PruneF1RepeatedBoulders(view);
                if (!mountedSurface) {
                    if(floor==1) { FloodedCave(b,view); b.DressOpenFirstFloor(); } else if(floor==2) Ruins(b); else if(floor==3) Fort(b); else City(b);
                    if(floor!=4 || !b.UsesAtlasKingdom) b.AtlasDistrict(floor);
                    if(floor==2) b.DressRuinsViaduct();
                    if(floor==3) b.PolishFortress();
                    if(floor==4 && !b.UsesAtlasKingdom) b.DressPolishedCity();
                    if(floor==2) { b.DressReferenceRuins(); b.ConnectRuinsColonnade(); }
                    if(floor==3) b.DressReferenceKnightHall();
                    if(floor==4) b.DressReferenceCity();
                    if(floor==1) b.DressWholeAtlasCave();
                    if(floor==2) b.DressWholeAtlasRuins();
                    if(floor==2) b.DressMandrakeHabitat();
                    if(floor==3) b.DressWholeAtlasFortress();
                    if(floor==4) b.DressWholeCity();
                    if(floor>=2) b.BuildAtlasShafts(floor,view);
                    b.IntegrateTerrain(floor); b.BuildNear(floor,view);
                    if(floor==1 && b.OpenFirstFloor) b.DressCamp(view);
                    b.CaptureSurface(view);
                }
                if(floor>=2) b.AddAtlasAccentLights(floor);
                if(floor==1 && !b.HasF1Exterior) b.InstallF1Exterior(view);
                if(!b.TryMountPreparedAtlasProps(view))
                {
                    if(b.HasF1Exterior) b.AppendF1ProtectedProps();
                    else b.AppendAuthoredProps();
                }
                if(floor==1) { b.RepairCaveContinuity(view); b.DressF1Architecture(view); b.DressFirstFloorInteriors(view,layout); b.BuildAtlasShafts(floor,view); }
                if(floor==2) b.RepairRuinsContinuity(view);
                if(floor==3) b.RepairFortressContinuity(view);
                if(floor==4) b.DressDragonMasonry(view);
                b.Flush(view);
                view.Level=floor; view.ClearCaveAir=floor>=2 || b.OpenFirstFloor;
#if UNITY_EDITOR
                PreparedFixedFortress.EditorRememberBeforeSwitch(view);
#endif
                view.Switch(true);
                if(!b.HasF1Exterior) BlueVistas.Install(world,layout,floor);
                return view;
            }
            catch(Exception e) {
                Debug.LogError("[Redesign] reverting visuals: "+e);
                if (floor==1 && b!=null && b.HasCompactF1Surface)
                {
                    view.Switch(false);
                    b.RestoreCompactF1Rocks();
                }
                UnityEngine.Object.Destroy(host); return null;
            }
        }

        internal sealed partial class Backdrop
        {
            // Match only the two grounded stone jambs. No physics is attached to
            // the decorative crown, an entire merged mesh, or unreachable skyline art.
            void AddArchPierPair(RedesignView view, string owner, Matrix4x4 frame,
                float inner, float outer, float bottom, float top, float halfDepth, float z = 0f)
            {
                var dungeon = DungeonManager.I;
                if (dungeon == null || !dungeon.InDungeon || dungeon.WorldRoot != _world || dungeon.Level != _level ||
                    _level < 1 || _level > 4 || view == null || view.transform != _host || _host.parent != _world ||
                    inner <= 0f || outer <= inner || top <= bottom || halfDepth <= 0f) return;
                Vector3 scale=frame.lossyScale;
                if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f) return;
                var pair=new GameObject("Dungeon arch collision - " + owner);
                pair.layer=_world.gameObject.layer;
                pair.transform.SetParent(_host,false);
                pair.transform.SetLocalPositionAndRotation(frame.MultiplyPoint3x4(Vector3.zero), frame.rotation);
                pair.transform.localScale=scale;
                for (int side=-1;side<=1;side+=2)
                {
                    var collider=pair.AddComponent<BoxCollider>();
                    collider.enabled=false; // Follow the corresponding art in RedesignView.Switch.
                    collider.isTrigger=false;
                    collider.center=new Vector3(side*(inner+outer)*.5f,(bottom+top)*.5f,z);
                    collider.size=new Vector3(outer-inner,top-bottom,halfDepth*2f);
                    view.ArchPierColliders.Add(collider);
                }
            }

            internal readonly Vector3 Min,Max,C,Eye;
            internal readonly Bounds[] Rooms;
            internal readonly System.Random Seed;
            readonly Transform _world,_host;
            readonly int _level;
            readonly Vector3? _descentDoor;
            readonly Vector3 _descentDirection;
            readonly Material _material;
            int _surfaceStyle;
            readonly Dictionary<Vector2Int,Chunk> _chunks=new Dictionary<Vector2Int,Chunk>();
            static readonly Dictionary<string,GameObject> Models=new Dictionary<string,GameObject>();
            internal bool Ready=>_material!=null;
            internal Backdrop(Transform root,Transform host,FloorLayout layout,int floor,Vector3 eye)
            {
                _world=root;_host=host;Eye=root.InverseTransformPoint(eye);
                _level=floor;
                if(floor==2 && layout!=null && layout.TransitionForward.sqrMagnitude>.5f) {
                    _descentDoor=root.InverseTransformPoint(layout.TransitionEntrance);
                    _descentDirection=root.InverseTransformDirection(layout.TransitionForward);
                }
                Seed=new System.Random(82190+floor*291);
                _material=Resources.Load<Material>("DungeonRedesign/Atmosphere");
                Bounds all=new Bounds(Vector3.zero,new Vector3(36,0,36));
                if(layout!=null&&layout.Rooms.Count>0) {
                    Rooms=new Bounds[layout.Rooms.Count];
                    for(int i=0;i<Rooms.Length;i++) {
                        var q=layout.Rooms[i];var c=root.InverseTransformPoint(q.center);c.y=0;
                        Rooms[i]=new Bounds(c,new Vector3(q.size.x,0,q.size.z));
                        if(i==0) all=Rooms[i]; else all.Encapsulate(Rooms[i]);
                    }
                } else Rooms=new[]{all};
                Min=all.min;Max=all.max;C=all.center;
            }
            internal sealed class Chunk {
                internal List<Vector3> V=new List<Vector3>();
                internal List<Color> C=new List<Color>();
                internal List<Vector3> N=new List<Vector3>();
                internal List<Vector2> U; // Allocated only for custom material chunks.
            }
            Chunk At(Vector3 point) {
                var k=new Vector2Int(Mathf.FloorToInt(point.x/25),Mathf.FloorToInt(point.z/25));
                var active = _activeChunks ?? _chunks;
                if(!active.TryGetValue(k,out var c)) active[k]=c=new Chunk();
                return c;
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Color color) {
                var normal=Vector3.Cross(b-a,c-a);
                if(normal.sqrMagnitude<1e-10f)return;
                var o=At((a+b+c)/3);
                if(_surfaceStyle==4) color *= .59f;
                color.a = _surfaceStyle == 1 || _surfaceStyle == 4 ? .18f : _surfaceStyle == 2 ? .42f : _surfaceStyle == 3 ? .66f : 1f;
                normal.Normalize();
                o.V.Add(a);o.V.Add(b);o.V.Add(c);o.C.Add(color);o.C.Add(color);o.C.Add(color);
                if (_oneProp!=null) RecordProp(a,b,c,normal,normal,normal,color,color,color);
                o.N.Add(normal);o.N.Add(normal);o.N.Add(normal);
            }
            internal Chunk CaveTriangle(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Color ca,Color cb,Color cc) {
                var face=Vector3.Cross(b-a,c-a);
                if(face.sqrMagnitude<1e-10f)return null;
                face.Normalize();
                Vector3 Orient(Vector3 v)=>v.sqrMagnitude<.01f?face:(Vector3.Dot(v,face)<0?-v:v);
                var o=At((a+b+c)/3);
                o.V.Add(a);o.V.Add(b);o.V.Add(c);o.C.Add(ca);o.C.Add(cb);o.C.Add(cc);
                var x=Orient(na);var y=Orient(nb);var z=Orient(nc);
                o.N.Add(x);o.N.Add(y);o.N.Add(z);
                if (_oneProp!=null) RecordProp(a,b,c,x,y,z,ca,cb,cc);
                return o;
            }
            void RecordProp(Vector3 a,Vector3 b,Vector3 c,Vector3 x,Vector3 y,Vector3 z,Color ca,Color cb,Color cc)
            {
                _oneProp.V.Add(a);_oneProp.V.Add(b);_oneProp.V.Add(c);
                _oneProp.N.Add(x);_oneProp.N.Add(y);_oneProp.N.Add(z);
                _oneProp.C.Add(ca);_oneProp.C.Add(cb);_oneProp.C.Add(cc);
            }
            internal void CaveWater(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float role) {
                color.a=role;
                CaveTriangle(a,b,c,Vector3.zero,Vector3.zero,Vector3.zero,color,color,color);
                CaveTriangle(a,c,d,Vector3.zero,Vector3.zero,Vector3.zero,color,color,color);
            }
            internal void VaultFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
            {
                // A distinct material role for the enclosing bedrock, not the playable walls.
                tint.a=.914f;
                CaveTriangle(a,b,c,Vector3.zero,Vector3.zero,Vector3.zero,tint,tint,tint);
                CaveTriangle(a,c,d,Vector3.zero,Vector3.zero,Vector3.zero,tint,tint,tint);
            }
            internal void Quad(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color color) { Tri(a,c,d,color);Tri(a,d,e,color); }
            internal void StrataBlock(Vector3 center,Vector3 size,Color color,float yaw) {
                int old=_surfaceStyle; _surfaceStyle=1; Block(center,size,color,yaw); _surfaceStyle=old;
            }
            internal void StrataQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color) {
                int old=_surfaceStyle; _surfaceStyle=1; Quad(a,b,c,d,color); _surfaceStyle=old;
            }
            internal void WaterQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color) {
                int old=_surfaceStyle; _surfaceStyle=3; Quad(a,b,c,d,color); _surfaceStyle=old;
            }
            internal void Block(Vector3 ctr,Vector3 size,Color color,float yaw=0) {
                int old=_surfaceStyle; if(old==0 && (size.x>8 || size.z>8) && size.y<2) _surfaceStyle=2;
                Vector3[] p=new Vector3[8];var q=Quaternion.Euler(0,yaw,0);
                for(int i=0;i<8;i++) p[i]=ctr+q*Vector3.Scale(size,new Vector3((i&1)==0?-.5f:.5f,(i&2)==0?-.5f:.5f,(i&4)==0?-.5f:.5f));
                Quad(p[0],p[2],p[3],p[1],color);Quad(p[5],p[7],p[6],p[4],color);
                Quad(p[4],p[6],p[2],p[0],color);Quad(p[1],p[3],p[7],p[5],color);
                Quad(p[2],p[6],p[7],p[3],color);Quad(p[4],p[0],p[1],p[5],color);
                _surfaceStyle=old;
            }
            internal void Prism(Vector3 ctr,Vector3 size,Color color,float yaw=0) {
                var q=Quaternion.Euler(0,yaw,0);var u=q*Vector3.right*(size.x*.5f); var v=q*Vector3.forward*(size.z*.5f);
                var bot=ctr-Vector3.up*(size.y*.5f);var top=ctr+Vector3.up*(size.y*.5f);
                Quad(bot-u-v,top-v,top+v,bot-u+v,color);Quad(top-v,bot+u-v,bot+u+v,top+v,color);
                Tri(bot-u-v,bot+u-v,top-v,color);Tri(bot+u+v,bot-u+v,top+v,color);
                Quad(bot-u-v,bot-u+v,bot+u+v,bot+u-v,color);
            }
            internal void Tube(Vector3 a,Vector3 z,float r0,float r1,Color color,int sides=7) {
                sides=Mathf.Clamp(sides,3,18);
                var axis=(z-a).normalized;if(axis.sqrMagnitude<.001f)return;
                var h=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
                var k=Vector3.Cross(axis,h);
                for(int i=0;i<sides;i++) {
                    float x=i*2*Mathf.PI/sides,y=(i+1)*2*Mathf.PI/sides;
                    var v=h*Mathf.Cos(x)+k*Mathf.Sin(x);var w=h*Mathf.Cos(y)+k*Mathf.Sin(y);
                    Quad(a+r0*v,a+r0*w,z+r1*w,z+r1*v,color);
                    Tri(a,a+r0*w,a+r0*v,color);Tri(z,z+r1*v,z+r1*w,color);
                }
            }
            internal void Rock(Vector3 center,Vector3 size,Color color,int seed) {
                int old=_surfaceStyle; if(old==0) _surfaceStyle=1;
                var rand=new System.Random(seed);const int n=8;var p=new Vector3[n*3];
                for(int j=0;j<3;j++) for(int i=0;i<n;i++) {
                    float a=(i+(j==1?.18f:0))*2*Mathf.PI/n;
                    float r=(j==1? .43f:j==0?.31f:.24f)+.14f*(float)rand.NextDouble();
                    p[j*n+i]=center+Vector3.Scale(size,new Vector3(Mathf.Cos(a)*r,(j-1)*.46f+((float)rand.NextDouble()-.5f)*.12f,Mathf.Sin(a)*r));
                }
                for(int i=0;i<n;i++) {
                    int k=(i+1)%n;
                    for(int j=0;j<2;j++) {
                        int m=j*n;var tint=color*(.86f+.24f*(float)rand.NextDouble());tint.a=1;
                        Quad(p[m+i],p[m+i+n],p[m+k+n],p[m+k],tint);
                    }
                    Tri(center+Vector3.up*size.y*.46f,p[2*n+k],p[2*n+i],color);
                    Tri(center-Vector3.up*size.y*.47f,p[i],p[k],color*.84f);
                }
                _surfaceStyle=old;
            }
            internal bool Model(string id,Vector3 basePos,Vector3 size,float yaw,Color tint) {
                if (!Models.TryGetValue(id,out var go)) Models[id]=go=Resources.Load<GameObject>("DungeonRedesign/Models/"+id);
                if(go==null)return false;
                if (_authoredProps!=null) return true;
                var filters=go.GetComponentsInChildren<MeshFilter>(true);
                var inv=go.transform.worldToLocalMatrix;var bounds=new Bounds();bool first=true;
                foreach(var f in filters) {
                    if(f.sharedMesh==null||!f.sharedMesh.isReadable)continue;
                    var sub=inv*f.transform.localToWorldMatrix;var b=f.sharedMesh.bounds;
                    for(int k=0;k<8;k++) {
                        var v=sub.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));
                        if(first){bounds=new Bounds(v,Vector3.zero);first=false;}else bounds.Encapsulate(v);
                    }
                }
                if(first||bounds.size.y<.001f)return false;
                var denom=bounds.size;var p=Vector3.Scale(size,new Vector3(1/Mathf.Max(denom.x,.01f),1/denom.y,1/Mathf.Max(denom.z,.01f)));
                var rot=Quaternion.Euler(0,yaw,0);var pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                BeginProp();
                foreach(var f in filters) {
                    var m=f.sharedMesh;if(m==null||!m.isReadable)continue;
                    var mat=inv*f.transform.localToWorldMatrix;var vertices=m.vertices;
                    for(int i=0;i<vertices.Length;i++)vertices[i]=basePos+rot*Vector3.Scale(p,mat.MultiplyPoint3x4(vertices[i])-pivot);
                    var ux=m.uv;
                    for(int s=0;s<m.subMeshCount;s++) {
                        var ts=m.GetTriangles(s);
                        for(int i=0;i+2<ts.Length;i+=3){
                            // Preserve a subdued rhythm between parts without another draw call or a texture atlas.
                            float shade=ux.Length==vertices.Length ? .70f+.28f*Mathf.Repeat(ux[ts[i]].x*6.31f+ux[ts[i]].y*4.83f,1) : .86f;
                            var col=tint*shade;col.a=1f;Tri(vertices[ts[i]],vertices[ts[i+1]],vertices[ts[i+2]],col);
                        }
                    }
                }
                EndProp(id,basePos);
                return true;
            }
            void ReplaceBand(MeshFilter mf,int floor) {
                var m=mf.sharedMesh;
                if(m==null||!m.isReadable)return;
                var tr=_world.worldToLocalMatrix*mf.transform.localToWorldMatrix;var verts=m.vertices;
                for(int i=0;i<verts.Length;i++)verts[i]=tr.MultiplyPoint3x4(verts[i]);
                Color stone=floor==1?new Color(.25f,.39f,.39f):floor==2?new Color(.53f,.48f,.31f):floor==3?new Color(.42f,.37f,.35f):new Color(.30f,.225f,.20f);
                float MaxY(Vector3 v) {
                    if(floor==1)return .78f+.48f*Mathf.PerlinNoise(v.x*.29f+28,v.z*.38f+4);
                    if(floor==2)return .95f+.55f*Mathf.PerlinNoise(v.x*.4f+44,v.z*.4f+21);
                    if(floor==3)return 1.16f+.18f*Mathf.PerlinNoise(v.x*.2f+15,v.z*.3f+32);
                    return .92f+.60f*Mathf.PerlinNoise(v.x*.37f+81,v.z*.33f+61);
                }
                var tris=m.triangles;
                for(int i=0;i+2<tris.Length;i+=3) {
                    var a=verts[tris[i]];var b=verts[tris[i+1]];var c=verts[tris[i+2]];
                    // Split long faces before clipping, giving broken stone and natural banks an uneven profile.
                    int span=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a-b).magnitude,(b-c).magnitude,(c-a).magnitude)/2.1f),1,20);
                    for(int j=0;j<span;j++)for(int k=0;k<span-j;k++) {
                        var u=a+(b-a)*(j/(float)span)+(c-a)*(k/(float)span);
                        var v=u+(b-a)/span;var w=u+(c-a)/span;
                        Clip(u,v,w);
                        if(j+k+1<span)Clip(v,v+(c-a)/span,w);
                    }
                }
                void Clip(Vector3 a,Vector3 b,Vector3 c) {
                    var yy=(a+b+c)/3;
                    float s=.79f+.26f*Mathf.PerlinNoise(yy.x*.41f+76,yy.z*.53f+112);var tint=stone*s;tint.a=1;
                    var p=new Vector3[4];int n=0;
                    Edge(c,a);Edge(a,b);Edge(b,c);
                    if(n>=3) Tri(p[0],p[1],p[2],tint); if(n==4) Tri(p[0],p[2],p[3],tint);
                    void Edge(Vector3 src,Vector3 dst) {
                        float t=src.y-MaxY(src), d=dst.y-MaxY(dst);
                        if((t<=0)!=(d<=0))p[n++]=Vector3.LerpUnclamped(src,dst,t/(t-d));
                        if(d<=0)p[n++]=dst;
                    }
                }
            }
            internal void BuildNear(int floor,RedesignView view) {
                int walls=0, fromCollider=0, uncut=0;
                var preparedNear=floor==3?MountPreparedFortressNear(view,out walls):null;
                foreach(var mf in _world.GetComponentsInChildren<MeshFilter>(true)) {
                    if(mf.transform.IsChildOf(_host)||mf.sharedMesh==null||
                        (preparedNear!=null&&preparedNear.Contains(mf)))continue;
                    var r=mf.GetComponent<MeshRenderer>();
                    string name=mf.name,p=mf.transform.parent?.name??"";
                    if(r==null||!r.enabled){
                        // The authored fourth floor hides its structural cave walls but retains their
                        // collision shell. Dress those walls without re-enabling their old renderers.
                        if(floor==4&&p=="Пещера и ограждение"&&
                           (name=="Север"||name=="Боковая стена"||name=="Стена у входа")&&
                           Naturalize(mf,floor,view)) walls++;
                        continue;
                    }
                    if(floor==2&&RebuildRuinArch(mf)){view.Hidden.Add(r);continue;}
                    if(AtlasOriginal(mf,r,floor,view))continue;
                    bool room=p.StartsWith("Room_")||p.StartsWith("FortressRoom_");
                    bool pass=p.StartsWith("Corridor_")||p.StartsWith("FortressPassage_");
                    bool lair=p.StartsWith("DragonLair")||p.StartsWith("Lair")||p.StartsWith("Dungeon_L4")||p.StartsWith("Floor04");
                    bool keepFortRoom=room&&p.Contains("12x8") && (p.EndsWith("_7")||p.EndsWith("_C"));
                    if(floor==1 && (name=="CaveStoneFloor"||name=="PassageFloor"||name=="PassageConnectedFloor"||
                        name=="NaturalFracturedRock"||name=="IrregularShallowPool") &&
                        RecastCaveStone(mf,name=="IrregularShallowPool"))
                    {
                        view.Hidden.Add(r);
                        continue;
                    }
                    bool wall=false,remove=false;
                    if(floor==1) { wall=name=="OrganicRockWalls"||name=="NaturalPassageWallsAndRoof"; remove=name=="ContinuousCaveVault"||SmallCaveProp(name); }
                    if(floor==2) { wall=name=="SolidMasonryWalls"||name=="PassageArchAndWalls";
                        remove=name=="ClosedStoneBarrelVault"||name=="AncientVaultRibs"||name=="MergedAgedStoneCourses"||
                            ((name=="ClimbingVine"||name=="VineLeaves")&&(p.StartsWith("RuinsRoom_")||p.StartsWith("F2_Room_")||p.StartsWith("Room_")));
                    }
                    if(floor==3&&name=="StoneVaultRib"&&mf.GetComponent<Collider>()==null) { view.Hidden.Add(r);continue; }
                    if(floor==3&&!keepFortRoom&&(room||pass)) { wall=name=="Wall"||name=="WallL"||name=="WallR";remove=name=="VaultStone"||name=="Ceiling"||name=="Lintel"; }
                    if(floor==4&&(lair||p.StartsWith("Block_4")||p.StartsWith("DungeonBlock_4"))) {
                        wall=name=="WallN"||name=="WallS"||name=="WallW"||name=="WallE"; } if(floor==4 && (p=="Пещера и ограждение"||p=="Заброшенная улица"||p=="Своды большой пещеры")){ wall=name=="Север"||name=="Боковая стена"||name=="Стена у входа"||name=="Граница улицы"||name=="Завал входного спуска"; remove=p=="Своды большой пещеры"||name=="Нависающий камень"; } if(floor==4&&(lair||p.StartsWith("Block_4")||p.StartsWith("DungeonBlock_4"))) {
                        remove=remove||name=="VaultStone";
                    }
                    for(var up=mf.transform.parent;up!=null&&up!=_world;up=up.parent) {
                        if(up.name=="AstaScenicVista"||up.name=="FortressVista_Dozor"||up.name=="Atmosphere_RenderOnly"||
                           (floor==4&&(up.name=="CinderCrown_B1"||up.name.StartsWith("Своды большой пещеры")))) { remove=true;break; }
                    }
                    if(floor==4&&(mf.sharedMesh.name.StartsWith("DistantCliffs")||mf.sharedMesh.name=="Cavern"||mf.sharedMesh.name=="Скальные своды"||name=="Своды большой пещеры"||p=="Дальний уступ и сталактиты"))remove=true;
                    if(floor==1 && OpenFirstFloor && name=="ContinuousCaveVault") { view.Hidden.Add(r); continue; }
                    if(floor==1 && name=="ContinuousCaveVault" && !IsLakeSection(_world.InverseTransformPoint(mf.transform.parent.position)+Vector3.forward*2f) && RecastCaveStone(mf,false)) { view.Hidden.Add(r); continue; }
                    if(wall){
                        if(Naturalize(mf,floor,view)){
                            if(floor==1 && OpenFirstFloor) { view.Hidden.Add(r);walls++;continue; }
                            if(floor==1 && (name=="NaturalPassageWallsAndRoof" ||
                                !IsLakeSection(_world.InverseTransformPoint(mf.transform.parent.position)+Vector3.forward*2f)))
                                if(!RecastCaveStone(mf,false)) { uncut++; continue; }
                            view.Hidden.Add(r);walls++;
                        }
                        else if(mf.sharedMesh.isReadable){int old=_surfaceStyle;_surfaceStyle=1;ReplaceBand(mf,floor);_surfaceStyle=old;view.Hidden.Add(r);fromCollider++;}
                        else uncut++;
                    }
                    else if(remove)view.Hidden.Add(r);
                }
                Debug.Log($"[Natural edges] floor={floor}, edges={view.EdgeProbePoints.Count}, meters={view.EdgeLength:0.0}, contourWalls={walls}, fallback={fromCollider}, unchanged={uncut}");
                if(floor==1) CaveRoomAccents();
                if(floor==4 && !UsesAtlasKingdom) {
                    var stone=new Color(.26f,.22f,.20f);var scorched=new Color(.16f,.14f,.14f);
                    for(int side=-1;side<=1;side+=2)
                    for(int q=0;q<7;q++) {
                        float z=-16+q*5.25f;
                        var at=new Vector3(side*(20.5f+(q%2)*1.1f),-1,z);
                        var s=new Vector3(4.6f,3.6f+(q%4)*.82f,3.7f);
                        Block(at+Vector3.up*s.y/2,s,q%3==0?scorched:stone,side*4);
                        if(q%3!=0)Prism(at+Vector3.up*(s.y+.85f),new Vector3(5,1.7f,4),scorched,side*4);
                        Rock(at+new Vector3(-side*1.8f,1,.8f),new Vector3(1.7f,.9f,1.5f),stone,80+q+side*4);
                    }
                }
            }
            internal void Flush(RedesignView view) {
                Emit(_chunks,_mountedSurface != null ? _mountedSurface.Atmosphere : _material,true);
                foreach(var group in _materialChunks) Emit(group.Value,group.Key,false);
                void Emit(Dictionary<Vector2Int,Chunk> cells, Material material, bool atlas)
                {
                    foreach(var pair in cells)
                    {
                        var ch=pair.Value;
                        var mesh=CreateVisualMesh(ch,"Cavern cell "+pair.Key);
                        var node=new GameObject(mesh.name);node.transform.SetParent(_host,false);
                        node.AddComponent<MeshFilter>().sharedMesh=mesh;
                        var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=material;
                        if(atlas){if(_mountedSurface != null) _mountedSurface.ApplyShaderState(r); else {BindAtlas(r);BindReferenceGrotto(r);}}
                        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                        view.Meshes.Add(mesh);view.Triangles+=ch.V.Count/3;
                    }
                }
                if(_authoredVaultCount>0) Debug.Log("[Fortress authored vault] Modules loaded: "+_authoredVaultCount);
                Debug.Log("[Redesign] "+view.Hidden.Count+" base surfaces replaced, "+view.Meshes.Count+" cells, "+view.Triangles+" tris; source colliders retained.");
            }
        }
    }

    internal sealed class RedesignView : MonoBehaviour {
        internal readonly List<Mesh> Meshes=new List<Mesh>();
        internal readonly List<Material> OwnedMaterials=new List<Material>();
        internal readonly List<Renderer> Hidden=new List<Renderer>();
        internal readonly List<BoxCollider> ArchPierColliders=new List<BoxCollider>();
        // Original F1 passage shell replaced only while the matching art is active.
        internal readonly List<MeshCollider> OpenPassageOriginalColliders=new List<MeshCollider>();
        internal readonly List<Vector3> EdgeProbePoints = new List<Vector3>();
        internal readonly List<Vector3> EdgeProbeNormals = new List<Vector3>();
        internal const int EdgeVisualRevision = 2;
        internal float EdgeLength;
        internal int Triangles;
        internal int Level;
        internal bool ClearCaveAir;
        internal GameObject AuthoredSurfaceRoot;
        Color _oldAmbient;
        SphericalHarmonicsL2 _oldAmbientProbe;
        bool _active,_hadFog; Camera _camera; float _oldFar,_fogStart,_fogEnd; Color _fogColor,_oldBackground; static RedesignView Current;
        internal static void ReleaseBeforeExit(Transform floor)
        {
            if (Current != null && Current.transform.IsChildOf(floor))
                Current.Switch(false);
        }

        internal void Switch(bool on) {
            if(_active==on)return;
            _active=on;
            foreach(var r in Hidden)if(r!=null)r.enabled=!on;
            if(AuthoredSurfaceRoot != null) AuthoredSurfaceRoot.SetActive(on);
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true))
                if(AuthoredSurfaceRoot == null || !r.transform.IsChildOf(AuthoredSurfaceRoot.transform)) r.enabled=on;
            foreach(var collider in ArchPierColliders)
                if(collider!=null) collider.enabled=on;
            if(Level==1) foreach(var original in OpenPassageOriginalColliders)
                if(original!=null)original.enabled=!on;
            if(ArchPierColliders.Count!=0||OpenPassageOriginalColliders.Count!=0) Physics.SyncTransforms();
            WorldLighting.SwitchLights(transform, on);
            if(on){
                _camera=PlayerRig.I?.Cam; if(_camera==null)_camera=Camera.main;
                _fogStart=RenderSettings.fogStartDistance;_fogEnd=RenderSettings.fogEndDistance;_fogColor=RenderSettings.fogColor;
                RenderSettings.fogStartDistance=Level==4?28:20;RenderSettings.fogEndDistance=Level==4?188:175;
                if(Level==1) RenderSettings.fogColor=new Color(.10f,.167f,.142f);
                _hadFog=RenderSettings.fog;
                if(ClearCaveAir) RenderSettings.fog=false;
                if(Level>=2){
                    _oldAmbient=RenderSettings.ambientLight;
                    _oldAmbientProbe=RenderSettings.ambientProbe;
                    var ambient=Level switch {
                        2 => new Color(.32f,.34f,.255f),
                        3 => new Color(.275f,.315f,.385f),
                        _ => new Color(.33f,.284f,.258f)
                    };
                    RenderSettings.ambientLight=ambient;
                    var sky=new SphericalHarmonicsL2();sky.AddAmbientLight(ambient);RenderSettings.ambientProbe=sky;
                }
                if(Level==2) RenderSettings.fogColor=new Color(.198f,.224f,.192f);
                if(_camera!=null){_oldFar=Current!=null&&Current!=this&&Current._camera==_camera?Current._oldFar:_camera.farClipPlane;
                    _oldBackground=_camera.backgroundColor;_camera.farClipPlane=Mathf.Max(_oldFar,Level==1?390f:255f);_camera.backgroundColor=ClearCaveAir?(Level switch {
                    1 => new Color(.055f,.16f,.215f),
                    2 => new Color(.072f,.111f,.081f),
                    3 => new Color(.053f,.082f,.145f),
                    _ => new Color(.109f,.065f,.050f)
                }):Color.Lerp(_oldBackground,RenderSettings.fogColor,Level<=2?.92f:.7f);}
                Current=this;
                WorldLighting.BindDungeon(Level, transform, _camera);
            }
            else {
                WorldLighting.UnbindDungeon(transform);
                if(ClearCaveAir) RenderSettings.fog=_hadFog;
                if(Level>=2){RenderSettings.ambientLight=_oldAmbient;RenderSettings.ambientProbe=_oldAmbientProbe;}
                RenderSettings.fogStartDistance=_fogStart;RenderSettings.fogEndDistance=_fogEnd;RenderSettings.fogColor=_fogColor;
                if(_camera!=null){_camera.farClipPlane=_oldFar;_camera.backgroundColor=_oldBackground;}
                if(Current==this)Current=null;
            }
        }
        void OnDestroy(){if(Level==1&&_active)foreach(var original in OpenPassageOriginalColliders)if(original!=null)original.enabled=true;if(Current==this){if(_active&&_camera!=null){_camera.farClipPlane=_oldFar;_camera.backgroundColor=_oldBackground;}Current=null;}foreach(var m in Meshes)if(m!=null)Destroy(m);foreach(var m in OwnedMaterials)if(m!=null)Destroy(m);}
    }
}