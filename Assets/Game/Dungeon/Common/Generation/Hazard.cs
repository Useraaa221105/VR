using System;
using UnityEngine;
namespace Podz
{
    public partial class Hazard : MonoBehaviour
    {
        [SerializeField] Renderer _r;
        [SerializeField] Color _c;
        [SerializeField] float _radius, _dmg, _t, _period;
        [SerializeField] string _name;
        Status? _status;
        [SerializeField, HideInInspector] bool _savedState, _hasStatus;
        [SerializeField, HideInInspector] Status _savedStatus;
#if UNITY_EDITOR
        public void PrepareSavedState() { _savedState=true;_hasStatus=_status.HasValue;if(_hasStatus)_savedStatus=_status.Value; }
#endif
        void Start() { if(!_savedState)return;_status=_hasStatus?(Status?)_savedStatus:null;_period=UnityEngine.Random.Range(4f,6f);_t=UnityEngine.Random.Range(0f,Mathf.Max(0f,_period-1.2f)); }
        bool _struck, _damagedCycle, _effectStarted;
        bool _warningSoundPending;
        float _warningRetryAt, _strikeRetryAt, _strikeRetryUntil;
        [SerializeField] Transform _vis; Vector3 _visRest;
        public static readonly System.Collections.Generic.List<Hazard> All = new System.Collections.Generic.List<Hazard>();
        public static int Strikes, PlayerHits;
        public static string LastHitName;
        public string Name => _name;
        public float Radius => _radius;
        internal bool UsesSavedVisual => _usesSavedVisual;
        public bool Warning => _t >= _period - 1.2f && _t < _period;
        /// <summary>Автотест: сразу перейти к предупреждению (через 1,2 с — удар).</summary>
        public void DebugTrigger() { _t = Mathf.Max(0f, _period - 1.201f); _struck = _damagedCycle = _effectStarted = false; _forced = true; }
        /// <summary>Автотест: остановить все ловушки, чтобы не мешали проверке монстров.</summary>
        public static bool Paused;
        bool _forced, _usesSavedVisual;
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Strikes = 0; PlayerHits = 0; LastHitName = null; Paused = false; }

        /// <summary>Внешний вид ловушки по названию: сталактит, споры, лозы, камни, маятник, дротики, решётка, кислота.</summary>
        void BuildVisual()
        {
            var t = transform;
            if (_name.Contains("сталактит") || _name.Contains("камнепад"))
            {
                var g = new GameObject("Drop"); g.transform.SetParent(t, false); g.transform.localPosition = Vector3.up * 3.2f;
                if (_name.Contains("сталактит"))
                    for (int i = 0; i < 3; i++) Prim.Part(PrimitiveType.Cylinder, "Stalactite", g.transform, new Vector3((i - 1) * 0.3f, -0.3f - (i % 2) * 0.15f, (i % 2) * 0.2f), new Vector3(0.18f - i * 0.03f, 0.7f, 0.18f), new Color(0.45f, 0.55f, 0.6f));
                else
                    for (int i = 0; i < 4; i++)
                    {
                        SampleRock(out var position, out var scale);
                        Prim.Sphere("Rock", g.transform, position, scale, new Color(0.45f, 0.42f, 0.35f));
                    }
                _vis = g.transform;
            }
            else if (_name.Contains("спор"))
            {
                Prim.Cyl("Stem", t, new Vector3(0, 0.3f, 0), new Vector3(0.15f, 0.6f, 0.15f), new Color(0.9f, 0.85f, 0.6f));
                var cap = Prim.Sphere("Cap", t, new Vector3(0, 0.62f, 0), new Vector3(0.6f, 0.3f, 0.6f), new Color(0.95f, 0.8f, 0.2f));
                Prim.Glow(cap, new Color(0.6f, 0.5f, 0.05f));
                _vis = cap.transform;
            }
            else if (_name.Contains("лоз"))
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Prim.Cyl("Vine", t, new Vector3(Mathf.Cos(a) * _radius * 0.6f, 0.05f, Mathf.Sin(a) * _radius * 0.6f), new Vector3(0.08f, _radius * 1.1f, 0.08f), new Color(0.2f, 0.5f, 0.15f), new Vector3(90, i * 60f + 90f, 0));
                }
            }
            else if (_name.Contains("маятник"))
            {
                var pivot = new GameObject("Pendulum"); pivot.transform.SetParent(t, false); pivot.transform.localPosition = Vector3.up * 3.4f;
                Prim.Cyl("Rod", pivot.transform, new Vector3(0, -1.3f, 0), new Vector3(0.06f, 2.6f, 0.06f), new Color(0.4f, 0.4f, 0.42f));
                Prim.Part(PrimitiveType.Cylinder, "Blade", pivot.transform, new Vector3(0, -2.7f, 0), new Vector3(1.1f, 0.06f, 0.4f), new Color(0.8f, 0.8f, 0.85f), new Vector3(0, 0, 0));
                _vis = pivot.transform;
            }
            else if (_name.Contains("дротик"))
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var wall = Prim.Part(PrimitiveType.Cube, "DartBox", t, new Vector3(s * (_radius + 0.2f), 1.2f, 0), new Vector3(0.2f, 0.4f, 0.6f), new Color(0.3f, 0.28f, 0.26f));
                    for (int i = 0; i < 3; i++) Prim.Glow(Prim.Sphere("Hole", wall.transform.parent, new Vector3(s * (_radius + 0.09f), 1.2f, -0.18f + i * 0.18f), Vector3.one * 0.06f, Color.black), new Color(0.6f, 0.1f, 0f));
                }
                Prim.Part(PrimitiveType.Cube, "Plate", t, new Vector3(0, 0.02f, 0), new Vector3(0.6f, 0.03f, 0.6f), new Color(0.45f, 0.4f, 0.35f));
            }
            else if (_name.Contains("решётк"))
            {
                for (int i = -2; i <= 2; i++)
                {
                    Prim.Part(PrimitiveType.Cube, "Bar", t, new Vector3(i * _radius * 0.35f, 0.03f, 0), new Vector3(0.06f, 0.05f, _radius * 1.6f), new Color(0.2f, 0.18f, 0.17f));
                    Prim.Part(PrimitiveType.Cube, "Bar", t, new Vector3(0, 0.03f, i * _radius * 0.35f), new Vector3(_radius * 1.6f, 0.05f, 0.06f), new Color(0.2f, 0.18f, 0.17f));
                }
            }
            else if (_name.Contains("кислот"))
            {
                var g = new GameObject("Drip"); g.transform.SetParent(t, false); g.transform.localPosition = Vector3.up * 3.3f;
                Prim.Glow(Prim.Sphere("Drop", g.transform, Vector3.zero, Vector3.one * 0.18f, new Color(0.4f, 1f, 0.6f)), new Color(0.2f, 0.8f, 0.3f));
                _vis = g.transform;
            }
            if (_vis != null) _visRest = _vis.localPosition;
            var label = Prim.Text(t, Vector3.up * 0.25f, "! " + _name + " !", 0.06f, new Color(1f, 0.85f, 0.4f, 0.9f));
            label.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }

        /// <summary>Оформление сталактита только −1; цикл, предупреждение и урон неизменны.</summary>
        public void UpperCaveStoneVisual(float ceilingHeight) {
            if(_vis==null || !_name.Contains("сталактит"))return;
            if (_usesSavedVisual)
            {
                _vis.localPosition = Vector3.up * ceilingHeight;
                _visRest = _vis.localPosition;
                return;
            }
            foreach(var r in _vis.GetComponentsInChildren<Renderer>())r.enabled=false;
            _vis.localPosition=Vector3.up*ceilingHeight;_visRest=_vis.localPosition;
            CavePrototype.Stalactite(_vis,Vector3.zero,.8f,81);
        }
        /// <summary>Только визуальная замена ловушек руин −2, без изменения урона/таймингов.</summary>
        public void RuinsVisual(float ceilingHeight) {
            if(_name.Contains("камнепад") && _vis!=null){
                _vis.localPosition=Vector3.up*(ceilingHeight+.05f);_visRest=_vis.localPosition;
                foreach(var r in _vis.GetComponentsInChildren<Renderer>()){r.sharedMaterial=OvergrownRuins.Stone;r.SetPropertyBlock(null);}
            }
            if(_name.Contains("лоз") && !_usesSavedVisual){
                foreach(var r in GetComponentsInChildren<Renderer>())if(r.name=="Vine")r.enabled=false;
                OvergrownRuins.ThreatVines(transform);
            }
            if(_name.Contains("дротик"))foreach(var r in GetComponentsInChildren<Renderer>())if(r.name=="DartBox" || r.name=="Hole")r.enabled=false;
        }
        const float WarningDuration = 1.2f;
        const float SwingSeconds = .27f, DropSeconds = .23f, RecoverySeconds = .30f;
        bool IsPendulum => _name == "маятник";
        bool IsDrop => _name == "сталактит" || _name == "камнепад" || _name == "кислотная капля";

        float SwingAngle(float time)
        {
            float warnAt = _period - WarningDuration;
            if (time < warnAt) return 35f;
            if (time < _period) return Mathf.Lerp(35f, -35f, (time - warnAt) / WarningDuration);
            return Mathf.Lerp(-35f, 35f, Mathf.Clamp01((time - _period) / SwingSeconds));
        }

        // The moving crescent crosses the original attack height after the full warning.
        // Contact is evaluated against the actual player capsule, once per sweep.
        void AnimateVisual()
        {
            if (_vis == null) return;
            float warnAt = _period - WarningDuration;
            if (IsPendulum)
                _vis.localRotation = Quaternion.Euler(0, 0, SwingAngle(_t));
            else if (_name.Contains("спор"))
                _vis.localScale = Vector3.one * (_t >= warnAt ? 1f + Mathf.PingPong(_t * 4f, .25f) : 1f);
            else if (IsDrop)
            {
                var p = _visRest;
                if (_t >= warnAt && _t < _period)
                    p += Vector3.right * Mathf.Sin(_t * 40f) * .03f;
                if (_t >= _period)
                {
                    // The authored stalactite tapers .8 m below its suspension point.
                    float landing = _name == "сталактит" ? .8f : _name == "камнепад" ? .42f : .10f;
                    float k = Mathf.Clamp01((_t - _period) / DropSeconds);
                    p.y = Mathf.Lerp(_visRest.y, landing, .42f*k + .58f*k*k);
                }
                _vis.localPosition = p;
                _vis.gameObject.SetActive(_t <= _period + DropSeconds + .025f);
            }
        }

        static float SegmentDistanceSq(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var u=b-a; var v=d-c; var w=a-c;
            float aa=Vector3.Dot(u,u), bb=Vector3.Dot(v,v), ab=Vector3.Dot(u,v);
            float ar=Vector3.Dot(u,w), br=Vector3.Dot(v,w);
            const float eps=.000001f;
            float x,y;
            if(aa<=eps && bb<=eps) return w.sqrMagnitude;
            if(aa<=eps){x=0f;y=Mathf.Clamp01(br/bb);}
            else if(bb<=eps){y=0f;x=Mathf.Clamp01(-ar/aa);}
            else
            {
                float det=aa*bb-ab*ab;
                x=det>eps?Mathf.Clamp01((ab*br-ar*bb)/det):0f;
                y=(ab*x+br)/bb;
                if(y<0f){y=0f;x=Mathf.Clamp01(-ar/aa);}
                else if(y>1f){y=1f;x=Mathf.Clamp01((ab-ar)/aa);}
            }
            return (a+u*x-c-v*y).sqrMagnitude;
        }

        Vector3 BladePoint(float swing, float arc)
        {
            // Midline of the visible crescent in Hazard.PeriodArt.InstallPeriodArt.
            // Its radii .32-.729 correspond to centre .5245 +/- .2045 m;
            // the same mesh is parented to the moving pivot.
            var p = _periodInstalled
                ? new Vector3(Mathf.Sin(arc)*.5245f,-2.36f-Mathf.Cos(arc)*.5245f,0f)
                : new Vector3(arc*.50f,-2.7f,0f);
            return _vis.parent.TransformPoint(_vis.localPosition + Quaternion.Euler(0,0,swing)*Vector3.Scale(p,_vis.localScale));
        }

        bool SwingTouchesPlayer(float before, float now, PlayerRig rig)
        {
            var capsule = rig.CollisionCapsule;
            if (_vis == null || capsule == null || !capsule.enabled) return false;
            float first = Mathf.Max(before, _period), last = Mathf.Min(now, _period+SwingSeconds);
            if (last < first) return false;
            float span = Mathf.Max(0f, capsule.height*.5f-capsule.radius);
            var bottom = capsule.transform.TransformPoint(capsule.center - Vector3.up*span);
            var top = capsule.transform.TransformPoint(capsule.center + Vector3.up*span);
            var size = capsule.transform.lossyScale;
            float bodyRadius = capsule.radius*Mathf.Max(Mathf.Abs(size.x),Mathf.Abs(size.z));
            float reach = bodyRadius + (_periodInstalled ? .215f : .21f);
            // Adaptive sweep angular steps (<=2.5 degrees), with a polyline
            // matching the actual crescent instead of the old circular feet test.
            float a0=SwingAngle(first),a1=SwingAngle(last);
            int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(a1-a0)/2.5f));
            for(int i=0;i<=steps;i++)
            {
                float angle=Mathf.Lerp(a0,a1,i/(float)steps);
                var prev=BladePoint(angle,-1.04f);
                for(int k=1;k<=8;k++)
                {
                    var next=BladePoint(angle,Mathf.Lerp(-1.04f,1.04f,k/8f));
                    if(SegmentDistanceSq(prev,next,bottom,top)<=reach*reach) return true;
                    prev=next;
                }
            }
            return false;
        }

        bool InImpactZone(PlayerRig player)
        {
            var d = player.Feet - transform.position;
            // Grounded floor hazards do not hit a player walking on a level above.
            return Mathf.Abs(d.y) < .65f && d.x*d.x + d.z*d.z < _radius*_radius;
        }

        void StrikePlayer(PlayerRig rig)
        {
            if (_damagedCycle || rig.Health.IsDead || rig.Health.EntryProtected) return;
            _damagedCycle = true;
            float hp=rig.Health.HP;
            if (_dmg > 0f) rig.Health.Damage(_dmg, _name);
            if (_status.HasValue && !rig.Health.IsDead) rig.Health.Apply(_status.Value, 3f);
            if (rig.Health.HP < hp) { PlayerHits++; LastHitName = _name; }
        }

        // F1's original roof is deliberately hidden by the open-cavern art.
        // Reuse the existing stone mesh as a wall-bonded projection and
        // restore the moving stone only after finding an actual visible face.
        internal bool ConfigureCaveMount(Vector3 position,Vector3 outward,float distance,float anchorHeight)
        {
            if(_name!="сталактит"||_vis==null)return false;
            var stone=_vis.Find("StoneStalactite");
            if(stone==null||!stone.TryGetComponent<MeshFilter>(out var filter)||filter.sharedMesh==null||
                !stone.TryGetComponent<MeshRenderer>(out var render))return false;
            transform.position=position;
            _vis.localPosition=Vector3.up*anchorHeight;
            _visRest=_vis.localPosition;
            var support=new GameObject("Wall-bonded rock projection");
            support.transform.SetParent(transform,false);
            support.transform.localPosition=outward*(distance+.07f)+Vector3.up*(anchorHeight+.16f);
            support.transform.localRotation=Quaternion.FromToRotation(Vector3.down,-outward);
            float length=distance+.65f;
            support.transform.localScale=new Vector3(2.25f,length/.8f,2.25f);
            support.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
            var r=support.AddComponent<MeshRenderer>();r.sharedMaterial=render.sharedMaterial;
            r.shadowCastingMode=render.shadowCastingMode;r.receiveShadows=render.receiveShadows;
            var block=new MaterialPropertyBlock();render.GetPropertyBlock(block);r.SetPropertyBlock(block);
            render.enabled=true;
            return true;
        }

        // F3 placement supplies a tested wall normal and distance. No mesh is
        // created here: the fixed bracket reuses the authored pendulum rod.
        internal void ConfigureFortressMount(Quaternion orientation, float wallDistance)
        {
            transform.rotation = orientation;
            if (IsPendulum && _vis != null)
            {
                var rod = _vis.Find("Rod");
                if (rod == null || !rod.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null ||
                    !rod.TryGetComponent<MeshRenderer>(out var renderer)) return;
                var pivot=_vis.localPosition;
                var wall=pivot+Vector3.forward*(wallDistance+.035f);
                FixedRod("Wall-mounted iron suspension", pivot, wall, .16f);
                FixedRod("Diagonal iron suspension brace", pivot+Vector3.forward*.24f,wall-Vector3.up*.72f,.11f);
                FixedRod("Fixed pendulum axle", pivot-Vector3.right*.22f,pivot+Vector3.right*.22f,.22f);

                void FixedRod(string name, Vector3 a, Vector3 b, float width)
                {
                    var go=new GameObject(name);go.transform.SetParent(transform,false);
                    var delta=b-a;
                    go.transform.localPosition=(a+b)*.5f;
                    go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
                    var bounds=filter.sharedMesh.bounds.size;
                    go.transform.localScale=new Vector3(width/Mathf.Max(.001f,bounds.x),delta.magnitude/Mathf.Max(.001f,bounds.y),width/Mathf.Max(.001f,bounds.z));
                    go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                    var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=renderer.sharedMaterials;
                    r.shadowCastingMode=renderer.shadowCastingMode;r.receiveShadows=renderer.receiveShadows;
                    var props=new MaterialPropertyBlock();renderer.GetPropertyBlock(props);r.SetPropertyBlock(props);
                }
            }
            else if (_name=="дротики")
            {
                // Local +X faces the verified wall. Keep the old plate and the
                // real side emitter; do not leave its unsupported opposite twin.
                _dartWallDistance=wallDistance;
                float shift=wallDistance-_radius-.30f;
                foreach(var r in GetComponentsInChildren<Renderer>(true))
                {
                    if(r.name!="DartBox" && r.name!="Hole") continue;
                    var local=transform.InverseTransformPoint(r.transform.position);
                    if(local.x<0f){r.enabled=false;continue;}
                    local.x += shift;
                    r.transform.position=transform.TransformPoint(local);
                }
            }
        }

        static void SampleRock(out Vector3 position, out Vector3 scale)
        {
            position = new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f), -0.2f, UnityEngine.Random.Range(-0.5f, 0.5f));
            scale = Vector3.one * UnityEngine.Random.Range(0.25f, 0.4f);
        }

        public static Hazard Create(Transform parent, Vector3 worldPos, string name, Color c, float radius, float dmg, Status? status = null)
        {
            var assets = SavedDungeonAssets.Active;
            var recipe = name switch
            {
                "споры" => assets?.CaveSpores,
                "споровый гриб" => assets?.RuinsSpores,
                "сталактит" when DungeonManager.I != null && DungeonManager.I.Level == 1 => assets?.CaveStalactite,
                "лозы" => assets?.RuinsVines,
                "камнепад" => assets?.RuinsRockfall,
                "дротики" when DungeonManager.I != null && DungeonManager.I.Level == 2 => assets?.RuinsDarts,
                "кислотная капля" => assets?.CaveAcid,
                "дротики" when DungeonManager.I != null && DungeonManager.I.Level == 3 => assets?.FortressDarts,
                "маятник" => assets?.FortressPendulum,
                "огненная решётка" => assets?.FortressFireGrate,
                _ => null
            };
            var prefab = recipe != null ? recipe.LastPrefab : null;
            var template = prefab != null ? prefab.GetComponentInChildren<Hazard>() : null;
            if (template != null && Mathf.Approximately(template._radius, radius) && template._dmg == dmg &&
                template._hasStatus == status.HasValue && (!status.HasValue || template._savedStatus == status.Value))
            {
                var root = Instantiate(prefab, worldPos, Quaternion.identity, parent);
                var saved = root.GetComponentInChildren<Hazard>();
                saved._name = name;
                saved._c = c;
                saved._status = status;
                saved._savedState = false;
                saved._usesSavedVisual = true;
                SavedDungeonAssets.RestoreText(saved.gameObject);
                saved._period = UnityEngine.Random.Range(4f, 6f);
                saved._t = UnityEngine.Random.Range(0f, saved._period - 1.2f);
                if (saved._vis != null)
                {
                    if (name == "камнепад")
                    {
                        saved._vis.localPosition = Vector3.up * 3.2f;
                        var rocks = Array.FindAll(saved._vis.GetComponentsInChildren<Transform>(true),
                            part => part.parent == saved._vis && part.name == "Rock");
                        for (int i = 0; i < 4; i++)
                        {
                            SampleRock(out var position, out var scale);
                            if (i >= rocks.Length) continue;
                            rocks[i].localPosition = position;
                            rocks[i].localScale = scale;
                        }
                    }
                    saved._visRest = saved._vis.localPosition;
                }
                var ring = saved.GetComponentInChildren<GlowRing>();
                if (ring != null) ring.RandomizePhase();
                return saved;
            }
            var go = new GameObject("Hazard_" + name);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var h = go.AddComponent<Hazard>();
            h._name = name; h._c = c; h._radius = radius; h._dmg = dmg; h._status = status;
            h._r = FX.Disc(go.transform, Vector3.up * 0.015f, radius, c * 0.5f).GetComponent<Renderer>();
            h._period = UnityEngine.Random.Range(4f, 6f);
            h._t = UnityEngine.Random.Range(0f, h._period - 1.2f);
            h.BuildVisual();
            GlowRing.Create(go.transform, worldPos, radius + 0.06f, c, RingKind.Trap); // исправление 5: красно-жёлтая «опасная» кайма
            return h;
        }

        void Update()
        {
            float dt = DTime.Delta;
            var player = PlayerRig.I;
            if (dt <= 0 || player == null) return;
            if ((player.Feet-transform.position).sqrMagnitude>400f) return;
            if (Paused && !_forced) return;
            // A simultaneous distant impact can also occupy the shared strike
            // sound throttle. Allow one successful retry within the impact tail.
            if (_strikeRetryUntil > 0f)
            {
                if (Time.unscaledTime > _strikeRetryUntil) _strikeRetryUntil = 0f;
                else if (Time.unscaledTime >= _strikeRetryAt)
                {
                    int played = Sfx.PlayedTotal;
                    Sfx.Play(SfxId.Strike, transform.position);
                    if (Sfx.PlayedTotal != played) _strikeRetryUntil = 0f;
                    else _strikeRetryAt = Time.unscaledTime + .06f;
                }
            }

            float before = _t;
            _t += dt;
            float armAt=_period-WarningDuration;
            // A real pressure plate stays armed after cooldown until stepped
            // on. This retains repeated-cycle damage but not invisible firing.
            if(IsDarts&&!_forced&&before<armAt&&_t>=armAt&&(!PlatePressed(player)||player.Health.EntryProtected))
                _t=armAt-.001f;
            var dungeon = DungeonManager.I;
            if (dungeon != null && dungeon.Level>=1 && dungeon.Level<=3 && GameAssets.I != null)
                UpdatePeriodArt(dungeon.Level);

            float warnAt = _period - WarningDuration;
            // Sfx deduplicates a clip globally for 50 ms. A distant trap can
            // suppress the warning for this trap in the same interval.
            // Retry only this pending warning, while the actual warning is active.
            if (before < warnAt && _t >= warnAt)
            {
                _warningSoundPending = true;
                _warningRetryAt = Time.unscaledTime;
            }
            if (_t < warnAt || _t >= _period) _warningSoundPending = false;
            if (_warningSoundPending && Time.unscaledTime >= _warningRetryAt)
            {
                int played = Sfx.PlayedTotal;
                Sfx.Play(SfxId.Warn, transform.position, .5f);
                _warningSoundPending = Sfx.PlayedTotal == played;
                _warningRetryAt = Time.unscaledTime + .06f;
            }
            if (_t < warnAt)
            {
                _struck = _damagedCycle = _effectStarted = false;
                if (_r != null && _r.enabled) Prim.SetColor(_r, _c*.5f);
            }
            else if (_t < _period && _r != null && _r.enabled)
                Prim.SetColor(_r, _c, _c*(Mathf.PingPong(_t*6f,1f)*2f));

            AnimateVisual();
            UpdateContactArt(player,dt);
            if(_t>=_period&&!_effectStarted)
            {
                _effectStarted=true;
                BeginContactArt();
            }

            // Visible spores/flames have a short rise before area damage; the
            // actual darts and pendulum instead use swept capsule contact.
            float strikeAt = _period + (IsDrop ? DropSeconds : IsCloudOrFire ? .07f : 0f);
            if (_t >= strikeAt && !_struck)
            {
                _struck = true;
                Strikes++;
                int played = Sfx.PlayedTotal;
                Sfx.Play(SfxId.Strike, transform.position);
                _strikeRetryUntil = Sfx.PlayedTotal == played ? Time.unscaledTime + .18f : 0f;
                _strikeRetryAt = Time.unscaledTime + .06f;
                if (_r != null && _r.enabled) Prim.SetColor(_r, Color.white, _c*4f);
                if (!IsPendulum && !IsDarts && InImpactZone(player)) StrikePlayer(player);
            }
            if (IsPendulum && !_damagedCycle && _t >= _period &&
                before <= _period + SwingSeconds && SwingTouchesPlayer(before,_t,player))
                StrikePlayer(player);
            if(IsDarts&&!_damagedCycle&&_t>=_period&&before<=_period+DartTravel&&DartsTouchPlayer(before,_t,player))
                StrikePlayer(player);

            if (_t > _period + RecoverySeconds)
            {
                _t=0f;
                _forced=_struck=_damagedCycle=_effectStarted=false;
                EndContactArt();
                if(_vis!=null)
                {
                    _vis.localPosition=_visRest;
                    _vis.gameObject.SetActive(true);
                    if(IsPendulum) _vis.localRotation=Quaternion.Euler(0,0,35f);
                }
            }
        }
    }
}
