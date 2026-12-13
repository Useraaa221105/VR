using UnityEngine;
using UnityEngine.XR;
namespace Podz
{
    // World-space panel: ПК E; VR trigger, registered by existing Pressable/XRI.
    public class DungeonSettings : MonoBehaviour
    {
        static DungeonSettings _i;
        public static bool Open => _i != null;
        [SerializeField] Pressable _toggle, _close;
        static Edge _settingsButton;
        static bool _otherMenuWasOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInput()
        {
            _settingsButton = default;
            _otherMenuWasOpen = false;
        }

        public static void PollVr()
        {
            _settingsButton.Update(ControlHints.XR && XRIn.Primary(XRNode.RightHand));
            bool otherMenuOpen = !Open && HudPanel.ModalOpen;
            if (_settingsButton.Down && (Open || (!otherMenuOpen && !_otherMenuWasOpen))) Toggle();
            _otherMenuWasOpen = otherMenuOpen;
        }
        public static void Toggle()
        {
            if (_i != null) { ClosePanel(); return; }
            if (PlayerRig.I == null || HudPanel.ModalOpen) return;
            var cam = PlayerRig.I.Cam.transform;
            var template = SavedDungeonAssets.Active?.Settings;
            _i = template != null && template._toggle != null && template._close != null
                ? Instantiate(template) : BuildVisual();
            SavedDungeonAssets.RestoreText(_i.gameObject);
            var facing = Prim.PanelForward(cam, PlayerRig.I.transform, .35f);
            _i.transform.position = cam.position + facing * 1.35f;
            _i.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            var panel = _i;
            panel._toggle.OnPress = () => { HintsToggle.Toggle(); panel.Refresh(); };
            panel._close.OnPress = ClosePanel;
            panel._close.SetLabel(ControlHints.ForMode("Закрыть · F2", "Закрыть · A"));
            foreach (var label in panel.GetComponentsInChildren<TextMesh>())
                if (label.text == "Кухонная помощь всегда включена") label.text = "";
            Pressable.Create("Как охотиться", panel.transform, new Vector3(0, -.09f, -.05f),
                new Color(.25f, .45f, .35f), () => { ClosePanel(); HuntIntro.ShowNow(); },
                new Vector3(.8f, .09f, .03f), .035f);
            Prim.OnTop(panel.transform);
            panel.Refresh();
            DTime.Paused = true;
        }

        public static DungeonSettings BuildVisual()
        {
            var go = SavedUi.CreateRoot("Настройки подземелья");
            var panel = go.AddComponent<DungeonSettings>();
            Prim.Cube("Panel", go.transform, Vector3.zero, new Vector3(1.2f, .65f, .03f), new Color(.12f,.1f,.08f), false);
            Prim.Text(go.transform, new Vector3(0,.24f,-.025f), "НАСТРОЙКИ ПОДЗЕМЕЛЬЯ", .06f, Color.white);
            panel._toggle = Pressable.Create("Помощь подземелья",go.transform,new Vector3(0,.05f,-.05f),new Color(.25f,.45f,.35f), null,new Vector3(.95f,.12f,.03f), .035f);
            Prim.Text(go.transform,new Vector3(0,-.09f,-.03f),"Кухонная помощь всегда включена",.035f,Color.white);
            panel._close = Pressable.Create("Закрыть (F2)",go.transform,new Vector3(0,-.23f,-.05f),Color.gray,null,new Vector3(.6f,.1f,.03f));
            return panel;
        }
        public static void ClosePanel() { if(_i != null) { var old=_i;_i=null; DTime.Paused=false; Object.Destroy(old.gameObject); } }
        void Refresh() { _toggle.SetLabel("Помощь подземелья: " + (HintsToggle.On ? "ВКЛ" : "ВЫКЛ")); }
        void OnDestroy() { if (_i == this) { _i = null; DTime.Paused = false; } }
    }
}
