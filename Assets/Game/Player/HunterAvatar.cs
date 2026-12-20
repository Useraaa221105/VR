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
        float yaw, walkCycle, gait;
        Vector3 lastFeet;
        Transform packHome;
        readonly Quaternion[] handBase=new Quaternion[30];
        struct RuinsArmFrame
        {
            public bool valid;
            public float leftGrip, rightGrip, leftTrigger, rightTrigger, scale;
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
            SaveLayers(torsoRenderers);
            SaveLayers(coatHemRenderers);
            SaveLayers(bagRenderers);
            SaveLayers(leftSleeveRenderers);
            SaveLayers(rightSleeveRenderers);
            bodyParts=new[]{chest,waist,midriff,head,neck,left.upper,left.lower,left.elbow,right.upper,right.lower,right.elbow,
                             leftLeg.upper,leftLeg.lower,leftLeg.foot,leftLeg.knee,rightLeg.upper,rightLeg.lower,rightLeg.foot,rightLeg.knee};
            Remember(left,0);Remember(right,15);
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
                bool near = allowNearMask && (eye - part.bounds.ClosestPoint(eye)).sqrMagnitude < clearance;
                int layer = hideWholeGroup || near ? CloseViewLayer : avatarLayers[part];
                if (part.gameObject.layer != layer) part.gameObject.layer = layer;
            }
        }

        void Remember(Hand hand,int start)
        {
            int count = hand.fingerBones != null ? Mathf.Min(15, hand.fingerBones.Length) : 0;
            for(int i=0;i<count;i++)
                if(hand.fingerBones[i]!=null)handBase[start+i]=hand.fingerBones[i].localRotation;
        }

        public bool AttachBackpack(Transform home,Transform bag)
        {
            if(packVisual==null || packMount==null)return false;
            packHome=home;
            // Keep the local offset from the authored wardrobe.
            packVisual.SetParent(bag,false);
            return true;
        }

        void LateUpdate()
        {
            if(rig==null)return;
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
                    if (socket != null && rig.Tools.TryGetValue(socket.tool, out var tool) && tool != null && tool.Home != null)
                        AlignMount(tool.Home, socket.mount, move && socket.mount != null);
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
            if(chest.gameObject.activeSelf==showBody)return;
            foreach(var root in bodyParts)root.gameObject.SetActive(showBody);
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
            float eye = Mathf.Clamp(visualEyeHeight, 1.05f, 2.10f);
            float rawHeight = eyes.position.y - feet.y;
            float height = rawHeight > .45f ? Mathf.Clamp(rawHeight, .69f, 2.25f) : eye;
            bodyHeight = relocated ? height : Mathf.Lerp(bodyHeight, height, 1f - Mathf.Exp(-14f * dt));
            UpdateBodyYaw(eyes, pace, dt, relocated);
            UpdateBodyAnchor(feet, relocated, dt);
            hasPose = true;
            transform.SetPositionAndRotation(visualFeet, Quaternion.Euler(0, yaw, 0));

            float adultScale = eye / 1.62f;
            float drop = Mathf.Clamp(eye - bodyHeight, 0, .78f);
            if (seated) drop = Mathf.Max(drop, seatedDrop);
            var hip = new Vector3(0, Mathf.Max(.36f, .88f * adultScale - drop * .76f), -.085f - drop * .15f);
            var sternum = new Vector3(0,
                Mathf.Max(hip.y + .25f, Mathf.Min(bodyHeight - .27f, 1.29f * adultScale - drop * .54f)),
                -.175f - drop * .08f);
            waist.localPosition = hip;
            waist.localRotation = Quaternion.identity;
            chest.localPosition = sternum;
            chest.localRotation = Quaternion.identity;
            Point(midriff,waist.TransformPoint(new Vector3(0,.01f,0)),chest.TransformPoint(new Vector3(0,-.055f,0)),.35f);
            head.SetPositionAndRotation(eyes.position-eyes.up*.072f,eyes.rotation);
            Point(neck,chest.TransformPoint(new Vector3(0,.19f,0)),eyes.position-eyes.up*.13f,.18f);

            float walkAmount = Mathf.Clamp01((pace - .11f) / 1.85f);
            gait = Mathf.MoveTowards(gait, seated ? walkAmount * .35f : walkAmount, dt * 6.8f);
            walkCycle += pace * dt * 5.2f;
            DrawLeg(leftLeg,-1,hip,walkCycle,drop);
            DrawLeg(rightLeg,1,hip,walkCycle+Mathf.PI,drop);
            DrawHands(leftTrack, rightTrack, new RuinsArmFrame
            {
                leftGrip = leftGrip, rightGrip = rightGrip, leftTrigger = leftTrigger, rightTrigger = rightTrigger,
                leftProfile = leftProfile, rightProfile = rightProfile, scale = adultScale,
                leftTool = leftTool, rightTool = rightTool
            });

            if (rig != null && eyes == rig.Cam.transform)
            {
                float threshold = downViewThreshold - (closeViewHidden ? .09f : 0f);
                float lookDown = Vector3.Dot(eyes.forward, Vector3.down);
                closeViewHidden = clearDownwardView && lookDown > threshold;
                ApplyFirstPersonMask(torsoRenderers, eyes.position, closeViewHidden);
                // Keep the belt and its attachment points. The coat hem and bag can fill the camera when looking nearly straight down.
                bool steep = clearDownwardView && lookDown > .90f;
                ApplyFirstPersonMask(coatHemRenderers, eyes.position, steep);
                bool bagOnBack = BackpackView.I == null || !BackpackView.I.IsHeld;
                ApplyFirstPersonMask(bagRenderers, eyes.position, steep && bagOnBack, bagOnBack);
                ApplyFirstPersonMask(leftSleeveRenderers, eyes.position, false);
                ApplyFirstPersonMask(rightSleeveRenderers, eyes.position, false);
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

        void DrawLeg(Leg leg,int side,Vector3 hip,float phase,float drop)
        {
            Vector3 top=hip+new Vector3(side*.115f,-.09f,0);
            float swing=Mathf.Sin(phase);
            Vector3 foot=new Vector3(side*.135f,.075f+Mathf.Max(0,Mathf.Cos(phase))*gait*.105f,
                .065f+gait*swing*.23f);
            var knee=Vector3.Lerp(top,foot,.48f)+Vector3.forward*(.085f+drop*.28f);
            leg.knee.localPosition=knee;
            leg.foot.localPosition=foot;
            leg.foot.localRotation=Quaternion.Euler(0,side*7,swing*gait*2);
            Point(leg.upper,transform.TransformPoint(top),transform.TransformPoint(knee),.42f);
            Point(leg.lower,transform.TransformPoint(knee),transform.TransformPoint(foot),.42f);
        }

        void SetWristVisibility(bool show)
        {
            bool l = show && !hideRuinsLeft, r = show && !hideRuinsRight;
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
            DrawArm(left,-1,l,pose.leftGrip,pose.leftTrigger,pose.leftProfile,pose.scale,0,pose.leftTool,ls);
            DrawArm(right,1,r,pose.rightGrip,pose.rightTrigger,pose.rightProfile,pose.scale,15,pose.rightTool,rs);
        }

        void WristPose(Hand arm, int side, Transform track, int profile, Tool tool,
            out Vector3 wrist, out Quaternion rotation)
        {
            Quaternion calibration = Quaternion.Euler(arm.controllerRotationOffset);
            wrist = track.TransformPoint(arm.controllerPositionOffset);
            rotation = track.rotation * calibration;
            HeldToolPose held = FindGrip(tool);
            if (profile >= 2 && held != null)
            {
                // Place the glove around the authored handle without moving the tracked hand, tool or hit geometry.
                float across = side < 0 ? held.leftYaw : held.rightYaw;
                rotation = tool.transform.rotation * Quaternion.Euler(0, across, 0) * calibration;
                var point = profile == 4 ? held.supportGripPoint : held.gripPoint;
                var contact = tool.transform.TransformPoint(point) + track.TransformVector(arm.controllerPositionOffset)
                    - rotation * new Vector3(0, -.018f, .030f);
                wrist += Vector3.ClampMagnitude(contact - wrist, profile == 4 ? .10f : .12f);
            }
        }

        void DrawArm(Hand arm,int side,Transform track,float grip,float trigger,int profile,float scale,int cache,Tool tool,
            Vector3 presentationShift)
        {
            WristPose(arm, side, track, profile, tool, out var wrist, out var rotation);
            wrist += presentationShift;
            arm.wrist.SetPositionAndRotation(wrist,rotation);
            arm.palm.localPosition = profile == 1 ? new Vector3(side*.012f,0,-.01f) : Vector3.zero;
            var shoulder=chest.TransformPoint(new Vector3(side*.205f*scale,.16f,0));
            var reach=wrist-shoulder;
            Vector3 along=reach.sqrMagnitude>.0001f?reach.normalized:transform.forward;
            float upper=.305f*armLength*scale, lower=.292f*armLength*scale;
            float length=Mathf.Clamp(reach.magnitude,.08f,upper+lower-.006f);
            Vector3 elbowBias = Vector3.ProjectOnPlane(-transform.up + side * transform.right * .72f - transform.forward * .20f, along);
            if (elbowBias.sqrMagnitude < .04f)
                elbowBias = Vector3.ProjectOnPlane(side * transform.right - transform.forward * .35f, along);
            float middle=(upper*upper-lower*lower+length*length)/(2*length);
            var elbow=shoulder+along*middle+elbowBias.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-middle*middle));
            var end=shoulder+along*length;
            arm.elbow.position=elbow;
            Point(arm.upper,shoulder,elbow,.30f);
            // The visual cuff can extend slightly without moving the tracked hand or the tool.
            var cuffEnd=end+Vector3.ClampMagnitude(wrist-end,forearmReachAllowance);
            Point(arm.lower,elbow,cuffEnd,.285f);

            float closedGrip = profile == 1 ? .68f : profile == 3 ? .76f : .91f;
            if (tool != null && (tool.Type == ToolType.Knife || tool.Type == ToolType.Ladle))
                closedGrip = .82f;
            float curled = profile == 0 ? grip : Mathf.Max(grip, closedGrip);
            int count = arm.fingerBones != null ? Mathf.Min(15, arm.fingerBones.Length) : 0;
            for(int i=0;i<count;i++)
            {
                var joint=arm.fingerBones[i];
                if(joint==null)continue;
                int finger=i/3, part=i%3;
                float amount=finger==1?Mathf.Max(trigger*.90f,curled*(profile==0?.58f:.91f)):curled;
                if(profile==0)amount=Mathf.Max(amount,finger==0?.07f:.11f);
                float angle=(finger==0?42:part==0?64:part==1?76:52)*amount;
                joint.localRotation=handBase[cache+i]*Quaternion.Euler(angle,0,0);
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


