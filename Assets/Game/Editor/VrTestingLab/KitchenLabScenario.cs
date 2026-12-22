#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorLab
{
    public static partial class VrLabSession
    {
        // Optional command-line driver. A normal interactive editor never starts/stops a test
        // or exits on its own. The session-state flag survives Play Mode domain reloads.
        const string KitchenCliKey = "Podz.KitchenCli.";
        static readonly string[] KitchenCases = { "Test Kitchen", "Test Kitchen Sweep", "Test Kitchen Ladle", "Profile Kitchen", "Profile Kitchen Load" };

        [InitializeOnLoadMethod]
        static void ArmKitchenCli()
        {
            EditorApplication.update -= TickKitchenCli;
            EditorApplication.update += TickKitchenCli;
        }

        public static void RunKitchenChecks()
        {
            int only = -1;
            string[] args = System.Environment.GetCommandLineArgs();
            int flag = System.Array.IndexOf(args, "-kitchenCase");
            if (flag >= 0 && (flag + 1 >= args.Length || !int.TryParse(args[flag + 1], out only) || only < 0 || only >= KitchenCases.Length))
                throw new System.ArgumentException("-kitchenCase must be between 0 and 4.");
            SessionState.SetBool(KitchenCliKey + "run", true);
            SessionState.SetInt(KitchenCliKey + "only", only);
            SessionState.SetInt(KitchenCliKey + "index", only < 0 ? 0 : only);
            SessionState.SetInt(KitchenCliKey + "phase", 0);
            SessionState.SetBool(KitchenCliKey + "failed", false);
        }

        static void TickKitchenCli()
        {
            if (!SessionState.GetBool(KitchenCliKey + "run", false) || EditorApplication.isCompiling) return;
            int phase = SessionState.GetInt(KitchenCliKey + "phase", 0);
            int i = SessionState.GetInt(KitchenCliKey + "index", 0);
            try
            {
                if (phase == 0)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating) return;
                    SessionState.SetInt(KitchenCliKey + "phase", 1);
                    SessionState.SetString(KitchenCliKey + "report", "");
                    Debug.Log("[Kitchen CLI] Start " + KitchenCases[i]);
                    if (i == 4) ProfileKitchenLoad(); else if (i == 3) ProfileKitchen(); else Start(KitchenCases[i], false, 20261218);
                }
                else if (phase == 1)
                {
                    if (!Active || string.IsNullOrEmpty(OutputDirectory)) return;
                    SessionState.SetString(KitchenCliKey + "report", System.IO.Path.Combine(OutputDirectory, "report.json"));
                    SessionState.SetInt(KitchenCliKey + "phase", 2);
                }
                else if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    var path = SessionState.GetString(KitchenCliKey + "report", "");
                    var report = JsonUtility.FromJson<LabReport>(System.IO.File.ReadAllText(path));
                    string expected = i == 4 ? "stress-recovered" : i == 2 ? "ladle-portion-cleanup" : "automatic-cleanup";
                    bool ok = report.observations != null &&
                        System.Array.Exists(report.observations, o => o.name == expected && o.status == "PASS") &&
                        !System.Array.Exists(report.observations, o => o.status == "FAIL");
                    Debug.Log("[Kitchen CLI] " + KitchenCases[i] + (ok ? " PASS " : " FAIL ") + path);
                    if (!ok) SessionState.SetBool(KitchenCliKey + "failed", true);
                    if (++i < KitchenCases.Length && SessionState.GetInt(KitchenCliKey + "only", -1) < 0)
                    {
                        SessionState.SetInt(KitchenCliKey + "index", i);
                        SessionState.SetInt(KitchenCliKey + "phase", 0);
                    }
                    else
                    {
                        SessionState.EraseBool(KitchenCliKey + "run");
                        EditorApplication.Exit(SessionState.GetBool(KitchenCliKey + "failed", true) ? 1 : 0);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                SessionState.EraseBool(KitchenCliKey + "run");
                EditorApplication.Exit(2);
            }
        }

        [MenuItem(Menu + "Test Kitchen")]
        public static void TestKitchen() => Start("Test Kitchen", false, 20261218);

        [MenuItem(Menu + "Test Kitchen Sweep")]
        public static void TestKitchenSweep() => Start("Test Kitchen Sweep", false, 20261218);

        [MenuItem(Menu + "Test Kitchen Ladle")]
        public static void TestKitchenLadle() => Start("Test Kitchen Ladle", false, 20261218);

        [MenuItem(Menu + "Profile Kitchen Load")]
        public static void ProfileKitchenLoad() => StartPerformance("kitchen-load", "Test Kitchen Load");

        [MenuItem(Menu + "Profile Kitchen")]
        public static void ProfileKitchen() => StartPerformance("kitchen", "Test Kitchen");
    }

    public static partial class LabGameScenario
    {
        public static bool IsKitchenTest(string name) =>
            name == "Test Kitchen Load" || name == "Test Kitchen" || name == "Test Kitchen Sweep" || name == "Test Kitchen Ladle";

        sealed partial class Runner
        {
            IEnumerator KitchenHand(bool left, Vector3 position, Quaternion rotation, bool grip, string label, int frames = 6)
            {
                var pose = VirtualVrInput.FromWorldPose(position, rotation);
                var hand = new VrHand { pose = pose, grip = grip ? 1 : 0 };
                if (left) frame.left = hand;
                else frame.right = hand;
                frame.label = label;
                frame.frames = 1;
                for (int i = 0; i < frames; ++i) { send(frame); yield return null; }
            }

            IEnumerator KitchenGrip(Vector3 at, string label, bool left = false)
            {
                yield return KitchenHand(left, at, Quaternion.identity, false, label + "-reach");
                yield return KitchenHand(left, at, Quaternion.identity, true, label + "-grip");
            }

            static readonly bool TraceLadle = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kitchenTrace") >= 0;
            // Log measured positions only. No transforms, rigidbodies or recipe state are driven here.
            static void TraceKitchen(string label, Cauldron pot, KitchenPiece piece, Transform carrier)
            {
                if (piece == null || !piece.isActiveAndEnabled || !TraceLadle) return;
                var rb = piece.GetComponent<Rigidbody>();
                var wp = rb.worldCenterOfMass;
                var hits = Physics.RaycastAll(wp + Vector3.up * .003f, Vector3.down, .65f,
                    ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
                var supports = "";
                foreach (var h in hits)
                {
                    if (h.collider.attachedRigidbody == rb) continue;
                    supports += h.collider.name + ":" + h.distance.ToString("F3") + ";";
                    if (supports.Length > 130) break;
                }
                Debug.Log($"[Kitchen trajectory] {label} t={DTime.Now:F3} id={piece.GetEntityId()} attached={piece.Attached} rb={rb.position:F3} center={wp:F3} v={rb.linearVelocity:F3} potLocal={pot.transform.InverseTransformPoint(wp):F3} rimY={pot.WorldRimY:F3} tip={carrier.position:F3} up={carrier.up:F3} supports={supports}");
            }

            IEnumerator KitchenLoadProfile(KitchenBoard board, Cauldron pot, BoxCollider dispenser)
            {
                var id = Quaternion.identity;
                var up = Vector3.up;
                var knife = Tool.FindWorldTool(ToolType.Knife);
                if (knife == null || knife.Home == null) { check("stress-knife", false, "No knife"); yield break; }
                var sources = new Ingredient[2];
                IEnumerator Window(string label,int want)
                {
                    // Statistics only; no activation/spawning, body editing, or injected hits.
                    var meshes = new System.Collections.Generic.HashSet<Mesh>();
                    var mats = new System.Collections.Generic.HashSet<Material>();
                    int bodies=0,solids=0;
                    foreach (var p in KitchenPiece.All)
                    {
                        if (p == null || !p.isActiveAndEnabled) continue;
                        if (p.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic) bodies++;
                        if (p.TryGetComponent<Collider>(out var c) && c.enabled) solids++;
                        var mf=p.GetComponentInChildren<MeshFilter>();
                        if (mf!=null && mf.sharedMesh!=null) meshes.Add(mf.sharedMesh);
                        var mr=p.GetComponentInChildren<MeshRenderer>();
                        if (mr!=null) foreach(var m in mr.sharedMaterials) if (m!=null) mats.Add(m);
                    }
                    var parked=Resources.FindObjectsOfTypeAll<KitchenPiece>().Length-KitchenPiece.All.Count;
                    check(label+"-geometry",KitchenPiece.All.Count==want && bodies==want && solids==want && meshes.Count==want,
                        $"live={KitchenPiece.All.Count}, dynamic bodies={bodies}, colliders={solids}, unique meshes={meshes.Count}, shared materials={mats.Count}, inactive pool={parked}");
                    int min=KitchenPiece.All.Count,max=min;
                    frame.label=label+"-warm"; frame.frames=1;
                    for (int t=0;t<60;t++) {send(frame);yield return null;}
                    frame.label=label;
                    for (int t=0;t<360;t++) {min=Mathf.Min(min,KitchenPiece.All.Count);max=Mathf.Max(max,KitchenPiece.All.Count);send(frame);yield return null;}
                    check(label+"-steady",min==want && max==want,$"360 frames after warmup; min={min}, max={max}");
                }
                yield return Window("load-00",0);
                for (int n=0;n<2;n++)
                {
                    yield return KitchenGrip(dispenser.bounds.center,"load-carrot");
                    var src = P.Right.Held as Ingredient;
                    sources[n]=src;
                    if (src==null || src.Id!=ItemId.Carrot) {check("stress-dispense-"+n,false,"No carrot from pantry");yield break;}
                    var drop=board.transform.position+board.transform.right*(n==0?-.122f:.122f)+up*.061f-Vector3.forward*.06f;
                    yield return KitchenHand(false,drop,id,true,"load-place",22);
                    yield return KitchenHand(false,drop,id,false,"load-settle",38);
                    yield return KitchenGrip(knife.Home.position,"load-knife");
                    if(P.Right.HeldTool!=knife){check("stress-grip-"+n,false,"No knife in hand"); yield break;}
                    var edge=P.Right.transform.InverseTransformPoint(knife.KitchenEdgeCenter);
                    int misses=0;
                    for(int attempt=0;attempt<48 && src.Pieces<15;attempt++)
                    {
                        var candidates=KitchenPiece.All.FindAll(p=>p!=null && p.Source==src && !p.Spoiled && !p.IsHeld);
                        candidates.Sort((a,b)=>b.GetComponent<BoxCollider>().bounds.size.x.CompareTo(a.GetComponent<BoxCollider>().bounds.size.x));
                        Bounds bounds = candidates.Count!=0 ? candidates[misses%candidates.Count].GetComponent<BoxCollider>().bounds : src.GetComponent<BoxCollider>().bounds;
                        var target=bounds.center;
                        var start=target-edge+up*.1f;
                        int before=src.Pieces;
                        yield return KitchenHand(false,start,id,true,"load-align",6);
                        var cutLabel=n==0 && before==1 ? "load-first-cut" : "load-cut";
                        for(int j=1;j<=10;j++)
                            yield return KitchenHand(false,start-up*(.01f*j),id,true,cutLabel,1);
                        yield return KitchenHand(false,target-edge,id,true,cutLabel,9);
                        yield return KitchenHand(false,start,id,true,"load-lift",12);
                        misses=src.Pieces==before?misses+1:0;
                    }
                    check("stress-cut-"+n,src.Pieces==15 && src.Hits==14,$"pieces={src.Pieces}, cuts={src.Hits}");
                    if(src.Pieces!=15 || src.Hits!=14) yield break;
                    yield return KitchenHand(false,knife.Home.position,id,true,"stress-holster");
                    yield return KitchenHand(false,knife.Home.position,id,false,"stress-release");
                    yield return Window(n==0 ? "load-15" : "load-30",15*(n+1));
                }
                var handle=new Vector3(-.278f,.014f,0);
                yield return KitchenGrip(board.transform.TransformPoint(handle),"stress-board",true);
                check("stress-board",board.Holder==P.Left && board.Count==30,$"held={board.Count} of 30");
                if(board.Holder!=P.Left) yield break;
                var lip=pot.MouthPosition+up*.16f+Vector3.forward*.14f;
                var edgePos=new Vector3(0,0,-.2f);
                yield return KitchenHand(true,lip + handle-edgePos,id,true,"stress-level-carry",26);
                for(int angle=1;angle<=90;angle++)
                {
                    var rot=Quaternion.Euler(-angle,0,0);
                    yield return KitchenHand(true,lip+rot*(handle-edgePos),rot,true,angle<50?"load-pre-dump":"load-simultaneous-drop",1);
                }
                for(int i=0;i<650 && KitchenPiece.All.Count!=0;i++){send(frame);yield return null;}
                yield return Window("load-recovered",0);
                check("stress-recovered",sources[0]==null && sources[1]==null && KitchenPiece.All.Count==0,
                    $"live={KitchenPiece.All.Count}, leftovers from either source={(sources[0]!=null || sources[1]!=null)}");
            }

            IEnumerator KitchenTest(string scenario)
            {
                var kitchen = Kitchen.I;
                var board = kitchen != null ? kitchen.Board : null;
                var pot = Cauldron.All.Find(c => c != null && c.Large && c.isActiveAndEnabled);
                var pitcher = WaterPitcher.I;
                var tap = TavernTap.Find(DrinkKind.Water);
                bool ready = board != null && pot != null && tap != null && pitcher != null && Fridge.I != null;
                check("kitchen-stations", ready, "Board, pitcher, water tap, fridge and large pot in Main");
                if (!ready) yield break;
                // A visual pot bottom must not put a spherical physics cap across its mouth.
                foreach (var testedPot in Cauldron.All)
                {
                    if (testedPot == null || !testedPot.isActiveAndEnabled) continue;
                    float rim = testedPot.WorldRimY;
                    var origin = testedPot.MouthPosition;
                    origin.y = rim + .5f;
                    float top = float.NegativeInfinity;
                    string support = "none";
                    foreach (var hit in Physics.RaycastAll(origin, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.GetComponentInParent<Cauldron>() != testedPot || hit.point.y <= top) continue;
                        support = hit.collider.name;
                        top = hit.point.y;
                    }
                    check(testedPot.Large ? "large-pot-mouth-open" : "small-pot-mouth-open", top < rim - .035f,
                        $"first pot solid={support}, topY={top:F3}, rimY={rim:F3}");
                }
                Neutral();
                var identity = Quaternion.identity;
                var above = Vector3.up;
                // All interactions below use tracked device poses and Grip, including water.
                yield return KitchenGrip(pitcher.transform.TransformPoint(0, .18f, 0), "pitcher");
                check("pitcher-in-hand", pitcher.Holder == P.Right, "Grip at the pitcher");
                if (pitcher.Holder != P.Right) yield break;
                var opening = P.Right.transform.InverseTransformPoint(pitcher.Opening);
                yield return KitchenHand(false, tap.Outlet - above * .1f - opening, identity, true, "fill-pitcher", 90);
                check("pitcher-filled", pitcher.Contents == DrinkKind.Water, "Water from the tap");
                if (pitcher.Contents != DrinkKind.Water) yield break;
                var spout = P.Right.transform.InverseTransformPoint(pitcher.Spout);
                var pour = Quaternion.Euler(64, 0, 0);
                var grip = pot.MouthPosition + above * .24f - pour * spout;
                yield return KitchenHand(false, grip, pour, true, "pour-water", 95);
                yield return KitchenHand(false, grip, pour, false, "return-pitcher");
                check("water-in-pot", pot.State == SoupState.Water, pot.State.ToString());
                if (pot.State != SoupState.Water) yield break;

                if (!Fridge.I.Slots.TryGetValue(ItemId.Carrot, out var slot) || slot == null || !slot.TryGetComponent<BoxCollider>(out var slotBox))
                { check("carrot-slot", false, "Missing pantry carrot dispenser or collider"); yield break; }
                if (scenario == "Test Kitchen Load")
                {
                    yield return KitchenLoadProfile(board, pot, slotBox);
                    yield break;
                }
                yield return KitchenGrip(slotBox.bounds.center, "carrot");
                var root = P.Right.Held as Ingredient;
                check("one-carrot", root != null && root.Id == ItemId.Carrot, "Picked from pantry");
                if (root == null || root.Id != ItemId.Carrot) yield break;
                Vector3 center = board.transform.position;
                var drop = center + above * .061f - Vector3.forward * .06f;
                yield return KitchenHand(false, drop, identity, true, "center-on-board", 22);
                yield return KitchenHand(false, drop, identity, false, "settle", 38);
                bool onBoard = root != null && kitchen.OnBoard(root.transform.position);
                check("on-board", onBoard, root != null ? root.transform.position.ToString("F3") : "Carrot was lost");
                if (!onBoard) yield break;
                var knife = Tool.FindWorldTool(ToolType.Knife);
                if (knife == null || knife.Home == null) { check("knife-exists", false, "Kitchen belt"); yield break; }
                yield return KitchenGrip(knife.Home.position, "belt-knife");
                check("knife-grabbed", P.Right.HeldTool == knife, "Right Grip");
                if (P.Right.HeldTool != knife) yield break;
                Vector3 edge = P.Right.transform.InverseTransformPoint(knife.KitchenEdgeCenter);
                for (int i = 0; i < 4; ++i)
                {
                    Vector3 target = root.transform.position;
                    float width = 0;
                    foreach (var p in KitchenPiece.All)
                    {
                        if (p.Source != root) continue;
                        var bounds = p.GetComponent<BoxCollider>().bounds;
                        if (bounds.size.x <= width) continue;
                        target = bounds.center;
                        width = bounds.size.x;
                    }
                    var start = target - edge + above * .1f;
                    yield return KitchenHand(false, start, identity, true, "knife-align");
                    for (int j = 1; j <= 10; ++j)
                        yield return KitchenHand(false, start - above * (.01f * j), identity, true, "knife-cut", 1);
                    yield return KitchenHand(false, target - edge, identity, true, "knife-stationary", 9);
                    bool split = root.Pieces == i + 2 && root.Hits == i + 1 && root.Prepared == (i >= 1);
                    check("single-cut-" + i, split, $"parts={root.Pieces}, hits={root.Hits}, prepared={root.Prepared}");
                    if (!split) yield break;
                    yield return KitchenHand(false, start, identity, true, "knife-lift", 12);
                }
                Shot("five-pieces");
                var ledger = root.Portion.Ledger;
                yield return KitchenHand(false, knife.Home.position, identity, true, "holster-knife");
                yield return KitchenHand(false, knife.Home.position, identity, false, "release-knife");
                if (scenario == "Test Kitchen Ladle")
                {
                    var ladle = Tool.FindWorldTool(ToolType.Ladle);
                    if (ladle == null || ladle.Home == null || ladle.Tip == null)
                    { check("ladle-exists", false, "Ladle, belt anchor or bowl is missing"); yield break; }
                    yield return KitchenGrip(ladle.Home.position, "ladle");
                    check("ladle-in-hand", P.Right.HeldTool == ladle, "Right Grip");
                    if (P.Right.HeldTool != ladle) yield break;
                    var tip = P.Right.transform.InverseTransformPoint(ladle.Tip.position);
                    var seen = new System.Collections.Generic.HashSet<KitchenPiece>();
                    var misses = new System.Collections.Generic.HashSet<KitchenPiece>();
                    var supportsCut = typeof(KitchenBoard).GetMethod("SupportsCut",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    int trips = 0;
                    for (int attempt = 1; attempt <= 8 && !ledger.Complete; attempt++)
                    {
                        KitchenPiece target = null;
                        float smallest = float.PositiveInfinity;
                        foreach (var piece in KitchenPiece.All)
                        {
                            if (piece == null || piece.Source != root || piece.IsHeld || piece.Attached || piece.Spoiled ||
                                misses.Contains(piece) || !piece.TryGetComponent<BoxCollider>(out var box)) continue;
                            var ext = box.bounds.extents;
                            float radius = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
                            if (radius < smallest) { target = piece; smallest = radius; }
                        }
                        if (target == null) break;
                        int before = ledger.Count(pot.PotId);
                        var here = target.transform.position;
                        var approach = here - Vector3.forward * .072f;
                        if (trips > 0)
                        {
                            var start = ladle.Tip.position;
                            var startRot = P.Right.transform.rotation;
                            var highStart = start + above * .18f;
                            for (int i = 1; i <= 12; i++)
                            {
                                var rot = Quaternion.Slerp(startRot, identity, i/12f);
                                yield return KitchenHand(false, Vector3.Lerp(start,highStart,i/12f) - rot*tip,rot,true,"right-ladle",1);
                            }
                            for (int i = 1; i <= 54; i++)
                                yield return KitchenHand(false,Vector3.Lerp(highStart,approach+above*.18f,i/54f)-tip,identity,true,"carry-back",1);
                            for (int i = 1; i <= 16; i++)
                                yield return KitchenHand(false,approach+above*(.18f*(1-i/16f))-tip,identity,true,"lower-ladle",1);
                        }
                        for (int i = 0; i <= 18 && board.LadleCount == 0; ++i)
                            yield return KitchenHand(false, here + Vector3.forward*((i-12)*.006f) - tip, identity, true, "scoop", 1);
                        int scooped = board.LadleCount;
                        if (scooped == 0)
                        {
                            misses.Add(target);
                            Debug.Log($"[Kitchen ladle] missed target extents={target.GetComponent<BoxCollider>().bounds.extents:F3} at {here:F3}");
                            continue;
                        }
                        trips++;
                        var passenger = KitchenPiece.All.Find(p => p != null && p.Source == root && p.Attached);
                        bool distinct = passenger != null && seen.Add(passenger);
                        check("scooped-" + trips, scooped == 1 && distinct, $"scooped={scooped}, distinct={distinct}, trip={trips}");
                        if (scooped != 1 || !distinct) yield break;
                        if (trips == 1)
                        {
                            bool deckSupportsNeighbour = false;
                            if (supportsCut != null)
                                foreach (var p in KitchenPiece.All)
                                    if (p != null && p.Source == root && !p.Attached &&
                                        (bool)supportsCut.Invoke(board,new object[]{p})) { deckSupportsNeighbour=true; break; }
                            bool inCup = supportsCut != null && (bool)supportsCut.Invoke(board,new object[]{passenger});
                            check("ladle-not-cut-support", supportsCut != null && !inCup && deckSupportsNeighbour,
                                $"cup cuttable={inCup}, neighbouring board piece cuttable={deckSupportsNeighbour}");
                        }
                        var scoopFrom = ladle.Tip.position;
                        var overPot = pot.MouthPosition + above*.19f;
                        for (int i=1;i<=12;i++)
                            yield return KitchenHand(false,scoopFrom+above*(.14f*i/12f)-tip,identity,true,"lift-ladle",1);
                        for (int i=1;i<=54;i++)
                            yield return KitchenHand(false,Vector3.Lerp(scoopFrom+above*.14f,overPot,i/54f)-tip,identity,true,"carry-ladle",1);
                        bool held = board.LadleCount == 1 && ledger.Count(pot.PotId) == before && pot.Contents.Count == 0;
                        check("held-in-ladle-" + trips, held, $"trip={trips}, carried={board.LadleCount}, landed={ledger.Count(pot.PotId)}");
                        if (!held) yield break;
                        TraceKitchen("carry-ladle", pot, passenger, ladle.Tip);
                        float startDrop = DTime.Now;
                        for (int i = 1; i <= 30; ++i)
                        {
                            var rot = Quaternion.Euler(0, 0, i*3);
                            yield return KitchenHand(false, overPot - rot*tip, rot, true, "tip-ladle",1);
                            if (i >= 15 && i <= 24 || i == 30) TraceKitchen("tip-" + i, pot, passenger, ladle.Tip);
                        }
                        for (int i=0; i<540 && DTime.Now-startDrop<6f && ledger.Count(pot.PotId)<before+1;++i)
                        {
                            if (i==0||i==15||i==35||i==90||i==240) TraceKitchen("fall-"+i,pot,passenger,ladle.Tip);
                            send(frame); yield return null;
                        }
                        bool landed = ledger.Locked && board.LadleCount == 0 && ledger.Count(pot.PotId) == before+1;
                        check("ladle-drop-" + trips,landed,$"trip={trips}, landed={ledger.Count(pot.PotId)}, elapsed={DTime.Now-startDrop:F3}s");
                        if (!landed) yield break;
                        if (before+1 < ledger.Required)
                            check(trips==1 ? "ladle-no-premature-credit" : "ladle-no-premature-credit-"+trips,
                                !ledger.Complete && pot.Contents.Count == 0,$"landed={before+1}, recipe={pot.Contents.Count}");
                    }
                    bool credited = ledger.Complete && ledger.Required==4 && ledger.Count(pot.PotId)==4 &&
                        trips==4 && seen.Count==4 && pot.Contents.Count==1 && pot.Contents[0]==ItemId.Carrot;
                    check("ladle-portion-credit",credited,$"trips={trips}, distinct={seen.Count}, landed={ledger.Count(pot.PotId)}, recipe={pot.Contents.Count}");
                    if (!credited) yield break;
                    for (int i=0;i<300 && root!=null;i++) { send(frame); yield return null; }
                    int residual=KitchenPiece.All.FindAll(p=>p!=null && object.ReferenceEquals(p.Source,root)).Count;
                    check("ladle-portion-cleanup",root==null && residual==0 && pot.Contents.Count==1 && pot.Contents[0]==ItemId.Carrot,
                        $"portion fragments={residual}, recipe={pot.Contents.Count}");
                    yield break;
                }

                Vector3 handle = new Vector3(-.278f, .014f, 0);
                yield return KitchenGrip(board.transform.TransformPoint(handle), "board", true);
                check("board-grabbed", board.Holder == P.Left && board.Count == 5, $"carried={board.Count}");
                if (board.Holder != P.Left || board.Count != 5) yield break;
                var edgePoint = pot.MouthPosition + above * .16f + Vector3.forward * .14f;
                var openEdge = new Vector3(0, 0, -.2f);
                yield return KitchenHand(true, edgePoint + handle - openEdge, identity, true, "level-carry", 26);
                int angle = scenario == "Test Kitchen Sweep" ? 25 : 49;
                for (int i = 1; i <= angle; i++)
                {
                    var rot = Quaternion.Euler(-i, 0, 0);
                    yield return KitchenHand(true, edgePoint + rot * (handle - openEdge), rot, true, "controlled-tilt", 1);
                }
                var heldRotation = Quaternion.Euler(-angle, 0, 0);
                yield return KitchenHand(true, edgePoint + heldRotation * (handle - openEdge), heldRotation, true, "hold-below-limit", 18);
                check("steady-over-pot", !ledger.Locked && board.Count == 5 && pot.Contents.Count == 0,
                    $"angle={angle}, on board={board.Count}");
                if (scenario == "Test Kitchen Sweep")
                {
                    // One palm-width pass is not supposed to push pieces outside the contacted lane.
                    // Start at the centre, then aim each return stroke at a real remaining piece.
                    for (int lane = 0; lane < 6 && board.Count != 0; lane++)
                    {
                        var remaining = KitchenPiece.All.Find(p => p != null && p.Source == root && p.Attached);
                        if (remaining == null) break;
                        float x = lane == 0 ? 0f : board.transform.InverseTransformPoint(remaining.transform.position).x;
                        var from = board.transform.InverseTransformPoint(P.Right.transform.position);
                        for (int i = 1; i <= 8; i++)
                            yield return KitchenHand(false, board.transform.TransformPoint(Vector3.Lerp(from,new Vector3(from.x,.24f,from.z),i/8f)),identity,false,"lift-hand",1);
                        for (int i = 1; i <= 14; i++)
                            yield return KitchenHand(false,board.transform.TransformPoint(Vector3.Lerp(new Vector3(from.x,.24f,from.z),new Vector3(x,.24f,.17f),i/14f)),identity,false,"return-above-board",1);
                        for (int i = 1; i <= 8; i++)
                            yield return KitchenHand(false,board.transform.TransformPoint(x,Mathf.Lerp(.24f,.045f,i/8f),.17f),identity,false,"lower-to-lane",1);
                        for (int i = 0; i <= 57; i++)
                            yield return KitchenHand(false, board.transform.TransformPoint(x, .045f, .17f - i * .008f),
                                identity, false, "sweep-free-hand", 1);
                        Debug.Log($"[Kitchen sweep] lane={lane}, x={x:F3}, remaining={board.Count}, landed={ledger.Count(pot.PotId)}");
                    }
                    check("sweep-cleared-deck", board.Count == 0, $"on board={board.Count}");
                }
                else
                {
                    for (int i = 50; i <= 90; i++)
                    {
                        var rot = Quaternion.Euler(-i, 0, 0);
                        yield return KitchenHand(true, edgePoint + rot * (handle - openEdge), rot, true, "tip-board", i == 50 ? 6 : 1);
                        if (i == 50) check("release-at-50", board.Count == 0, $"on board={board.Count}");
                    }
                }
                // The laboratory fixes simulation time to 1/72 second per frame.
                // Wait for observable outcomes with timeouts; do not force physics or game state.
                float startFall = DTime.Now;
                for (int i = 0; i < 540 && DTime.Now - startFall < 6f && (!ledger.Complete || pot.Contents.Count == 0); i++)
                { send(frame); yield return null; }
                check("single-credit", ledger.Total == 5 && ledger.Required == 4 && ledger.Complete && ledger.Count(pot.PotId) == ledger.Required && pot.Contents.Count == 1 &&
                    pot.Contents[0] == ItemId.Carrot, $"hits={ledger.Count(pot.PotId)}, contents={pot.Contents.Count}, elapsed={DTime.Now - startFall:F3}s");
                Shot("after-transfer");
                for (int i = 0; i < 300 && root != null; i++) { send(frame); yield return null; }
                int leftovers = KitchenPiece.All.FindAll(p => p != null && object.ReferenceEquals(p.Source, root)).Count;
                check("automatic-cleanup", root == null && leftovers == 0 && pot.Contents.Count == 1 &&
                    pot.Contents[0] == ItemId.Carrot, $"portion fragments={leftovers}, recipe={pot.Contents.Count}");
            }
        }
    }
}
#endif
