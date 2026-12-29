using UnityEngine;

namespace Podz
{
    [DefaultExecutionOrder(80)]
    public sealed class HunterAvatar : MonoBehaviour
    {
        [System.Serializable]
        public class Hand
        {
            public Transform wrist, palm, upper, lower, elbow;
            public Transform[] fingerBones;
            [Tooltip("Visual wrist offset in controller-local metres.")]
            public Vector3 controllerPositionOffset;
            [Tooltip("Visual wrist rotation in controller-local degrees.")]
            public Vector3 controllerRotationOffset;
        }
        [System.Serializable]
        public class Leg
        {
            public Transform upper, lower, foot, knee;
        }
        [System.Serializable]
        public class Socket
        {
            public ToolType tool;
            public Transform mount;
        }

        [System.Serializable]
        public class HeldToolPose
        {
            public ToolType tool;
            [Tooltip("Position of the grasp in tool-local metres.")]
            public Vector3 gripPoint;
            [Tooltip("Second-hand grasp on the cleaver; does not change hit detection.")]
            public Vector3 supportGripPoint;
            [Range(0, 100)] public float leftYaw;
            [Range(-100, 0)] public float rightYaw;
        }

        public Transform waist, chest, midriff, head, neck, packMount, packVisual;
        public Hand left, right;
        public Leg leftLeg, rightLeg;
        public Socket[] sockets;
        [Min(1.05f)] public float visualEyeHeight=1.62f;
        [Range(.75f,1.3f)] public float armLength=1.03f;
        [Range(0,.35f)] public float seatedDrop=.20f;
        public bool visibleBody=true;
        public bool seated;
        public bool showOnDesktop;
        public bool useAvatarMounts=true;
        [Header("Visual grip profiles")]
        public HeldToolPose[] toolGrips;
        [Header("Body follows the headset")]
        [Range(0, 40)] public float freeHeadYaw = 22;
        [Range(30, 90)] public float bodyTurnStartsAt = 42;
        [Min(1)] public float bodyTurnSpeed = 100;
        [Range(0, .15f)] public float bodyFollowSlack = .06f;

        PlayerRig rig;
        const int LocalHeadLayer=28;
        const int CloseViewLayer=29;
        [Header("First-person comfort")]
        public bool clearDownwardView=true;
        [Range(0,.12f)] public float forearmReachAllowance=.085f;
        [Range(0,.3f)] public float nearBodyDistance = .16f;
        [Range(.5f,1f)] public float downViewThreshold = .76f;
        bool closeViewHidden, turningBody, hasPose;
        float lastRigYaw, bodyHeight;
        Vector3 visualFeet;
        Renderer[] torsoRenderers, coatHemRenderers, bagRenderers, leftSleeveRenderers, rightSleeveRenderers;
        readonly System.Collections.Generic.Dictionary<Renderer,int> avatarLayers = new System.Collections.Generic.Dictionary<Renderer,int>();
        Transform[] bodyParts;
        readonly System.Collections.Generic.Dictionary<Transform,UnityEngine.Pose> originalMounts=new System.Collections.Generic.Dictionary<Transform,UnityEngine.Pose>();
        float yaw;
        float lifeTime, weightShift, shoulderCounter, lastLifeYaw, turnLean;
        readonly System.Collections.Generic.List<Transform> clothBones = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Quaternion> clothRest = new System.Collections.Generic.List<Quaternion>();
        readonly System.Collections.Generic.List<SkinnedMeshRenderer> blinkMeshes = new System.Collections.Generic.List<SkinnedMeshRenderer>();
        readonly System.Collections.Generic.List<int> blinkIndices = new System.Collections.Generic.List<int>();

        void BindLifeVisuals()
        {
            clothBones.Clear(); clothRest.Clear(); blinkMeshes.Clear(); blinkIndices.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("HunterCloth_", System.StringComparison.Ordinal) &&
                    !t.name.StartsWith("HunterStrap_", System.StringComparison.Ordinal)) continue;
                clothBones.Add(t); clothRest.Add(t.localRotation);
            }
            foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (mesh.sharedMesh == null) continue;
                int index = mesh.sharedMesh.GetBlendShapeIndex("Blink");
                if (index < 0) continue;
                blinkMeshes.Add(mesh); blinkIndices.Add(index);
            }
        }

        void AnimateLifeDetails(float breath, float pace)
        {
            for (int i = 0; i < clothBones.Count; i++)
            {
                var t = clothBones[i];
                if (t == null) continue;
                float side = t.name.EndsWith("_L", System.StringComparison.Ordinal) ? -1f : 1f;
                float cloth = t.name.StartsWith("HunterCloth_", System.StringComparison.Ordinal) ? 1f : .45f;
                float flutter = Mathf.Sin(lifeTime * 5.2f + side) * (pace > .2f ? .8f : .22f);
                t.localRotation = clothRest[i] * Quaternion.Euler(
                    cloth * (breath * .5f + pace * .65f + flutter),
                    cloth * turnLean * .45f, cloth * side * weightShift * 40f);
            }

            // Closed-open pulse with deterministic varying intervals, no per-frame random state.
            float blinkCycle = Mathf.Repeat(lifeTime, 11.7f);
            float eyeClosure = Mathf.Max(BlinkPulse(blinkCycle - 2.8f), BlinkPulse(blinkCycle - 7.3f));
            for (int i = 0; i < blinkMeshes.Count; i++)
                if (blinkMeshes[i] != null) blinkMeshes[i].SetBlendShapeWeight(blinkIndices[i], eyeClosure * 100f);
        }

        static float BlinkPulse(float elapsed)
        {
            if (elapsed < 0f || elapsed > .19f) return 0f;
            return elapsed < .075f ? Mathf.SmoothStep(0f, 1f, elapsed / .075f)
                : Mathf.SmoothStep(1f, 0f, (elapsed - .075f) / .115f);
        }
        float calibratedEyeHeight, calibrationSample, calibrationTimer;
        bool calibrated;
        struct FootPlant
        {
            public Vector3 planted, from, to;
            public float heading, fromHeading, toHeading;
        }
        FootPlant leftPlant, rightPlant;
        int swingSide, lastSwingSide;
        float swingTime, swingDuration;
        Vector3 lastFeet;
        Transform packHome;
        readonly Quaternion[] handBase=new Quaternion[30];
        readonly Quaternion[] handPose = new Quaternion[30];
        readonly int[] handPoseFrame = { -1, -1 };
        readonly CuffClearance[] cuffFits = { new CuffClearance(), new CuffClearance() };
        struct RuinsArmFrame
        {
            public bool valid;
            public float leftGrip, rightGrip, leftTrigger, rightTrigger, scale, dt;
            public int leftProfile, rightProfile;
            public Tool leftTool, rightTool;
            public Vector3 leftPosition, rightPosition;
            public Quaternion leftRotation, rightRotation;
        }
        RuinsArmFrame ruinsArms;
        bool hideRuinsLeft, hideRuinsRight;

        // Visual accessories may be removed in Prefab Mode; core pose
        // anchors must remain so PC and tracked controller poses still bind.
        public bool HasPoseBindings => waist != null && chest != null && midriff != null &&
            head != null && neck != null && Ready(left) && Ready(right) && Ready(leftLeg) && Ready(rightLeg);

        static bool Ready(Hand hand) => hand != null && hand.wrist != null && hand.palm != null &&
            hand.upper != null && hand.lower != null && hand.elbow != null;
        static bool Ready(Leg leg) => leg != null && leg.upper != null && leg.lower != null &&
            leg.foot != null && leg.knee != null;

        public void Bind(PlayerRig owner)
        {
            rig=owner;
            yaw=lastRigYaw=owner.transform.eulerAngles.y;
            lastFeet=owner.Feet;
            foreach(var piece in head.GetComponentsInChildren<Renderer>(true))piece.gameObject.layer=LocalHeadLayer;
            rig.Cam.cullingMask &= ~((1 << LocalHeadLayer) | (1 << CloseViewLayer));

            var torso = new System.Collections.Generic.List<Renderer>();
            foreach (Transform detail in chest)
                if (detail.TryGetComponent<Renderer>(out var part)) torso.Add(part);
            torso.AddRange(neck.GetComponentsInChildren<Renderer>(true));
            torso.AddRange(midriff.GetComponentsInChildren<Renderer>(true));
            torsoRenderers = torso.ToArray();
            torso.Clear();
            foreach (Transform detail in waist)
                if (detail.name.StartsWith("Кожаная куртка") && detail.TryGetComponent<Renderer>(out var hem))
                    torso.Add(hem);
            coatHemRenderers = torso.ToArray();
            bagRenderers = packVisual != null ? packVisual.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
            leftSleeveRenderers = CollectSleeves(left);
            rightSleeveRenderers = CollectSleeves(right);
            fullSleeves.Clear();
            FindFullSleeves(left, leftSleeveRenderers);
            FindFullSleeves(right, rightSleeveRenderers);
            SaveLayers(torsoRenderers);
            SaveLayers(coatHemRenderers);
            SaveLayers(bagRenderers);
            SaveLayers(leftSleeveRenderers);
            SaveLayers(rightSleeveRenderers);
            bodyParts=new[]{chest,waist,midriff,head,neck,left.upper,left.lower,left.elbow,right.upper,right.lower,right.elbow,
                             leftLeg.upper,leftLeg.lower,leftLeg.foot,leftLeg.knee,rightLeg.upper,rightLeg.lower,rightLeg.foot,rightLeg.knee};
            Remember(left,0);Remember(right,15);
            cuffFits[0].Bind(left); cuffFits[1].Bind(right);
            BindLifeVisuals();
            (GetComponent<HunterAppearanceMotion>() ?? gameObject.AddComponent<HunterAppearanceMotion>()).Bind(this);
        }

        // Skinned localBounds is deliberately larger than the arm for renderer visibility.
        // Never reuse it as a physical camera-contact volume for a full-length sleeve.
        readonly System.Collections.Generic.HashSet<Renderer> fullSleeves =
            new System.Collections.Generic.HashSet<Renderer>();

        void FindFullSleeves(Hand hand, Renderer[] renderers)
        {
            foreach (var renderer in renderers)
            {
                if (renderer is SkinnedMeshRenderer skin && skin.rootBone == hand.upper &&
                    System.Array.IndexOf(skin.bones, hand.lower) >= 0)
                    fullSleeves.Add(renderer);
            }
        }

        static bool NearSleeveSegment(Vector3 eye, Vector3 start, Vector3 end,
            float radiusStart, float radiusEnd, float margin, float taperStart)
        {
            Vector3 axis = end - start;
            float t = Mathf.Clamp01(Vector3.Dot(eye - start, axis) / Mathf.Max(.000001f, axis.sqrMagnitude));
            float radius = Mathf.Lerp(radiusStart, radiusEnd, Mathf.InverseLerp(taperStart, 1f, t)) + margin;
            return (eye - (start + axis * t)).sqrMagnitude <= radius * radius;
        }

        void ApplySleeveMask(Hand hand, Renderer[] renderers, Vector3 eye)
        {
            var fit = cuffFits[hand == left ? 0 : 1];
            // Derive endpoints from the solved (including late visual presentation) arm,
            // not the controller target, which can extend beyond the visual cuff.
            Vector3 shoulder = hand.upper.TransformPoint(Vector3.down * .15f);
            Vector3 cuff = hand.lower.TransformPoint(Vector3.up * .1425f);
            Vector3 elbow = hand.elbow.position;
            float nearClip = Mathf.Clamp(rig.Cam.nearClipPlane, .015f, .05f);
            foreach (var part in renderers)
            {
                bool wasMasked = part.gameObject.layer == CloseViewLayer;
                bool near;
                if (fullSleeves.Contains(part))
                {
                    float margin = nearClip + (wasMasked ? .008f : 0f);
                    near = NearSleeveSegment(eye, shoulder, elbow, .078f, .052f, margin, .34f) ||
                        NearSleeveSegment(eye, elbow, cuff, .051f, .031f, margin, .13f);
                }
                else
                {
                    float clearance = nearBodyDistance + (wasMasked ? .025f : 0f);
                    near = (eye - part.bounds.ClosestPoint(eye)).sqrMagnitude < clearance * clearance;
                }
                int layer = near || !fit.Tracked || fit.Detached ? CloseViewLayer : avatarLayers[part];
                if (part.gameObject.layer != layer) part.gameObject.layer = layer;
            }
        }

        static Renderer[] CollectSleeves(Hand hand)
        {
            var renderers = new System.Collections.Generic.List<Renderer>();
            renderers.AddRange(hand.upper.GetComponentsInChildren<Renderer>(true));
            renderers.AddRange(hand.elbow.GetComponentsInChildren<Renderer>(true));
            renderers.AddRange(hand.lower.GetComponentsInChildren<Renderer>(true));
            return renderers.ToArray();
        }

        void SaveLayers(Renderer[] renderers)
        {
            foreach (var renderer in renderers) avatarLayers[renderer] = renderer.gameObject.layer;
        }

        void ApplyFirstPersonMask(Renderer[] renderers, Vector3 eye, bool hideWholeGroup, bool allowNearMask = true)
        {
            foreach (var part in renderers)
            {
                float distance = part.gameObject.layer == CloseViewLayer && !hideWholeGroup
                    ? nearBodyDistance + .025f : nearBodyDistance;
                float clearance = distance * distance;
                bool near;
                if (allowNearMask && part is SkinnedMeshRenderer skin && skin.rootBone == chest)
                {
                    float margin = Mathf.Clamp(rig.Cam.nearClipPlane, .015f, .05f) +
                        (part.gameObject.layer == CloseViewLayer ? .008f : 0f);
                    Vector3 collar = chest.TransformPoint(new Vector3(0f, .19f, .01f));
                    Vector3 lowerChest = chest.TransformPoint(new Vector3(0f, -.10f, .01f));
                    // Two narrow collision proxies approximate the tunic chest and neckline.
                    // Neck and hair have independent masks; a bounds inflated for skinning
                    // should never make the entire torso vanish in the ordinary down view.
                    near = NearSleeveSegment(eye, lowerChest, collar, .102f, .073f, margin, .15f);
                }
                else near = allowNearMask && (eye - part.bounds.ClosestPoint(eye)).sqrMagnitude < clearance;
                int layer = hideWholeGroup || near ? CloseViewLayer : avatarLayers[part];
                if (part.gameObject.layer != layer) part.gameObject.layer = layer;
            }
        }

        void Remember(Hand hand,int start)
        {
            int count = hand.fingerBones != null ? Mathf.Min(15, hand.fingerBones.Length) : 0;
            for(int i=0;i<count;i++)
                if(hand.fingerBones[i]!=null)handPose[start+i]=handBase[start+i]=hand.fingerBones[i].localRotation;
            handPoseFrame[start / 15] = -1;
        }

        public bool AttachBackpack(Transform home,Transform bag)
        {
            if(packVisual==null || packMount==null)return false;
            packHome=home;
            // Keep the local offset from the authored wardrobe.
            packVisual.SetParent(bag,false);
            return true;
        }

        readonly System.Collections.Generic.HashSet<Transform> hiddenHuntMounts=new();
        bool beltSeatedApplied, previousSeated;
        void RefreshHuntBelt()
        {
            bool hunting=rig.IsXR && Tools.InDungeon;
            int level=DungeonManager.I?.Level??0;
            foreach(var pair in rig.Tools)
            {
                var tool=pair.Value;
                if(tool==null || tool.AvatarHome==null || ToolRules.IsKitchenTool(pair.Key))continue;
                var home=tool.AvatarHome;
                if(!hunting)
                {
                    if(hiddenHuntMounts.Remove(home))home.gameObject.SetActive(true);
                    continue;
                }
                int side=ToolRules.FloorSide(pair.Key,level);
                if(side==0)
                {
                    if(home.gameObject.activeSelf){hiddenHuntMounts.Add(home);home.gameObject.SetActive(false);}
                    continue;
                }
                if(hiddenHuntMounts.Remove(home))home.gameObject.SetActive(true);
                if(!originalMounts.ContainsKey(home))originalMounts.Add(home,new UnityEngine.Pose(home.localPosition,home.localRotation));
                // Shoulder and belt positions follow the standing/seated avatar, not raw controller movement.
                Vector3 p=waist.position+waist.right*(side*(ToolRules.BeltMirrored?-1:1)*ToolRules.BeltWidth)+waist.up*ToolRules.BeltHeight+waist.forward*ToolRules.BeltForward;
                Quaternion q=waist.rotation*Quaternion.Euler(pair.Key==ToolType.Shield?0f:90f,0f,0f);
                home.SetPositionAndRotation(p,q);
            }
        }

        void LateUpdate()
        {
            if(rig==null)return;
            if(rig.IsXR&&Tools.InDungeon)
            {if(!beltSeatedApplied){previousSeated=seated;beltSeatedApplied=true;}seated=ToolRules.BeltSeated;}
            else if(beltSeatedApplied){seated=previousSeated;beltSeatedApplied=false;}
            var a=rig.Left;var b=rig.Right;
            var cleaver=a.HeldTool!=null && a.HeldTool.Type==ToolType.Cleaver?a.HeldTool:b.HeldTool;
            bool supportLeft=cleaver!=null && cleaver.Type==ToolType.Cleaver && cleaver.Holder==b &&
                (rig.IsXR ? XRIn.Grip(a.Node)>.6f && a.CanSupport(cleaver) :
                 cleaver.GetComponent<DragonFinisher>() is DragonFinisher f && f.DesktopStroke);
            bool supportRight=rig.IsXR && XRIn.Grip(b.Node)>.6f && b.CanSupport(cleaver);
            float leftGrip=rig.IsXR?XRIn.Grip(a.Node):0, rightGrip=rig.IsXR?XRIn.Grip(b.Node):0;
            Pose(rig.Feet,rig.Cam.transform, a.transform,b.transform,leftGrip,rightGrip,
                 rig.IsXR?XRIn.Trigger(a.Node):0,rig.IsXR?XRIn.Trigger(b.Node):0,
                 Grip(a,supportLeft), Grip(b,supportRight), Time.deltaTime,
                 supportLeft ? cleaver : a.HeldTool, supportRight ? cleaver : b.HeldTool);
            bool show=rig.IsXR || showOnDesktop;
            SetVisible(show);
            bool move=rig.IsXR && useAvatarMounts;
            if (sockets != null)
                foreach (var socket in sockets)
                    if (socket != null && rig.Tools.TryGetValue(socket.tool, out var tool) && tool != null && tool.AvatarHome != null)
                        AlignMount(tool.AvatarHome, socket.mount, move && socket.mount != null);
            RefreshHuntBelt();
            if(packHome!=null)AlignMount(packHome,packMount,move);
        }

        void AlignMount(Transform home,Transform design,bool apply)
        {
            if(apply)
            {
                if(!originalMounts.ContainsKey(home))originalMounts.Add(home,new UnityEngine.Pose(home.localPosition,home.localRotation));
                home.SetPositionAndRotation(design.position,design.rotation);
            }
            else if(originalMounts.TryGetValue(home,out var original))
            {
                home.SetLocalPositionAndRotation(original.position,original.rotation);
                originalMounts.Remove(home);
            }
        }

        // Visual profiles leave all tracked transforms and held-item physics under PlayerRig/HandController.
        static int Grip(HandController hand,bool support)
        {
            if(support)return 4;
            if(hand.HeldTool!=null)return hand.HeldTool.Type==ToolType.Shield?3:2;
            if(hand.Held!=null || hand.ElixirOut)return 1;
            return 0;
        }

        void SetVisible(bool show)
        {
            SetWristVisibility(show);
            bool showBody=show && visibleBody;
            if(chest.gameObject.activeSelf!=showBody)
                foreach(var root in bodyParts)root.gameObject.SetActive(showBody);
            SetArmVisible(left,showBody && (rig==null || !rig.IsXR || (Tools.InDungeon?rig.Left.TrackingAvailable:cuffFits[0].Tracked) && !hideRuinsLeft));
            SetArmVisible(right,showBody && (rig==null || !rig.IsXR || (Tools.InDungeon?rig.Right.TrackingAvailable:cuffFits[1].Tracked) && !hideRuinsRight));
        }

        static void SetArmVisible(Hand arm,bool show)
        {
            if(arm.upper.gameObject.activeSelf!=show)arm.upper.gameObject.SetActive(show);
            if(arm.lower.gameObject.activeSelf!=show)arm.lower.gameObject.SetActive(show);
            if(arm.elbow.gameObject.activeSelf!=show)arm.elbow.gameObject.SetActive(show);
        }

        public void Pose(Vector3 feet,Transform eyes,Transform leftTrack,Transform rightTrack,
            float leftGrip,float rightGrip,float leftTrigger,float rightTrigger,int leftProfile,int rightProfile,float dt,
            Tool leftTool = null, Tool rightTool = null)
        {
            dt = Mathf.Clamp(dt, .001f, .05f);
            var movement = Vector3.ProjectOnPlane(feet - lastFeet, Vector3.up);
            bool relocated = !hasPose || (feet - lastFeet).sqrMagnitude > .85f * .85f;
            lastFeet = feet;
            float pace = relocated ? 0f : Mathf.Min(movement.magnitude / dt, 3.8f);
            float eye = StandingEyeHeight(eyes, feet, pace, dt, relocated);
            float rawHeight = eyes.position.y - feet.y;
            float height = rawHeight > .45f ? Mathf.Clamp(rawHeight, .69f, 2.25f) : eye;
            bodyHeight = relocated ? height : Mathf.Lerp(bodyHeight, height, 1f - Mathf.Exp(-14f * dt));
            UpdateBodyYaw(eyes, pace, dt, relocated);
            UpdateBodyAnchor(feet, relocated, dt);
            hasPose = true;
            transform.SetPositionAndRotation(visualFeet, Quaternion.Euler(0, yaw, 0));

            lifeTime += dt;
            float breathAngle = lifeTime * 1.7f + Mathf.Sin(lifeTime * .29f) * .19f;
            float breath = Mathf.Sin(breathAngle);
            float yawRate = relocated ? 0f : Mathf.DeltaAngle(lastLifeYaw, yaw) / dt;
            lastLifeYaw = yaw;
            float supportSide = swingSide != 0 ? -swingSide : -lastSwingSide;
            float shiftTarget = (pace < .12f ? 0f : supportSide) * Mathf.Min(.028f, pace * .017f);
            float blend = 1f - Mathf.Exp(-8f * dt);
            weightShift = relocated ? 0f : Mathf.Lerp(weightShift, shiftTarget, blend);
            shoulderCounter = relocated ? 0f : Mathf.Lerp(shoulderCounter, -weightShift * 120f, blend);
            turnLean = relocated ? 0f : Mathf.Lerp(turnLean, Mathf.Clamp(-yawRate * .055f, -5f, 5f), blend);

            float adultScale = eye / 1.62f;
            float drop = Mathf.Clamp(eye - bodyHeight, 0, .78f);
            if (seated) drop = Mathf.Max(drop, seatedDrop);
            Vector3 localEyes = transform.InverseTransformPoint(eyes.position);
            float leanX = Mathf.Clamp(localEyes.x, -.14f, .14f);
            float leanZ = Mathf.Clamp(localEyes.z, -.095f, .20f);
            var hip = new Vector3(leanX * .28f + weightShift * adultScale,
                Mathf.Max(.36f, .88f * adultScale - drop * .76f), -.085f - drop * .15f + leanZ * .22f);
            var sternum = new Vector3(leanX * .65f + weightShift * .35f * adultScale,
                Mathf.Max(hip.y + .22f * adultScale, Mathf.Min(bodyHeight - .27f * adultScale, 1.29f * adultScale - drop * .54f + breath * .006f * adultScale)),
                -.175f - drop * .08f + leanZ * .68f);
            waist.localPosition = hip;
            waist.localRotation = Quaternion.Euler(0, -shoulderCounter * .45f, weightShift * 105f);
            chest.localPosition = sternum;
            chest.localRotation = Quaternion.Euler(
                Mathf.Clamp(leanZ * 55f + drop * 9f, -9f, 18f) + breath * .6f, shoulderCounter,
                Mathf.Clamp(-leanX * 58f + turnLean - weightShift * 50f, -12f, 12f));
            Point(midriff,waist.TransformPoint(new Vector3(0,.01f,0)),chest.TransformPoint(new Vector3(0,-.055f,0)),.35f);
            head.SetPositionAndRotation(eyes.position-eyes.up*.072f,eyes.rotation);
            Point(neck,chest.TransformPoint(new Vector3(0,.19f,0)),eyes.position-eyes.up*.13f,.18f);

            AnimateLifeDetails(breath, pace);
            UpdateFootPlants(feet, movement / dt, adultScale, dt, relocated);
            DrawLeg(leftLeg, -1, hip, ref leftPlant, adultScale);
            DrawLeg(rightLeg, 1, hip, ref rightPlant, adultScale);
            DrawHands(leftTrack, rightTrack, new RuinsArmFrame
            {
                leftGrip = leftGrip, rightGrip = rightGrip, leftTrigger = leftTrigger, rightTrigger = rightTrigger,
                leftProfile = leftProfile, rightProfile = rightProfile, scale = adultScale, dt = dt,
                leftTool = leftTool, rightTool = rightTool
            });

            if (rig != null && eyes == rig.Cam.transform)
            {
                float threshold = downViewThreshold - (closeViewHidden ? .09f : 0f);
                float lookDown = Vector3.Dot(eyes.forward, Vector3.down);
                closeViewHidden = clearDownwardView && lookDown > threshold;
                // Keep the torso in view when looking down; only geometry overlapping the near-eye
                // safety radius is masked. The head remains on an excluded camera layer.
                ApplyFirstPersonMask(torsoRenderers, eyes.position, false);
                // Keep the belt and its attachment points. The coat hem and bag can fill the camera when looking nearly straight down.
                bool steep = clearDownwardView && lookDown > .90f;
                ApplyFirstPersonMask(coatHemRenderers, eyes.position, steep);
                bool bagOnBack = BackpackView.I == null || !BackpackView.I.IsHeld;
                ApplyFirstPersonMask(bagRenderers, eyes.position, steep && bagOnBack, bagOnBack);
                ApplySleeveMask(left, leftSleeveRenderers, eyes.position);
                ApplySleeveMask(right, rightSleeveRenderers, eyes.position);
            }
        }

        void UpdateBodyYaw(Transform eyes, float pace, float dt, bool relocated)
        {
            float rigYaw = rig != null ? rig.transform.eulerAngles.y : lastRigYaw;
            yaw += Mathf.DeltaAngle(lastRigYaw, rigYaw);
            lastRigYaw = rigYaw;
            // A stationary glance turns the head. Equipment keeps the torso heading until the rig turns or walks.
            if (rig != null && rig.IsXR && pace <= .25f)
            {
                turningBody = false;
                return;
            }
            var flat = Vector3.ProjectOnPlane(eyes.forward, Vector3.up);
            if (flat.sqrMagnitude < .08f) return;
            float target = Quaternion.LookRotation(flat).eulerAngles.y;
            if (relocated)
            {
                yaw = rigYaw;
                turningBody = false;
            }
            float cone = Mathf.Clamp(freeHeadYaw, 0f, bodyTurnStartsAt - 1f);
            float start = Mathf.Lerp(bodyTurnStartsAt, cone + 6f, Mathf.InverseLerp(.25f, 1.4f, pace));
            float delta = Mathf.DeltaAngle(yaw, target);
            if (Mathf.Abs(delta) >= start) turningBody = true;
            if (Mathf.Abs(delta) <= cone + .5f) turningBody = false;
            if (turningBody)
            {
                float desired = target - Mathf.Sign(delta) * cone;
                yaw = Mathf.MoveTowardsAngle(yaw, desired, bodyTurnSpeed * dt);
            }
        }

        void UpdateBodyAnchor(Vector3 feet, bool relocated, float dt)
        {
            if (relocated)
            {
                visualFeet = feet;
                return;
            }
            var motion = Vector3.ProjectOnPlane(feet - visualFeet, Vector3.up);
            float gap = motion.magnitude - bodyFollowSlack;
            if (gap > 0f)
                visualFeet += Vector3.ClampMagnitude(motion.normalized * gap, 5f * dt);
            visualFeet.y = feet.y;
        }

        float StandingEyeHeight(Transform eyes, Vector3 feet, float pace, float dt, bool relocated)
        {
            float authored = Mathf.Clamp(visualEyeHeight, 1.05f, 2.10f);
            if (!calibrated) calibratedEyeHeight = authored;
            if (rig == null || !rig.IsXR || eyes != rig.Cam.transform || seated)
            {
                calibrationTimer = 0f;
                return calibratedEyeHeight;
            }

            // Do not infer scale from every change in live headset height. In particular, a
            // crouch, tracking loss or portal movement must not rescale the visual anatomy.
            float live = eyes.position.y - feet.y;
            float minNeutral = calibrated && calibrationTimer < 1.6f ? calibratedEyeHeight + .07f : 1.28f;
            bool neutral = rig.HasValidHeadPose && !relocated && pace < .18f &&
                live >= minNeutral && live <= 2.10f && Mathf.Abs(eyes.forward.y) < .42f;
            if (!neutral || Mathf.Abs(live - calibrationSample) > .035f)
            {
                calibrationTimer = 0f;
                calibrationSample = live;
            }
            else
            {
                calibrationTimer += dt;
                if (calibrationTimer >= 1.6f)
                {
                    if (!calibrated)
                    {
                        calibrated = true; // Smooth into even the first calibration.
                        calibratedEyeHeight = authored;
                    }
                    calibratedEyeHeight = Mathf.MoveTowards(calibratedEyeHeight, calibrationSample, .34f * dt);
                }
            }
            return calibratedEyeHeight;
        }

        Vector3 FootRest(int side, Vector3 feet, float scale)
        {
            var resting=feet + transform.right * (side * .135f * scale) +
                transform.forward * ((seated ? .22f : .07f) * scale) + Vector3.up * (.075f * scale);
            return rig!=null?rig.ProjectFootSupport(resting,.075f*scale):resting;
        }

        void UpdateFootPlants(Vector3 feet, Vector3 velocity, float scale, float dt, bool relocated)
        {
            Vector3 leftRest = FootRest(-1, feet, scale);
            Vector3 rightRest = FootRest(1, feet, scale);
            float speed = Mathf.Min(3.8f, velocity.magnitude);
            if (relocated)
            {
                leftPlant.planted = leftRest; rightPlant.planted = rightRest;
                leftPlant.heading = yaw; rightPlant.heading = yaw;
                swingSide = lastSwingSide = 0;
                return;
            }

            if (swingSide != 0)
            {
                ref FootPlant moving = ref (swingSide < 0 ? ref leftPlant : ref rightPlant);
                swingTime += dt;
                float t = Mathf.Clamp01(swingTime / swingDuration);
                float blend = t * t * (3f - 2f * t);
                moving.planted = Vector3.Lerp(moving.from, moving.to, blend) +
                    Vector3.up * (Mathf.Sin(Mathf.PI * t) * (seated ? .045f : .093f) * scale);
                moving.heading = Mathf.LerpAngle(moving.fromHeading, moving.toHeading, blend);
                if (t >= 1f)
                {
                    moving.planted = moving.to;
                    if(rig!=null&&speed>.15f&&Vector3.ProjectOnPlane(moving.to-moving.from,Vector3.up).magnitude>.06f)
                        rig.PlayFootstep(moving.to,speed);
                    lastSwingSide = swingSide;
                    swingSide = 0;
                }
            }
            else
            {
                float leftDrift = Vector3.Distance(leftPlant.planted, leftRest);
                float rightDrift = Vector3.Distance(rightPlant.planted, rightRest);
                float threshold = Mathf.Lerp(.12f, .075f, Mathf.InverseLerp(.2f, 3f, speed)) * scale;
                bool leftReady = leftDrift > threshold || Mathf.Abs(Mathf.DeltaAngle(leftPlant.heading, yaw)) > 28f;
                bool rightReady = rightDrift > threshold || Mathf.Abs(Mathf.DeltaAngle(rightPlant.heading, yaw)) > 28f;
                if (leftReady || rightReady)
                {
                    swingSide = speed > .35f && lastSwingSide != 0 ? -lastSwingSide : leftReady && rightReady
                        ? (lastSwingSide != 0 ? -lastSwingSide : (leftDrift >= rightDrift ? -1 : 1))
                        : (leftReady ? -1 : 1);
                    ref FootPlant moving = ref (swingSide < 0 ? ref leftPlant : ref rightPlant);
                    moving.from = moving.planted;
                    moving.fromHeading = moving.heading;
                    moving.to = (swingSide < 0 ? leftRest : rightRest) +
                        Vector3.ClampMagnitude(velocity * (seated ? .055f : .14f), .36f * scale);
                    if(rig!=null)moving.to=rig.ProjectFootSupport(moving.to,.075f*scale);
                    moving.toHeading = yaw;
                    swingTime = 0f;
                    swingDuration = Mathf.Lerp(.25f, .12f, Mathf.InverseLerp(.2f, 3.4f, speed));
                }
            }

            // The gameplay floor remains the source of vertical truth; horizontal stance stays planted.
            if (swingSide != -1)
            { var target=leftPlant.planted; target.y=leftRest.y; leftPlant.planted=rig!=null?rig.ProjectFootSupport(target,.075f*scale):target; }
            if (swingSide != 1)
            { var target=rightPlant.planted; target.y=rightRest.y; rightPlant.planted=rig!=null?rig.ProjectFootSupport(target,.075f*scale):target; }
        }

        void DrawLeg(Leg leg, int side, Vector3 hip, ref FootPlant plant, float scale)
        {
            Vector3 top = transform.TransformPoint(hip + new Vector3(side * .115f * scale, -.09f * scale, 0));
            float thigh = .372f * scale, calf = .372f * scale;
            float maxReach = thigh + calf - .003f;
            // Correct the visual foot target before solving IK. Keep its floor height whenever
            // reachable; an outdated planted target may slide minimally rather than stretch a leg.
            Vector3 offset = plant.planted - top;
            float vertical = Mathf.Clamp(offset.y, -maxReach, maxReach);
            Vector3 horizontal = new Vector3(offset.x, 0f, offset.z);
            float allowed = Mathf.Sqrt(Mathf.Max(0f, maxReach * maxReach - vertical * vertical));
            horizontal = Vector3.ClampMagnitude(horizontal, allowed);
            plant.planted = top + horizontal + Vector3.up * vertical;
            Vector3 toFoot = plant.planted - top;
            float reach = Mathf.Max(.0001f, toFoot.magnitude);
            Vector3 axis = toFoot.sqrMagnitude > .00000001f ? toFoot.normalized : -transform.up;
            float along = (thigh * thigh - calf * calf + reach * reach) / (2f * reach);
            Vector3 kneePole = Vector3.ProjectOnPlane(transform.forward + transform.right * (side * .15f), axis);
            if (kneePole.sqrMagnitude < .0001f) kneePole = Vector3.ProjectOnPlane(transform.right * side, axis);
            Vector3 knee = top + axis * along + kneePole.normalized * Mathf.Sqrt(Mathf.Max(0, thigh * thigh - along * along));
            leg.knee.position = knee;
            leg.foot.SetPositionAndRotation(plant.planted, Quaternion.Euler(0, plant.heading + side * 7f, 0));
            Point(leg.upper, top, knee, .42f);
            Point(leg.lower, knee, plant.planted, .42f);
        }
        void SetWristVisibility(bool show)
        {
            bool l = show && !hideRuinsLeft && cuffFits[0].Tracked && (rig==null || !rig.IsXR || !Tools.InDungeon || rig.Left.TrackingAvailable);
            bool r = show && !hideRuinsRight && cuffFits[1].Tracked && (rig==null || !rig.IsXR || !Tools.InDungeon || rig.Right.TrackingAvailable);
            if (left.wrist.gameObject.activeSelf != l) left.wrist.gameObject.SetActive(l);
            if (right.wrist.gameObject.activeSelf != r) right.wrist.gameObject.SetActive(r);
        }

        internal void RefreshRuinsHandsForRender()
        {
            if (!ruinsArms.valid || rig == null || !rig.IsXR || RuinsHandPresentation.World == null) return;
            var l = rig.Left.transform;
            var r = rig.Right.transform;
            if ((l.position - ruinsArms.leftPosition).sqrMagnitude < .0000001f &&
                (r.position - ruinsArms.rightPosition).sqrMagnitude < .0000001f &&
                Mathf.Abs(Quaternion.Dot(l.rotation, ruinsArms.leftRotation)) > .999999f &&
                Mathf.Abs(Quaternion.Dot(r.rotation, ruinsArms.rightRotation)) > .999999f) return;
            DrawHands(l, r, ruinsArms);
            SetWristVisibility(true);
        }

        void DrawHands(Transform l, Transform r, RuinsArmFrame pose)
        {
            var world = rig != null && rig.IsXR && rig.Left.transform == l && rig.Right.transform == r
                ? RuinsHandPresentation.World : null;
            var ls = Vector3.zero; var rs = Vector3.zero;
            hideRuinsLeft = hideRuinsRight = false;
            if (world != null)
            {
                WristPose(left, -1, l, pose.leftProfile, pose.leftTool, out var lw, out var lr);
                WristPose(right, 1, r, pose.rightProfile, pose.rightTool, out var rw, out var rr);
                if (pose.leftProfile == 4 && pose.leftTool != null && pose.leftTool == pose.rightTool)
                {
                    hideRuinsLeft = hideRuinsRight = !RuinsHandPresentation.Resolve(world, rig, rw, rr,
                        pose.rightTool, lw, lr, out rs);
                    ls = rs;
                }
                else if (pose.rightProfile == 4 && pose.rightTool != null && pose.rightTool == pose.leftTool)
                {
                    hideRuinsLeft = hideRuinsRight = !RuinsHandPresentation.Resolve(world, rig, lw, lr,
                        pose.leftTool, rw, rr, out ls);
                    rs = ls;
                }
                else
                {
                    hideRuinsLeft = !RuinsHandPresentation.Resolve(world, rig, lw, lr, pose.leftTool, null, default, out ls);
                    hideRuinsRight = !RuinsHandPresentation.Resolve(world, rig, rw, rr, pose.rightTool, null, default, out rs);
                }
                hideRuinsLeft |= !rig.Left.TrackingAvailable;
                hideRuinsRight |= !rig.Right.TrackingAvailable;
                if (pose.leftTool != null && pose.leftTool.Holder == rig.Left)
                    pose.leftTool.SetRuinsPresentation(ls, !hideRuinsLeft);
                if (pose.rightTool != null && pose.rightTool.Holder == rig.Right)
                    pose.rightTool.SetRuinsPresentation(rs, !hideRuinsRight);
                pose.valid = true;
                pose.leftPosition = l.position; pose.rightPosition = r.position;
                pose.leftRotation = l.rotation; pose.rightRotation = r.rotation;
            }
            else pose.valid = false;
            ruinsArms = pose;
            bool xr = rig != null && rig.IsXR && l == rig.Left.transform && r == rig.Right.transform;
            cuffFits[0].UpdateTracking(xr, !xr || rig.Left.TrackingAvailable);
            cuffFits[1].UpdateTracking(xr, !xr || rig.Right.TrackingAvailable);
            DrawArm(left,-1,l,pose.leftGrip,pose.leftTrigger,pose.leftProfile,pose.scale,0,pose.leftTool,ls,pose.dt);
            DrawArm(right,1,r,pose.rightGrip,pose.rightTrigger,pose.rightProfile,pose.scale,15,pose.rightTool,rs,pose.dt);
        }

        void WristPose(Hand arm, int side, Transform track, int profile, Tool tool,
            out Vector3 wrist, out Quaternion rotation)
        {
            Quaternion calibration = Quaternion.Euler(arm.controllerRotationOffset);
            wrist = track.TransformPoint(arm.controllerPositionOffset);
            rotation = track.rotation * calibration;
            HeldToolPose held = FindGrip(tool);
            bool kitchen = DungeonGripPose.KitchenTool(tool);
            if (profile >= 2 && (held != null || kitchen))
            {
                // Place the glove around the authored handle without moving the tracked hand, tool or hit geometry.
                float across = held == null ? -side * 90 : side < 0 ? held.leftYaw : held.rightYaw;
                var point = held == null ? Vector3.zero : profile == 4 ? held.supportGripPoint : held.gripPoint;
                var palmContact = new Vector3(0, -.018f, .030f);
                Quaternion gripRotation = Quaternion.Euler(0, across, 0);
                if (kitchen) DungeonGripPose.KitchenRefine(tool.Type, side, ref point, ref palmContact, ref gripRotation);
                else DungeonGripPose.Refine(tool.Type, side, profile == 4, ref point, ref palmContact, ref gripRotation);
                rotation = tool.transform.rotation * gripRotation * calibration;
                var contact = tool.transform.TransformPoint(point) + track.TransformVector(arm.controllerPositionOffset)
                    - rotation * palmContact;
                wrist += Vector3.ClampMagnitude(contact - wrist, profile == 4 ? .10f : .12f);
            }
            else if (profile == 1 && rig != null && !ToolRules.InDungeon)
            {
                var item = (side < 0 ? rig.Left : rig.Right).Held;
                if (item is KitchenBoard board)
                {
                    // Align palm to nearest board edge; never alter Board's captured physical pose.
                    var local = board.transform.InverseTransformPoint(track.position);
                    Vector3 inward;
                    if (.3f - Mathf.Abs(local.x) < .2f - Mathf.Abs(local.z))
                    {
                        inward = new Vector3(-Mathf.Sign(local.x),0,0);
                        local.x = Mathf.Sign(local.x)* .3f; local.z = Mathf.Clamp(local.z,-.2f,.2f);
                    }
                    else
                    {
                        inward = new Vector3(0,0,-Mathf.Sign(local.z));
                        local.z = Mathf.Sign(local.z)* .2f; local.x = Mathf.Clamp(local.x,-.3f,.3f);
                    }
                    local.y = .022f;
                    Vector3 f = board.transform.TransformDirection(inward);
                    var desiredRotation = Quaternion.LookRotation(f, board.transform.up);
                    // Do not twist a hand a half-turn if a player grasps from the underside.
                    if (Quaternion.Angle(rotation, desiredRotation) > 85f)
                        desiredRotation = Quaternion.LookRotation(f, -board.transform.up);
                    rotation = Quaternion.RotateTowards(rotation, desiredRotation, 75f);
                    Vector3 desiredWrist = board.transform.TransformPoint(local) - rotation * new Vector3(0,-.013f,.04f);
                    wrist += Vector3.ClampMagnitude(desiredWrist-wrist,.065f);
                }
                else if (item is KitchenGrabItem food && food.TryGetComponent<BoxCollider>(out var box))
                {
                    // A small grasp shift to the actual held portion, not a snap of the food.
                    Vector3 center = box.transform.TransformPoint(box.center);
                    Vector3 desiredWrist = center - rotation * new Vector3(0,-.021f,.043f);
                    wrist += Vector3.ClampMagnitude(desiredWrist-wrist,.04f);
                }
            }
        }

        void DrawArm(Hand arm,int side,Transform track,float grip,float trigger,int profile,float scale,int cache,Tool tool,
            Vector3 presentationShift, float dt)
        {
            WristPose(arm, side, track, profile, tool, out var wrist, out var rotation);
            wrist += presentationShift;
            arm.wrist.SetPositionAndRotation(wrist,rotation);
            arm.palm.localPosition = profile == 1 ? new Vector3(side*.012f,0,-.01f) : Vector3.zero;
            var neutralShoulder = chest.TransformPoint(new Vector3(side * .205f * scale, .16f, 0));
            Vector3 shoulderReach = chest.InverseTransformVector(wrist - neutralShoulder);
            float reachElevation = Mathf.Clamp((shoulderReach.y - .04f) * .14f, -.014f, .038f);
            float reachForward = Mathf.Clamp((shoulderReach.z - .18f) * .07f, -.012f, .032f);
            var shoulder = chest.TransformPoint(new Vector3(side * .205f * scale,
                .16f + reachElevation, reachForward));
            var reach=wrist-shoulder;
            Vector3 along=reach.sqrMagnitude>.0001f?reach.normalized:transform.forward;
            float upper=.305f*armLength*scale, lower=.292f*armLength*scale;
            var fit = cuffFits[cache/15];
            if (fit.XR)
            {
                // The gloved wrist stays on the controller. Share excess reach between
                // shoulder travel and both sleeve segments, never across the glove.
                float extra = Mathf.Max(0, reach.magnitude - upper - lower + .006f);
                float travel = Mathf.Min(extra * .30f, .085f * scale);
                shoulder += along * travel;
                reach = wrist - shoulder;
                float extension = Mathf.Min((extra - travel) * .5f, forearmReachAllowance * scale);
                upper += extension;
                lower += extension;
            }
            float length=Mathf.Clamp(reach.magnitude,.08f,upper+lower-.006f);
            Vector3 elbowBias = Vector3.ProjectOnPlane(-transform.up + side * transform.right * .72f - transform.forward * .20f, along);
            if (elbowBias.sqrMagnitude < .04f)
                elbowBias = Vector3.ProjectOnPlane(side * transform.right - transform.forward * .35f, along);
            float middle=(upper*upper-lower*lower+length*length)/(2*length);
            Vector3 center = shoulder + along * middle;
            Vector3 radial = elbowBias.normalized * Mathf.Sqrt(Mathf.Max(0,upper*upper-middle*middle));
            var end=shoulder+along*length;
            // Keep the approved fingers, wrist, tools and controller roots unchanged. For
            // cleaver only, resolve cuff interference with a bounded IK elbow-pole change.
            var cuffEnd=end+Vector3.ClampMagnitude(wrist-end,fit.XR ? .05f : forearmReachAllowance);
            var elbow = fit.Solve(arm, tool, center, radial, along, cuffEnd, presentationShift, dt);
            arm.elbow.position=elbow;
            fit.PoseSleeve(arm, shoulder, elbow, cuffEnd, transform.rotation);

            float closedGrip = profile == 1 ? .68f : profile == 3 ? .76f : .91f;
            if (tool != null && (tool.Type == ToolType.Knife || tool.Type == ToolType.Ladle))
                closedGrip = .82f;
            float curled = profile == 0 ? grip : Mathf.Max(grip, closedGrip);
            int count = arm.fingerBones != null ? Mathf.Min(15, arm.fingerBones.Length) : 0;
            int handIndex = cache / 15;
            // Pose may be refreshed again in BeforeRender. Never integrate time twice.
            bool advance = handPoseFrame[handIndex] != Time.frameCount;
            float blend = 1f - Mathf.Exp(-(profile >= 2 ? 34f : 20f) * dt);
            for (int i = 0; i < count; i++)
            {
                var joint = arm.fingerBones[i];
                if (joint == null) continue;
                int finger = i / 3, part = i % 3;
                float amount = finger == 1 ? Mathf.Max(trigger * .90f, curled * (profile == 0 ? .58f : .91f)) : curled;
                if (profile == 0)
                {
                    float relaxed = finger == 0 ? .07f : .105f + finger * .013f;
                    float micro = Mathf.Sin(lifeTime * 2.15f + finger * .62f + side * .4f) * .012f;
                    amount = Mathf.Max(amount, relaxed + micro);
                }
                float angle = (finger == 0 ? 42 : part == 0 ? 64 : part == 1 ? 76 : 52) * amount;
                var delta = Quaternion.Euler(angle, 0, 0);
                if (tool != null && profile >= 2)
                {
                    if (DungeonGripPose.KitchenTool(tool))
                        delta = DungeonGripPose.KitchenCurl(tool.Type, side, i, grip);
                    else DungeonGripPose.TryCurl(tool.Type, side, profile == 4, i, grip, ref delta);
                }
                else if (profile == 1 && rig != null && !ToolRules.InDungeon)
                {
                    var item = (side < 0 ? rig.Left : rig.Right).Held;
                    if (item is KitchenBoard || item is KitchenGrabItem)
                        delta = DungeonGripPose.LooseCurl(item,side,i,amount);
                }
                var desired = handBase[cache+i] * delta;
                // The first pose establishes a correct grasp immediately. Later releases relax
                // towards tracked analog input over ~0.1s, without moving item/controller roots.
                if (advance)
                    handPose[cache+i] = handPoseFrame[handIndex] < 0 ? desired :
                        Quaternion.Slerp(handPose[cache+i], desired, blend);
                joint.localRotation = handPose[cache+i];
            }
            if (advance) handPoseFrame[handIndex] = Time.frameCount;
        }

        // The cuff is a two-bone sleeve. Cache the exact bind-space points once, then
        // evaluate only its forearm-weighted region against the authored handle envelope.
        // No per-frame mesh baking, edits, physics, or allocation.
        sealed class CuffClearance
        {
            Transform cuff;
            SkinnedMeshRenderer glove;
            Transform[] originalBones, trackedBones;
            Quaternion bindRotation, upperRest, lowerRest;
            Vector3 bindOffset;
            float lastTracked = float.NegativeInfinity;
            public bool XR { get; private set; }
            public bool Tracked { get; private set; } = true;
            public bool Detached { get; private set; }

            public void UpdateTracking(bool xr, bool valid)
            {
                if (XR != xr)
                {
                    XR = xr;
                    lastTracked = float.NegativeInfinity;
                    if (glove != null) glove.bones = xr ? trackedBones : originalBones;
                }
                if (xr && valid) lastTracked = Time.unscaledTime;
                // Brief losses retain the last pose. Do not display an uninitialised
                // controller at the origin, or keep a stale arm after tracking stops.
                Tracked = !xr || Time.unscaledTime - lastTracked < .35f;
            }

            public void PoseSleeve(Hand arm, Vector3 shoulder, Vector3 elbow, Vector3 end, Quaternion body)
            {
                Point(arm.upper, shoulder, elbow, .30f);
                Point(arm.lower, elbow, end, .285f);
                Detached = XR && (end - arm.wrist.position).sqrMagnitude > .025f * .025f;
                if (!XR) return;
                // Swing from the authored hanging pose, avoiding the 180° singularity
                // of rotating world up to a hanging arm.
                var upper = body * upperRest;
                var lower = body * lowerRest;
                arm.upper.rotation = Quaternion.FromToRotation(upper * Vector3.up, elbow - shoulder) * upper;
                arm.lower.rotation = Quaternion.FromToRotation(lower * Vector3.up, end - elbow) * lower;
                PoseCuff(arm, end - elbow);
            }

            void PoseCuff(Hand arm, Vector3 direction)
            {
                if (cuff == null) return;
                // Preserve the bind length and remove forearm roll. Limit the swing
                // so opposing controller poses cannot invert the blended cuff rings.
                var axis = bindRotation * Vector3.up;
                var target = arm.wrist.InverseTransformDirection(direction).normalized;
                var swing = Quaternion.FromToRotation(axis, target);
                float limit = 65f * Mathf.InverseLerp(-1f, -.86f, Vector3.Dot(axis, target));
                swing = Quaternion.RotateTowards(Quaternion.identity, swing, limit);
                cuff.SetLocalPositionAndRotation(swing * bindOffset, swing * bindRotation);
            }

            struct Sample { public Vector3 lower, wrist; public float weight; }
            Sample[] samples = System.Array.Empty<Sample>();
            float angle;
            int frame = -1;
            static readonly float[] candidates = { 0, -12,12,-24,24,-36,36,-48,48 };
            public void Bind(Hand arm)
            {
                upperRest = arm.upper.localRotation;
                lowerRest = arm.lower.localRotation;
                var list = new System.Collections.Generic.List<Sample>();
                foreach (var m in arm.wrist.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = m.sharedMesh;
                    if (mesh == null) continue;
                    var bones = m.bones;
                    int l = System.Array.IndexOf(bones,arm.lower), w = System.Array.IndexOf(bones,arm.wrist);
                    if (l < 0 || w < 0) continue;
                    var poses=mesh.bindposes;
                    if (glove == null)
                    {
                        glove = m;
                        originalBones = bones;
                        trackedBones = (Transform[])bones.Clone();
                        var bind = poses[w] * poses[l].inverse;
                        bindOffset = bind.GetColumn(3);
                        bindRotation = bind.rotation;
                        cuff = new GameObject("XR Cuff").transform;
                        cuff.SetParent(arm.wrist, false);
                        cuff.localScale = bind.lossyScale;
                        trackedBones[l] = cuff;
                    }
                    if (!mesh.isReadable) continue;
                    var vertices=mesh.vertices;var weights=mesh.boneWeights;
                    for (int i=0;i<vertices.Length;i++)
                    {
                        var b=weights[i];
                        float Weight(int k) => (b.boneIndex0==k?b.weight0:0)+(b.boneIndex1==k?b.weight1:0)+
                            (b.boneIndex2==k?b.weight2:0)+(b.boneIndex3==k?b.weight3:0);
                        float a=Weight(l), h=Weight(w);
                        if(a < .20f || a+h < .999f) continue;
                        list.Add(new Sample{lower=poses[l].MultiplyPoint3x4(vertices[i]),
                            wrist=poses[w].MultiplyPoint3x4(vertices[i]),weight=a});
                    }
                }
                samples=list.ToArray();
            }
            float Score(Hand arm, Matrix4x4 worldToTool, float hx, float hy, float z0, float z1)
            {
                var ml = worldToTool * (XR && cuff != null ? cuff : arm.lower).localToWorldMatrix;
                var mw = worldToTool * arm.wrist.localToWorldMatrix;
                float max=0, sum=0;
                foreach(var s in samples)
                {
                    Vector3 p = ml.MultiplyPoint3x4(s.lower)*s.weight +
                        mw.MultiplyPoint3x4(s.wrist)*(1-s.weight);
                    float d=Mathf.Min(Mathf.Min(hx-Mathf.Abs(p.x),hy-Mathf.Abs(p.y)),Mathf.Min(p.z-z0,z1-p.z));
                    d=Mathf.Max(0,d);max=Mathf.Max(max,d);sum+=d*d;
                }
                return max*max + sum*.06f;
            }
            public Vector3 Solve(Hand arm,Tool tool,Vector3 center,Vector3 radial,Vector3 axis,
                Vector3 cuffEnd,Vector3 shift,float dt)
            {
                bool active = tool != null && tool.Type == ToolType.Cleaver && samples.Length != 0;
                if (frame != Time.frameCount)
                {
                    frame=Time.frameCount;
                    float target=0;
                    if(active)
                    {
                        bool kitchen=DungeonGripPose.KitchenTool(tool);
                        var m=tool.transform.worldToLocalMatrix * Matrix4x4.Translate(-shift);
                        float hx=kitchen?.01455f:.012f, hy=kitchen?.01605f:.015f;
                        float z0=kitchen?0f:.012f, z1=kitchen?.139f:.136f;
                        float best=float.MaxValue;
                        foreach(var a in candidates)
                        {
                            var e=center+Quaternion.AngleAxis(a,axis)*radial;
                            if (XR && cuff != null) PoseCuff(arm, cuffEnd - e);
                            else Point(arm.lower,e,cuffEnd,.285f);
                            float score=Score(arm,m,hx,hy,z0,z1)+Mathf.Abs(a)*.00000012f;
                            if(score<best){best=score;target=a;}
                            if(a==0 && score<.00000025f)break;
                        }
                    }
                    angle=Mathf.MoveTowards(angle,target,180f*dt);
                }
                return center + Quaternion.AngleAxis(angle,axis)*radial;
            }
        }

        HeldToolPose FindGrip(Tool tool)
        {
            if (tool == null || toolGrips == null) return null;
            foreach (var pose in toolGrips)
                if (pose != null && pose.tool == tool.Type) return pose;
            return null;
        }

        static void Point(Transform t,Vector3 from,Vector3 to,float authoredLength)
        {
            var axis=to-from;
            t.SetPositionAndRotation((from+to)*.5f,Quaternion.FromToRotation(Vector3.up,axis.normalized));
            t.localScale=new Vector3(1,axis.magnitude/authoredLength,1);
        }
    }
}


