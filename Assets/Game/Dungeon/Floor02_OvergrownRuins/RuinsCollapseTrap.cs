using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    /// <summary>
    /// Floor -2 only. The ruined rib rests on the temple's existing solid columns.
    /// No new collider or rigidbody is installed: the playable floor stays unchanged.
    /// Falling visible fragments sweep against the real player capsule; small rubble is cosmetic.
    /// </summary>
    public sealed class RuinsCollapseTrap : MonoBehaviour
    {
        public enum Phase { Armed, Warning, Falling, Spent }

        public const float WarningSeconds = 1.70f;
        public const string DamageName = "обрушение древних руин";
        const float FinishAge = WarningSeconds + 1.20f;
        const float PlateHalfWidth = .46f, PlateHalfLength = .39f;
        const float HorizontalPad = .025f;
        const int Motes = 14;

        public Phase State { get; private set; }
        public bool Ready { get; private set; }
        public float Elapsed { get; private set; }
        public int ArmCount { get; private set; }
        public int CollapseCount { get; private set; }
        public int HitCount { get; private set; }
        public float FirstDamageAt { get; private set; } = -1f;
        public Vector3 PlatePosition => transform.position;
        public Vector3 ReleasePosition => transform.TransformPoint(_source);

        Transform _world, _plate;
        Vector3 _templeCentre;
        Vector3 _source = new Vector3(0f, 3.40f, 0f);
        Material _stone, _lit;
        readonly RaycastHit[] _floorProbes = new RaycastHit[16];
        readonly List<Mesh> _owned = new List<Mesh>(10);
        readonly Fragment[] _fragments = new Fragment[8];
        Mesh _dust;
        Renderer _dustRenderer;
        readonly Vector3[] _dustPoints = new Vector3[Motes * 8];
        readonly Color32[] _dustColors = new Color32[Motes * 8];
        Capsule _lastCapsule;
        bool _hadCapsule, _plateDown, _impactPlayed, _canHit;

        struct Capsule
        {
            public Vector3 Bottom, Top, Feet;
            public float Radius;
        }

        struct Fragment
        {
            public Transform Node;
            public Vector3 From, To, Spin, Size, RestAngles;
            public float At, Duration, Radius;
            public bool Heavy;
        }

        public static RuinsCollapseTrap Create(Transform dungeon, Vector3 plateWorld, Vector3 templeCentre)
        {
            // Call once in place of (not alongside) the old Rockfall create.
            // Retain the former 15 global draws before the dart trap, elixirs and monster spawning.
            var formerPeriod = Random.Range(4f, 6f);
            Random.Range(0f, formerPeriod);
            for (int i = 0; i < 4; i++)
            {
                Random.Range(-.5f, .5f);
                Random.Range(-.5f, .5f);
                Random.Range(.25f, .4f);
            }
            _ = Random.value; // former GlowRing seed

            var go = new GameObject("RuinsCollapseTrap");
            go.transform.SetParent(dungeon, false);
            go.transform.position = plateWorld;
            var trap = go.AddComponent<RuinsCollapseTrap>();
            trap._world = dungeon;
            trap._templeCentre = templeCentre;
            return trap;
        }

        void Start()
        {
            // Main builds the ordinary floor and installs its art before Start.
            // Probe the active foundation and visible masonry anchors, not the invisible old roof.
            if (_world == null || !TryFloor(transform.position, out float floor) ||
                !TryColumn(-2.8f, out var south) || !TryColumn(2.8f, out var north))
            {
                Debug.LogError("[Ruins collapse] no legitimate temple floor or column anchors; trap left disarmed.");
                enabled = false;
                return;
            }

            var p = transform.position;
            p.y = floor;
            transform.position = p;
            _stone = OvergrownRuins.Stone;
            _lit = GameAssets.I != null && GameAssets.I.lit != null ? GameAssets.I.lit : _stone;
            BuildVault(transform.InverseTransformPoint(south), transform.InverseTransformPoint(north));
            BuildPlate();
            BuildFragments();
            BuildDust();
            Ready = true;
        }

        bool TryFloor(Vector3 around, out float floor)
        {
            floor = around.y;
            float best = float.PositiveInfinity;
            int n = Physics.RaycastNonAlloc(around + Vector3.up * .74f, Vector3.down, _floorProbes,
                1.20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var hit = _floorProbes[i];
                if (hit.collider == null || !hit.collider.transform.IsChildOf(_world) ||
                    hit.normal.y < .65f || Mathf.Abs(hit.point.y - around.y) > .27f) continue;
                if (hit.distance < best) { best = hit.distance; floor = hit.point.y; }
            }
            return !float.IsPositiveInfinity(best);
        }

        bool TryColumn(float templeZ, out Vector3 cap)
        {
            // These are column positions authored in F2_Room_5 and its procedural fallback.
            cap = default;
            var wanted = _templeCentre + new Vector3(3.7f, 0f, templeZ);
            float best = .45f * .45f;
            foreach (var c in _world.GetComponentsInChildren<BoxCollider>(false))
            {
                if (c.name != "ColumnCollision" || !c.enabled || c.isTrigger) continue;
                var b = c.bounds;
                var diff = b.center - wanted; diff.y = 0f;
                if (diff.sqrMagnitude >= best || b.max.y < wanted.y + 1.95f || b.min.y > wanted.y + .15f) continue;
                best = diff.sqrMagnitude;
                cap = new Vector3(b.center.x, b.max.y, b.center.z);
            }
            return best < .45f * .45f;
        }

        void BuildVault(Vector3 south, Vector3 north)
        {
            // Two supported branches, with the original keystone seat above the press plate.
            // The first cross sections overlap the existing crowns by 8 cm.
            Vector3 S(float x, float y, float z) => new Vector3(x, y, z);
            var spine = new[]
            {
                south - Vector3.up*.08f, south + S(-.07f,.47f,.08f),
                new Vector3(1.02f,3.04f,-.66f), new Vector3(.65f,3.35f,-.49f),
                new Vector3(.24f,3.48f,-.28f), new Vector3(.03f,3.50f,-.15f)
            };
            var back = new[]
            {
                new Vector3(-.14f,3.52f,.18f), new Vector3(-.19f,3.49f,.65f),
                new Vector3(-.02f,3.46f,1.18f), new Vector3(.28f,3.31f,1.94f),
                new Vector3(.76f,3.10f,2.77f), new Vector3(1.18f,2.86f,3.66f),
                north + S(-.06f,.19f,-.22f), north - Vector3.up*.08f
            };
            var body = new Shape();
            var chipped = new Shape();
            var moss = new Shape();
            AddVaultBranch(spine, body, chipped, moss, 1);
            AddVaultBranch(back, body, chipped, moss, 9);
            Render("Ruined vault · bonded ribs", transform, HeldMesh(body, "Ruins collapse arches"), _stone);
            Render("Riven masonry joints and old iron", transform, HeldMesh(chipped, "Ruins collapse fissures"), _lit, new Color(.22f,.19f,.15f));
            Render("Moss on fractured cracks", transform, HeldMesh(moss, "Ruins collapse moss"), _lit, new Color(.31f,.40f,.19f));
            _source = new Vector3(.025f, 3.37f, .015f);
        }

        static void AddVaultBranch(Vector3[] path, Shape body, Shape seam, Shape moss, int seed)
        {
            for (int i = 1; i < path.Length; i++)
            {
                var a = path[i - 1]; var b = path[i];
                var d = (b - a).normalized;
                // Continuous backing; split face blocks end short of the seam.
                body.Prism(a - d*.028f, b + d*.028f, .228f, .185f, seed+i);
                body.Prism(a + d*.053f, b - d*.041f, .292f, .230f, seed+i*2);
                var edge = Vector3.Cross(d, Vector3.up).normalized;
                if (edge.sqrMagnitude < .1f) edge = Vector3.right;
                var normal = Vector3.Cross(edge,d).normalized;
                var c = Vector3.Lerp(a,b,.72f) - normal*.242f + edge*.015f;
                Vector3 c0 = c-edge*.158f-d*.052f, c1 = c+edge*.013f+d*.012f, c2 = c+edge*.166f-d*.038f;
                seam.Ribbon(c0,c1,-normal,.014f);
                seam.Ribbon(c1,c2,-normal,.010f);
                if (i == path.Length-1 && seed == 1 || i == 1 && seed == 9)
                {
                    // Rust-dark clamps still fastened to each broken joint; visible below the rib.
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var iron = Vector3.Lerp(a,b,.49f) - normal*.242f + edge*(j*.16f);
                        seam.Prism(iron-d*.086f, iron+d*.093f, .022f, .011f, i+j+4);
                        seam.Prism(iron-d*.053f-edge*.046f, iron-d*.053f+edge*.046f,.012f,.012f,i+j+11);
                    }
                }
                var at = Vector3.Lerp(a,b,.43f) - normal*.237f + edge*((i%2==0?.23f:-.23f));
                moss.Tri(at-d*.077f,at+edge*.075f+d*.022f,at+d*.147f,-normal);
                moss.Tri(at-d*.051f,at+edge*.036f+d*.169f,at-edge*.049f+d*.089f,-normal);
            }
        }

        void BuildPlate()
        {
            var border = new Shape();
            for (int i = 0; i < 4; i++)
            {
                float sign = i%2==0 ? -1f : 1f;
                if(i < 2)
                    border.Prism(new Vector3(-.52f,.019f,sign*.453f),new Vector3(.52f,.019f,sign*.453f),.065f,.022f,i);
                else
                    border.Prism(new Vector3(sign*.50f,.020f,-.426f),new Vector3(sign*.50f,.020f,.426f),.055f,.022f,i);
            }
            Render("Sunken limestone plate rim",transform,HeldMesh(border,"Ruins collapse sill"),_stone);
            var plate = new Shape();
            plate.Prism(new Vector3(0,0,-PlateHalfLength),new Vector3(0,0,PlateHalfLength),PlateHalfWidth,.026f,31);
            _plate = Render("Disguised press plate",transform,HeldMesh(plate,"Ruins collapse plate"),_stone).transform;
            _plate.localPosition = Vector3.up * .030f;
            var seams = new Shape();
            var at = new Vector3(-.309f,.029f,-.213f);
            var mid = new Vector3(-.04f,.030f,-.075f);
            seams.Ribbon(at,mid,Vector3.up,.013f);
            seams.Ribbon(mid,new Vector3(.238f,.030f,.243f),Vector3.up,.011f);
            seams.Ribbon(mid,new Vector3(.171f,.030f,-.241f),Vector3.up,.007f);
            Render("Faded stone seams",_plate,HeldMesh(seams,"Ruins collapse plate seams"),_lit,new Color(.30f,.28f,.22f));
        }

        void BuildFragments()
        {
            var a = new Shape(); a.Chip(7);
            var b = new Shape(); b.Chip(19);
            var facetA = HeldMesh(a,"Ruins collapse fragment · fractured limestone A");
            var facetB = HeldMesh(b,"Ruins collapse fragment · fractured limestone B");
            AddFragment(0, .35f,.48f, new Vector2(-.18f,-.21f),new Vector2(-.47f,-.34f),.061f,false,facetA);
            AddFragment(1, .53f,.44f, new Vector2(.19f,-.15f),new Vector2(.52f,-.28f),.055f,false,facetB);
            AddFragment(2, .77f,.43f, new Vector2(.06f,.19f), new Vector2(.38f,.46f), .077f,false,facetA);
            AddFragment(3, 1.11f,.40f,new Vector2(-.22f,.11f),new Vector2(-.58f,.39f),.072f,false,facetB);
            AddFragment(4, 1.33f,.36f,new Vector2(.18f,.18f),new Vector2(.58f,.26f), .076f,false,facetA);
            AddFragment(5, WarningSeconds,.292f,new Vector2(.01f,-.10f),new Vector2(.00f,.025f),.26f,true,facetA);
            AddFragment(6, WarningSeconds+.033f,.294f,new Vector2(.26f,-.17f),new Vector2(.61f,-.24f),.23f,true,facetB);
            AddFragment(7, WarningSeconds+.052f,.278f,new Vector2(-.22f,.15f),new Vector2(-.56f,.31f),.24f,true,facetB);
        }

        void AddFragment(int index, float at, float duration, Vector2 mouth, Vector2 landing, float radial,
            bool heavy, Mesh shape)
        {
            var tr = Render(heavy ? "Falling fractured arch voussoir" : "Loose fractured chips",transform,shape,_stone).transform;
            // Variant shapes are centred; the swept radius is slightly smaller than the longest chipped corner.
            var from = _source + new Vector3(mouth.x, heavy ? -.016f*index : -.021f-(index%3)*.035f, mouth.y);
            var target = transform.TransformPoint(new Vector3(landing.x,0f,landing.y));
            float floor = transform.position.y;
            if (TryFloor(target,out float surface)) floor = surface;
            var to = transform.InverseTransformPoint(new Vector3(target.x,floor,target.z));
            to.y += radial*.64f;
            _fragments[index] = new Fragment {
                Node=tr, From=from, To=to, At=at, Duration=duration, Heavy=heavy,
                Radius=radial*.84f, Size=new Vector3(radial*(1.71f+(index%3)*.20f),radial*1.52f,radial*1.86f),
                Spin=new Vector3(190f+(index%3)*44f,82f+index*17f,(index%2==0?1f:-1f)*234f),
                RestAngles=heavy ? new Vector3(index==5?7f:-14f, index*37f, index==7?17f:-8f) : Vector3.zero
            };
            // The very stones that fall are present as fractured masonry, touching the rib until release.
            if (heavy)
            {
                tr.localPosition=from;
                tr.localRotation=Quaternion.Euler(_fragments[index].RestAngles);
                tr.localScale=_fragments[index].Size;
            }
            else tr.gameObject.SetActive(false);
        }

        void BuildDust()
        {
            var faces = new int[Motes * 24];
            var uv = new Vector2[_dustPoints.Length];
            for(int i=0;i<Motes*2;i++)
            {
                int a=i*4,t=i*12;
                faces[t]=a;faces[t+1]=a+1;faces[t+2]=a+2;
                faces[t+3]=a;faces[t+4]=a+2;faces[t+5]=a+3;
                faces[t+6]=a;faces[t+7]=a+2;faces[t+8]=a+1;
                faces[t+9]=a;faces[t+10]=a+3;faces[t+11]=a+2;
                uv[a]=Vector2.zero;uv[a+1]=Vector2.right;uv[a+2]=Vector2.one;uv[a+3]=Vector2.up;
            }
            _dust = new Mesh{name="Ruins collapse · one pooled dust mesh"};
            _dust.MarkDynamic();
            _owned.Add(_dust);
            _dust.vertices = _dustPoints;
            _dust.colors32 = _dustColors;
            _dust.uv = uv;
            _dust.triangles = faces;
            _dust.bounds = new Bounds(Vector3.up*1.8f,new Vector3(4.5f,4.6f,4.5f));
            var overlay = GameAssets.I != null && GameAssets.I.overlay != null ? GameAssets.I.overlay : _stone;
            _dustRenderer = Render("Dust from the vaulted stone and impact",transform,_dust,overlay);
            _dustRenderer.enabled = false;
        }

        void LateUpdate()
        {
            var dungeon = DungeonManager.I;
            var p = PlayerRig.I;
            float dt = DTime.Delta;
            if(!Ready || State==Phase.Spent) return;
            if(dt<=0f || dungeon==null || !dungeon.InDungeon || dungeon.Level!=2 || dungeon.WorldRoot!=_world ||
               Hazard.Paused)
            { _hadCapsule=false; return; }

            bool canSense = p!=null && !p.Health.IsDead && Fader.I?.Busy!=true;
            if (State==Phase.Armed && (!canSense || (p.Feet-transform.position).sqrMagnitude>64f))
            { _hadCapsule=false; _plateDown=false; return; }
            Capsule body=default;
            bool hasBody = canSense && ReadPlayer(p,out body);
            if (State==Phase.Armed)
            {
                if (!hasBody) { _hadCapsule=false; _plateDown=false; return; }
                var feet = transform.InverseTransformPoint(body.Feet);
                bool inside = Mathf.Abs(feet.x) <= PlateHalfWidth+HorizontalPad &&
                              Mathf.Abs(feet.z) <= PlateHalfLength+HorizontalPad &&
                              feet.y >= -.11f && feet.y <= .20f;
                if (inside && !_plateDown && !p.Health.EntryProtected)
                {
                    State=Phase.Warning; Elapsed=0f; ArmCount++;
                    _canHit=true;
                    _dustRenderer.enabled=true;
                    Sfx.Play(SfxId.Hit,transform.position,.42f);
                    Sfx.Play(SfxId.Ruin,ReleasePosition,.64f);
                    Hints.Show("Кладка трещит! Отойди от просевшей плиты",HintPri.Danger,WarningSeconds);
                }
                _plateDown = inside && !p.Health.EntryProtected;
                _lastCapsule=body; _hadCapsule=true;
                return;
            }

            float before = Elapsed;
            Elapsed += dt;
            _plate.localPosition = Vector3.up * Mathf.Lerp(.030f,-.008f,Mathf.SmoothStep(0f,1f,Elapsed/.115f));
            if (before < .81f && Elapsed >= .81f) Sfx.Play(SfxId.Hit,ReleasePosition,.62f);
            if(State==Phase.Warning && Elapsed>=WarningSeconds)
            {
                State=Phase.Falling; CollapseCount++;
                Sfx.Play(SfxId.Ruin,ReleasePosition,.83f);
            }

            var oldBody = _hadCapsule ? _lastCapsule : body;
            for(int i=0;i<_fragments.Length;i++)
            {
                var f = _fragments[i];
                float age = Elapsed - f.At;
                if(age<0f) continue;
                if(f.Heavy && _canHit && hasBody && !p.Health.EntryProtected &&
                   SweepTouchesPlayer(f,before,Elapsed,oldBody,body))
                {
                    _canHit=false; // One hit for this entire collapse, even if several fragments overlap.
                    float hp=p.Health.HP;
                    p.Health.Damage(Dmg.TrapRockfall,DamageName);
                    if (p.Health.HP < hp) { HitCount++; FirstDamageAt=Elapsed; }
                }
                if(age >= f.Duration+.78f)
                { if(f.Node.gameObject.activeSelf) f.Node.gameObject.SetActive(false); continue; }
                if(!f.Node.gameObject.activeSelf) f.Node.gameObject.SetActive(true);
                f.Node.localPosition = Position(f,Elapsed);
                float settle=Mathf.Clamp01((age-f.Duration)/.14f);
                f.Node.localRotation=Quaternion.Euler(f.RestAngles+f.Spin*(Mathf.Min(age,f.Duration)+settle*.065f));
                float fade=1f-Mathf.SmoothStep(0f,1f,(age-f.Duration-.39f)/.38f);
                f.Node.localScale=f.Size*fade;
            }

            if(!_impactPlayed && Elapsed >= WarningSeconds+.292f)
            {
                _impactPlayed=true;
                Sfx.Play(SfxId.Strike,transform.position,.76f);
            }
            UpdateDust(Elapsed);
            _lastCapsule=body; _hadCapsule=hasBody;
            if(Elapsed>=FinishAge)
            {
                State=Phase.Spent;
                _dustRenderer.enabled=false;
                foreach(var f in _fragments) if(f.Node.gameObject.activeSelf) f.Node.gameObject.SetActive(false);
            }
        }

        static Vector3 Position(Fragment f, float age)
        {
            float t=Mathf.Clamp01((age-f.At)/f.Duration);
            var p=Vector3.Lerp(f.From,f.To,t);
            // Falling accelerates; the last tiny settling motion is visual only.
            p.y=Mathf.Lerp(f.From.y,f.To.y,.42f*t+.58f*t*t);
            if(!f.Heavy && t>=1f)
            {
                float u=Mathf.Clamp01((age-f.At-f.Duration)/.13f);
                p.y+=Mathf.Sin(u*Mathf.PI)*.029f*(1-u);
            }
            return p;
        }

        static bool ReadPlayer(PlayerRig player,out Capsule cap)
        {
            cap=default;
            var c=player.CollisionCapsule;
            if(c==null || !c.enabled) return false;
            float span=Mathf.Max(0f,c.height*.5f-c.radius);
            cap.Bottom=c.transform.TransformPoint(c.center-Vector3.up*span);
            cap.Top=c.transform.TransformPoint(c.center+Vector3.up*span);
            cap.Feet=player.Feet;
            var scale=c.transform.lossyScale;
            cap.Radius=c.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            return true;
        }

        bool SweepTouchesPlayer(Fragment f,float from,float to,Capsule oldBody,Capsule newBody)
        {
            float begin=Mathf.Max(f.At,from), end=Mathf.Min(f.At+f.Duration,to);
            if(end<begin || to<=from) return false;
            float radius=f.Radius+Mathf.Max(oldBody.Radius,newBody.Radius);
            for(int i=0;i<4;i++)
            {
                float a=Mathf.Lerp(begin,end,i/4f), b=Mathf.Lerp(begin,end,(i+1)/4f);
                float ta=(a-from)/(to-from), tb=(b-from)/(to-from), midpoint=(ta+tb)*.5f;
                var bottom=Vector3.Lerp(oldBody.Bottom,newBody.Bottom,midpoint);
                var top=Vector3.Lerp(oldBody.Top,newBody.Top,midpoint);
                // Sweep the actual stone path in player-relative coordinates, including locomotion.
                var offsetA=bottom-Vector3.Lerp(oldBody.Bottom,newBody.Bottom,ta);
                var offsetB=bottom-Vector3.Lerp(oldBody.Bottom,newBody.Bottom,tb);
                var p0=transform.TransformPoint(Position(f,a))+offsetA;
                var p1=transform.TransformPoint(Position(f,b))+offsetB;
                if(SegmentSq(p0,p1,bottom,top) <= radius*radius) return true;
            }
            return false;
        }

        static float SegmentSq(Vector3 first,Vector3 last,Vector3 bottom,Vector3 top)
        {
            var a=last-first; var b=top-bottom; var offset=first-bottom;
            float aa=Vector3.Dot(a,a), bb=Vector3.Dot(b,b), ab=Vector3.Dot(a,b);
            float ar=Vector3.Dot(a,offset), br=Vector3.Dot(b,offset);
            const float e=.000001f;
            float u,v;
            if(aa<=e && bb<=e) return offset.sqrMagnitude;
            if(aa<=e){u=0f;v=Mathf.Clamp01(br/bb);}
            else if(bb<=e){v=0f;u=Mathf.Clamp01(-ar/aa);}
            else
            {
                float det=aa*bb-ab*ab;
                u=det>e?Mathf.Clamp01((ab*br-ar*bb)/det):0f;
                v=(ab*u+br)/bb;
                if(v<0f){v=0f;u=Mathf.Clamp01(-ar/aa);}
                else if(v>1f){v=1f;u=Mathf.Clamp01((ab-ar)/aa);}
            }
            return (first+a*u-bottom-b*v).sqrMagnitude;
        }

        void UpdateDust(float age)
        {
            for(int i=0;i<Motes;i++)
            {
                float angle=i*2.399963f;
                var outwards=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                float t=age-((i*5)%Motes)*.092f-.067f;
                float life=.45f+(i%4)*.068f;
                float u=Mathf.Clamp01(t/life);
                bool doImpact=age >= WarningSeconds+.29f;
                if(doImpact)
                {
                    t=age-(WarningSeconds+.29f)-(i%5)*.032f;
                    life=.44f+(i%4)*.072f;u=Mathf.Clamp01(t/life);
                }
                bool live=t>=0f && t<life;
                float weight=live ? Mathf.Sin(u*Mathf.PI)*.40f : 0f;
                var at=doImpact?
                    outwards*Mathf.Lerp(.16f,1.36f,u)+Vector3.up*(.105f+.38f*Mathf.Sin(u*Mathf.PI*.85f)):
                    _source + outwards*(.086f+(i%4)*.111f+u*.44f)+Vector3.down*(.26f+1.65f*u*u);
                float w=live? Mathf.Lerp(.038f,.136f,u)*(doImpact?1.57f:1f) : 0f;
                var alpha=(byte)Mathf.Clamp(weight*255f,0f,255f);
                var col=doImpact ? new Color32(167,142,107,alpha) : new Color32(189,169,128,alpha);
                DustQuad(i*8,at,outwards*w,Vector3.up*(w*.76f),col);
                DustQuad(i*8+4,at,Vector3.Cross(outwards,Vector3.up)*w,Vector3.up*(w*.70f),col);
            }
            _dust.SetVertices(_dustPoints);
            _dust.colors32=_dustColors;
            _dust.bounds=new Bounds(Vector3.up*1.8f,new Vector3(4.5f,4.6f,4.5f));
        }

        void DustQuad(int i,Vector3 c,Vector3 x,Vector3 y,Color32 tint)
        {
            _dustPoints[i]=c-x-y*.67f; _dustPoints[i+1]=c+x-y;
            _dustPoints[i+2]=c+x*.78f+y*.72f; _dustPoints[i+3]=c-x*.65f+y;
            _dustColors[i]=_dustColors[i+1]=_dustColors[i+2]=_dustColors[i+3]=tint;
        }

        Mesh HeldMesh(Shape s,string label)
        {
            var m = new Mesh{name=label};
            m.SetVertices(s.Vertices);
            m.SetUVs(0,s.Uv);
            m.SetTriangles(s.Triangles,0,true);
            m.RecalculateNormals();
            _owned.Add(m);
            return m;
        }

        static MeshRenderer Render(string label,Transform parent,Mesh mesh,Material mat,Color? tint=null)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            if(tint.HasValue) Prim.SetColor(r,tint.Value);
            return r;
        }

        void OnDestroy()
        {
            foreach(var m in _owned) if(m!=null) Destroy(m);
        }

        sealed class Shape
        {
            internal readonly List<Vector3> Vertices=new List<Vector3>();
            internal readonly List<Vector2> Uv=new List<Vector2>();
            internal readonly List<int> Triangles=new List<int>();

            internal void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
            {
                Vector3 n=Vector3.Cross(b-a,c-a);
                if(n.sqrMagnitude<.00000001f) return;
                if(Vector3.Dot(n,outward)<0f){var p=b;b=c;c=p;n=-n;}
                Vector3 an=new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));
                Vector2 Map(Vector3 p)=> an.y>an.x && an.y>an.z ?
                    new Vector2(p.x*.88f,p.z*.88f):an.x>an.z?new Vector2(p.z*.88f,p.y*.84f):new Vector2(p.x*.88f,p.y*.84f);
                int i=Vertices.Count;
                Vertices.Add(a);Vertices.Add(b);Vertices.Add(c);
                Uv.Add(Map(a));Uv.Add(Map(b));Uv.Add(Map(c));
                Triangles.Add(i);Triangles.Add(i+1);Triangles.Add(i+2);
            }

            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outwards)
            { Tri(a,b,c,outwards);Tri(a,c,d,outwards); }

            internal void Ribbon(Vector3 a,Vector3 b,Vector3 normal,float width)
            {
                var side=Vector3.Cross((b-a).normalized,normal)*width*.5f;
                Quad(a-side,a+side,b+side*.78f,b-side*.84f,normal);
            }

            internal void Prism(Vector3 a,Vector3 b,float halfWidth,float halfHeight,int seed)
            {
                var axis=(b-a).normalized;
                if(axis.sqrMagnitude<.001f)return;
                var side=Vector3.Cross(axis,Vector3.up).normalized;
                if(side.sqrMagnitude<.1f)side=Vector3.right;
                var up=Vector3.Cross(side,axis).normalized;
                Vector3 Outer(int j,float t)
                {
                    float angle=(j+.5f)*Mathf.PI/4f;
                    float ragged=.92f+.08f*Mathf.Sin(j*2.93f+seed*.83f+t*1.3f);
                    return side*(halfWidth*Mathf.Cos(angle)*1.12f*ragged)+up*(halfHeight*Mathf.Sin(angle)*1.11f*ragged);
                }
                for(int j=0;j<8;j++)
                {
                    int k=(j+1)%8;
                    var sa=Outer(j,0f); var sb=Outer(k,0f); var ea=Outer(j,1f);var eb=Outer(k,1f);
                    var outwards=sa+sb+ea+eb;
                    Quad(a+sa,a+sb,b+eb,b+ea,outwards);
                    Tri(a,a+sa,a+sb,-axis);
                    Tri(b,b+ea,b+eb,axis);
                }
            }

            internal void Chip(int seed)
            {
                Vector3 P(int j,int ring)
                {
                    float t=(j+seed*.17f)*Mathf.PI/3f;
                    float r=(ring==0?.38f:.50f)*(.81f+.18f*Mathf.Sin(j*5.31f+seed+ring*1.82f));
                    float y=(ring==0?-.41f:.28f)+.13f*Mathf.Sin(j*2.07f+seed*.31f+ring*.83f);
                    return new Vector3(Mathf.Cos(t)*r + (ring==1?.076f:-.071f),y,Mathf.Sin(t)*r);
                }
                var head=new Vector3(-.077f,.472f,.096f);
                var basePoint=new Vector3(.058f,-.44f,-.047f);
                for (int j=0;j<6;j++)
                {
                    int k=(j+1)%6;
                    var a=P(j,0); var b=P(k,0);var c=P(k,1);var d=P(j,1);
                    var dir=new Vector3(a.x+b.x+c.x+d.x,0f,a.z+b.z+c.z+d.z);
                    Quad(a,b,c,d,dir);
                    Tri(head,d,c,Vector3.up+dir*.36f);
                    Tri(basePoint,b,a,Vector3.down+dir*.28f);
                }
            }
        }
    }
}
