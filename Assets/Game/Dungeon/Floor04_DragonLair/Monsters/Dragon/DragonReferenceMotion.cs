using System.Collections.Generic;
using UnityEngine;
namespace Podz
{
    public class DragonReferenceMotion : MonoBehaviour
    {
        public Dragon Owner; public Transform HeadPivot,Jaw; public Mesh Neck;
        public List<Transform> Wings=new List<Transform>();
        readonly Vector3[] _vertices=new Vector3[62];
        readonly Vector3[] _path=new Vector3[5];
        readonly float[] _radii={.85f,.73f,.55f,.42f,.35f};
        // Only baked prefab instances need a private deformation mesh. Legacy generated dragons keep their old path.
        [SerializeField, HideInInspector] bool _savedNeck;
        public bool Animate = true;
        Mesh _ownedNeck;
#if UNITY_EDITOR
        public void MarkSavedNeck() { _savedNeck = true; }
#endif
        Transform[] feet;
        Vector3[] rest;
        BoxCollider pawCollider;
        Vector3 pawCenter;
        Transform torso;
        Vector3 torsoRest;
        Quaternion torsoRotation;
        Transform scaleCracks, wingTears;
        readonly List<Transform> joints=new List<Transform>();
        readonly List<Vector3> jointRest=new List<Vector3>();
        public float DamagedWingAngle { get; private set; }
        Vector3[] wingRest;
        [Header("Работа крыльев (визуальная, не правила полёта)")]
        [SerializeField, Min(.1f)] float groundWingRate = 1.7f;
        [SerializeField, Min(.1f)] float flightWingRate = 8f;
        [SerializeField, Range(0f, 70f)] float groundWingAmount = 5f;
        [SerializeField, Range(0f, 70f)] float flightWingAmount = 34f;
        [SerializeField, Min(.05f)] float wingBlendSeconds = .24f;
        float _wingPhase, _wingFlight;
        Transform[] lids;
        Vector3[] lidSizes;
        void CaptureRestPose()
        {
            var legs=new List<Transform>();
            var eyes=new List<Transform>();
            foreach(var t in GetComponentsInChildren<Transform>(true)){
                if(t.name=="SculptedJointedDragonLeg")legs.Add(t);
                if(t.name=="SleepingLid")eyes.Add(t);
                if(t.name=="Body")torso=t;
                if(t.name=="ScaleDamage")scaleCracks=t;
                if(t.name=="WingDamage")wingTears=t;
                if(t.name=="Shoulder" || t.name=="Haunch" || t.name=="WingRoot" || t.name=="TailBase"){joints.Add(t);jointRest.Add(t.localPosition);}
                if(t.name=="Paw" && t.TryGetComponent<BoxCollider>(out pawCollider))pawCenter=pawCollider.center;
            }
            wingRest=new Vector3[Wings.Count];
            for(int i=0;i<Wings.Count;i++)wingRest[i]=Wings[i].localPosition;
            feet=legs.ToArray();lids=eyes.ToArray();rest=new Vector3[feet.Length];
            lidSizes=new Vector3[lids.Length];
            for(int i=0;i<lids.Length;i++)lidSizes[i]=lids[i].localScale;
            for(int i=0;i<feet.Length;i++)rest[i]=feet[i].localPosition;
            if(torso!=null){torsoRest=torso.localPosition;torsoRotation=torso.localRotation;}
        }
        void GroundPose()
        {
            float wake=Owner.WakeAmount;
            float down=Owner.FallWeight;
            int fall=Owner.FallKind;
            if(scaleCracks!=null)scaleCracks.gameObject.SetActive(Owner.ScalesDamaged);
            if(wingTears!=null)wingTears.gameObject.SetActive(Owner.WingDamaged);
            float breath=(1-Owner.LastBreath)*Mathf.Sin(DTime.Now*(Owner.WingDamaged?3.2f:1.6f))*(Owner.WingDamaged?.077f:.035f);
            if(torso!=null)torso.localPosition=torsoRest+Vector3.up*(breath-(1-wake)*.43f-Owner.PushOff*.28f-(Owner.State=="Башня"?.18f*Mathf.Exp(-Owner.StateAge*5):0)-(Owner.State=="После посадки"?.29f*Mathf.Exp(-Owner.StateAge*3):0))+(Owner.State=="Лапа: замах"?Vector3.left*.20f*Mathf.Clamp01(Owner.StateAge*2):Vector3.zero);
            float roll=fall==2?21*down:0;
            if(torso!=null){
                torso.localPosition+=new Vector3(fall==2?-.3f*down:0,-down*(fall==3?.66f:.54f),0);
                torso.localRotation=torsoRotation*Quaternion.Euler(fall==1?10*down:fall==3?5*down:0,0,roll);
                for(int i=0;i<joints.Count;i++){
                    var original=jointRest[i];
                    joints[i].localPosition=torso.localPosition+torso.localRotation*Quaternion.Inverse(torsoRotation)*(original-torsoRest);
                }
            }
            for(int i=0;i<lids.Length;i++)
            {
                float close=Owner.LastBreath;
                lids[i].gameObject.SetActive(wake<.46f || close>.12f);
                var size=lidSizes[i];
                if(close>0)size.y*=Mathf.Lerp(.08f,1,close);
                lids[i].localScale=size;
            }
            for(int i=0;i<feet.Length;i++){
                var leg=feet[i];
                Vector3 anchor=transform.InverseTransformPoint(leg.parent.TransformPoint(rest[i]));
                float phase=Owner.StepCycle+(anchor.x*anchor.z<0?Mathf.PI:0);
                float lift=Mathf.Max(0,Mathf.Sin(phase))*Owner.StepWeight;
                Vector3 offset=Vector3.up*(lift*.28f+Owner.AirStep*.37f)+Vector3.back*Owner.AirStep*.21f+Vector3.forward*(-Mathf.Cos(phase)*.25f*Owner.StepWeight);
                bool front=anchor.z>0;
                float fold=down*(front?1f:fall==3?.8f:fall==2?.72f:.23f);
                if(Owner.WingDamaged)offset.z*=anchor.x<0?.58f:.88f;
                offset+=Vector3.back*(fold*(front?.71f:.31f))+Vector3.right*(fall==2?-.32f*fold:0)+Vector3.up*(fold*.20f);
                if(pawCollider!=null && leg.IsChildOf(pawCollider.transform))pawCollider.center=pawCenter+pawCollider.transform.InverseTransformVector(transform.TransformVector(offset));
                leg.localPosition=rest[i]+leg.parent.InverseTransformVector(transform.TransformVector(offset));
                leg.localRotation=Quaternion.Euler(6*lift+Owner.AirStep*21-fold*33,0,roll*.45f);
            }
        }
        void Start()
        {
            // Generated dragons add their wings and legs after AddComponent returns.
            CaptureRestPose();
            _wingPhase=Mathf.Repeat(DTime.Now * groundWingRate, 2f * Mathf.PI);
            if (!_savedNeck || Neck == null) return;
            var source = Neck; _ownedNeck = Instantiate(source); _ownedNeck.name = source.name + "_Instance";
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh == source) filter.sharedMesh = _ownedNeck;
            Neck = _ownedNeck;
        }
        void OnDestroy() { if (_ownedNeck != null) Destroy(_ownedNeck); }
        float AdvanceWingBeat(float dt,out float amount)
        {
            // Integrate the beat across the mode boundary; do not reinterpret absolute game time.
            float oldFlight=_wingFlight;
            _wingFlight=Mathf.MoveTowards(oldFlight,Owner.InTransfer?1f:0f,dt/wingBlendSeconds);
            float midpoint=Mathf.SmoothStep(0f,1f,(oldFlight+_wingFlight)*.5f);
            float rate=Mathf.Lerp(groundWingRate,flightWingRate,midpoint);
            _wingPhase=Mathf.Repeat(_wingPhase+rate*dt,2f*Mathf.PI);
            amount=Mathf.Lerp(groundWingAmount,flightWingAmount,Mathf.SmoothStep(0f,1f,_wingFlight));
            return Mathf.Sin(_wingPhase);
        }
        void LateUpdate()
        {
            float dt=DTime.Delta;
            if(!Animate || Owner==null || !Owner.Initialized || Owner.Dead || Neck==null || dt<=0)return;
            GroundPose();
            var start=new Vector3(0,2,1.5f)+Vector3.down*(Owner.FallWeight*.58f);var end=transform.InverseTransformPoint(HeadPivot.position);
            for(int k=0;k<5;k++){float t=k/4f;_path[k]=Vector3.Lerp(start,end,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.3f);}
            for(int k=0;k<5;k++)
            {
                var dir=k==4?_path[4]-_path[3]:_path[k+1]-_path[k];
                var q=Quaternion.FromToRotation(Vector3.up,dir.normalized);
                for(int j=0;j<12;j++){float a=j*Mathf.PI/6;_vertices[k*12+j]=_path[k]+q*new Vector3(Mathf.Cos(a)*_radii[k],0,Mathf.Sin(a)*_radii[k]);}
            }
            _vertices[60]=_path[0];_vertices[61]=_path[4];Neck.vertices=_vertices;Neck.RecalculateNormals();Neck.RecalculateBounds();
            bool bite=Owner.State=="Укус: замах" || Owner.State=="Укус";
            Jaw.localRotation=Quaternion.Slerp(Jaw.localRotation,Quaternion.Euler(Owner.IsPetrifying?18*Mathf.Sin(Owner.LastBreath*Mathf.PI):Owner.State=="Огонь"?29:Owner.State=="Вдох"?25*Mathf.Clamp01(Owner.StateAge):bite?24:Owner.State=="Пробуждается"?20*Mathf.Sin(Mathf.PI*Owner.WakeAmount):0,0,0),DTime.Delta*10);
            float beat=AdvanceWingBeat(dt,out float amount);
            for(int j=0;j<Wings.Count;j++){
                float droop=j==0 && Owner.WingDamaged?-25:0;
                if(Owner.FallKind==2 && j==0)droop-=16*Owner.FallWeight;
                else droop-=12*Owner.FallWeight;
                var angle=(1-Owner.LastBreath)*beat*(droop<-20?2:amount)+Owner.PushOff*16+(1-Owner.WakeAmount)*-24+Owner.StepWeight*2*Mathf.Sin(Owner.StepCycle)+droop;
                if(j==0)DamagedWingAngle=angle;
                Wings[j].localPosition=wingRest[j]+Vector3.up*(j==0 && Owner.FallKind==2?.48f*Owner.FallWeight:0);
                Wings[j].localRotation=Quaternion.Euler(0,(j==0 && Owner.WingDamaged?22:0), (j==0?-1:1)*angle);
            }
        }
    }
}
