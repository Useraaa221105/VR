using System.Collections;
using UnityEngine;

namespace Podz
{
    // Floor-2-only binding owner. The outgoing floor can run
    // Resources.UnloadUnusedAssets after the new floor is created. Keep concrete
    // serialized Unity object references through that cleanup, and validate the
    // runtime material slots once the transition settles. No global setting,
    // built-in material, asset or other floor is modified.
    internal sealed class RuinVistaTextureLease : MonoBehaviour
    {
        static readonly int Stone=Shader.PropertyToID("_Stone");
        static readonly int Lush=Shader.PropertyToID("_LushTile");
        static readonly int Normal=Shader.PropertyToID("_VistaNormal");
        static readonly int Arm=Shader.PropertyToID("_VistaArm");
        static readonly int Variation=Shader.PropertyToID("_VistaVariation");

        [SerializeField] Material _material;
        [SerializeField] Texture2D _stone, _lush, _normal, _arm, _variation;

        internal void Bind(Material material)
        {
            _material=material;
            RepairSlots();
        }

        void RepairSlots()
        {
            if(_material==null)return;
            const string root="DungeonRedesign/ReferenceGrotto/";
            if(_stone==null)_stone=Resources.Load<Texture2D>(root+"wall_albedo");
            if(_lush==null)_lush=Resources.Load<Texture2D>("RuinCliffMoss");
            if(_normal==null)_normal=Resources.Load<Texture2D>(root+"wall_normal");
            if(_arm==null)_arm=Resources.Load<Texture2D>(root+"wall_arm");
            if(_variation==null)_variation=Resources.Load<Texture2D>(root+"stone_weather");
            Set(Stone,_stone,Texture2D.grayTexture);
            Set(Lush,_lush,Texture2D.grayTexture);
            // Keep the author's neutral bump default if the normal asset cannot load.
            if(_normal!=null&&_material.GetTexture(Normal)!=_normal)_material.SetTexture(Normal,_normal);
            Set(Arm,_arm,Texture2D.whiteTexture);
            Set(Variation,_variation,Texture2D.grayTexture);
        }

        void Set(int slot,Texture2D concrete,Texture2D fallback)
        {
            var tex=concrete!=null?concrete:fallback;
            if(_material.GetTexture(slot)!=tex)_material.SetTexture(slot,tex);
        }

        IEnumerator Start()
        {
            // Validate both sides of the outgoing floor's async unload, and
            // once more after the entry fade. This is bounded, not per-frame work.
            yield return null;
            RepairSlots();
            yield return new WaitForSecondsRealtime(.15f);
            RepairSlots();
            yield return new WaitForSecondsRealtime(.32f);
            RepairSlots();
            yield return new WaitForSecondsRealtime(.60f);
            RepairSlots();
            if(_stone==null||_lush==null||_variation==null)
                Debug.LogWarning("[Ruins Vista] Required terrain texture missing; neutral fallback bound.");
        }
    }
}
