using System.Collections.Generic;
using UnityEngine;
namespace Podz
{
    /// <summary>Дверь входа в комнату портала. Только физический проход: телепортации здесь нет.</summary>
    public class TransitionDoor : MonoBehaviour
    {
        public static readonly List<TransitionDoor> All = new List<TransitionDoor>();
        [field: SerializeField] public int NextLevel { get; private set; }
        public bool IsOpen { get; private set; }
        public bool UsesSavedAsset { get; private set; }
        public bool Transitioned { get; private set; }
        [field: SerializeField] public Collider LeafCollider { get; private set; }
        [SerializeField] Transform _hinge; float _angle;
        bool kitHintShown;
        [SerializeField] Pressable _handle;
        [SerializeField, HideInInspector] bool _savedBindings;
#if UNITY_EDITOR
        public void PrepareSavedBindings() { _savedBindings=true; }
#endif
        void Start() {
            if(!_savedBindings)return;
            foreach(var handle in _hinge.GetComponentsInChildren<Pressable>(true))handle.OnPress=ToggleFromHandle;
            RefreshDisplayLabel();
            if(!All.Contains(this))All.Add(this);
        }
        public static TransitionDoor Create(Transform parent,Vector3 pos,int next,Biome b)
        {
            var template = SavedDungeonAssets.FindTemplate<TransitionDoor>(
                SavedDungeonAssets.Variant(SavedDungeonAssets.Active?.Doors, next - 2));
            if (template != null && template.NextLevel == next && template._hinge != null &&
                template._handle != null && template.LeafCollider != null)
            {
                var instance = Instantiate(template, pos, Quaternion.identity, parent);
                instance.name = "DoorToFloor_" + next;
                instance._savedBindings = false;
                instance.UsesSavedAsset = true;
                foreach (var handle in instance._hinge.GetComponentsInChildren<Pressable>(true))
                    handle.OnPress = instance.ToggleFromHandle;
                SavedDungeonAssets.RestoreText(instance.gameObject);
                instance.RefreshDisplayLabel();
                All.Add(instance);
                return instance;
            }
            var go=new GameObject("DoorToFloor_"+next); go.transform.SetParent(parent,true); go.transform.position=pos;
            var door=go.AddComponent<TransitionDoor>(); door.NextLevel=next;
            var t=go.transform;
            Prim.Cube("ArchL",t,new Vector3(-1.2f,1.3f,0),new Vector3(.3f,2.6f,.4f),b.Wall);
            Prim.Cube("ArchR",t,new Vector3(1.2f,1.3f,0),new Vector3(.3f,2.6f,.4f),b.Wall);
            Prim.Cube("ArchTop",t,new Vector3(0,2.55f,0),new Vector3(2.7f,.3f,.4f),b.Wall);
            Prim.FitWidth(Prim.Text(t,new Vector3(0,2.85f,-.1f),DungeonManager.FloorDisplayName(next),.1f,Color.white),2.45f);
            Prim.PointLight(t,new Vector3(0,2,1.5f),new Color(1f,.65f,.25f),3f,.65f);
            door._hinge=new GameObject("Hinge").transform; door._hinge.SetParent(t,false); door._hinge.localPosition=new Vector3(-1.05f,0,0);
            var leaf=Prim.Cube("DoorLeaf",door._hinge,new Vector3(1.05f,1.15f,0),new Vector3(2.1f,2.3f,.16f),new Color(.28f,.18f,.09f));
            door.LeafCollider=leaf.GetComponent<Collider>();
            for(int i=0;i<5;i++)Prim.Cube("Board",door._hinge,new Vector3(.21f+i*.42f,1.15f,-.09f),new Vector3(.025f,2.2f,.02f),new Color(.12f,.08f,.04f),false);
            door._handle=Pressable.Create("",door._hinge,new Vector3(1.85f,1.1f,-.14f),new Color(.7f,.55f,.2f),door.ToggleFromHandle,new Vector3(.12f,.12f,.1f));
            Pressable.Create("",door._hinge,new Vector3(1.85f,1.1f,.14f),new Color(.7f,.55f,.2f),door.ToggleFromHandle,new Vector3(.12f,.12f,.1f));
            door.RefreshDisplayLabel();
            All.Add(door); return door;
        }
        void RefreshDisplayLabel()
        {
            string destination=DungeonManager.FloorDisplayName(NextLevel);
            var lintel=transform.Find("ArchTop");
            foreach(var text in GetComponentsInChildren<TextMesh>(true))
            {
                // The two unlabelled door handles retain their Pressable references,
                // but an empty world TextMesh has no gameplay or visual function.
                if(string.IsNullOrEmpty(text.text)) { text.gameObject.SetActive(false); continue; }
                bool destinationTitle=text.transform.parent==transform &&
                    (text.text.StartsWith("ГЛУБЖЕ",System.StringComparison.OrdinalIgnoreCase)||text.text==destination);
                if(!destinationTitle)continue;
                text.text=destination;
                // Existing ArchTop is a 2.7 x .3 x .4m cube in all three saved
                // variants and the procedural recipe. Place the lettering directly on
                // its readable front face, not detached 15cm above the lintel.
                if(lintel!=null)
                {
                    text.transform.position=lintel.TransformPoint(new Vector3(0,0,-.52f));
                    text.transform.rotation=lintel.rotation;
                }
                Prim.FitWidth(text,2.35f);
            }
        }
        void ShowKitWarning()
        {
            var p=PlayerRig.I;if(p==null||!Tools.InDungeon||HudPanel.ModalOpen||Fader.I?.Busy==true)return;
            float distance=Vector3.Distance(p.Feet,transform.position);
            if(distance>3f){kitHintShown=false;return;}
            if(distance>2f||kitHintShown)return;kitHintShown=true;
            var missing=new System.Collections.Generic.List<string>();
            var needed=new System.Collections.Generic.List<string>();
            foreach(var kind in Hotbar.DungeonSet)if(ToolRules.FloorSide(kind,NextLevel)!=0){needed.Add(Tools.Name(kind));if(!p.Has(kind))missing.Add(Tools.Name(kind));}
            if(needed.Count>0)Hints.Show(missing.Count>0?"Дальше нужны: "+string.Join(", ",missing)+". Купи в лавке.":"Дальше: "+string.Join(", ",needed),missing.Count>0?HintPri.Error:HintPri.Action,3.8f);
        }
        public bool Toggle()
        {
            if(Transitioned || Fader.I != null && Fader.I.Busy)return false;
            if(IsOpen && PlayerRig.I != null)
            {
                var p=transform.InverseTransformPoint(PlayerRig.I.Feet);
                // Не начинаем закрытие, пока игрок в проёме/зоне движения створки.
                if(Mathf.Abs(p.x)<1.5f && p.z>-.6f && p.z<2f) { Banner.Show(false,"Дверь не закрыта","Проём занят","");return false; }
            }
            IsOpen=!IsOpen;
            DungeonFoley.Door(_handle!=null?_handle.transform.position:transform.position);
            InteractionFeedback.Emit(_handle.transform.position,NearestHand());
            return true;
        }
        void ToggleFromHandle() { Toggle(); }
        HandController NearestHand()
        {
            var p=PlayerRig.I;if(p==null)return null;
            return Vector3.Distance(p.Left.transform.position,_handle.transform.position)<Vector3.Distance(p.Right.transform.position,_handle.transform.position)?p.Left:p.Right;
        }
        // Compatibility for archived test harnesses. Door crossing must NEVER change floor.
        public bool TryTraverse(Vector3 before,Vector3 after) => false;
        public Vector3 FrontHandle => _handle.transform.position;
        void Update()
        {
            ShowKitWarning();
            var p=PlayerRig.I;if(p==null)return;
            if(!IsOpen)
            {
                var local=transform.InverseTransformPoint(p.Feet);
                if(Mathf.Abs(local.x)<1.45f && local.z>-.5f && local.z<1.8f && _angle>1f) { IsOpen=true; }
            }
            _angle=Mathf.MoveTowards(_angle,IsOpen?105f:0f,150f*Time.deltaTime);
            _hinge.localRotation=Quaternion.Euler(0,-_angle,0);
        }
        void OnDestroy(){All.Remove(this);}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset(){All.Clear();}
    }
}
