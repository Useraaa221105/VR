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

        PlayerRig rig;
        const int LocalHeadLayer=28;
        const int CloseViewLayer=29;
        [Header("First-person comfort")]
        public bool clearDownwardView=true;
        [Range(0,.12f)] public float forearmReachAllowance=.085f;
        bool closeViewHidden;
        Transform[] bodyParts;
        readonly System.Collections.Generic.Dictionary<Transform,UnityEngine.Pose> originalMounts=new System.Collections.Generic.Dictionary<Transform,UnityEngine.Pose>();
        float yaw, walkCycle, gait;
        Vector3 lastFeet;
        Transform packHome;
        readonly Quaternion[] handBase=new Quaternion[30];

        public void Bind(PlayerRig owner)
        {
            rig=owner;
            yaw=owner.transform.eulerAngles.y;
            lastFeet=owner.Feet;
            foreach(var piece in head.GetComponentsInChildren<Renderer>(true))piece.gameObject.layer=LocalHeadLayer;
            rig.Cam.cullingMask&=~(1<<LocalHeadLayer);
            // Keep the belt and equipment visible. Only the near torso uses the camera mask.
            foreach(Transform detail in chest)
                if(detail.TryGetComponent<Renderer>(out _))detail.gameObject.layer=CloseViewLayer;
            foreach(var part in neck.GetComponentsInChildren<Renderer>(true))part.gameObject.layer=CloseViewLayer;
            foreach(var part in midriff.GetComponentsInChildren<Renderer>(true))part.gameObject.layer=CloseViewLayer;
            bodyParts=new[]{chest,waist,midriff,head,neck,left.upper,left.lower,left.elbow,right.upper,right.lower,right.elbow,
                             leftLeg.upper,leftLeg.lower,leftLeg.foot,leftLeg.knee,rightLeg.upper,rightLeg.lower,rightLeg.foot,rightLeg.knee};
            Remember(left,0);Remember(right,15);
        }

        void Remember(Hand hand,int start)
        {
            for(int i=0;i<hand.fingerBones.Length;i++)
                if(hand.fingerBones[i]!=null)handBase[start+i]=hand.fingerBones[i].localRotation;
        }

        public bool AttachBackpack(Transform home,Transform bag)
        {
            if(packVisual==null || packMount==null)return false;
            packHome=home;
            packVisual.SetParent(bag,false);
            packVisual.localPosition=Vector3.zero;
            packVisual.localRotation=Quaternion.identity;
            return true;
        }

        void LateUpdate()
        {
            if(rig==null)return;
            var a=rig.Left;var b=rig.Right;
            var cleaver=a.HeldTool!=null && a.HeldTool.Type==ToolType.Cleaver?a.HeldTool:b.HeldTool;
            bool supportLeft=cleaver!=null && cleaver.Type==ToolType.Cleaver && cleaver.Holder==b &&
                (rig.IsXR ? a.Held==null && !a.ElixirOut && XRIn.Grip(a.Node)>.6f && Vector3.Distance(a.transform.position,cleaver.transform.TransformPoint(new Vector3(0,0,-.035f)))<.16f :
                 cleaver.GetComponent<DragonFinisher>() is DragonFinisher f && f.DesktopStroke);
            bool supportRight=rig.IsXR && cleaver!=null && cleaver.Type==ToolType.Cleaver && cleaver.Holder==a &&
                b.Held==null && !b.ElixirOut && XRIn.Grip(b.Node)>.6f && Vector3.Distance(b.transform.position,cleaver.transform.TransformPoint(new Vector3(0,0,-.035f)))<.16f;
            float leftGrip=rig.IsXR?XRIn.Grip(a.Node):0, rightGrip=rig.IsXR?XRIn.Grip(b.Node):0;
            Pose(rig.Feet,rig.Cam.transform, a.transform,b.transform,leftGrip,rightGrip,
                 rig.IsXR?XRIn.Trigger(a.Node):0,rig.IsXR?XRIn.Trigger(b.Node):0,
                 Grip(a,supportLeft),Grip(b,supportRight),Time.deltaTime);
            bool show=rig.IsXR || showOnDesktop;
            SetVisible(show);
            bool move=rig.IsXR && useAvatarMounts;
            foreach(var socket in sockets)
                if(rig.Tools.TryGetValue(socket.tool,out var tool) && tool.Home!=null)AlignMount(tool.Home,socket.mount,move);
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
            if(left.wrist.gameObject.activeSelf!=show)left.wrist.gameObject.SetActive(show);
            if(right.wrist.gameObject.activeSelf!=show)right.wrist.gameObject.SetActive(show);
            bool showBody=show && visibleBody;
            if(chest.gameObject.activeSelf==showBody)return;
            foreach(var root in bodyParts)root.gameObject.SetActive(showBody);
        }

        public void Pose(Vector3 feet,Transform eyes,Transform leftTrack,Transform rightTrack,
            float leftGrip,float rightGrip,float leftTrigger,float rightTrigger,int leftProfile,int rightProfile,float dt)
        {
            dt=Mathf.Max(.001f,dt);
            var flat=Vector3.ProjectOnPlane(eyes.forward,Vector3.up);
            if(flat.sqrMagnitude>.04f)
            {
                float target=Quaternion.LookRotation(flat).eulerAngles.y;
                float headTurn=Mathf.DeltaAngle(yaw,target);
                float rate=Mathf.Abs(headTurn)>65?220:115;
                yaw=Mathf.MoveTowardsAngle(yaw,target,rate*dt);
            }
            transform.SetPositionAndRotation(feet,Quaternion.Euler(0,yaw,0));
            float height=Mathf.Clamp(eyes.position.y-feet.y,.69f,2.25f);
            float eye=Mathf.Clamp(visualEyeHeight,1.05f,2.10f);
            float adultScale=eye/1.62f;
            float drop=Mathf.Clamp(eye-height,0,.78f);
            if(seated)drop=Mathf.Max(drop,seatedDrop);
            float lean=Mathf.Clamp(-Vector3.Dot(eyes.forward,Vector3.up),-.32f,.67f);
            var hip=new Vector3(0,Mathf.Max(.36f,.88f*adultScale-drop*.76f),-.08f-drop*.16f);
            var sternum=new Vector3(0,Mathf.Max(hip.y+.25f,Mathf.Min(height-.24f,1.31f*adultScale-drop*.54f)),-.155f-lean*.17f);
            waist.localPosition=hip;waist.localRotation=Quaternion.identity;
            chest.localPosition=sternum;chest.localRotation=Quaternion.Euler(lean*19,0,0);
            Point(midriff,waist.TransformPoint(new Vector3(0,.01f,0)),chest.TransformPoint(new Vector3(0,-.055f,0)),.35f);
            head.SetPositionAndRotation(eyes.position-eyes.up*.072f,eyes.rotation);
            Point(neck,chest.TransformPoint(new Vector3(0,.19f,0)),eyes.position-eyes.up*.13f,.18f);

            if(rig!=null && eyes==rig.Cam.transform)
            {
                float down=Vector3.Dot(eyes.forward,Vector3.down);
                closeViewHidden=clearDownwardView && down>(closeViewHidden?.64f:.73f);
                const int bit=1<<CloseViewLayer;
                if(closeViewHidden)rig.Cam.cullingMask&=~bit;
                else rig.Cam.cullingMask|=bit;
            }
            var movement=Vector3.ProjectOnPlane(feet-lastFeet,Vector3.up);
            lastFeet=feet;
            float pace=movement.magnitude<.43f?movement.magnitude/dt:0;
            gait=Mathf.MoveTowards(gait,Mathf.Clamp01((pace-.11f)/1.85f),dt*6.8f);
            walkCycle+=Mathf.Min(pace,3.8f)*dt*5.2f;
            DrawLeg(leftLeg,-1,hip,walkCycle,drop);
            DrawLeg(rightLeg,1,hip,walkCycle+Mathf.PI,drop);
            DrawArm(left,-1,leftTrack,leftGrip,leftTrigger,leftProfile,adultScale,0);
            DrawArm(right,1,rightTrack,rightGrip,rightTrigger,rightProfile,adultScale,15);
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

        void DrawArm(Hand arm,int side,Transform track,float grip,float trigger,int profile,float scale,int cache)
        {
            arm.wrist.SetPositionAndRotation(track.position,track.rotation);
            Vector3 poseOffset=profile==3?new Vector3(side*.022f,0,-.016f):profile==1?new Vector3(side*.012f,0,-.01f):Vector3.zero;
            arm.palm.localPosition=poseOffset;
            var shoulder=chest.TransformPoint(new Vector3(side*.205f*scale,.16f,0));
            var reach=track.position-shoulder;
            Vector3 along=reach.sqrMagnitude>.0001f?reach.normalized:transform.forward;
            float upper=.305f*armLength*scale, lower=.292f*armLength*scale;
            float length=Mathf.Clamp(reach.magnitude,.08f,upper+lower-.006f);
            Vector3 elbowBias=Vector3.ProjectOnPlane(-transform.up+side*transform.right*.48f-transform.forward*.12f,along);
            if(elbowBias.sqrMagnitude<.01f)elbowBias=Vector3.ProjectOnPlane(side*transform.right+transform.forward*.3f,along);
            float middle=(upper*upper-lower*lower+length*length)/(2*length);
            var elbow=shoulder+along*middle+elbowBias.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-middle*middle));
            var end=shoulder+along*length;
            arm.elbow.position=elbow;
            Point(arm.upper,shoulder,elbow,.30f);
            // The visual cuff can extend slightly without moving the tracked hand or the tool.
            var cuffEnd=end+Vector3.ClampMagnitude(track.position-end,forearmReachAllowance);
            Point(arm.lower,elbow,cuffEnd,.285f);

            float curled=profile==0?grip:Mathf.Max(grip,profile==1?.68f:profile==3?.76f:.91f);
            for(int i=0;i<arm.fingerBones.Length;i++)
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

        static void Point(Transform t,Vector3 from,Vector3 to,float authoredLength)
        {
            var axis=to-from;
            t.SetPositionAndRotation((from+to)*.5f,Quaternion.FromToRotation(Vector3.up,axis.normalized));
            t.localScale=new Vector3(1,axis.magnitude/authoredLength,1);
        }
    }
}


