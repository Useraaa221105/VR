using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace Podz
{
    /// <summary>Подробная карточка монстра: инструмент (цвет, клавиша), КАК МОЖНО по шагам, КАК НЕЛЬЗЯ, чем опасен, как увернуться, окно, ингредиент.</summary>
    public struct MonsterInfo
    {
        public string Name, Floor, FloorName;
        public int Danger;              // 1..3 (дракон — 3, особо опасен)
        public ToolType Tool;
        public bool NeedsHand;          // нужна ещё и рука (E / хват в VR)
        public ToolType? Extra;         // второй инструмент (дракон — щит)
        public string[] Steps, Dont;
        public string Threat, Dodge, Window;
        public ItemId Loot;
    }

    public static class Bestiary
    {
        static readonly HashSet<MonsterKind> _seen = new HashSet<MonsterKind>();
        static string C => Tools.CrouchKey;

        public static readonly Dictionary<MonsterKind, MonsterInfo> Info = new Dictionary<MonsterKind, MonsterInfo>
        {
            { MonsterKind.Slime, new MonsterInfo { Name = "Слайм", Floor = "−1", FloorName = DungeonManager.FloorDisplayName(1), Danger = 1, Tool = ToolType.Spatula, Loot = ItemId.SlimeJelly,
                Steps = new[] {
                    "Возьми лопатку и подойди. Слайм сожмётся и покраснеет перед прыжком.",
                    "Ударь лопаткой плашмя сверху{0pc} или шагни вбок, чтобы слайм промахнулся.",
                    "Разрежь оглушённого слайма ребром сверху (на ПК: ПКМ; в шлеме поверни лопатку). Скорость от 1,5 м/с." },
                Dont = new[] {
                    "Сачок, тесак и молоток портят добычу.",
                    "Бить ребром: желе разбрызгается. В прыжке и на лице удар не засчитывается." },
                Threat = "Прыгает на лицо: теряешь 2 здоровья в секунду.",
                Dodge = "Сжался и покраснел? Шагни вбок. Прилип? Схвати метку, оттяни руку и отпусти. На ПК нажми E три раза.",
                Window = "2 с, пока оглушён (после удара лопаткой или промаха)" } },
            { MonsterKind.Mushroom, new MonsterInfo { Name = "Ходячий гриб", Floor = "−1", FloorName = DungeonManager.FloorDisplayName(1), Danger = 1, Tool = ToolType.Net, Loot = ItemId.MushroomLegs,
                Steps = new[] {
                    "Подходи в приседе ({C}): медленное движение гриб замечает с 2 м.",
                    "Подкрадись или гони его в угол: побегав, он устаёт.",
                    "Гриб устал (3 с) или загнан в угол: накрой сачком сверху{7pc}" },
                Dont = new[] {
                    "Лопатка, тесак и молоток портят гриб.",
                    "Не лови бодрый гриб: выскользнет.",
                    "Не стой рядом дольше 3 с: споры вредят." },
                Threat = "Споры: потеря 3 здоровья и жёлтая пелена.",
                Dodge = "Подошёл? Сразу лови или отойди.",
                Window = "3 с усталости после бега или пока загнан в угол" } },
            { MonsterKind.Mandrake, new MonsterInfo { Name = "Мандрагора", Floor = "−2", FloorName = DungeonManager.FloorDisplayName(2), Danger = 2, Tool = ToolType.Cleaver, NeedsHand = true, Loot = ItemId.MandrakeRoot,
                Steps = new[] {
                    "Подходи тихо, присев ({C}): громкие шаги её будят.",
                    "Удерживай листья одной рукой{1pc} и сразу срезай.",
                    "Другой рукой срежь основание листьев тесаком у земли: горизонтально, лезвием{2pc}.",
                    "После среза {mandrakePull}." },
                Dont = new[] {
                    "Без среза листьев корень испортится, а крик отнимет 15 здоровья.",
                    "Не руби корень прямо в земле.",
                    "Лопатка, сачок и молоток портят корень.",
                    "После среза не медли: корень завянет." },
                Threat = "Крик в радиусе 4 м: потеря 8 здоровья, без среза листьев 15.",
                Dodge = "Шевелит листьями? Отойди дальше 4 м и подожди.",
                Window = FormatMandrakeWindow(Mandrake.HoldTime, Mandrake.WiltTime) } },
            { MonsterKind.Basilisk, new MonsterInfo { Name = "Василиск", Floor = "−2", FloorName = DungeonManager.FloorDisplayName(2), Danger = 3, Tool = ToolType.Cleaver, NeedsHand = true, Loot = ItemId.BasiliskMeat,
                Steps = new[] {
                    "Смотри на лапы, не в глаза.",
                    "Подпусти близко: дождись замаха, затем шагни вбок, когда голова пойдёт вниз.",
                    "Клюв застрял на 5 с: дважды руби середину открытой шеи тесаком (от 2 м/с). После первого удара окно остаётся.",
                    "Оглушён на 5 с: схвати голову рукой{3pc}" },
                Dont = new[] {
                    "Взгляд в глаза 2 с: окаменение на 3 с.",
                    "Сзади кусает хвост-змея: потеря 8 здоровья.",
                    "Лопатка, сачок и молоток портят мясо." },
                Threat = "Клевок: 12 урона; хвост: 8. Взгляд окаменяет.",
                Dodge = "Поднял красную голову? Шагни вбок, не назад. Держись спереди-сбоку.",
                Window = "5 с, пока клюв застрял в полу (+ оглушение 5 с на захват)" } },
            { MonsterKind.Armor, new MonsterInfo { Name = "Живые доспехи", Floor = "−3", FloorName = DungeonManager.FloorDisplayName(3), Danger = 2, Tool = ToolType.Hammer, NeedsHand = true, Loot = ItemId.ShellfishMeat,
                Steps = new[] {
                    "Зайди за спину или уклонись от меча.",
                    "Бей молотком трижды по спине или по открытой броне после промаха. Не бей в щит.{4pc}",
                    "Доспех на колене 3 с. Схвати шлем свободной рукой и подними на 20 см.{5pc}" },
                Dont = new[] {
                    "Щит отклоняет удар всегда. Спереди и сбоку бей по броне после промаха меча.",
                    "Лопатка, сачок, тесак ломаются о броню на 10 с.",
                    "Без слизи в щелях шлема доспех пуст. Добычи нет." },
                Threat = "Меч: 12 урона.",
                Dodge = "Меч сверху? Шагни вбок. У бедра? Отступи.",
                Window = FormatArmorWindow(LivingArmor.DefaultOverheadRecovery, LivingArmor.DefaultKneelTime) } },
            { MonsterKind.Mimic, new MonsterInfo { Name = "Мимик", Floor = "−3", FloorName = DungeonManager.FloorDisplayName(3), Danger = 2, Tool = ToolType.Hammer, NeedsHand = true, Loot = ItemId.MimicMeat,
                Steps = new[] {
                    "На сундуке нет пыли и крышка шевелится. Слегка постучи молотком по крышке сверху или спереди.{6pc}",
                    "Бей молотком по крышке СИЛЬНО 3 раза{7pc}",
                    "Панцирь открыт 3 с. Схвати ногу свободной рукой и вытяни.{5pc}" },
                Dont = new[] {
                    "Не открывай подозрительный сундук рукой: 18 урона.",
                    "Тесак разрубит панцирь вместе с мясом.",
                    "Лопатка и сачок отскакивают." },
                Threat = "Засада: 18 урона. Клешни спереди: 15.",
                Dodge = "Стой сбоку от сундука, не прямо перед крышкой.",
                Window = "3 с, пока панцирь треснул" } },
            { MonsterKind.Dragon, new MonsterInfo { Name = "Красный дракон", Floor = "Логово", FloorName = DungeonManager.FloorDisplayName(4), Danger = 3, Tool = ToolType.Cleaver, Extra = ToolType.Shield, Loot = ItemId.DragonMeat,
                Steps = new[] {
                    "Набирает воздух? Подними котёл-щит ({K5}) и лови огонь.",
                    "Поймай щитом не менее 90% огня: голова опустится на 5 с. Уклонись от хвоста: окно 4 с.",
                    "Руби тесаком ({K3}, ЛКМ) обратную чешую на горле." },
                Dont = new[] {
                    "Стоять в огне без щита или колонны.",
                    "Стоять в красных кругах на полу.",
                    $"Стоять в полный рост, когда метёт хвост." },
                Threat = "Лапа и хвост: до 25 урона, круги: 20, огонь без щита: 10 в секунду.",
                Dodge = "Присядь под хвостом ({C}), выйди из кругов, прикройся щитом или колонной.",
                Window = "5 с перегрева / 4 с после удара хвостом" } },
        };

        public static MonsterInfo Get(MonsterKind k)
        {
            var info = Info[k];
            if (k == MonsterKind.Mandrake) info.Window = MandrakeWindow();
            if (k == MonsterKind.Armor)
            {
                var armor = DungeonManager.I?.SavedMonsters?.Get(MonsterKind.Armor) as LivingArmor;
                info.Window = FormatArmorWindow(armor?.OverheadOpeningSeconds ?? LivingArmor.DefaultOverheadRecovery,
                    armor?.HelmetWindowSeconds ?? LivingArmor.DefaultKneelTime);
            }
            return info;
        }

        static string FormatArmorWindow(float overhead, float kneel)
            => $"Сверху мимо: {overhead:0.##} с; боковой промах: {LivingArmor.SweepRecovery:0.##} с; шлем на колене: {kneel:0.##} с.";

        internal static string MandrakeWindow()
        {
            var prefab = DungeonManager.I?.SavedMonsters?.Get(MonsterKind.Mandrake) as Mandrake;
            return FormatMandrakeWindow(prefab?.HoldWindowSeconds ?? Mandrake.HoldTime,
                prefab?.RootWindowSeconds ?? Mandrake.WiltTime);
        }

        static string FormatMandrakeWindow(float hold, float wilt)
            => $"{hold:0.##} с после захвата листьев, {wilt:0.##} с на корень после среза";
        public static MonsterInfo Presentation(MonsterKind kind)
        {
            var info = Get(kind);
            switch (kind)
            {
                case MonsterKind.Slime:
                    info.Dodge = ControlHints.ForMode("Шагни вбок. Прилип? Нажми E три раза.", "Шагни вбок. Прилип? Зажми хват на светлой метке, оттяни руку и отпусти.");
                    break;
            }
            info.Steps = (string[])info.Steps.Clone();
            switch (kind)
            {
                case MonsterKind.Mushroom:
                    info.Steps[2] = "Устал или загнан в угол: накрой гриб обручем сверху.";
                    break;
                case MonsterKind.Dragon:
                    info.Steps[0] = "При дыхании подними щит и держи его перед огнём.";
                    info.Steps[2] = "Руби тесаком обратную чешую только в открытое окно. Падения после 3, 6 и 8 попаданий. Девятый удар двумя руками.";
                    break;
            }
            return info;
        }

        public static string Fill(string s) => s.Replace(" ({C})", ControlHints.ForMode(" (" + C + ")", "")).Replace("{K5}", Tools.DungeonKey(ToolType.Shield)).Replace("{K3}", ControlHints.ForMode(Tools.DungeonKey(ToolType.Cleaver), Tools.VrSlot(ToolType.Cleaver)))
            .Replace("{0pc}", ControlHints.ForMode(" (ЛКМ)", ""))
            .Replace("{1pc}", ControlHints.ForMode(" (E)", " (хват)"))
            .Replace("{2pc}", ControlHints.ForMode(" (ПКМ)", ""))
            .Replace("{3pc}", ControlHints.ForMode(" (E).", " (хват)."))
            .Replace("{mandrakePull}", ControlHints.ForMode("нажми E на корне, затем Q, чтобы вытащить",
                "удерживай хват на корне и подними руку на 18 см"))
            .Replace("{4pc}", ControlHints.ForMode(" ПК: ЛКМ.", ""))
            .Replace("{5pc}", ControlHints.ForMode(" ПК: E.", ""))
            .Replace("{6pc}", ControlHints.ForMode(" ПК: F.", ""))
            .Replace("{7pc}", ControlHints.ForMode(" (ЛКМ).", "."));
        public static bool Seen(MonsterKind k) => _seen.Contains(k);
        public static void MarkSeen(MonsterKind k) => _seen.Add(k);
        public static IEnumerable<MonsterKind> AllSeen => _seen;
        /// <summary>Увиденные монстры по порядку этажей (для листания бестиария).</summary>
        public static List<MonsterKind> SeenOrdered()
        {
            var l = new List<MonsterKind>();
            foreach (MonsterKind k in System.Enum.GetValues(typeof(MonsterKind))) if (_seen.Contains(k)) l.Add(k);
            return l;
        }
        internal static List<MonsterKind> BookOrder() => new List<MonsterKind>(
            (MonsterKind[])System.Enum.GetValues(typeof(MonsterKind)));

        public static void Load(List<string> names)
        {
            _seen.Clear();
            foreach (var n in names) if (System.Enum.TryParse(n, out MonsterKind k)) _seen.Add(k);
        }
        public static List<string> ToList() { var l = new List<string>(); foreach (var k in _seen) l.Add(k.ToString()); return l; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){_seen.Clear();_yArmed=false;}

        /// <summary>Кнопка «Бестиарий»: ПК — B, VR — Y (левый контроллер). Вызывается каждый кадр из Guide.</summary>
        static bool _yArmed;
        public static void PollButton()
        {
            var p=PlayerRig.I;if(p==null)return;
            bool requested;
            if(ControlHints.XR)
            {
                if(!p.Left.CurrentTrackingAvailable){_yArmed=false;return;}
                bool raw=XRIn.Secondary(XRNode.LeftHand);
                if(!raw){_yArmed=true;return;}
                requested=_yArmed;_yArmed=false;
            }else {_yArmed=false;requested=DIn.Down(Key.B);}
            if(requested&&!p.Health.IsDead&&Fader.I?.Busy!=true&&DragonAdventure.I?.DeathOpen!=true&&
                (BestiaryCard.Open||(!HudPanel.ModalOpen&&!DTime.Paused)))ToggleBook();
        }

        /// <summary>Открыть/закрыть бестиарий (карточка ближайшего знакомого монстра или последнего встреченного).</summary>
        public static void ToggleBook()
        {
            if (BestiaryCard.Open) { BestiaryCard.ForceClose(); return; }
            if (DungeonSettings.Open) DungeonSettings.ClosePanel();
            BackpackView.ClosePanel();
            var seen = SeenOrdered();
            var near = Guide.NearestMonster(12f);
            var k = near != null && _seen.Contains(near.Kind) ? near.Kind
                : seen.Count > 0 ? seen[seen.Count - 1] : MonsterKind.Slime;
            BestiaryCard.ShowKind(k, null, true);
        }
    }

    /// <summary>
    /// Карточка монстра. Открывается только вручную (время подземелья стоит).
    /// Открыть снова: B (ПК) / Y (VR). Листать: ← → (ПК) / стик (VR). Закрыть: Enter/Пробел/B, A/X; сама — через 25 с.
    /// </summary>
    public class BestiaryCard : MonoBehaviour
    {
        static BestiaryCard _i;
        Monster _target;
        float _openedAt;
        bool _reopen;
        MonsterKind _kind;
        bool _aArmed,_xArmed; readonly bool[] _pageArmed=new bool[2];

        public static bool Open => _i != null;
        public static int Shown, Reopened;
        public static MonsterKind LastKind;
        public static string LastText = "";
        /// <summary>Текст лицевой страницы (картинки, шаги, светофор) — для автотеста.</summary>
        public static string LastFace = "";
        /// <summary>Сколько раз нажали «Понятно» (Enter/Пробел/A/X).</summary>
        public static int Understood;
        public static bool DetailsOpen => _i != null && _i._details != null && _i._details.activeSelf;
        GameObject _face, _details;
        const float AutoClose = 90f;
        public static bool HidesHud { get; private set; }

        public static void Show(Monster m)
        {
            if (HudPanel.ModalOpen || m == null || PlayerRig.I == null) return;
            ShowKind(m.Kind, m, false);
        }

        public static void ShowKind(MonsterKind kind, Monster m, bool reopen)
        {
            if (PlayerRig.I == null) return;
            var previous = _i;
            if (m != null) Bestiary.MarkSeen(m.Kind);
            var cam = PlayerRig.I.Cam.transform;
            var template = SavedDungeonAssets.Active?.BestiaryCanvas;
            GameObject go = null;
            BestiaryCard card = null;
            string faceText = null;
            string oldText = LastText;
            bool built = false;
            try
            {
                go = template != null ? Instantiate(template) : BuildCanvas();
                var fwd = Prim.PanelForward(cam, PlayerRig.I.transform, .35f);
                go.transform.position = cam.position + fwd * 1.4f + Vector3.up * .05f;
                float scale = Mathf.Max(.22f,Mathf.Min(ControlHints.XR ? .98f : .88f,Mathf.Min((HudPanel.SafeHudHalfW*2-.08f)*1.4f/HudPanel.Z/1.62f,(HudPanel.SafeHudHalfH*2-.08f)*1.4f/HudPanel.Z/1.08f)));
                go.transform.localScale = Vector3.one * scale;
                go.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                card = go.AddComponent<BestiaryCard>();
                card._kind = kind;
                card._reopen = reopen;
                card._openedAt = Time.unscaledTime;
                var face = go.transform.Find("Face");
                var details = go.transform.Find("Details");
                var info0 = Bestiary.Get(kind);
                var dc = info0.Danger >= 3 ? new Color(1f, 0.3f, 0.2f) : info0.Danger == 2 ? new Color(1f, 0.7f, 0.2f) : new Color(0.5f, 0.95f, 0.45f);
                Prim.SetColor(face.Find("Frame").GetComponent<Renderer>(), dc * 0.8f);
                Prim.SetColor(details.Find("Frame").GetComponent<Renderer>(), dc * 0.8f);
                var pages = reopen ? Bestiary.BookOrder() : Bestiary.SeenOrdered();
                faceText = MonsterCard.BuildFace(face, kind, m, reopen, pages.IndexOf(kind) + 1, pages.Count);
                Build(details, kind, reopen);
                Prim.OnTop(go.transform);
                details.gameObject.SetActive(false);
                card._face = face.gameObject;
                card._details = details.gameObject;
                built = true;
            }
            finally
            {
                // An incomplete page must not become the current modal or hide the existing one.
                if (!built)
                {
                    LastText = oldText;
                    if (go != null) { go.SetActive(false); Destroy(go); }
                }
            }
            if (previous != null) previous.CloseQuiet();
            _i = card;
            if (reopen) Reopened++; else Shown++;
            LastKind = kind;
            LastFace = faceText;
            LastText = faceText + "\n" + LastText;
            HidesHud = true;
            DTime.Paused = true;
            if (previous == null) Sfx.Play(SfxId.Card);
            if (m != null && !m.Dead) { card._target = m; m.Highlight(true); }
            GameEvents.MonsterDied += card.OnMonsterDied;
        }

        public static GameObject BuildCanvas()
        {
            var root = SavedUi.CreateRoot("BestiaryCard");
            foreach (string name in new[] { "Face", "Details" })
            {
                var page = new GameObject(name).transform;
                page.SetParent(root.transform, false);
                Prim.Cube("Frame", page, new Vector3(0, 0, 0.03f), new Vector3(1.62f, 1.08f, 0.02f), Color.white, false);
                Prim.Cube("Panel", page, new Vector3(0, 0, 0.018f), new Vector3(1.58f, 1.04f, 0.02f), new Color(0.11f, 0.075f, 0.05f), false);
            }
            return root;
        }

        static TextMesh T(Transform p, float x, float y, string s, float h, Color c, TextAnchor a = TextAnchor.UpperLeft)
        {
            var t = Prim.Text(p, new Vector3(x, y, 0), s, h, c, a);
            t.GetComponent<MeshRenderer>().sortingOrder = 5;
            return t;
        }

        static void Build(Transform root, MonsterKind kind, bool reopen)
        {
            var info = Bestiary.Presentation(kind);
            var dangerCol = info.Danger >= 3 ? new Color(1f, 0.3f, 0.2f) : info.Danger == 2 ? new Color(1f, 0.7f, 0.2f) : new Color(0.5f, 0.95f, 0.45f);
            float L = -0.75f, R = 0.04f;
            var sb = new System.Text.StringBuilder();
            // заголовок
            var list = Bestiary.BookOrder();
            string head = reopen ? $"БЕСТИАРИЙ ({list.IndexOf(kind) + 1}/{list.Count}): {info.Name}" : $"НОВЫЙ МОНСТР: {info.Name}";
            if(kind==MonsterKind.Dragon && GameFlow.I?.Save?.dragonDefeated==true)head+=" (повержен)";
            T(root, 0, 0.5f, head, 0.07f, new Color(1f, 0.82f, 0.35f), TextAnchor.UpperCenter);
            sb.AppendLine(head);
            // этаж и опасность (квадратики вместо звёзд — встроенный шрифт не рисует ★)
            string floor = $"{info.FloorName}. Опасность:";
            Prim.FitWidth(T(root, L, 0.41f, floor, 0.036f, Color.white), 0.76f);
            for (int i = 0; i < 3; i++)
            {
                Swatch(root, new Vector3(0.02f + i * 0.05f, 0.392f, 0), 0.036f, i < info.Danger ? dangerCol : new Color(0.32f, 0.28f, 0.25f));
            }
            string dz = info.Danger >= 3 ? "высокая" : info.Danger == 2 ? "средняя" : "низкая";
            T(root, 0.17f, 0.41f, dz, 0.036f, dangerCol);
            sb.AppendLine(floor + " " + dz);
            // инструмент: цветная плашка + клавиша
            float ty = 0.335f;
            ToolRowMaxRight = -1f;
            // пункт 6: строка «Инструмент…» не наезжает: при двух инструментах каждая в своей половине, длинная уменьшается
            bool two = info.Extra.HasValue;
            ToolRow(root, L, ty, info.Tool, info.NeedsHand, sb, two ? (R + 0.06f) - (L + 0.065f) - 0.03f : 0.75f - (L + 0.065f));
            if (two) ToolRow(root, R + 0.06f, ty, info.Extra.Value, false, sb, 0.75f - (R + 0.06f + 0.065f));
            ToolRowLimit = two ? R + 0.06f : 0.8f;
            // две колонки: КАК МОЖНО / КАК НЕЛЬЗЯ
            float cy = 0.245f;
            T(root, L, cy, "КАК ОХОТИТЬСЯ:", 0.04f, new Color(0.45f, 1f, 0.5f));
            T(root, R, cy, "КАК НЕЛЬЗЯ:", 0.04f, new Color(1f, 0.45f, 0.4f));
            var steps = new System.Text.StringBuilder();
            for (int i = 0; i < info.Steps.Length; i++) steps.Append($"{i + 1}. ").Append(Wrap(Bestiary.Fill(info.Steps[i]), 46, "    ")).Append('\n');
            var dont = new System.Text.StringBuilder();
            foreach (var d in info.Dont) dont.Append("- ").Append(Wrap(Bestiary.Fill(d), 46, "    ")).Append('\n');
            var tSteps = T(root, L, cy - 0.06f, steps.ToString().TrimEnd(), 0.031f, new Color(0.85f, 1f, 0.85f));
            var tDont = T(root, R, cy - 0.06f, dont.ToString().TrimEnd(), 0.031f, new Color(1f, 0.85f, 0.82f));
            tSteps.lineSpacing = 1.05f; tDont.lineSpacing = 1.05f;
            Prim.FitWidth(tSteps, R - L - 0.03f); Prim.FitWidth(tDont, 0.75f - R);
            sb.AppendLine("КАК МОЖНО:\n" + steps).AppendLine("КАК НЕЛЬЗЯ:\n" + dont);
            // опасность и уворот
            float dy = -0.2f;
            Prim.Cube("Sep", root, new Vector3(0, dy + 0.025f, 0.008f), new Vector3(1.5f, 0.004f, 0.01f), new Color(0.5f, 0.4f, 0.3f), false);
            T(root, L, dy, "ЧЕМ ОПАСЕН:", 0.034f, new Color(1f, 0.6f, 0.3f));
            Prim.FitWidth(T(root, L, dy - 0.045f, Wrap(Bestiary.Fill(info.Threat), 48, ""), 0.03f, Color.white), R - L - 0.03f);
            T(root, R, dy, "КАК УВЕРНУТЬСЯ:", 0.034f, new Color(0.5f, 0.85f, 1f));
            Prim.FitWidth(T(root, R, dy - 0.045f, Wrap(Bestiary.Fill(info.Dodge), 48, ""), 0.03f, Color.white), 0.75f - R);
            sb.AppendLine("ЧЕМ ОПАСЕН: " + info.Threat).AppendLine("КАК УВЕРНУТЬСЯ: " + Bestiary.Fill(info.Dodge));
            // окно добычи и ингредиент
            float wy = -0.345f;
            Prim.FitWidth(T(root, L, wy, "ОКНО ДОБЫЧИ: " + info.Window, 0.032f, new Color(1f, 0.85f, 0.3f)), 1.5f);
            var item = Items.Get(info.Loot);
            Swatch(root, new Vector3(L + 0.015f, wy - 0.068f, 0), 0.032f, item.Color);
            string ing = $"Добыча: {item.Name}. Сложи в мешочек, затем в ледник. На кухне: {item.PrepText}";
            Prim.FitWidth(T(root, L + 0.045f, wy - 0.05f, ing, 0.032f, new Color(0.7f, 0.95f, 1f)), 0.75f - (L + 0.045f));
            sb.AppendLine("ОКНО: " + info.Window).AppendLine(ing);
            string foot = ControlHints.ForMode("Стрелки: листать. Tab: детали. Enter: закрыть.", "Любой стик: листать. X: детали. A / Y: закрыть.");
            T(root, 0, -0.47f, foot, 0.028f, new Color(1, 1, 1, 0.65f), TextAnchor.UpperCenter);
            LastText = sb.ToString();
        }

        /// <summary>Автотест: правый край первой строки «Инструмент…» и где начинается вторая колонка.</summary>
        public static float ToolRowMaxRight, ToolRowLimit;
        static void Swatch(Transform root, Vector3 p, float size, Color c)
        {
            var q = Prim.Quad("Swatch", root, p + new Vector3(0, 0, 0.004f), new Vector2(size, size), c);
            q.sortingOrder = 4;
        }

        static void ToolRow(Transform root, float x, float y, ToolType t, bool hand, System.Text.StringBuilder sb, float maxW)
        {
            var col = Tools.ColorOf(t);
            Swatch(root, new Vector3(x + 0.025f, y - 0.022f, 0), 0.055f, col);
            // цифра клавиши на плашке
            var k = T(root, x + 0.025f, y - 0.022f, Tools.DungeonKey(t), 0.04f, Color.black, TextAnchor.MiddleCenter);
            k.transform.localPosition += new Vector3(0, 0, -0.002f);
            k.fontStyle = FontStyle.Bold;
            string s = $"ИНСТРУМЕНТ: {Tools.Name(t)} ({Tools.ColorName(t)}): {ControlHints.ForMode("клавиша " + Tools.DungeonKey(t), Tools.VrSlot(t))}{(hand ? ControlHints.ForMode(" + рука (E)", " + свободная рука") : "")}";
            var main = T(root, x + 0.065f, y, s, 0.034f, col);
            Prim.FitWidth(main, maxW);
            float minSize = 0.034f * 10f / 64f * 0.8f;
            if (main.characterSize < minSize) { main.characterSize = minSize; main.text = Tools.Name(t) + ": " + ControlHints.ForMode(Tools.DungeonKey(t), Tools.VrSlot(t)) + (hand ? ControlHints.ForMode(" + E", " + хват") : ""); Prim.FitWidth(main, maxW); }
            if (ToolRowMaxRight < -0.5f) ToolRowMaxRight = x + 0.065f + HudPanel.TextWidth(main);
            var vr = T(root, x + 0.065f, y - 0.04f, $"В шлеме: {Tools.VrSlot(t)}", 0.026f, new Color(1, 1, 1, 0.6f));
            Prim.FitWidth(vr, maxW);
            sb.AppendLine(s + $". В шлеме: {Tools.VrSlot(t)}");
        }

        static string Wrap(string s, int width, string indent)
        {
            var words = s.Split(' ');
            var sb = new System.Text.StringBuilder();
            int line = 0;
            foreach (var w in words)
            {
                if (line > 0 && line + w.Length > width) { sb.Append('\n').Append(indent); line = indent.Length; }
                sb.Append(w).Append(' ');
                line += w.Length + 1;
            }
            return sb.ToString().TrimEnd();
        }

        void OnMonsterDied(Monster m, DeathReason r) { if (m == _target) _target = null; } // не держим ссылку на удалённого

        static bool Press(bool tracked,bool raw,ref bool armed)
        {if(!tracked){armed=false;return false;}if(!raw){armed=true;return false;}if(!armed)return false;armed=false;return true;}
        void Update()
        {
            if(_i!=this)return;
            var p=PlayerRig.I;if(p==null||p.Health.IsDead){Close();return;}
            bool a=ControlHints.XR&&Press(p.Right.CurrentTrackingAvailable,XRIn.Primary(XRNode.RightHand),ref _aArmed);
            bool x=ControlHints.XR&&Press(p.Left.CurrentTrackingAvailable,XRIn.Primary(XRNode.LeftHand),ref _xArmed);
            int direction=0;
            if(ControlHints.XR)for(int side=0;side<2;side++)
            {
                var h=side==0?p.Left:p.Right;
                if(!h.CurrentTrackingAvailable){_pageArmed[side]=false;continue;}
                float v=XRIn.Stick(h.Node).x;
                if(Mathf.Abs(v)<.30f)_pageArmed[side]=true;
                else if(Mathf.Abs(v)>.70f&&_pageArmed[side]){_pageArmed[side]=false;if(direction==0)direction=v<0?-1:1;}
            }
            else if(DIn.Down(Key.LeftArrow))direction=-1;else if(DIn.Down(Key.RightArrow))direction=1;
            if(Time.unscaledTime-_openedAt<.3f)return;
            if(direction!=0)
            {
                var list=Bestiary.BookOrder();
                ShowKind(list[(list.IndexOf(_kind)+direction+list.Count)%list.Count],null,true);return;
            }
            if((x||!ControlHints.XR&&DIn.Down(Key.Tab))&&_face!=null&&_details!=null)
            {bool det=!_details.activeSelf;_details.SetActive(det);_face.SetActive(!det);return;}
            bool ok=ControlHints.XR?a:DIn.Down(Key.Enter)||DIn.Down(Key.NumpadEnter)||DIn.Down(Key.Space);
            if(ok)Understood++;
            if(ok||Time.unscaledTime-_openedAt>AutoClose)Close();
        }

        public static void ForceClose() { if (_i != null) _i.Close(); }

        /// <summary>Тихо закрыть перед открытием другой карточки (пауза не снимается).</summary>
        void CloseQuiet()
        {
            GameEvents.MonsterDied -= OnMonsterDied;
            if (_target != null) _target.Highlight(false);
            _target = null;
            if (_i == this) _i = null;
            gameObject.SetActive(false);Destroy(gameObject);
        }

        void Close()
        {
            CloseQuiet();
            HidesHud = false;
            DTime.Paused = false;
        }

        void OnDestroy()
        {
            GameEvents.MonsterDied -= OnMonsterDied;
            if (_i == this) { _i = null; HidesHud = false; DTime.Paused = false; }
        }
    }

    /// <summary>Короткоживущие эффекты: сами уничтожаются (Destroy с таймером), ничего не копится.</summary>
    public sealed class VanishEvidence { public int RenderersCreated; public bool RenderedByPlayerCamera; }
    public sealed class VanishRenderProbe : MonoBehaviour {
        [System.NonSerialized] public VanishEvidence Evidence;
        void OnWillRenderObject() {
            if(Evidence!=null && PlayerRig.I!=null && Camera.current==PlayerRig.I.Cam)Evidence.RenderedByPlayerCamera=true;
        }
    }
    public static class FX
    {
        /// <summary>Монстр исчезает: облачко из сфер разлетается и тает (объекты самоуничтожаются).</summary>
        public static VanishEvidence Vanish(Vector3 pos, float size, Color c)
        {
            var evidence = new VanishEvidence();
            var root = new GameObject("VanishFx");
            root.transform.position = pos;
            for (int i = 0; i < 10; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.2f;
                var s = Prim.Shape(PrimitiveType.Sphere, "Puff", root.transform, d * size * 0.15f, Vector3.one * size * Random.Range(0.25f, 0.45f), Color.Lerp(c, Color.white, 0.6f), false);
                Prim.SetEmission(s.GetComponent<Renderer>(), Color.white * 0.4f);
                s.AddComponent<PuffFx>().Dir = d * Random.Range(0.8f, 1.6f);
                s.AddComponent<VanishRenderProbe>().Evidence = evidence;
                if(s.GetComponent<Renderer>().enabled) evidence.RenderersCreated++;
            }
            Object.Destroy(root, 1.3f);
            return evidence;
        }

        /// <summary>Зелёные искры вверх при удачной добыче (сами исчезают).</summary>
        public static void Sparkle(Vector3 pos, Color c)
        {
            var root = new GameObject("SparkleFx");
            root.transform.position = pos;
            for (int i = 0; i < 14; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + 0.6f;
                var s = Prim.Shape(PrimitiveType.Cube, "Spark", root.transform, Vector3.zero, Vector3.one * Random.Range(0.04f, 0.07f), c, false);
                Prim.SetEmission(s.GetComponent<Renderer>(), c * 2f);
                s.AddComponent<PuffFx>().Dir = d.normalized * Random.Range(1.2f, 2.2f);
            }
            Object.Destroy(root, 1.0f);
        }

        public static void Splat(Vector3 pos, Color c)
        {
            var go = Prim.Cube("Splat", null, pos + Vector3.up * 0.01f, new Vector3(0.6f, 0.02f, 0.6f), c * 0.7f, false);
            Object.Destroy(go, 1.5f);
        }

        public static void LootFly(Vector3 pos, Color c)
        {
            var go = Prim.Cube("Loot", null, pos, Vector3.one * 0.12f, c, false);
            go.AddComponent<LootFly>();
            Object.Destroy(go, 1.2f);
        }

        public static GameObject Disc(Transform parent, Vector3 pos, float radius, Color c)
        {
            var go = Prim.Shape(PrimitiveType.Cylinder, "Disc", parent, pos, new Vector3(radius * 2, 0.01f, radius * 2), c, false);
            return go;
        }
    }

    public class PuffFx : MonoBehaviour
    {
        public Vector3 Dir;
        void Update()
        {
            transform.position += Dir * Time.deltaTime;
            transform.localScale *= 1f - Mathf.Clamp01(Time.deltaTime * 1.6f);
        }
    }

    public class LootFly : MonoBehaviour
    {
        void Update()
        {
            if (PlayerRig.I == null) return;
            var target = PlayerRig.I.Body.position + Vector3.up * 1.1f - PlayerRig.I.Body.forward * 0.2f;
            transform.position = Vector3.MoveTowards(transform.position, target, 6f * Time.deltaTime);
            transform.localScale *= 0.985f;
        }
    }

    public static class Inventory
    {
        public static readonly ItemStore Backpack = new ItemStore(100, 100);
        public static readonly ItemStore Fridge = new ItemStore(int.MaxValue, int.MaxValue);

        public static List<ItemCount> TransferToFridge()
        {
            var moved = new List<ItemCount>();
            foreach(var kv in new List<KeyValuePair<ItemId,int>>(Backpack.All))
            {
                int accepted=Fridge.Add(kv.Key,kv.Value);
                if(accepted>0) { Backpack.Take(kv.Key,accepted);moved.Add(new ItemCount {id=kv.Key,n=accepted}); }
            }
            return moved;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Backpack.Clear(); Fridge.Clear(); }
    }
}
