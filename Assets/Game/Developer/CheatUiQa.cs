#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Podz
{
    internal static class CheatUiQa
    {
        static IEnumerator Click(Mouse mouse, int index)
        {
            var pt = DebugOverlay.DesktopButtonRect(index).center;
            var p = new Vector2(pt.x, Screen.height - pt.y);
            InputSystem.QueueStateEvent(mouse, new MouseState {position=p, buttons=0});
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState {position=p, buttons=1});
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState {position=p, buttons=0});
            yield return null;
        }

        static bool Show(string check, bool ok, string values)
        {
            Debug.Log($"[B Cheats QA] {(ok ? "PASS" : "FAIL")} {check}: {values}");
            return ok;
        }

        public static IEnumerator Run(DebugOverlay owner)
        {
            yield return null;
            var mouse = InputSystem.AddDevice<Mouse>();
            bool all = true;
            var dm = DungeonManager.I;
            var health = PlayerRig.I.Health;
            all &= Show("auto menu",DebugOverlay.DesktopMenuOpen && DebugOverlay.TestMode,
                $"visible={DebugOverlay.DesktopMenuOpen}, editor={Application.isEditor}, mode={XRIn.Mode}");
            float end = Time.realtimeSinceStartup + 25;
            while (Fader.I.Busy && Time.realtimeSinceStartup<end) yield return null;
            var coins = Wallet.Coins;
            yield return Click(mouse,0);
            all &= Show("1000 coins",Wallet.Coins == coins+1000,$"{coins} -> {Wallet.Coins}");
            yield return Click(mouse,1);
            int tools=0;
            foreach(ToolType type in Enum.GetValues(typeof(ToolType))) if(PlayerRig.I.Has(type)) tools++;
            all &= Show("all tools",tools==7,$"{tools}/7");
            yield return new WaitForSecondsRealtime(2.5f);
            var initial=health.HP;
            health.Damage(14f,"B test: controlled damage");
            var damaged=health.HP;
            all &= Show("damage works unprotected",damaged<initial,$"{initial} -> {damaged}");
            yield return Click(mouse,3);
            all &= Show("restore HP",health.HP>=PlayerHealth.Max-.01f,$"{damaged} -> {health.HP}");
            yield return Click(mouse,2);
            var protectedHp=health.HP;
            health.Damage(54f,"B test: same gameplay damage path");
            all &= Show("god protects",Guide.God && Mathf.Approximately(protectedHp,health.HP),$"{protectedHp} -> {health.HP}; god={Guide.God}");
            for (int floor=1; floor<=4; floor++)
            {
                yield return Click(mouse,3+floor);
                end=Time.realtimeSinceStartup+35;
                while ((Fader.I.Busy || !dm.InDungeon || dm.Level!=floor) && Time.realtimeSinceStartup<end)
                    yield return null;
                all &= Show($"floor {floor}",!Fader.I.Busy && dm.InDungeon && dm.Level==floor,$"actual={dm.Level}, dungeon={dm.InDungeon}");
            }
            yield return Click(mouse,8);
            end=Time.realtimeSinceStartup+35;
            while ((Fader.I.Busy || dm.InDungeon) && Time.realtimeSinceStartup<end) yield return null;
            all &= Show("return to tavern",!Fader.I.Busy && !dm.InDungeon,$"dungeon={dm.InDungeon}");
            yield return Click(mouse,2);
            all &= Show("god off",!Guide.God,$"god={Guide.God}");
            yield return Click(mouse,9);
            all &= Show("close menu",!DebugOverlay.DesktopMenuOpen,$"visible={DebugOverlay.DesktopMenuOpen}");
            DIn.DebugTap(Key.F1);
            yield return null;
            yield return null;
            all &= Show("F1 reopens",DebugOverlay.DesktopMenuOpen,$"visible={DebugOverlay.DesktopMenuOpen}");
            DIn.DebugTap(Key.M);
            yield return null;
            yield return null;
            all &= Show("M toggles",!DebugOverlay.DesktopMenuOpen,$"visible={DebugOverlay.DesktopMenuOpen}");
            InputSystem.RemoveDevice(mouse);
            Debug.Log("[B Cheats QA] RESULT " + (all ? "PASS" : "FAIL"));
        }
    }
}
#endif
