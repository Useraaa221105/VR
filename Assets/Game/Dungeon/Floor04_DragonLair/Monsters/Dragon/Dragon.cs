using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Boss FSM: ground deck, bite, perch flight, three rain waves, landing and distinct two-hand finisher.</summary>
    public class Dragon : Monster
    {
        static readonly Vector3 HeadRest = new Vector3(0, 3.4f, 3.4f);
        static readonly Vector3 HeadLow = new Vector3(0, 1.7f, 4.2f); // throat collider centre at 1.35 m
        [SerializeField] Transform _head, _flame, _paw, _tail;
        [SerializeField] Renderer _throatR;
        Vector3 _pawRest, _tailRest;
        Collider[] _physical;
        int _phase = 1, _throatHits, _perch = -1, _wave;
        public int Phase => _phase;
        public int ThroatHits => _throatHits;
        public int TotalThroatHits => (_phase - 1) * 3 + _throatHits;
        public bool Airborne { get; private set; }
        public bool Vulnerable => State == "Последняя чешуя" || State == "Перегрев" || State == "Хвост пролетел" || State == "После посадки";
        public static bool AttackState(string s) => s == "Лапа: удар" || s == "Хвост: удар" || s == "Укус: замах" || s == "Укус" || s == "Разбег" || s == "Башня" || s == "Перелёт" || s == "Тень посадки" || s == "Снижение";
        public const float OverheatTime = 5f, TailOpenTime = 4f, LandingOpenTime = 4.5f;
        [SerializeField, Min(0)] float overheatTime = OverheatTime;
        [SerializeField, Min(0)] float tailOpenTime = TailOpenTime;
        [SerializeField, Min(0)] float landingOpenTime = LandingOpenTime;
        public const float BiteDamage = 25f, ShieldedBiteDamage = 5f, LandingDamage = 25f;
        [SerializeField, Min(0)] float biteDamage = BiteDamage;
        [SerializeField, Min(0)] float shieldedBiteDamage = ShieldedBiteDamage;
        [SerializeField, Min(0)] float landingDamage = LandingDamage;
        [SerializeField, Range(0f, Dmg.Max)] float pawDamage = Dmg.DragonPaw;
        [SerializeField, Range(0f, Dmg.Max)] float tailDamage = Dmg.DragonTail;
        [SerializeField, Range(0f, Dmg.Max)] float rainDamage = Dmg.DragonRain;
        [SerializeField, Range(0f, Dmg.Max)] float breathDamagePerSecond = Dmg.DragonBreathPerSec;
        float K => _phase >= 3 ? .8f : 1f;
        // VR preserves the fast third phase but leaves time for a head/body movement or a real shield lift.
        float PawWindup => (IsXR ? (_phase >= 3 ? .86f : .95f) : .8f * K) + .17f;
        float TailWindup => (IsXR ? (_phase >= 3 ? .96f : 1.04f) : K) + .14f;
        float BiteWindup => (IsXR ? (_phase >= 3 ? .78f : .88f) : .7f * K) + .20f;

        // Keep shared warning/impact clocks in sync; extend time, not damage or hit geometry.
        const float WindowGrace = .60f, RainWarningGrace = .32f, RainRecoveryGrace = .25f;
        float RainFlightStart => 1.29f * K + RainWarningGrace;
        float RainFlightDuration => .54f * K;
        float RainWaveEnd => RainFlightStart + RainFlightDuration + .15f * K + RainRecoveryGrace;
        float _breathIn, _breathBlocked;
        Vector3 _rainSource, _breathDir, _biteOrigin, _biteTarget, _biteStart, _biteEnd, _flightStart, _flightEnd, _landingPoint;
        [SerializeField, Min(.1f)] float groundRecovery=.95f;
        Vector3 pawTarget, flankTarget;
        bool tailDodged;
        float tailAim;
        BoxCollider tailBox, pawBox;
        Renderer mouthGlow;
        float flankSide=1, flankAge;
        int flankAttempt;
        const int Flames=17;
        Mesh fireMesh;
        readonly Vector3[] fireVertices=new Vector3[Flames*4];
        readonly RaycastHit[] fireHits=new RaycastHit[32];
        float redrawFire;
        void DrawBreath()
        {
            _flame.SetPositionAndRotation(Mouth,Quaternion.LookRotation(_breathDir));
            if(fireMesh==null){
                var original=_flame.GetComponentsInChildren<Renderer>(true);
                fireMesh=new Mesh{name="Языки огня"};fireMesh.MarkDynamic();
                var meshNode=new GameObject("Огненный конус");meshNode.transform.SetParent(_flame,false);
                meshNode.AddComponent<MeshFilter>().sharedMesh=fireMesh;
                var renderer=meshNode.AddComponent<MeshRenderer>();renderer.sharedMaterial=original[0].sharedMaterial;
                Prim.SetColor(renderer,new Color(1,.30f,.045f),new Color(.75f,.14f,.015f));
                foreach(var old in original)old.enabled=false;
                var triangles=new int[Flames*12];
                for(int i=0;i<Flames;i++){
                    int v=4*i;
                    int[] face={v,v+1,v+2,v,v+2,v+3,v+2,v+1,v,v+3,v+2,v};
                    face.CopyTo(triangles,i*12);
                }
                fireMesh.vertices=fireVertices;fireMesh.triangles=triangles;
            }
            if(DTime.Now<redrawFire)return;
            redrawFire=DTime.Now+.065f;
            float angle=(_phase>=3?27.5f:22f)*Mathf.Deg2Rad;
            for(int i=0;i<Flames;i++){
                float a=i*Mathf.PI*.25f;
                Vector3 radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                float spread=i==16?0:i<8?1:.48f;
                var local=(Vector3.forward+radial*(spread*Mathf.Tan(angle))).normalized;
                var direction=_flame.TransformDirection(local);
                float length=12;
                int count=Physics.RaycastNonAlloc(Mouth,direction,fireHits,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++){
                    var hit=fireHits[j];if(!hit.transform.IsChildOf(transform)&&!hit.transform.IsChildOf(P.transform))length=Mathf.Min(length,hit.distance);
                }
                var width=new Vector3(-radial.y,radial.x,0)*Mathf.Min(.42f,length*.1f);
                int v=4*i;fireVertices[v]=Vector3.zero;
                fireVertices[v+1]=local*(length*.62f)+width;
                fireVertices[v+2]=local*length;
                fireVertices[v+3]=local*(length*.49f)-width;
            }
            fireMesh.vertices=fireVertices;fireMesh.RecalculateNormals();fireMesh.RecalculateBounds();
        }
        bool ShieldInPath() => ShieldInPathFrom(Mouth);

        bool ShieldInPathFrom(Vector3 source)
        {
            if(!P.ShieldRaisedTowards(source))return false;
            var shield=P.Tools[ToolType.Shield].transform.position;
            var line=P.HeadPos-source;
            float along=Vector3.Dot(shield-source,line.normalized);
            return along>=0 && along<=line.magnitude+.12f && Vector3.Distance(shield,source+line.normalized*along)<.63f;
        }
        bool ShieldStopsBite()
        {
            if (ShieldInPath()) return true;
            if (!ShieldInPathFrom(_biteOrigin)) return false;
            var shield = P.Tools[ToolType.Shield].transform.position;
            var direction = P.HeadPos - _biteOrigin;
            // A fast lunge may put the muzzle past a correctly raised shield in the impact frame.
            return Vector3.Dot(Mouth - shield, direction) >= 0;
        }

        void SwingTail(float angle)
        {
            var rotation=Quaternion.Euler(0,angle,0);
            var hinge=_tailRest+Vector3.forward*1.8f;
            _tail.localPosition=hinge+rotation*(_tailRest-hinge)+Vector3.up*.45f*Mathf.Clamp01(Mathf.Abs(angle)/25);
            _tail.localRotation=rotation;
        }
        bool PlayerTouches(BoxCollider box)
        {
            var pos=P.HeadPos;
            float height=Mathf.Max(.2f,pos.y-P.Feet.y);
            for(int i=0;i<5;i++){
                var sample=pos-Vector3.up*(height*.80f*i/4f);
                if((box.ClosestPoint(sample)-sample).sqrMagnitude<.27f*.27f)return true;
            }
            return false;
        }
        string _lastAttack, lastClose;
        bool _hitDone;
        [Header("Звуки боя. Рёв пробуждения — AudioSource на корне")]
        [SerializeField, Tooltip("Музыка только для настоящего логова. Пусто = PodzDungeonAudio/DragonVault.")] AudioClip battleMusicClip;
        [SerializeField, Tooltip("Замена предупреждающего звука перед основными атаками.")] AudioClip attackWarningClip;
        [SerializeField, Range(0f, 1f)] float battleMusicGain = .14f;
        [SerializeField] AudioSource battleMusic;
        Material stoneSurface, darkStone, stoneWingSurface;
        MaterialPropertyBlock stoneTint;
        struct StonePart { public Renderer Renderer; public Color Original; public float Start; public bool Detail, WingMembrane, Converted; }
        StonePart[] stoneParts;
        float musicVolume;
        bool localScore;
        float scoreDuckUntil;

        // Separate 2D layer: the source on the root is the dragon's spatial voice.
        void PrepareBattleScore()
        {
            if (Dungeon == null || !Dungeon.InDungeon || Dungeon.Level != 4) return;
            var loop = battleMusicClip != null ? battleMusicClip :
                battleMusic != null && battleMusic.clip != null ? battleMusic.clip : Resources.Load<AudioClip>("PodzDungeonAudio/DragonVault");
            if (loop == null) return;
            if (battleMusic == null)
            {
                var track = new GameObject("Audio_DragonVault");
                track.transform.SetParent(transform, false);
                battleMusic = track.AddComponent<AudioSource>();
                battleMusic.spatialBlend = 0f;
                battleMusic.priority = 160;
            }
            battleMusic.playOnAwake = false;
            battleMusic.loop = true;
            battleMusic.volume = 0f;
            battleMusic.clip = loop;
            localScore = true;
        }

        bool ScoreEnding => State == "Спит" || P == null || P.Health == null || P.Health.IsDead;

        // Monster.Tick can be paused while a panel is open. Fade before the 0.35 s room teardown.
        void LateUpdate()
        {
            if (!localScore || battleMusic == null || !battleMusic.isPlaying) return;
            bool ending = ScoreEnding;
            // Fader also covers fall recovery: silence, but resume if the room survives.
            bool silent = ending || (Fader.I != null && Fader.I.Busy);
            if (IsPetrifying && !silent) return; // the existing stone sequence owns the victory fade
            bool duck = DTime.Paused || Time.unscaledTime < scoreDuckUntil;
            float target = silent ? 0f : duck ? battleMusicGain * .5f : battleMusicGain;
            float rate = silent ? .70f : target < battleMusic.volume ? 1.6f : .07f;
            battleMusic.volume = Mathf.MoveTowards(battleMusic.volume, target, rate * Time.unscaledDeltaTime);
            if (ending && battleMusic.volume <= 0f) battleMusic.Stop();
        }

        const float StoneDuration=4.8f;
        public bool Victory { get; private set; }
        public bool IsPetrifying => State=="Каменеет";
        public float LastBreath => IsPetrifying ? Mathf.Clamp01(StateTime/1.1f):0;

        GameObject _landingShadow;
        readonly List<GameObject> _circles = new List<GameObject>();
        readonly List<GameObject> _balls = new List<GameObject>();
        readonly List<string> _deck = new List<string>();
        protected override float CardDistance => 30f;
        Vector3 Mouth => _head.TransformPoint(new Vector3(0, .1f, 1f));

        protected override void OnSavedModelBound()
        {
            if (_head == null || _flame == null || _paw == null || _tail == null || _throatR == null)
                throw new System.InvalidOperationException("Дракон: потеряны ссылки сохранённой модели.");
            _pawRest = _paw.localPosition; _tailRest = _tail.localPosition;
            _physical = GetComponentsInChildren<Collider>(true); SetAirborne(false); BeginSleep();
        }

        protected override void Build()
        {
            Height = 4f; Radius = 2.2f;
            var red = new Color(.42f, .13f, .075f);
            var body = Prim.Cube("Body", transform, new Vector3(0, 1.4f, 0), new Vector3(3, 2.4f, 4.6f), red);
            HitZone.Add(body, this, Zone.Body);
            Prim.Cube("WingL", transform, new Vector3(-1.35f, 2.6f, 0), new Vector3(2.2f, .1f, 2.6f), red * .7f, false);
            Prim.Cube("WingR", transform, new Vector3(1.35f, 2.6f, 0), new Vector3(2.2f, .1f, 2.6f), red * .7f, false);
            _head = new GameObject("HeadPivot").transform; _head.SetParent(transform, false); _head.localPosition = HeadRest;
            var head = Prim.Cube("Head", _head, new Vector3(0, .2f, .4f), new Vector3(.9f, .7f, 1.3f), red);
            HitZone.Add(head, this, Zone.Head);
            var throat = Prim.Cube("Throat", _head, new Vector3(0, -.35f, -.1f), new Vector3(.6f, .5f, .6f), new Color(.72f, .48f, .12f));
            HitZone.Add(throat, this, Zone.Throat); _throatR = throat.GetComponent<Renderer>();
            Prim.Cube("Neck", _head, new Vector3(0, -.3f, -.9f), new Vector3(.6f, .6f, 1.4f), red, false);
            // Small segmented fire stream rather than an opaque ten-metre cuboid.
            _flame = new GameObject("BreathStream").transform; _flame.SetParent(_head, false);
            for(int j=0;j<7;j++)
            {
                var f=Prim.Sphere("BreathEmber",_flame,new Vector3(0,0,1.6f+j*1.3f),new Vector3(.32f+j*.09f,.25f+j*.045f,.65f),new Color(.74f,.40f,.08f));
                Prim.SetEmission(f.GetComponent<Renderer>(),new Color(.14f,.06f,.003f));
            }
            _flame.gameObject.SetActive(false);
            _paw = Prim.Cube("Paw", transform, new Vector3(1.2f, .4f, 2.6f), new Vector3(.8f, .8f, .9f), red).transform;
            HitZone.Add(_paw.gameObject, this, Zone.Front); _pawRest = _paw.localPosition;
            _tail = Prim.Cube("Tail", transform, new Vector3(0, .8f, -4.2f), new Vector3(.7f, .6f, 4), red).transform;
            HitZone.Add(_tail.gameObject, this, Zone.Tail); _tailRest = _tail.localPosition;
            _physical=GetComponentsInChildren<Collider>(true);
            SetAirborne(false);
            BeginSleep();
        }
        [SerializeField, Min(1)] float wakeDistance=13f;
        [SerializeField, Min(.1f)] float walkingSpeed=1.65f;
        [SerializeField, Min(1)] float stoppingRange=4.8f;
        Vector3 lastSeen;
        float groundSpeed;
        public float StepCycle {get; private set;}
        public float StepWeight {get; private set;}
        public float WakeAmount => State=="Спит" ? 0 : State=="Пробуждается" ? Mathf.SmoothStep(0,1,StateAge/2.8f) : 1;
        void BeginSleep()
        {
            PrepareBattleScore();
            pawBox=_paw.GetComponent<BoxCollider>();tailBox=_tail.GetComponent<BoxCollider>();
            if(mouthGlow==null){
                // The primitive is only a mesh source. Never parent its delayed-destroy
                // collider to a monster before MonsterCache.Build enumerates hit zones.
                var sample=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sample.SetActive(false);
                var sphereMesh=sample.GetComponent<MeshFilter>().sharedMesh;
                Destroy(sample);
                var glow=new GameObject("Жар в пасти");
                glow.AddComponent<MeshFilter>().sharedMesh=sphereMesh;
                glow.AddComponent<MeshRenderer>();
                glow.transform.SetParent(_head,false);
                glow.transform.localPosition=new Vector3(0,.05f,.96f);glow.transform.localScale=new Vector3(.26f,.15f,.22f);
                mouthGlow=glow.GetComponent<Renderer>();mouthGlow.sharedMaterial=_flame.GetComponentInChildren<Renderer>(true).sharedMaterial;mouthGlow.enabled=false;
            }
            _head.localPosition=new Vector3(0,1.05f,3.2f);
            groundSpeed=StepWeight=StepCycle=0;
            escapeLeft=blockedFor=0;
            navigation?.Reset();
            SetState("Спит");
        }
        Vector3 FindFlank(FireCover cover,Vector3 previous)
        {
            var center=cover.transform.position;
            var best=previous;
            float bestCost=float.PositiveInfinity;
            for(int i=0;i<16;i++){
                var offset=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*6.8f;
                var point=center+offset;
                var relative=point-RoomBounds.center;
                if(Mathf.Abs(relative.x)>RoomBounds.extents.x-6.8f || Mathf.Abs(relative.z)>RoomBounds.extents.z-6.8f)continue;
                var eye=point+Vector3.up*2.2f;
                if(Rays.Blocked(eye,P.HeadPos,transform))continue;
                float cost=(point-transform.position).magnitude;
                if(Rays.Blocked(transform.position+Vector3.up*2,eye,transform))cost+=10;
                if((point-previous).sqrMagnitude<1 && flankAttempt>1)cost+=8;
                if(cost<bestCost){best=point;bestCost=cost;}
            }
            return best;
        }
        DragonGroundNavigation navigation;
        Vector3 escapeHeading;
        float escapeLeft, blockedFor;
        string lastRouteMode;
        float routeLogAfter;
        bool NavigationLog => XRIn.Diagnostics;
        public string GroundRoute => navigation != null ? navigation.Mode : "idle";
        public Vector3 GroundTarget => navigation != null ? navigation.Target : transform.position;

        void PrepareNavigation()
        {
            // The authored and fallback models both supply a solid Body box.
            BoxCollider body = null;
            foreach(var shape in _physical)
                if(shape is BoxCollider box && shape.name=="Body"){body=box;break;}
            if(body!=null)navigation=new DragonGroundNavigation(transform,P.transform,body,RoomBounds);
        }

        bool CanGroundStep(Vector3 next,Quaternion facing,float current)
        {
            float overlap=navigation.PoseOverlap(next,facing);
            // Recover from a pose already touching a column by shrinking contact, never by entering another collider.
            if(overlap>.004f && !(current>.004f && overlap<current-.0004f))return false;
            return navigation.CameraClear(next,facing,P.HeadPos) || !navigation.CameraClear(transform.position,transform.rotation,P.HeadPos);
        }

        Vector3 Backstep(Vector3 desired,float current)
        {
            float best=float.PositiveInfinity;
            Vector3 choice=Vector3.zero;
            for(int i=0;i<8;i++)
            {
                var way=Quaternion.AngleAxis(i*45f,Vector3.up)*-transform.forward;
                var point=transform.position+way*.38f;
                if(!CanGroundStep(point,transform.rotation,current))continue;
                float score=navigation.PoseOverlap(point,transform.rotation)*12-Vector3.Dot(way,desired)*.55f+i*.001f;
                if(score<best){best=score;choice=way;}
            }
            return choice;
        }

        void GroundLog(string message)
        {
            if(NavigationLog)
                Debug.Log($"[Dragon] {message} state={State} phase={Phase} hits={TotalThroatHits} distance={DistToPlayer:F2} route={GroundRoute} target={GroundTarget:F2}");
        }

        void Pursue(float dt)
        {
            if(navigation==null)PrepareNavigation();
            if(navigation==null)return;
            var obstruction=FireCover.Between(transform.position+Vector3.up*2.2f,P.HeadPos,out _);
            bool visible=obstruction==null && CanSeePlayer(32);
            if(visible){lastSeen=P.Feet;flankTarget=lastSeen;flankAge=0;flankAttempt=0;}
            else flankAge+=dt;
            // Let the obstacle-aware ground route pursue the last visible position.
            // Replacing that goal every few seconds can lead the dragon away from the player.
            if (!visible && obstruction != null && (transform.position - lastSeen).sqrMagnitude > 3f)
                flankTarget = lastSeen;
            else if(!visible && ((transform.position-flankTarget).sqrMagnitude<3 || flankTarget==lastSeen || flankAge>3.2f)){
                var side=Vector3.Cross(Vector3.up,(lastSeen-transform.position).normalized)*flankSide;
                flankAge=0;
                flankAttempt++;
                flankTarget=RoomBounds.ClosestPoint(lastSeen+side*(flankAttempt%3+1)*2.4f);
                if(obstruction!=null)flankTarget=FindFlank(obstruction,flankTarget);
                flankSide=-flankSide;
            }
            var eyeDirection=Flat(P.Feet-transform.position).normalized;
            var delta=Flat((visible?lastSeen:flankTarget)-transform.position);
            bool travel=delta.magnitude>(visible?stoppingRange:.7f);
            var goal=transform.position+delta-(visible?delta.normalized*stoppingRange:Vector3.zero);
            float maxX=RoomBounds.extents.x-2.7f,maxZ=RoomBounds.extents.z-2.7f;
            goal.x=Mathf.Clamp(goal.x,RoomBounds.center.x-maxX,RoomBounds.center.x+maxX);
            goal.z=Mathf.Clamp(goal.z,RoomBounds.center.z-maxZ,RoomBounds.center.z+maxZ);
            var route=travel?Flat(navigation.Steer(transform.position,goal,dt,blockedFor>.30f)).normalized:eyeDirection;
            var before=transform.rotation;
            float overlap=navigation.PoseOverlap(transform.position,before);
            bool movingAway=escapeLeft>0;
            bool sidestep=false;
            if(!movingAway && route.sqrMagnitude>.1f)
            {
                var turnTo=Quaternion.RotateTowards(before,Quaternion.LookRotation(route),48*dt);
                if(CanGroundStep(transform.position,turnTo,overlap))transform.rotation=turnTo;
                else if(travel && CanGroundStep(transform.position+route*.18f,before,overlap))sidestep=true;
            }
            float turn=Quaternion.Angle(before,transform.rotation);
            float yaw=Mathf.Clamp(Vector3.SignedAngle(transform.forward,eyeDirection,Vector3.up),-35,35);
            _head.localRotation=Quaternion.RotateTowards(_head.localRotation,Quaternion.Euler(0,yaw,0),dt*90);
            float target=travel?walkingSpeed*Mathf.Clamp01(Vector3.Dot(transform.forward,route)):0;
            if(escapeLeft>0 || sidestep)target=walkingSpeed*.62f;
            groundSpeed=Mathf.MoveTowards(groundSpeed,target,dt*2.6f);
            float step=groundSpeed*dt;
            var direction=movingAway?escapeHeading:sidestep?route:transform.forward;
            var next=transform.position+direction*step;
            if(step>0 && CanGroundStep(next,transform.rotation,overlap))transform.position=next;
            else step=0;
            if(movingAway)escapeLeft=Mathf.Max(0,escapeLeft-dt);
            if(!travel || step>.002f || turn>.12f)blockedFor=0;
            else blockedFor+=dt;
            if(travel && blockedFor>.48f && escapeLeft<=0)
            {
                escapeHeading=Backstep(route,overlap);
                if(escapeHeading!=Vector3.zero)
                {
                    escapeLeft=.65f;
                    blockedFor=.24f;
                    navigation.MarkEscape(transform.position+escapeHeading*.65f);
                }
            }
            float stride=step+turn*.025f;
            StepCycle+=stride*3.6f;
            StepWeight=Mathf.MoveTowards(StepWeight,Mathf.Clamp01(stride/Mathf.Max(dt,.001f)),dt*5);
            _tail.localRotation=Quaternion.Euler(0,Mathf.Sin(StepCycle)*7*StepWeight,0);
            if(lastRouteMode!=GroundRoute || (blockedFor>.5f && DTime.Now>=routeLogAfter))
            {
                lastRouteMode=GroundRoute;routeLogAfter=DTime.Now+.8f;
                GroundLog(blockedFor>.5f?"ground blocked":"ground route");
            }
            if(visible && escapeLeft<=0 && (_phase==1 ? StateTime>.28f*K : StateTime>1.5f*K && (DistToPlayer<stoppingRange+.75f || (!travel && DistToPlayer<11)) && Vector3.Dot(transform.forward,eyeDirection)>.70f))ChooseAttack();
        }

        void HeadTo(Vector3 target,float dt) => _head.localPosition=Vector3.MoveTowards(_head.localPosition,target,4*dt);
        void SetAirborne(bool value)
        {
            Airborne=value;
            foreach(var c in _physical)if(c!=null)c.isTrigger=value || c.name!="Body"; // solid torso only; head/tail/paw remain hittable triggers
        }
        void HurtFrom(Vector3 source,float amount,string reason)
        {
            if(P!=null && !Rays.Blocked(source,P.HeadPos,transform) && AttackGate.MayHurt(this))P.Health.Damage(amount,reason);
        }
        protected override void OnStateChanged(string from,string to)
        {
            if(mouthGlow!=null)mouthGlow.enabled=to=="Вдох" || to=="Огонь";
            if(to=="Хвост: замах"){
                var point=transform.InverseTransformPoint(P.Feet)-(_tailRest+Vector3.forward*1.8f);
                tailAim=Mathf.Clamp(Vector3.SignedAngle(Vector3.back,Vector3.ProjectOnPlane(point,Vector3.up),Vector3.up),-68,68);
            }
            if(to=="Вдох"){
                var raisedHead=transform.TransformPoint(HeadRest+Vector3.up*.4f);
                _breathDir=(P.HeadPos-raisedHead).normalized;
                if(mouthGlow!=null)Prim.SetEmission(mouthGlow,new Color(1.7f,.32f,.03f));
            }
            if(to=="Пробуждается"){
                DragonAdventure.I?.BeginDragonAttempt();
                if(TryGetComponent<AudioSource>(out var voice))voice.PlayDelayed(.94f);
            }
            // The 0.94 s delayed, 1.55 s roar finishes before wake-up ends at 2.8 s.
            if (from == "Пробуждается" && to == "Ждёт" && localScore && battleMusic != null && !ScoreEnding)
            {
                battleMusic.volume = 0f;
                battleMusic.Play();
            }
            if(to!="Ждёт"){groundSpeed=0;StepWeight=0;escapeLeft=blockedFor=0;navigation?.Reset();}
            GroundLog($"transition {from} -> {to}");
            if(to=="Вдох" || to=="Лапа: замах" || to=="Хвост: замах" || to=="Укус: замах" || to=="Тень посадки")
            {
                scoreDuckUntil = Time.unscaledTime + .42f;
                var origin = to == "Вдох" || to == "Укус: замах" ? Mouth :
                    to == "Лапа: замах" ? _paw.position : to == "Хвост: замах" ? _tail.position : transform.position;
                if (!TryPlayPrefabCue(attackWarningClip, origin, .65f))
                    MonsterSpatialCue.Play(Kind, MonsterSpatialCue.Event.Warning, origin);
            }
            if(to=="Перелёт")Sfx.Play(SfxId.Whoosh,transform.position,.55f);
            if(to=="Укус" || to=="Снижение")Sfx.Play(SfxId.Strike,transform.position,.55f);
            if(to=="Рёв")Sfx.Play(SfxId.Whoosh,transform.position,.75f);
        }
        const string FirstFall="Первое падение", WingFall="Второе падение", LastFall="Третье падение", FinalWindow="Последняя чешуя";
        public bool ScalesDamaged { get; private set; }
        public bool WingDamaged { get; private set; }
        public int FallKind => State==FirstFall?1:State==WingFall?2:State==LastFall || State==FinalWindow || IsPetrifying?3:0;
        public float FallWeight { get; private set; }
        bool fallImpact;

        void BeginFall(string state)
        {
            ClearRain();ClearShadow();
            _flame.gameObject.SetActive(false);
            if(mouthGlow!=null)mouthGlow.enabled=false;
            fallImpact=false;FallWeight=0;
            SetState(state);
        }
        void AnimateFall(float dt)
        {
            int kind=FallKind;
            float impact=kind==1?.7f:kind==2?.95f:1.13f;
            float rest=kind==1?1.33f:1.93f;
            float end=kind==1?3.05f:4.15f;
            float down=Mathf.SmoothStep(0,1,StateTime/impact);
            if(kind<3 && StateTime>rest)down*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(rest,end,StateTime));
            if(kind==3)down-=.20f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1.65f,2.95f,StateTime));
            FallWeight=down;
            var target=kind==1?new Vector3(0,1.08f,3.8f):kind==2?new Vector3(-.72f,1.18f,3.45f):new Vector3(0,1.08f,3.7f);
            HeadTo(Vector3.Lerp(HeadLow,target,down),dt*2);
            _head.localRotation=Quaternion.RotateTowards(_head.localRotation,Quaternion.Euler(13*down,0,(kind==2?19:5)*down),120*dt);
            _paw.localPosition=Vector3.MoveTowards(_paw.localPosition,_pawRest,dt*4);
            _tail.localPosition=Vector3.MoveTowards(_tail.localPosition,_tailRest,dt*4);
            _tail.localRotation=Quaternion.RotateTowards(_tail.localRotation,Quaternion.Euler(3*down,down*(kind==2?-19:9),0),dt*105);
            if(!fallImpact && StateTime>=impact){
                fallImpact=true;
                if(kind==1)ScalesDamaged=true;
                if(kind==2)WingDamaged=true;
                Sfx.Play(SfxId.Strike,transform.position,.70f);
                FX.Sparkle(transform.position+transform.forward*1.3f+Vector3.up*.16f,new Color(.51f,.42f,.31f));
            }
            if(StateTime<end)return;
            if(kind==3){SetState(FinalWindow);return;}
            _phase++;_throatHits=0;_deck.Clear();_lastAttack=null;
            SetState("Ждёт");
            Hints.Show(_phase==2?"Чешуя раскололась. Следи за крыльями.":"Крыло повреждено. Дракон на земле.",HintPri.Danger);
        }
        protected override void Tick(float dt)
        {
            Prim.SetEmission(_throatR,Vulnerable?new Color(.18f,.13f,.015f):Color.black);
            switch(State)
            {
                case FirstFall:case WingFall:case LastFall:
                    AnimateFall(dt);break;
                case FinalWindow:
                    Window();HeadTo(new Vector3(0,1.08f,3.7f),dt);break;
                case "Спит":
                    if(CanSeePlayer(wakeDistance)){lastSeen=P.Feet;SetState("Пробуждается");}
                    break;
                case "Пробуждается":
                    _head.localPosition=Vector3.Lerp(new Vector3(0,1.05f,3.2f),HeadRest,WakeAmount);
                    if(StateTime>=2.8f)SetState("Ждёт");
                    break;
                case "Ждёт":
                    NoGlow();HeadTo(HeadRest,dt);_paw.localPosition=_pawRest;Pursue(dt);break;
                case "Вдох":
                    Telegraph();HeadTo(HeadRest+Vector3.up*.4f,dt);
                    if(StateTime>1.5f*K+.30f)
                    {

                        _head.rotation=Quaternion.LookRotation(_breathDir,Vector3.up);
                        _flame.position=Mouth;_flame.rotation=Quaternion.LookRotation(_breathDir);_flame.gameObject.SetActive(true);redrawFire=0;DrawBreath();_breathIn=0;_breathBlocked=0;SetState("Огонь");
                    }
                    break;
                case "Огонь":
                    Telegraph();DrawBreath();
                    var to=P.HeadPos-Mouth;
                    if(to.magnitude<12 && Vector3.Angle(_breathDir,to)<(_phase>=3?27.5f:22f))
                    {
                        _breathIn+=dt;
                        bool shield=ShieldInPath();
                        bool cover=FireCover.Between(Mouth,P.HeadPos,out _)!=null || Rays.Blocked(Mouth,P.HeadPos,transform);
                        if(shield || cover)_breathBlocked+=dt;
                        else HurtFrom(Mouth,breathDamagePerSecond*dt,"дыхание дракона (щит или камень!)");
                    }
                    if(StateTime>2.5f*K)
                    {
                        _flame.gameObject.SetActive(false);_head.localRotation=Quaternion.identity;
                        if(_breathIn>.5f && _breathBlocked/_breathIn>=.9f){SetState("Перегрев");Hints.Show("Перегрев! Тесаком по золотой чешуе",HintPri.Window);}
                        else SetState("Восстановление");
                    }
                    break;
                case "Перегрев": OpenWindow(overheatTime+WindowGrace,dt);break;
                case "Хвост пролетел": OpenWindow(tailOpenTime+WindowGrace,dt);break;
                case "После посадки": OpenWindow(landingOpenTime+WindowGrace,dt);break;
                case "Восстановление":
                    HeadTo(HeadRest,dt);
                    _head.localRotation=Quaternion.RotateTowards(_head.localRotation,Quaternion.identity,dt*95);
                    _paw.localPosition=Vector3.MoveTowards(_paw.localPosition,_pawRest,dt*4);
                    SwingTail(Mathf.LerpAngle(_tail.localEulerAngles.y,0,Mathf.Clamp01(dt*9)));
                    if(StateTime>=groundRecovery+.40f+(_phase==3?.65f:0)){_paw.localPosition=_pawRest;SwingTail(0);SetState("Ждёт");}
                    break;
                case "Лапа: замах":
                    Telegraph();_paw.localPosition=Vector3.Lerp(_pawRest,_pawRest+new Vector3(0,1.16f,-.34f),Mathf.SmoothStep(0,1,StateTime/PawWindup));
                    if(StateTime>=PawWindup){_hitDone=false;SetState("Лапа: удар");}break;
                case "Лапа: удар":
                    _paw.localPosition=Vector3.Lerp(_pawRest+new Vector3(0,1.16f,-.34f),pawTarget,Mathf.SmoothStep(0,1,StateTime/.30f));
                    Physics.SyncTransforms();
                    if(!_hitDone && PlayerTouches(pawBox)){_hitDone=true;HurtFrom(_paw.position,pawDamage,"удар лапой");}
                    if(StateTime>=.32f)SetState("Восстановление");break;
                case "Хвост: замах":
                    Telegraph();SwingTail(Mathf.Lerp(0,tailAim+62,Mathf.SmoothStep(0,1,StateTime/TailWindup)));
                    if(StateTime>=TailWindup){tailDodged=false;_hitDone=false;SetState("Хвост: удар");}break;
                case "Хвост: удар":
                    SwingTail(Mathf.Lerp(tailAim+62,tailAim-62,Mathf.SmoothStep(0,1,StateTime/.65f)));
                    Physics.SyncTransforms();
                    var lowPoint=P.HeadPos; lowPoint.y=tailBox.bounds.center.y;
                    bool low=(!P.IsXR && P.Crouched) || P.HeadPos.y-P.Feet.y<1.1f;
                    if(low && (tailBox.ClosestPoint(lowPoint)-lowPoint).sqrMagnitude<.27f*.27f && !Rays.Blocked(_tail.position,P.HeadPos,transform))tailDodged=true;
                    if(!_hitDone && PlayerTouches(tailBox)){
                        if((!P.IsXR && P.Crouched) || P.HeadPos.y-P.Feet.y<1.1f)tailDodged=true;
                        else{_hitDone=true;HurtFrom(_tail.position,tailDamage,"удар хвостом");}
                    }
                    if(StateTime>=.65f)SetState(tailDodged && !_hitDone?"Хвост пролетел":"Восстановление");break;
                case "Укус: замах":
                    Telegraph();HeadTo(HeadRest+new Vector3(0,.2f,-.9f),dt*2);
                    if(StateTime>BiteWindup)
                    {
                        _biteStart=_head.localPosition;
                        _biteOrigin=Mouth;
                        var end=transform.InverseTransformPoint(_biteTarget)-Vector3.forward*.8f;
                        _biteEnd=new Vector3(Mathf.Clamp(end.x,-.65f,.65f),Mathf.Clamp(end.y,1,2.3f),Mathf.Clamp(end.z,1.8f,4.8f));
                        _hitDone=false;SetState("Укус");
                    }
                    break;
                case "Укус":
                    Telegraph();_head.localPosition=Vector3.Lerp(_biteStart,_biteEnd,Mathf.Clamp01(StateTime/(.22f*K)));
                    if(!_hitDone && StateTime>=.22f*K)
                    {
                        _hitDone=true;
                        if(Vector3.Distance(Mouth,P.HeadPos)<1.15f && PlayerInFront(.2f))
                            HurtFrom(Mouth,ShieldStopsBite()?shieldedBiteDamage:biteDamage,"укус дракона");
                    }
                    if(StateTime>.5f*K)SetState("Восстановление");break;
                case "Разбег":
                    Telegraph();HeadTo(HeadRest-Vector3.up*.5f,dt);
                    if(StateTime>=takeoffPreparation)BeginTransfer("Перелёт",_flightEnd);
                    break;
                case "Перелёт":
                    Telegraph();HeadTo(HeadRest+Vector3.forward*.42f,dt);
                    if(FlyArc()){_wave=0;SetAirborne(false);SetState("Башня");}
                    break;
                case "Башня":
                    HeadTo(HeadRest-Vector3.up*.38f,dt);
                    if(StateTime>.32f)StartRainWave();
                    break;
                case "Дождь":
                    Telegraph();HeadTo(HeadRest,dt);
                    float t=Mathf.Clamp01((StateTime-RainFlightStart)/RainFlightDuration);
                    bool visibleRain = StateTime >= RainFlightStart;
                    if (visibleRain)
                    {
                        // Same visible trajectory, checks and timing as before.
                        for (int j=0;j<_balls.Count;j++)
                        {
                            var ball = _balls[j];
                            if (ball == null) continue;
                            var end = _circles[j].transform.position + Vector3.up*.2f;
                            FireCover.Between(_rainSource,end,out var impact);
                            ball.transform.position=Vector3.Lerp(_rainSource,impact,t);
                            if (!ball.activeSelf) ball.SetActive(true);
                        }
                    }
                    if(!_hitDone && t>=1){_hitDone=true;ResolveRain();}
                    if(StateTime>RainWaveEnd){ClearRain();if(_wave<3)StartRainWave();else StartLanding();}break;
                case "Тень посадки":
                    Telegraph();
                    if(StateTime>=landingWarning+.40f){
                        var look=Vector3.ProjectOnPlane(P.Feet-_landingPoint,Vector3.up);
                        flightFacing=look.sqrMagnitude>.02f?Quaternion.LookRotation(look):transform.rotation;
                        BeginTransfer("Снижение",_landingPoint);
                    }
                    break;
                case "Снижение":
                    Telegraph();HeadTo(HeadLow,dt);
                    if(FlyArc()){
                        SetAirborne(false);ClearShadow();
                        bool inside=Vector3.ProjectOnPlane(P.Feet-_landingPoint,Vector3.up).sqrMagnitude<16;
                        if(inside){
                            HurtFrom(transform.position+Vector3.up*.3f,landingDamage,"приземление дракона. Отойди от тени");
                            if(State=="Снижение")SetState("Восстановление");
                        }else{
                            SetState("После посадки");Hints.Show("Дракон опустил голову! Атакуй золотую чешую.",HintPri.Window);
                        }
                    }
                    break;
                case "Рёв":
                    NoGlow();HeadTo(HeadRest+Vector3.up*.6f,dt);if(StateTime>=3)SetState("Ждёт");break;
                case "Каменеет":
                    UpdatePetrification(dt);break;
            }
        }
        void OpenWindow(float duration,float dt)
        {
            Window();HeadTo(HeadLow,dt*2);
            WindowTimer(duration-StateTime,duration);if(StateTime>duration)SetState("Восстановление");
        }
        void ChooseAttack()
        {
            if(_phase>=2){ChooseLaterPhaseAttack();return;}
            float front=Vector3.Dot(transform.forward,ToPlayerFlat.normalized);
            float distance=DistToPlayer;
            string selected=null;
            if(front<-.25f && distance<6.5f && _lastAttack!="Хвост: замах")selected="Хвост: замах";
            else if(front>.64f && distance<=5.55f){
                selected=lastClose=="Укус: замах"?"Лапа: замах":"Укус: замах";
                var local=transform.InverseTransformPoint(P.Feet);
                pawTarget=new Vector3(Mathf.Clamp(local.x,-.65f,2.2f),.55f,Mathf.Clamp(local.z,2,4.9f));
            }
            else if(front>.76f && distance<=12 && _lastAttack!="Вдох")selected="Вдох";
            if(selected==null || !AttackGate.Request(this))return;
            _lastAttack=selected;
            if(selected=="Укус: замах" || selected=="Лапа: замах")lastClose=selected;
            if(selected=="Перелёт"){StartFlight();return;}
            if(selected=="Укус: замах")_biteTarget=P.HeadPos;
            SetState(selected);
            Hints.Show(selected=="Вдох"?"Огонь! Щит или каменное укрытие":selected=="Укус: замах"?"Укус! Отойди или закройся щитом":selected=="Хвост: замах"?"Хвост! Пригнись":"Лапа! Шаг в сторону",HintPri.Danger);
        }
        void ChooseLaterPhaseAttack()
        {
            // Request before changing attack-specific data; respects the existing shared FIFO/gap.
            if(!AttackGate.Request(this))return;
            if(FlightAllowed){StartFlight();return;}
            if(_deck.Count==0)
            {
                _deck.AddRange(new[]{"Вдох","Лапа: замах","Хвост: замах","Укус: замах"});

            }
            var candidates=new List<string>();foreach(var name in _deck)if(name!=_lastAttack)candidates.Add(name);
            if(candidates.Count==0){_deck.Clear();AttackGate.Release(this);return;}
            string selected=candidates[Random.Range(0,candidates.Count)];_deck.Remove(selected);_lastAttack=selected;
            if(selected=="Перелёт"){StartFlight();return;}
            if(selected=="Укус: замах")_biteTarget=P.HeadPos;
            if(selected=="Лапа: замах"){var local=transform.InverseTransformPoint(P.Feet);pawTarget=new Vector3(Mathf.Clamp(local.x,-.65f,2.2f),.55f,Mathf.Clamp(local.z,2,4.9f));}
            SetState(selected);
            Hints.Show(selected=="Вдох"?"Огонь! Щит или каменное укрытие":selected=="Укус: замах"?"Укус! Отойди или закройся щитом":selected=="Хвост: замах"?"Хвост! Пригнись":"Лапа! Шаг в сторону",HintPri.Danger);
        }
        Vector3 GroundAt(int index) => Dungeon != null && Dungeon.Arena != null
            ? Dungeon.Arena.GroundAt(index) : DungeonManager.Origin + DragonLair.GroundPoints[index];

        Vector3 PerchAt(int index) => Dungeon != null && Dungeon.Arena != null
            ? Dungeon.Arena.PerchAt(index) : DungeonManager.Origin + DragonLair.Perches[index];

        [SerializeField, Min(.1f)] float takeoffPreparation=1.5f;
        [SerializeField, Range(2,3)] float transferSeconds=2.8f;
        [SerializeField, Range(1.5f,2)] float landingWarning=1.65f;
        public bool FlightAllowed => Phase==2 && TotalThroatHits<6 && !WingDamaged && !Dead && FallKind==0;
        public bool InTransfer => State=="Перелёт" || State=="Снижение";
        public float AirStep => InTransfer ? Mathf.Sin(Mathf.PI*Mathf.Clamp01(StateTime/transferSeconds)) : 0;
        public float PushOff => State=="Разбег" ? Mathf.Sin(Mathf.PI*Mathf.Clamp01(StateTime/takeoffPreparation)) : 0;
        Quaternion flightFacing, flightInitialRotation;
        void StartFlight()
        {
            if(!FlightAllowed)return;
            _perch=(_perch+1)%DragonLair.Perches.Length;
            var platform=PerchAt(_perch);
            var toward=Vector3.ProjectOnPlane(GroundAt(0)-platform,Vector3.up).normalized;
            if(Dungeon?.Arena!=null)toward=Dungeon.Arena.Perches[_perch].forward;
            // Keep the wings across the inner edge and center the front/rear foot span.
            flightFacing=Quaternion.LookRotation(toward);
            _flightEnd=platform-toward*1.14f;
            SetState("Разбег");Hints.Show("Дракон расправляет крылья. Следи за башней.",HintPri.Danger);
        }
        void BeginTransfer(string state,Vector3 end)
        {
            _flightStart=transform.position;_flightEnd=end;flightInitialRotation=transform.rotation;
            SetAirborne(true);SetState(state);
        }
        bool FlyArc()
        {
            float t=Mathf.Clamp01(StateTime/transferSeconds);
            float advance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.84f,t));
            Vector3 position=Vector3.Lerp(_flightStart,_flightEnd,advance);
            float peak=Mathf.Max(_flightStart.y,_flightEnd.y)+2.35f;
            float up=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.39f,t));
            float down=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,t));
            position.y=Mathf.Lerp(Mathf.Lerp(_flightStart.y,peak,up),_flightEnd.y,down);
            transform.SetPositionAndRotation(position,Quaternion.Slerp(flightInitialRotation,flightFacing,Mathf.SmoothStep(0,1,t)));
            bool outbound=State=="Перелёт";
            float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.76f,outbound?t:1-t));
            SwingTail(((_perch==1)?-1:1)*55*fold+Mathf.Sin(t*2*Mathf.PI)*4);
            _tail.localPosition-=Vector3.up*.45f*Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(0,_tail.localEulerAngles.y))/25);
            _tail.localRotation*=Quaternion.Euler(Mathf.Sin(t*Mathf.PI)*-7,0,0);
            return t>=1;
        }
        void StartRainWave()
        {
            ClearRain();_wave++;_hitDone=false;_rainSource=Mouth;
            for(int j=0;j<3;j++)
            {
                var side=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(P.Feet-_rainSource,Vector3.up).normalized);
                var off=j==0?Vector3.zero:side*(j==1?-2.8f:2.8f);
                var pos=P.Feet+off;pos.x=Mathf.Clamp(pos.x,DungeonManager.Origin.x-16.5f,DungeonManager.Origin.x+16.5f);pos.z=Mathf.Clamp(pos.z,DungeonManager.Origin.z-16.5f,DungeonManager.Origin.z+16.5f);pos.y=DungeonManager.Origin.y+.02f;
                _circles.Add(WorldDisc(pos,1.2f,new Color(.68f,.38f,.06f,.35f)));
                var ball=Prim.Sphere("RainFireball",Dungeon!=null?Dungeon.WorldRoot:null,Vector3.zero,Vector3.one*.45f,new Color(.8f,.42f,.09f));
                ball.transform.position=Mouth;ball.SetActive(false);_balls.Add(ball);
            }
            // Consecutive waves keep one attack token; reset timer without releasing the queue.
            if(State=="Дождь")StateTime=0;else SetState("Дождь");
            scoreDuckUntil = Time.unscaledTime + .42f;
            Sfx.Play(SfxId.Warn,_rainSource,.65f);
            Hints.Show("Огненный дождь! Выйди из кругов.",HintPri.Danger);
        }
        readonly HashSet<FireCover> coversThisWave=new HashSet<FireCover>();
        void ResolveRain()
        {
            coversThisWave.Clear();
            bool playerHit=false;
            foreach(var circle in _circles)
            {
                var target=circle.transform.position+Vector3.up*.2f;
                var cover=FireCover.Between(_rainSource,target,out var impact);
                if(cover!=null){coversThisWave.Add(cover);FX.Sparkle(impact,new Color(.42f,.32f,.14f));continue;}
                if(Rays.Blocked(_rainSource,target,transform))continue;
                var delta=P.Feet-target;delta.y=0;
                if(!playerHit && delta.magnitude<1.2f && FireCover.Between(_rainSource,P.HeadPos,out _)==null)
                {
                    playerHit=true;
                    HurtFrom(target,rainDamage,"огненный дождь");
                    // Death synchronously resets the encounter and can clear _circles.
                    if(P.Health.HP<=0 || State!="Дождь")return;
                }
            }
            foreach(var cover in coversThisWave)if(cover!=null)cover.InterceptFireball();
        }
        void StartLanding()
        {
            _landingPoint=GroundAt(0);
            _landingShadow=WorldDisc(_landingPoint+Vector3.up*.025f,4,new Color(.30f,.24f,.12f,.3f));
            SetState("Тень посадки");Hints.Show("Приземление! Отойди от большой тени",HintPri.Danger);
        }
        GameObject WorldDisc(Vector3 pos,float radius,Color color)
        {
            var disc=FX.Disc(Dungeon!=null?Dungeon.WorldRoot:null,Vector3.zero,radius,color);
            disc.transform.position=pos;return disc;
        }
        void ClearRain(){foreach(var g in _circles)if(g!=null)Destroy(g);foreach(var g in _balls)if(g!=null)Destroy(g);_circles.Clear();_balls.Clear();}
        void ClearShadow(){if(_landingShadow!=null)Destroy(_landingShadow);_landingShadow=null;}
        public override HuntStep Hunt()
        {
            if(Vulnerable)
            {
                if(TotalThroatHits==8)return HuntStep.Of(3,3,IsXR?"Финал: возьми тесак двумя руками и коли вперёд!":"Финал: убери щит (5), держи Shift + F",_throatR.transform,true);
                return HuntStep.Of(3,3,$"Золотая чешуя! Тесаком ({TotalThroatHits}/9)",_throatR.transform,true);
            }
            switch(State)
            {
                case "Вдох":case "Огонь":return HuntStep.Of(2,3,"Огонь! Щит или за каменное укрытие",null,false,true);
                case "Укус: замах":case "Укус":return HuntStep.Of(2,3,"Укус! Отойди или щит",null,false,true);
                case "Перелёт":return HuntStep.Of(2,3,"Дракон летит на насест. Готовься к дождю");
                case "Дождь":return HuntStep.Of(2,3,"Огненный дождь. Уйди из кругов",null,false,true);
                case "Тень посадки":case "Снижение":return HuntStep.Of(2,3,"Приземление! Уйди из тени",null,false,true);
                case "Хвост: замах":return HuntStep.Of(2,3,IsXR?"Хвост! Пригнись":"Хвост! Присядь (C)",null,false,true);
                case "Лапа: замах":return HuntStep.Of(2,3,"Лапа! Шаг в сторону");
                case "Каменеет":return default;
                default:return HuntStep.Of(2,3,$"Жди открытой чешуи. Фаза {_phase}/3");
            }
        }
        public override void OnHit(HitInfo h,Zone zone)
        {
            if(State=="Каменеет" || Dead || (FallKind!=0 && State!=FinalWindow)){GroundLog("hit rejected: transition");ReportHuntHit(h, "dragon-transition");return;}
            if(zone!=Zone.Throat || h.Type!=ToolType.Cleaver){GroundLog($"hit rejected: {h.Type} / {zone}");ReportHuntHit(h, "dragon-wrong-target", h.IsHuntingTool && h.Speed>=1.5f ? "Только тесаком по золотой чешуе" : null);return;}
            if(!Vulnerable){GroundLog("hit rejected: closed scale");ReportHuntHit(h, "dragon-window-closed", "Чешуя закрыта. Жди открытия.");return;}
            if(TotalThroatHits==8)
            {
                if(h.Collider!=_throatR.GetComponent<Collider>() || !DragonFinisher.TwoHands(h) || !DragonFinisher.ForwardThrust(h,_throatR.transform.position))
                {GroundLog("hit rejected: final grip or thrust");ReportHuntHit(h, "dragon-final-grip", IsXR?"Нужны две руки и укол вперёд ≥2 м/с":"Финал: свободная левая рука, Shift + F");return;}
            }
            else if(h.Speed<1.5f || !h.Edge){GroundLog("hit rejected: edge or speed");ReportHuntHit(h, "dragon-edge-or-speed", "Нужен удар лезвием ≥1,5 м/с");return;}
            _throatHits++;
            GroundLog($"hit accepted: throat, speed={h.Speed:F2}");
            ReportHuntHit(h, "dragon-throat-hit", $"Золотая чешуя: {TotalThroatHits}/9", accepted:true);
            switch(TotalThroatHits){
                case 3:BeginFall(FirstFall);return;
                case 6:BeginFall(WingFall);return;
                case 8:BeginFall(LastFall);return;
            }
            if(TotalThroatHits==9)BeginPetrification();
        }
        void BeginPetrification()
        {
            ClearRain();ClearShadow();_flame.gameObject.SetActive(false);
            if(mouthGlow!=null)mouthGlow.enabled=false;
            foreach(var shape in _physical)if(shape!=null && shape.name!="Body")shape.enabled=false;
            if(battleMusic!=null)musicVolume=battleMusic.volume;
            if(TryGetComponent<AudioSource>(out var voice) && voice.clip!=null)voice.Play();
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader!=null)
            {
                stoneSurface=new Material(shader){name="Dragon Stone",color=new Color(.49f,.47f,.42f)};
                darkStone=new Material(stoneSurface){name="Broken Dragon Stone",color=new Color(.28f,.26f,.23f)};
                stoneSurface.SetFloat("_Smoothness",.08f);darkStone.SetFloat("_Smoothness",.10f);
            }
            stoneTint=new MaterialPropertyBlock();
            var renderers=GetComponentsInChildren<MeshRenderer>(true);
            var active=new List<StonePart>();
            foreach(var renderer in renderers)
            {
                if(!renderer.enabled || (!renderer.gameObject.activeInHierarchy && renderer.name!="SleepingLid") || renderer.sharedMaterial==null || renderer.transform.IsChildOf(_flame))continue;
                string part=renderer.name;
                bool early=renderer.transform.IsChildOf(_head) || part.Contains("FlexibleScaledNeck");
                bool late=renderer.transform.IsChildOf(_tail) || part.Contains("Wing");
                bool detail=part.Contains("разлом",System.StringComparison.OrdinalIgnoreCase) || part.Contains("скол",System.StringComparison.OrdinalIgnoreCase) || part.Contains("надрыв",System.StringComparison.OrdinalIgnoreCase);
                // The authored membranes have no back faces of their own.
                bool membrane=part=="ScallopedBatWingMembrane" && renderer.sharedMaterial.HasProperty("_Cull") &&
                    renderer.sharedMaterial.GetFloat("_Cull")==0f;
                if(membrane && stoneWingSurface==null && stoneSurface!=null && stoneSurface.HasProperty("_Cull"))
                {
                    stoneWingSurface=new Material(stoneSurface){name="Dragon Stone Wing"};
                    stoneWingSurface.SetFloat("_Cull",0f);
                }
                renderer.GetPropertyBlock(stoneTint);
                var color=stoneTint.HasColor("_BaseColor")?stoneTint.GetColor("_BaseColor"):renderer.sharedMaterial.color;
                float start=renderer.transform.IsChildOf(_throatR.transform)?0:early?.55f:late?2.45f:1.55f;
                active.Add(new StonePart{Renderer=renderer,Original=color,Start=start,Detail=detail,WingMembrane=membrane});
            }
            stoneParts=active.ToArray();
            SetState("Каменеет");
            FX.Sparkle(_throatR.transform.position,new Color(.53f,.49f,.39f));
        }

        void UpdatePetrification(float dt)
        {
            NoGlow();
            HeadTo(new Vector3(0,.89f,3.83f),dt);
            _head.localRotation=Quaternion.RotateTowards(_head.localRotation,Quaternion.Euler(16,0,6),dt*18);
            if(battleMusic!=null)battleMusic.volume=Mathf.Min(battleMusic.volume,musicVolume*(1-Mathf.Clamp01(StateTime/StoneDuration)));
            for(int i=0;i<stoneParts.Length;i++)
            {
                var part=stoneParts[i];
                if(part.Converted || part.Renderer==null)continue;
                float amount=Mathf.SmoothStep(0,1,(StateTime-part.Start)/1.35f);
                if(amount<=0)continue;
                var material=part.Detail?darkStone:part.WingMembrane && stoneWingSurface!=null?stoneWingSurface:stoneSurface;
                var color=material!=null?material.color:new Color(.45f,.43f,.40f);
                Prim.SetColor(part.Renderer,Color.Lerp(part.Original,color,amount),Color.black);
                if(amount<1)continue;
                if(material!=null)
                {
                    var materials=part.Renderer.sharedMaterials;
                    for(int j=0;j<materials.Length;j++)materials[j]=material;
                    part.Renderer.sharedMaterials=materials;
                    part.Renderer.SetPropertyBlock(null);
                }
                stoneParts[i].Converted=true;
            }
            if(StateTime>=StoneDuration)CompleteVictory();
        }

        Vector3 RewardPoint(float side)
        {
            var origin=transform.position;
            for(int i=0;i<12;i++)
            {
                float angle=side+30*i;
                var point=origin+Quaternion.AngleAxis(angle,Vector3.up)*transform.forward*5.25f;
                if(Physics.Raycast(point+Vector3.up*2,Vector3.down,out var hit,2.4f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(hit.point.y-DungeonManager.Origin.y)<.2f &&
                    !Physics.CheckSphere(hit.point+Vector3.up*.29f,.19f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    return hit.point+Vector3.up*.14f;
            }
            return GroundAt(0)+Vector3.right*4+Vector3.up*.14f;
        }
        void CompleteVictory()
        {
            if(Victory)return;
            Victory=true;
            if(battleMusic!=null)battleMusic.Stop();
            var dungeon=Dungeon;
            var parent=dungeon!=null?dungeon.WorldRoot:null;
            DungeonLoot.Create(ItemId.DragonMeat,1,parent,RewardPoint(-18));
            DungeonLoot.Create(ItemId.DragonMeat,1,parent,RewardPoint(18));
            if(GameFlow.I!=null && !GameFlow.I.Save.dragonScaleCollected)
                DungeonLoot.Create(ItemId.DragonScale,1,parent,RewardPoint(0));
            ResolveDefeat(DeathReason.DragonDefeated,true);
            if(dungeon!=null)dungeon.OnDragonDefeated();
            GameEvents.RaiseDragonVictory(this);
        }

        protected override void CancelAttack()
        {
            ClearRain();ClearShadow();if(_flame!=null)_flame.gameObject.SetActive(false);
            _head.localRotation=Quaternion.identity;
            if(Airborne || State=="Башня" || State=="Дождь" || State=="Тень посадки"){transform.position=GroundAt(0);SetAirborne(false);}
            base.CancelAttack();
        }
        protected override void OnPlayerDied()
        {
            if(Victory || IsPetrifying)return;
            CancelAttack();_phase=1;_throatHits=0;_deck.Clear();_lastAttack=null;_perch=-1;
            ScalesDamaged=WingDamaged=false;FallWeight=0;
            transform.position=GroundAt(0);BeginSleep();
        }
        protected override void OnCleanup(){ClearRain();ClearShadow();if(fireMesh!=null)Destroy(fireMesh);}
        protected override void OnDestroy()
        {
            base.OnDestroy();
            if(stoneSurface!=null)Destroy(stoneSurface);
            if(darkStone!=null)Destroy(darkStone);
            if(stoneWingSurface!=null)Destroy(stoneWingSurface);
        }
    }
}



