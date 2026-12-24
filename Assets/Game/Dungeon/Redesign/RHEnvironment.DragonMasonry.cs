using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Fixed, authored fourth-floor plan only; keep the old generated fallback exactly as it is.
            // Only the two entry-arch jambs get new solids. Covers, portals, lights
            // and the original arena wall collision remain untouched.
            internal void DressDragonMasonry(RedesignView view)
            {
                if (_level != 4 || !UsesAtlasKingdom ||
                    Array.IndexOf(Environment.GetCommandLineArgs(), "-podz-dragon-masonry-control") >= 0)
                    return;
                var arena = _world.GetComponentInChildren<DragonArenaLayout>();
                if (arena == null || arena.Entrance == null ||
                    Mathf.Abs(arena.InteriorSize - 36f) > .05f ||
                    Vector3.Distance(_world.InverseTransformPoint(arena.Entrance.position), new Vector3(0, 0, -22.5f)) > .1f)
                    return;

                if (TryMountPreparedDragonMasonry(arena, view)) return;
                DragonMasonryGroup(view, "Lair modules - ancient entrance arch", DragonEntranceArch);
                // Between the two dressed faces of the standing entrance piers.
                // Keep the entire 7.60 m stock south-wall opening and all far arcade art clear.
                AddArchPierPair(view, "Lair entrance",_host.worldToLocalMatrix*_world.localToWorldMatrix,
                    4.322f,4.809f,0f,2.562f,.558f,-18.88f);
                foreach (int side in new[] {-1, 1})
                {
                    DragonMasonryGroup(view, side < 0 ? "Lair modules - west collapsed masonry" :
                        "Lair modules - east collapsed masonry", () =>
                    {
                        foreach (var wall in arena.GetComponentsInChildren<BoxCollider>(false))
                        {
                            if (!wall.enabled || wall.isTrigger || wall.transform.parent == null ||
                                wall.transform.parent.name != "Разрушенный дом") continue;
                            if (wall.name != "Дальний фасад" && wall.name != "Целая стена" &&
                                wall.name != "Обломок стены") continue;
                            var pos = _world.InverseTransformPoint(wall.transform.parent.position);
                            if (Mathf.Sign(pos.x) == side) DragonRuinWallFoot(wall);
                        }
                        ReplaceSouthernWatchtowerShells(arena, view, side);
                        DragonCourtScars(side);
                        DragonDistantArcade(side);
                    });
                }
                DragonMasonryGroup(view, "Lair modules - three rooted perches", () =>
                {
                    if (arena.Perches == null) return;
                    for (int i=0;i<arena.Perches.Length;i++)
                        if (arena.Perches[i]!=null) DragonPerchMasonry(arena.Perches[i], i);
                });
#if UNITY_EDITOR
                CapturePreparedDragonMasonry(arena, view);
#endif
            }

            // Batch within a single visual module, not a whole floor; no per-stone objects or material instances.
            void DragonMasonryGroup(RedesignView view, string name, Action emit)
            {
                var old = _activeChunks;
                var cells = new System.Collections.Generic.Dictionary<Vector2Int, Chunk>();
                _activeChunks = cells;
                try { emit(); }
                finally { _activeChunks = old; }
                var merged = new Chunk();
                foreach (var c in cells.Values)
                {
                    merged.V.AddRange(c.V);
                    merged.C.AddRange(c.C);
                    merged.N.AddRange(c.N);
                }
                if (merged.V.Count == 0) return;
                var mesh = CreateVisualMesh(merged, name);
                var node = new GameObject(name);
                node.transform.SetParent(_host, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = node.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mountedSurface != null ? _mountedSurface.Atmosphere : _material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_mountedSurface != null) _mountedSurface.ApplyShaderState(r);
                else { BindAtlas(r); BindReferenceGrotto(r); }
                view.Meshes.Add(mesh);
                view.Triangles += merged.V.Count / 3;
            }

            void DragonEntranceArch()
            {
                // Refacing of the existing ReferenceCity barrel at z=-18.88.
                // Keep the 7.60 m south-wall opening and the original spring height undisturbed.
                const float spring = 2.57f, z = -18.88f, depth = .57f, halfOpening = 4.31f;
                const int wedges = 24;
                var soot = new Color(.30f,.234f,.21f);
                var stone = new Color(.53f,.421f,.36f);
                var trim = new Color(.64f,.510f,.42f);
                Vector3 At(float a,float d,float w,float h) =>
                    new Vector3(Mathf.Cos(a)*w,spring + Mathf.Sin(a)*h,z+d);
                for (int i=0;i<wedges;i++)
                {
                    float a=i*Mathf.PI/wedges,b=(i+1)*Mathf.PI/wedges;
                    float ash = .17f + .30f * Mathf.PerlinNoise(i*.59f, 4.46f) +
                        .12f * Mathf.Sin(a);
                    var shade = Color.Lerp(stone,soot,ash);
                    for (int front=-1;front<=1;front+=2)
                    {
                        float d = front*depth;
                        // Joined annular face; no radial gap through the arch.
                        CaveWater(At(a,d,halfOpening,2.06f),At(b,d,halfOpening,2.06f),
                            At(b,d,4.73f,2.48f),At(a,d,4.73f,2.48f),shade,AtlasStone);
                        // Thin bevel follows the face without changing the open outline.
                        CaveWater(At(a,d,4.73f,2.48f),At(b,d,4.73f,2.48f),
                            At(b,d-front*.06f,4.82f,2.57f),At(a,d-front*.06f,4.82f,2.57f),
                            trim*(.81f+.12f*Mathf.PerlinNoise(3.2f,i*.43f)),AtlasStone);
                    }
                    // Intrados of the new edges ends against the old barrel.
                    CaveWater(At(a,-depth,halfOpening,2.06f),At(a,depth,halfOpening,2.06f),
                        At(b,depth,halfOpening,2.06f),At(b,-depth,halfOpening,2.06f),shade*.75f,AtlasStone);
                    CaveWater(At(a,-depth+.06f,4.82f,2.57f),At(b,-depth+.06f,4.82f,2.57f),
                        At(b,depth-.06f,4.82f,2.57f),At(a,depth-.06f,4.82f,2.57f),shade*.93f,AtlasStone);
                }

                for (int side = -1;side <= 1;side += 2)
                {
                    // Narrow dressed faces anchor the ring into the two real piers, down to the road.
                    for (int face=-1;face<=1;face+=2)
                    for (int row=0;row<8;row++)
                    {
                        float y0=row*spring/8f,y1=(row+1)*spring/8f;
                        float ux=4.31f, vx=row<2 ? 4.98f : 4.82f;
                        var d=z+face*(depth+(row<2?.060f:0f));
                        var tint=Color.Lerp(stone,soot,.20f+.26f*Mathf.PerlinNoise(side+3.1f,row*.73f));
                        CaveWater(new Vector3(side*ux,y0,d),new Vector3(side*vx,y0,d),
                            new Vector3(side*vx,y1,d),new Vector3(side*ux,y1,d),tint,AtlasStone);
                        var back = d-face*.11f;
                        CaveWater(new Vector3(side*vx,y0,d),new Vector3(side*vx,y0,back),
                            new Vector3(side*vx,y1,back),new Vector3(side*vx,y1,d),tint*.79f,AtlasStone);
                    }
                }
            }

            void DragonRuinWallFoot(BoxCollider wall)
            {
                // Only paint the side of each original ruined wall. No effect on walkable paths, windows or openings.
                var t=wall.transform;
                var size=wall.size;
                var c=wall.center;
                var half=size*.5f;
                Vector3 P(float x,float y,float z) => _world.InverseTransformPoint(t.TransformPoint(c+new Vector3(x,y,z)));
                float yBase=-half.y;
                float height=P(0,half.y,0).y-P(0,yBase,0).y;
                if (height<.45f || Mathf.Abs(P(0,yBase,0).y)>.18f) return;
                float xWorld=(P(half.x,yBase,0)-P(-half.x,yBase,0)).magnitude;
                float zWorld=(P(0,yBase,half.z)-P(0,yBase,-half.z)).magnitude;
                bool alongX=xWorld>zWorld;
                float run=alongX?half.x:half.z;
                float deep=alongX?half.z:half.x;
                float inset=alongX ? .026f/zWorld : .026f/xWorld;
                float tH = size.y/height;
                var stone = new Color(.47f,.353f,.31f);
                var charred = new Color(.275f,.195f,.169f);
                for(int face=-1;face<=1;face+=2)
                for(int i=0;i<6;i++)
                {
                    float x0=Mathf.Lerp(-run,run,i/6f),x1=Mathf.Lerp(-run,run,(i+1)/6f);
                    float noise0=Mathf.PerlinNoise(x0*5.7f+1.6f,P(0,yBase,0).z*.21f+3.7f);
                    float noise1=Mathf.PerlinNoise(x1*5.7f+1.6f,P(0,yBase,0).z*.21f+3.7f);
                    Vector3 F(float x,float y,float grow) =>
                        alongX ? P(x,yBase+tH*y,face*(deep+inset*grow)) :
                            P(face*(deep+inset*grow),yBase+tH*y,x);
                    var tint=Color.Lerp(stone,charred,.19f+.62f*(noise0+noise1)*.5f);
                    float h0=.17f+.11f*noise0,h1=.17f+.11f*noise1;
                    CaveWater(F(x0,-.045f,.70f),F(x1,-.045f,.70f),F(x1,h1,1f),F(x0,h0,1f),tint,AtlasStone);
                    CaveWater(F(x0,h0,1f),F(x1,h1,1f),F(x1,h1+.048f,-.04f),F(x0,h0+.048f,-.04f),tint*1.14f,AtlasStone);
                }
            }


            void DragonDistantArcade(int side)
            {
                // Refacing uses the known positions of the existing two-tier city banks.
                // All new faces are beyond x abs 21 m and z 27 m; the skyline, portal line
                // of sight and complete playable square/outer boundary remain untouched.
                var stone = new Color(.53f,.418f,.354f);
                var soot = new Color(.285f,.214f,.188f);
                var bezel = new Color(.65f,.515f,.424f);
                for (int tier=0;tier<2;tier++)
                {
                    for (int bay=0;bay<4;bay++)
                    {
                        float x=side*(24.6f+tier*7.2f+bay*3.73f);
                        float y=2.75f+tier*7.15f+bay*.48f;
                        float z=29.2f+tier*11.4f+bay*1.3f;
                        float h=tier==0 ? 4.65f : 4.20f;
                        var origin=new Vector3(x,y-.07f,z);
                        var rot=Quaternion.Euler(0,-side*17f,0);
                        Vector3 P(float s,float v,float d) => origin+rot*new Vector3(s,v,d);
                        float spring=h*.54f, opening=1.28f, rise=h*.41f;
                        for (int i=0;i<14;i++)
                        {
                            float a=i*Mathf.PI/14,b=(i+1)*Mathf.PI/14;
                            Vector3 A(float angle,float w,float lift,float d)
                                =>P(Mathf.Cos(angle)*w,spring+Mathf.Sin(angle)*lift,d);
                            var tint=Color.Lerp(stone,soot,.22f+.19f*Mathf.PerlinNoise(i*.59f,bay*.7f+1.6f));
                            CaveWater(A(a,opening,rise,-.63f),A(b,opening,rise,-.63f),
                                A(b,opening+.25f,rise+.15f,-.63f),A(a,opening+.25f,rise+.15f,-.63f),tint,AtlasStone);
                            CaveWater(A(a,opening+.25f,rise+.15f,-.63f),A(b,opening+.25f,rise+.15f,-.63f),
                                A(b,opening+.29f,rise+.19f,-.58f),A(a,opening+.29f,rise+.19f,-.58f),bezel*.88f,AtlasStone);
                        }
                        // Let existing interiors and flames show between the two grounded jambs.
                        for (int jamb=-1;jamb<=1;jamb+=2)
                        for (int i=0;i<5;i++)
                        {
                            float a=i*spring/5f,b=(i+1)*spring/5f;
                            float w=i==0?1.64f:1.55f;
                            var tint=Color.Lerp(stone,soot,.29f+.19f*Mathf.PerlinNoise(bay*1.3f,i*.72f+1.7f));
                            CaveWater(P(jamb*opening,a,-.63f),P(jamb*w,a,-.63f),
                                P(jamb*w,b,-.63f),P(jamb*opening,b,-.63f),tint,AtlasStone);
                        }
                        // The plinth anchors the bay to the existing substructure, only below the opening.
                        float g=tier==0?-.44f:-.28f;
                        CaveWater(P(-1.70f,g,-.78f),P(1.70f,g,-.78f),
                            P(1.70f,-.035f,-.72f),P(-1.70f,-.035f,-.72f),soot*.96f,AtlasStone);
                    }
                }
            }

            void DragonPerchMasonry(Transform perch,int seed)
            {
                // Three sunken footings under the already-authored round ruins. Never widen
                // the visual footprint into the arena or interfere with the three landing pads.
                var dark=new Color(.32f,.242f,.208f);
                var rock=new Color(.49f,.376f,.321f);
                Vector3 P(float a,float y,float radius)
                    => _world.InverseTransformPoint(perch.TransformPoint(
                        new Vector3(Mathf.Sin(a)*radius,y-perch.localPosition.y,Mathf.Cos(a)*radius)));
                for(int i=0;i<18;i++)
                {
                    float a=i*Mathf.PI/9,b=(i+1)*Mathf.PI/9;
                    if (a<.45f || b>Mathf.PI*2-.45f) continue; // existing tower's open front notch
                    float h0=.17f+.12f*Mathf.PerlinNoise(i*.41f+1.7f,seed*.67f+7);
                    float h1=.17f+.12f*Mathf.PerlinNoise((i+1)*.41f+1.7f,seed*.67f+7);
                    var col=Color.Lerp(rock,dark,.24f+.52f*Mathf.PerlinNoise(i*.63f+3.1f,seed*1.13f+5.68f));
                    CaveWater(P(a,-.06f,1.80f),P(b,-.06f,1.80f),
                        P(b,h1,1.80f),P(a,h0,1.80f),col,AtlasStone);
                    CaveWater(P(a,h0,1.80f),P(b,h1,1.80f),
                        P(b,h1+.05f,1.63f),P(a,h0+.05f,1.63f),col*1.07f,AtlasStone);
                }
            }


            // The southern pair was traced from the two flat silhouettes in the
            // actual West/East frames. Replace exactly this visible cube, never its BoxCollider.
            void ReplaceSouthernWatchtowerShells(DragonArenaLayout arena, RedesignView view, int side)
            {
                foreach (var wall in arena.GetComponentsInChildren<BoxCollider>(false))
                {
                    if (!wall.enabled || wall.isTrigger || wall.name != "Остаток сторожевой башни" ||
                        wall.transform.parent?.name != "Руины и остатки башен" ||
                        !wall.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null ||
                        filter.sharedMesh.name != "Cube" ||
                        !wall.TryGetComponent<MeshRenderer>(out var source) || !source.enabled ||
                        source.sharedMaterial == null || source.sharedMaterial.name != "Limestone" ||
                        view.Hidden.Contains(source)) continue;
                    var t=wall.transform;
                    var center=_world.InverseTransformPoint(t.TransformPoint(wall.center));
                    if (Mathf.Sign(center.x)!=side || Mathf.Abs(Mathf.Abs(center.x)-16.6f)>.08f ||
                        Mathf.Abs(center.z+16.55f)>.08f || Mathf.Abs(center.y-3.2f)>.08f) continue;

                    var h=wall.size*.5f;
                    Vector3 P(float x,float y,float z) =>
                        _world.InverseTransformPoint(t.TransformPoint(wall.center+new Vector3(x*h.x,y*h.y,z*h.z)));
                    // Eight corners of a tiny bevel; all side planes stay on the original box.
                    const float cut=.045f;
                    var foot=new[] { new Vector2(-1+cut,-1),new Vector2(1-cut,-1),
                        new Vector2(1,-1+cut),new Vector2(1,1-cut),new Vector2(1-cut,1),
                        new Vector2(-1+cut,1),new Vector2(-1,1-cut),new Vector2(-1,-1+cut) };
                    var brown=new Color(.53f,.43f,.39f);
                    var charcoal=new Color(.31f,.244f,.216f);
                    float Cap(int i) => 1f - .009f*(1+Mathf.Abs(((i*5+side+13)%7)-3));
                    Vector3 At(int i,float u,float y) =>
                        P(Mathf.Lerp(foot[i].x,foot[(i+1)%foot.Length].x,u),y,
                          Mathf.Lerp(foot[i].y,foot[(i+1)%foot.Length].y,u));
                    for (int face=0;face<foot.Length;face++)
                    {
                        bool broad=face%2==0;
                        int splits=broad?3:1;
                        for(int row=0;row<8;row++)
                        for(int col=0;col<splits;col++)
                        {
                            float u0=col/(float)splits,u1=(col+1)/(float)splits;
                            float low=Mathf.Lerp(-1,1,row/8f),high=Mathf.Lerp(-1,1,(row+1)/8f);
                            float cap0=Mathf.Lerp(Cap(face),Cap((face+1)%foot.Length),u0);
                            float cap1=Mathf.Lerp(Cap(face),Cap((face+1)%foot.Length),u1);
                            var tint=Color.Lerp(brown,charcoal,
                                .15f+.32f*Mathf.PerlinNoise(face*1.63f+col*.57f, row*.72f+side+3) +
                                (row == 0 ? .22f : 0));
                            CaveWater(At(face,u0,low),At(face,u1,low),
                                At(face,u1,high<1f?high:cap1),At(face,u0,high<1f?high:cap0),tint,AtlasStone);
                        }
                        var tip0=At(face,0,Cap(face));
                        var tip1=At(face,1,Cap((face+1)%foot.Length));
                        CaveTriangle(P(0,.964f,0),tip1,tip0,Vector3.zero,Vector3.zero,Vector3.zero,
                            new Color(.41f,.319f,.283f,AtlasStone),
                            new Color(.48f,.366f,.327f,AtlasStone),
                            new Color(.48f,.366f,.327f,AtlasStone));
                    }
                    view.Hidden.Add(source);
                }
            }


            void DragonCourtScars(int side)
            {
                // Dark weathering only: no emissive colour, point lights, particles or fake walkable platforms.
                // Keep the boss circle, four covers, portal and central crossing visually legible.
                var lightStone=new Color(.39f,.294f,.257f);
                var darkStone=new Color(.244f,.188f,.173f);
                for(int patch=0;patch<3;patch++)
                {
                    var c=new Vector3(side*(14.20f + (patch%2)*.76f),.036f,-7.2f+patch*7.2f);
                    float Key(int i,float p) => Mathf.PerlinNoise(i*.67f+patch*1.13f,p+side*.8f);
                    var tip=c;
                    var tangent=new Vector3(side*.71f,0,.70f).normalized;
                    for(int i=0;i<6;i++)
                    {
                        var next=tip+tangent*(.28f+Key(i,9.3f)*.38f)+new Vector3(0,0,(Key(i,15f)-.5f)*.38f);
                        var across=Vector3.Cross(Vector3.up,next-tip).normalized;
                        var tint=Color.Lerp(lightStone,darkStone,.22f+.59f*Key(i,6.2f));
                        float width=(1f-i/8f)*(.053f+Key(i,5.6f)*.067f);
                        CaveWater(tip-across*width,tip+across*width,next+across*width*.65f,next-across*width*.65f,
                            tint,AtlasStone);
                        tip=next;
                    }
                }
            }
        }
    }
}

