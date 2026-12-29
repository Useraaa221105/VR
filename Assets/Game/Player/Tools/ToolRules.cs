using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Где какие инструменты можно брать (исправление 4).
    /// Подземелье: охотничьи 1–5 (+6 эликсир); кухонные нож и половник — нельзя, они остаются на кухне.
    /// Кухня/таверна (пункт 7 — свои номера): 1 нож, 2 половник, 3 тесак, 4 молоток — тесак и молоток можно (по рецептам ими разделывают мясо василиска и мимика);
    /// лопатка 1, сачок 2, котёл-щит 5 — нельзя (охотничьи). При попытке — подсказка «почему» и короткий сигнал.
    /// </summary>
    public static class ToolRules
    {
        public static bool InDungeon => DungeonManager.I != null && DungeonManager.I.InDungeon;
        internal static bool HuntActionsBlocked => InDungeon &&
            (DTime.Paused || HudPanel.ModalOpen || DebugOverlay.DesktopMenuOpen || (Fader.I != null && Fader.I.Busy));
        // Floor-specific physical holsters. The existing ownership and tool allow-list remain authoritative.
        public static int FloorSide(ToolType type,int level) => level switch
        {
            1 => type==ToolType.Spatula ? 1 : type==ToolType.Net ? -1 : 0,
            2 => type==ToolType.Cleaver ? 1 : 0,
            3 => type==ToolType.Hammer ? 1 : 0,
            4 => type==ToolType.Cleaver ? 1 : type==ToolType.Shield ? -1 : 0,
            _ => 0
        };
        public static bool Recommended(ToolType type) => FloorSide(type,DungeonManager.I?.Level??0)!=0;
        public static float BeltWidth {get;private set;}=.33f;
        public static float BeltHeight {get;private set;}=.055f;
        public static float BeltForward {get;private set;}=.10f;
        public static bool BeltMirrored {get;private set;}
        public static bool BeltSeated {get;private set;}
        static int pendingBeltMask;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBelt(){BeltWidth=.33f;BeltHeight=.055f;BeltForward=.10f;BeltMirrored=BeltSeated=false;pendingBeltMask=0;}
        static string BeltKey(string key)=>SaveSystem.ProfilePreference("podz_belt_"+key);
        public static void LoadBelt()
        {
            if(GameMenu.MenuOnly)return;
            int mask=pendingBeltMask;float width=BeltWidth,height=BeltHeight,forward=BeltForward;bool mirror=BeltMirrored,seated=BeltSeated;
            BeltWidth=Mathf.Clamp(PlayerPrefs.GetFloat(BeltKey("width"),.33f),.28f,.42f);
            BeltHeight=Mathf.Clamp(PlayerPrefs.GetFloat(BeltKey("height"),.055f),-.08f,.18f);
            BeltForward=Mathf.Clamp(PlayerPrefs.GetFloat(BeltKey("forward"),.10f),.08f,.24f);
            BeltMirrored=PlayerPrefs.GetInt(BeltKey("mirror"),0)==1;
            BeltSeated=PlayerPrefs.GetInt(BeltKey("seated"),0)==1; if(mask!=0){if((mask&1)!=0)BeltWidth=width;if((mask&2)!=0)BeltHeight=height;if((mask&4)!=0)BeltForward=forward;if((mask&8)!=0)BeltMirrored=mirror;if((mask&16)!=0)BeltSeated=seated;StoreBelt(mask);}
        }
        static void StoreBelt(int mask)
        {
            if(GameMenu.MenuOnly){pendingBeltMask|=mask;return;}
            pendingBeltMask=0;
            PlayerPrefs.SetFloat(BeltKey("width"),BeltWidth);PlayerPrefs.SetFloat(BeltKey("height"),BeltHeight);PlayerPrefs.SetFloat(BeltKey("forward"),BeltForward);
            PlayerPrefs.SetInt(BeltKey("mirror"),BeltMirrored?1:0);PlayerPrefs.SetInt(BeltKey("seated"),BeltSeated?1:0);
            PlayerPrefs.Save();
        }
        public static void CycleWidth(){BeltWidth=BeltWidth>=.41f?.28f:Mathf.Min(.42f,BeltWidth+.045f);StoreBelt(1);}
        public static void CycleHeight(){BeltHeight=BeltHeight>=.16f?-.08f:Mathf.Min(.18f,BeltHeight+.08f);StoreBelt(2);}
        public static void CycleForward(){BeltForward=BeltForward>=.22f?.08f:Mathf.Min(.24f,BeltForward+.07f);StoreBelt(4);}
        public static void ToggleMirror(){BeltMirrored=!BeltMirrored;StoreBelt(8);}
        public static void ToggleSeated(){BeltSeated=!BeltSeated;StoreBelt(16);}
        public static int Blocked;
        public static string LastWhy = "";

        public static bool IsKitchenTool(ToolType t) => t == ToolType.Knife || t == ToolType.Ladle;
        public static bool IsHuntOnly(ToolType t) => t == ToolType.Spatula || t == ToolType.Net || t == ToolType.Shield;

        enum Restriction { None, KitchenToolInDungeon, HuntToolInTavern }

        static Restriction RestrictionFor(ToolType t)
        {
            if (InDungeon) return IsKitchenTool(t) ? Restriction.KitchenToolInDungeon : Restriction.None;
            return IsHuntOnly(t) ? Restriction.HuntToolInTavern : Restriction.None;
        }

        static string NoteFor(Restriction restriction)
        {
            if (restriction == Restriction.KitchenToolInDungeon) return "кухня";
            return restriction == Restriction.HuntToolInTavern ? "охота" : "";
        }

        public static bool Allowed(ToolType t) => RestrictionFor(t) == Restriction.None;

        internal static bool AllowedForDisplay(ToolType t, out string note)
        {
            var restriction = RestrictionFor(t);
            note = NoteFor(restriction);
            return restriction == Restriction.None;
        }

        public static bool Allowed(ToolType t, out string why, out string note)
        {
            var restriction = RestrictionFor(t);
            note = NoteFor(restriction);
            if (restriction == Restriction.KitchenToolInDungeon)
            {
                why = $"{Tools.Name(t)} — кухонный, он остался на кухне: монстра им не добыть. Здесь охотятся инструментами 1–5 (6 — эликсир)";
                return false;
            }
            if (restriction == Restriction.HuntToolInTavern)
            {
                why = $"{Tools.Name(t)} — для охоты в подземелье, на кухне им только испачкаешь еду. Здесь: 1 — нож, 2 — половник, 3 — тесак, 4 — молоток (тесак и молоток — для разделки мяса)";
                return false;
            }
            why = "";
            return true;
        }

        /// <summary>Проверка при выборе инструмента: нельзя — подсказка «почему» и звук.</summary>
        public static bool Check(ToolType t)
        {
            if (Allowed(t, out var why, out _)) return true;
            Blocked++; LastWhy = why;
            Hints.Show(why, HintPri.Error, 4.5f);
            Sfx.Play(SfxId.Warn, null, 0.5f);
            return false;
        }

        /// <summary>Каждый кадр: если игрок перешёл в другое место с «чужим» инструментом в руке — инструмент убирается на место.</summary>
        public static void Tick(PlayerRig p)
        {
            if (p == null) return;
            // Capture both hands before callbacks, just as the previous right/left array did.
            var right = p.Right;
            var left = p.Left;
            TickHand(right);
            TickHand(left);
        }

        static void TickHand(HandController hand)
        {
            var tool = hand != null ? hand.HeldTool : null;
            if (tool == null || Allowed(tool.Type)) return;
            hand.ForceRelease(); // Also returns a held Tool to its assigned holder.
            Check(tool.Type);
        }
    }
}
