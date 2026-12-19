#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
namespace Podz.EditorLab
{
    public static partial class LabGameScenario
    {
        sealed partial class Runner
        {
            // Fixed virtual-camera benchmark only. Not a gameplay progression test.
            IEnumerator Stage2FixedViews()
            {
                if (!SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats)
                { check("perf-isolation",false,"Requires new isolated editor-only profile"); yield break; }
                yield return MenuButton("Инструменты и +1000", "perf-kit", ()=>P.Has(ToolType.Cleaver), ()=>"Test kit only");
                for (int floor=1; floor<=4; floor++)
                {
                    int level = floor;
                    yield return MenuButton("Этаж "+level, "perf-enter-"+level, ()=>D!=null && D.InDungeon && D.Level==level && Steady && !DebugOverlay.VrMenuOpen, ()=>"floor="+D?.Level);
                    if (D==null || D.Level!=level || !Steady) yield break;
                    Neutral();
                    // Use the entry pose on 1–3, and keep the entrance view on floor 4
                    // so the stationary test does not accidentally start combat.
                    Vector3 feet=P.Feet;
                    for(int i=0;i<195;i++){frame.label="warmup-fixed-f"+level;send(frame);yield return null;}
                    Shot("FIXED-floor-"+level);
                    for(int i=0;i<45;i++){frame.label="warmup-after-shot-f"+level;send(frame);yield return null;}
                    for(int i=0;i<180;i++){frame.label="activity=stationary fixed-f"+level;send(frame);yield return null;}
                    check("fixed-view-"+level, (P.Feet-feet).sqrMagnitude<.015f,
                        "feet="+P.Feet.ToString("F4")+"; camera="+P.Cam.transform.position.ToString("F4")+"; rotation="+P.Cam.transform.rotation.ToString("F5")+"; same live scene camera");
                }
            }
        }
    }
}
#endif
