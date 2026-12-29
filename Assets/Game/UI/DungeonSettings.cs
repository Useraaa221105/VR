using UnityEngine;
using UnityEngine.XR;
namespace Podz
{
    // World-space panel: ПК E; VR trigger, registered by existing Pressable/XRI.
    public class DungeonSettings : MonoBehaviour
    {
        static DungeonSettings _i;
        public static bool Open => _i != null || GameMenu.PauseOpen;
        [SerializeField] Pressable _toggle, _close;

        public static void PollVr() { } // GameMenu polls once per frame.
        public static void Toggle() => GameMenu.TogglePause();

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
        public static void ClosePanel() { GameMenu.CloseGameplayPanel(); if(_i != null) { var old=_i;_i=null; DTime.Paused=false; Object.Destroy(old.gameObject); } }
        void Refresh() { _toggle.SetLabel("Помощь подземелья: " + (HintsToggle.On ? "ВКЛ" : "ВЫКЛ")); }
        void OnDestroy() { if (_i == this) { _i = null; DTime.Paused = false; } }
    }
}
