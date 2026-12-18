using System.Collections.Generic;
using UnityEngine;
namespace Podz {
    /// <summary>Только зрительные соединители шеи василиска −2; не управляет ударами, состояниями или звуком.</summary>
    [DefaultExecutionOrder(50)]
    public class RuinsNeckLinks : MonoBehaviour {
        public Transform Neck,Head;public List<Transform> Links=new List<Transform>();
        public void Refresh(){
            if(Neck==null || Head==null || Links.Count!=2)return;
            // Keep the frame-local pose snapshot, but do not allocate an array on every LateUpdate.
            var a=transform.TransformPoint(new Vector3(0,1.15f,.30f));
            var b=Neck.position;
            var c=Head.position-transform.up*.08f;
            SetLink(Links[0],a,b);
            SetLink(Links[1],b,c);
        }
        static void SetLink(Transform t,Vector3 a,Vector3 b){
            var delta=b-a;
            t.position=(a+b)*.5f;
            t.rotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            t.localScale=new Vector3(.20f,delta.magnitude*.5f+.08f,.20f);
        }
        void LateUpdate(){Refresh();}
    }
}
