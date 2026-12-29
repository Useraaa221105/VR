using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace Podz
{
    /// <summary>Единая маршрутизация меню, профиля и назначенных кнопок. Не создаёт копии инструментов.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameMenu : MonoBehaviour
    {
        enum View { None, Main, Pause, Gear, Settings, Controls, ConfirmNew, ConfirmHome, ConfirmExit }
        enum Destination { None, Home, Normal, NewNormal, AllTools, Training }
        static Destination pending;
        static bool initialized, allTools, menuOnly, fresh, boolSaveFresh, training;
        static bool immortalityRequested;
        static bool? menuHints;
        static int blockFrame = -1, activatedFrame = -1;
        static bool awaitingNeutral;
        static float releaseAt;
        public static GameMenu I { get; private set; }
        public static bool AllTools => allTools;
        // Session-only: never stored in profile or PlayerPrefs. Main-menu selection applies only to AllTools.
        public static bool AllToolsImmortality => allTools && !menuOnly && !training && immortalityRequested;
        public static bool TrainingMode => training;
        public static bool MenuOnly => menuOnly;
        public static bool Fresh => fresh;
        public static bool Open => I != null && I.view != View.None;
        public static bool InputTransition => awaitingNeutral&&PollInputTransition(PlayerRig.I);
        public static bool Blocking => Open || InputTransition || blockFrame == Time.frameCount;
        public static bool GearOpen => I != null && I.view == View.Gear;
        public static bool PauseOpen => Open && !menuOnly && !GearOpen;
        public static string CurrentView => I == null ? "None" : I.view.ToString();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            I=null; pending=Destination.None; initialized=allTools=menuOnly=fresh=boolSaveFresh=training=false;
            immortalityRequested=false; menuHints=null; blockFrame=activatedFrame=-1; awaitingNeutral=false;releaseAt=0;
        }

        public static void BeginScene()
        {
            fresh=false; boolSaveFresh=false;
            if (pending != Destination.None)
            {
                releaseAt=Time.unscaledTime+.28f;
                if(pending!=Destination.AllTools) immortalityRequested=false;
                menuOnly=pending==Destination.Home;
                training=pending==Destination.Training;
                if (!menuOnly)
                {
                    allTools=pending==Destination.AllTools;
                    fresh=pending==Destination.NewNormal;
                    boolSaveFresh=fresh;
                }
                else allTools=false;
                pending=Destination.None;
            }
            else if (!initialized)
            {
                bool qa=DebugOverlay.TestMode;
#if UNITY_EDITOR
                qa |= SaveSystem.VrLabProfileExpected && !UnityEditor.SessionState.GetBool("Podz.MenuQa",false);
#endif
                menuOnly=!qa;
            }
            initialized=true;
            ToolRules.LoadBelt();
            if(fresh) PlayerPrefs.DeleteKey(SaveSystem.ProfilePreference("podz_tutorial_done"));
            HintsToggle.Reload();
            if (!menuOnly && menuHints.HasValue) { HintsToggle.On=menuHints.Value; menuHints=null; }
        }

        public void AfterBootstrap()
        {
            I=this;
            if (boolSaveFresh) { fresh=false; boolSaveFresh=false; GameFlow.I.SaveNow(); }
            if (menuOnly) Show(View.Main);
            else if(training)gameObject.AddComponent<TrainingLesson>();
        }

        class Entry
        {
            public Rect Area; public Vector2? NavCenter;
            public Action<HandController> Action;
            public Renderer Surface;
            public Color Base, Highlight;
            public TextMesh Label;
            public ToolType? Tool;
            public bool Enabled=true; public bool Stow;
            public TextMesh Availability;
            public Renderer Icon, Glow;
            public GameObject Lock;
            public bool Available;
            public string Note;
        }
        readonly List<Entry> entries=new List<Entry>();
        Transform panel, pointer, wristGuide, focusCursor;
        TextMesh wristText;
        ToolType? shownWristTool;
        int shownWristElixirs=-1;
        float wristIntentAt=-1;
        TextMesh status;
        View view, parentView;
        bool aPrevious, xPrevious, modeWasXR, inputSynced, aAccepted, aLong;
        float aStarted;
        int hover=-1;
        readonly bool[] gripArmed=new bool[2], triggerArmed=new bool[2];
        bool mouseArmed;
        bool gearAll;
        float gearRefreshAt;
        readonly MenuStickNavigation navigation=new();
        readonly bool[] stickClickArmed=new bool[2];
        public static int StickFocus => I==null?-1:I.navigation.Focus;
        public static bool StickNavigationActive => Open && I.navigation.UsingStick;
        float inputReadyAt;
        const float W=1.30f,H=1.03f;
        static readonly Color Gold=new Color(.91f,.72f,.33f);
        static readonly Color Brown=new Color(.26f,.16f,.085f);
        static readonly Color Dark=new Color(.065f,.045f,.031f,.98f);

        void Awake() { I=this; }
        void OnDestroy() { if(panel!=null)Destroy(panel.gameObject); if (I==this) I=null; }
        static bool CanOpen => PlayerRig.I != null && !PlayerRig.I.Health.IsDead && DragonAdventure.I?.DeathOpen != true && Fader.I?.Busy != true;
        public static void TogglePause()
        {
            if (I==null || !CanOpen || menuOnly) return;
            if (PauseOpen) { I.Close(); return; }
            if (GearOpen) I.Close(false);
            if (BackpackView.Open) BackpackView.ClosePanel();
            if (HudPanel.ModalOpen && !Blocking) return;
            if (!DTime.Paused) I.Show(View.Pause);
        }
        public static void CloseGameplayPanel()
        {
            if (I!=null && !menuOnly && Open) I.Close();
        }
        public static void ToggleGear()
        {
            if (I==null || !CanOpen || menuOnly || !Tools.InDungeon) return;
            if (GearOpen) { I.Close(); return; }
            if (HudPanel.ModalOpen || DTime.Paused) return;
            I.gearAll=!PlayerRig.I.IsXR; I.Show(View.Gear);
        }

        internal static bool PollInputTransition(PlayerRig p)
        {
            if(!awaitingNeutral)return false;
            if(p==null||Time.unscaledTime<releaseAt)return true;
            bool neutral;
            if(p.IsXR)
                neutral=XRIn.Grip(XRNode.LeftHand)<.6f&&XRIn.Grip(XRNode.RightHand)<.6f&&
                    XRIn.Trigger(XRNode.LeftHand)<.6f&&XRIn.Trigger(XRNode.RightHand)<.6f&&
                    !XRIn.Primary(XRNode.LeftHand)&&!XRIn.Primary(XRNode.RightHand)&&
                    XRIn.Stick(XRNode.LeftHand).magnitude<.30f&&XRIn.Stick(XRNode.RightHand).magnitude<.30f&&
                    !XRIn.StickClick(XRNode.LeftHand)&&!XRIn.StickClick(XRNode.RightHand);
            else neutral=Mouse.current==null||!Mouse.current.leftButton.isPressed;
            if(!neutral)return true;
            awaitingNeutral=false;blockFrame=Time.frameCount;
            if(I!=null)I.inputSynced=false;
            return false;
        }

        void Update()
        {
            var p=PlayerRig.I;
            if (p==null) return;
            UpdateWristGuide(p);
            if(PollInputTransition(p))return;
            if (Open && !menuOnly && (!CanOpen || (GearOpen && !Tools.InDungeon))) Close();
            if (!inputSynced || modeWasXR != p.IsXR)
            {
                inputSynced=true; modeWasXR=p.IsXR;
                aPrevious=p.IsXR && XRIn.Primary(XRNode.RightHand);
                xPrevious=p.IsXR && XRIn.Primary(XRNode.LeftHand);
                aAccepted=aLong=false;
                if (Open && !p.IsXR) p.Capture(false);
                if (Open) Show(view);
                return;
            }
            if (p.IsXR)
            {
                bool a=XRIn.Primary(XRNode.RightHand), x=XRIn.Primary(XRNode.LeftHand);
                bool right=p.Right.CurrentTrackingAvailable, left=p.Left.CurrentTrackingAvailable;
                if (!right) { aAccepted=false; aLong=false; }
                if (right && a && !aPrevious)
                {
                    // A that dismissed another modal must not open the bag on release.
                    if(menuOnly){Recenter();}
                    aAccepted=CanOpen && !menuOnly &&
                        (GearOpen || PauseOpen || BackpackView.Open || (!HudPanel.ModalOpen && !DTime.Paused));
                    aStarted=Time.unscaledTime; aLong=false;
                }
                if (right && a && aAccepted && !aLong && Time.unscaledTime-aStarted>=.7f)
                { aLong=true; TogglePause(); }
                if (right && !a && aPrevious)
                {
                    if (aAccepted && !aLong && PauseOpen) Recenter();
                    else if (aAccepted && !aLong && !Open && CanOpen) BackpackView.TogglePanel();
                    aAccepted=aLong=false;
                }
                if (left && x && !xPrevious && CanOpen && !menuOnly) ToggleGear();
                aPrevious=a; xPrevious=x;
                if(Open && Time.unscaledTime>=inputReadyAt)
                {
                    Vector2 leftAxis=left?XRIn.Stick(XRNode.LeftHand):Vector2.zero;
                    Vector2 rightAxis=right?XRIn.Stick(XRNode.RightHand):Vector2.zero;
                    navigation.TickPair(leftAxis,left&&!GearOpen,rightAxis,right,entries.Count,i=>entries[i].Enabled,i=>entries[i].NavCenter??entries[i].Area.center);
                    if(!GearOpen)
                    {
                        HandleStickClick(0,p.Left,left);
                        HandleStickClick(1,p.Right,right);
                    }
                }
            }
            else
            {
                if (DIn.Down(Key.X) && CanOpen) ToggleGear();
                if (DIn.Down(Key.F2) && !menuOnly) TogglePause();
                if (Open && !menuOnly && DIn.Down(Key.Escape)) Close();
                if(Open && Time.unscaledTime>=inputReadyAt && Mouse.current!=null && !Mouse.current.leftButton.isPressed) mouseArmed=true;
                if (Open && mouseArmed && DIn.LMB && Mouse.current!=null && Time.unscaledTime>=inputReadyAt)
                {
                    var ray=p.Cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                    mouseArmed=false; Activate(Hit(ray), null);
                }
                if (GearOpen && activatedFrame!=Time.frameCount && Time.unscaledTime>=inputReadyAt)
                    for (int n=0;n<5;n++) if(DIn.Down(Key.Digit1+n)) { activatedFrame=Time.frameCount; ChooseGear(Hotbar.DungeonSet[n],null); break; }
            }
            if(GearOpen && Time.unscaledTime>=gearRefreshAt)
            {
                gearRefreshAt=Time.unscaledTime+.15f;
                RefreshGearCards();
            }
            if (!Open || panel==null) return;
            if (!p.IsXR && p.MouseCaptured) p.Capture(false);
            Layout();
            int h=-1;
            if(p.IsXR)
            {
                Ray ray=default; bool valid=false;
                if(p.Right.CurrentTrackingAvailable) {ray=new Ray(p.Right.transform.position,p.Right.transform.forward);h=Hit(ray);valid=true;}
                if(h<0 && p.Left.CurrentTrackingAvailable){ ray=new Ray(p.Left.transform.position,p.Left.transform.forward);h=Hit(ray);valid=true; }
                Vector3 point=default; bool show=valid && Project(ray,out point) && Mathf.Abs(point.x)<W*.5f && Mathf.Abs(point.y)<H*.5f;
                if(pointer!=null){pointer.gameObject.SetActive(show);if(show)pointer.localPosition=new Vector3(point.x,point.y,-.033f);}
                if(h<0&&navigation.UsingStick)h=navigation.Focus;
            }
            else if(Mouse.current!=null) {h=Hit(p.Cam.ScreenPointToRay(Mouse.current.position.ReadValue()));if(pointer!=null)pointer.gameObject.SetActive(false);}
            if(focusCursor!=null)
            {
                bool active=p.IsXR&&navigation.UsingStick&&navigation.Focus>=0&&navigation.Focus<entries.Count;
                focusCursor.gameObject.SetActive(active);
                if(active){var cell=entries[navigation.Focus].Area;focusCursor.localPosition=new Vector3(cell.xMin-.014f,cell.center.y,-.034f);}
            }
            if(h!=hover)
            {
                if(hover>=0 && hover<entries.Count) Prim.SetOverlayColor(entries[hover].Surface,entries[hover].Base);
                if(h>=0&&entries[h].Enabled) Prim.SetOverlayColor(entries[h].Surface,entries[h].Highlight);
                hover=h;
            }
        }

        // Called before the ordinary hand-grab/trigger code. The same tracked hand selects
        // and receives a tool; the other hand and its item are not touched.
        public static void HandleHand(HandController hand, bool gripDown, bool triggerDown)
        {
            if (!Open || awaitingNeutral || I==null || hand==null || !hand.CurrentTrackingAvailable || Time.unscaledTime<I.inputReadyAt) return;
            int side=hand.IsLeft?0:1;
            if(XRIn.Grip(hand.Node)<.6f)I.gripArmed[side]=true;
            if(XRIn.Trigger(hand.Node)<.6f)I.triggerArmed[side]=true;
            int hit=I.Hit(new Ray(hand.transform.position,hand.transform.forward));
            int target=hit>=0?hit:I.navigation.UsingStick?I.navigation.Focus:-1;
            if(target<0||target>=I.entries.Count)return;
            bool stow=GearOpen&&I.entries[target].Stow;
            if(GearOpen&&!stow)
            {
                if(!gripDown||!I.gripArmed[side])return;
                I.gripArmed[side]=false;
            }
            else
            {
                if(!triggerDown||!I.triggerArmed[side])return;
                I.triggerArmed[side]=false;
            }
            I.Activate(target,hand);
        }
        void HandleStickClick(int side,HandController hand,bool tracked)
        {
            if(!tracked){stickClickArmed[side]=false;return;}
            if(!XRIn.StickClick(hand.Node)){stickClickArmed[side]=true;return;}
            if(!stickClickArmed[side]||!Open||GearOpen)return;
            stickClickArmed[side]=false;navigation.Use();Activate(navigation.Focus,hand);
        }

        bool Project(Ray ray,out Vector3 hit)
        {
            hit=Vector3.zero;if(panel==null)return false;
            var o=panel.InverseTransformPoint(ray.origin);
            var d=panel.InverseTransformVector(ray.direction);
            if(Mathf.Abs(d.z)<.00001f)return false;
            float t=-o.z/d.z;if(t<0 || t>4f)return false;
            hit=o+d*t;return true;
        }
        int Hit(Ray ray)
        {
            if(!Project(ray,out var hit))return -1;
            for(int i=0;i<entries.Count;i++) if(entries[i].Area.Contains(new Vector2(hit.x,hit.y))) return i;
            return -1;
        }
        void Activate(int index,HandController hand)
        {
            if(index<0 || index>=entries.Count || !entries[index].Enabled || !Open || activatedFrame==Time.frameCount) return;
            activatedFrame=Time.frameCount;
            var action=entries[index].Action;
            Sfx.Play(SfxId.Click, panel.position,.5f);
            if(hand!=null) InteractionFeedback.Emit(hand.transform.position,hand,true);
            action?.Invoke(hand);
        }

        void Show(View next)
        {
            if(panel!=null){ panel.gameObject.SetActive(false); Destroy(panel.gameObject); }
            entries.Clear(); hover=-1; status=null;
            Array.Clear(gripArmed,0,gripArmed.Length);Array.Clear(triggerArmed,0,triggerArmed.Length);
            mouseArmed=false;inputReadyAt=Time.unscaledTime+.12f;
            Array.Clear(stickClickArmed,0,stickClickArmed.Length);
            view=next;
            var p=PlayerRig.I;
            if(p==null){view=View.None;return;}
            if(next!=View.Gear) DTime.Paused=true;
            if(!p.IsXR) p.Capture(false);
            panel=new GameObject("GameMenu_"+next).transform;
            if(next==View.Gear || !p.IsXR)
            {panel.SetParent(p.Cam.transform,false);panel.localPosition=new Vector3(0,0,HudPanel.Z);panel.localRotation=Quaternion.identity;}
            else Recenter();
            MenuStyle.Frame(panel,W,H,.04f);
            switch(next)
            {
                case View.Main:
                    Title("ПОДЗЕМЕЛЬЕ ВКУСНОСТЕЙ");
                    Line("Выбери режим игры",.35f,.036f,new Color(.9f,.83f,.7f));
                    var resume=Row(SaveSystem.HasNormalSave()?"Продолжить игру":"Продолжить (нет сохранения)",.25f,()=>{if(SaveSystem.HasNormalSave())Switch(Destination.Normal);});
                    if(!SaveSystem.HasNormalSave()){resume.Enabled=false;resume.Base=new Color(.13f,.12f,.10f);Prim.SetOverlayColor(resume.Surface,resume.Base);resume.Label.color=new Color(.55f,.52f,.47f);}
                    Row("Новая игра",.15f,()=>Show(View.ConfirmNew));
                    Button("Игра со всеми инструментами",-.165f,.05f,.77f,.095f,_=>Switch(Destination.AllTools),Brown,.050f).NavCenter=new Vector2(0,.05f);
                    ImmortalityButton(.395f,.05f,.31f,true);
                    Row("Тренировка (без сохранения)",-.05f,()=>Switch(Destination.Training));
                    Row("Настройки",-.15f,()=>Sub(View.Settings));
                    Row("Управление",-.25f,()=>Sub(View.Controls));
                    Row("Выход",-.35f,()=>Show(View.ConfirmExit));
                    break;
                case View.Pause:
                    Title("ПАУЗА");
                    Line(training?(TrainingLesson.I?.Step>=6?"Тренировка завершена. Прогресс не сохранён":"Тренировка: прогресс не сохраняется"):AllTools?"Режим со всеми инструментами":"Обычная игра",.35f,.033f,Gold);
                    if(AllTools && !training)
                    {
                        Row("Продолжить игру",.25f,()=>Close());
                        ImmortalityButton(0,.15f,1.10f,false);
                        Row("Настройки",.05f,()=>Sub(View.Settings));
                        Row("Управление",-.05f,()=>Sub(View.Controls));
                        Row("Бестиарий",-.15f,()=>{Close(false);Bestiary.ToggleBook();blockFrame=Time.frameCount;});
                        Row("Как охотиться",-.25f,()=>{Close(false);HuntIntro.ShowNow();blockFrame=Time.frameCount;});
                        Row("В главное меню",-.35f,()=>Show(View.ConfirmHome));
                    }
                    else
                    {
                        Row("Продолжить игру",.24f,()=>Close());
                        Row("Настройки",.12f,()=>Sub(View.Settings));
                        Row("Управление",0f,()=>Sub(View.Controls));
                        Row("Бестиарий",-.12f,()=>{Close(false);Bestiary.ToggleBook();blockFrame=Time.frameCount;});
                        Row("Как охотиться",-.24f,()=>{Close(false);HuntIntro.ShowNow();blockFrame=Time.frameCount;});
                        Row("В главное меню",-.36f,()=>Show(View.ConfirmHome));
                    }
                    break;
                case View.Gear:
                    Title("СНАРЯЖЕНИЕ");
                    Line(p.IsXR?"Правый стик или наведение. Grip: взять.":"1–5 или щелчок мыши",.35f,.035f,Gold);
                    var shown=new List<ToolType>();
                    foreach(var toolType in Hotbar.DungeonSet)
                        if(gearAll || ToolRules.Recommended(toolType))shown.Add(toolType);
                    for(int i=0;i<shown.Count;i++)
                    {
                        var type=shown[i]; int original=Array.IndexOf(Hotbar.DungeonSet,type);
                        float x=shown.Count<=2?(i-(shown.Count-1)*.5f)*.45f:(i%3-1)*.39f;
                        float y=shown.Count<=2?.14f:i<3?.12f:-.15f;
                        GearEntry(type,original,x,y);
                    }
                    if(gearAll)
                        Button("Убрать (курок)",.39f,-.15f,.34f,.23f,h=>StowGear(h),Brown,.043f).Stow=true;
                    else
                    {
                        Button("Все инструменты",-.30f,-.18f,.54f,.115f,_=>{gearAll=true;Show(View.Gear);},Brown,.043f);
                        Button("Убрать (курок)",.30f,-.18f,.54f,.115f,h=>StowGear(h),Brown,.043f).Stow=true;
                    }
                    status=Line(p.IsXR?"X: закрыть. Grip: взять; курок: убрать.":"X: закрыть",-.405f,.032f,Gold);
                    if(p.IsXR && p.Left.Held!=null && p.Right.Held!=null)Say("Убери инструмент или освободи одну руку");
                    break;
                case View.Settings:
                    Title("НАСТРОЙКИ");
                    Line("Пояс и подсказки. Графика не изменяется.",.34f,.032f,Gold);
                    Row("Ширина пояса: "+Mathf.RoundToInt(ToolRules.BeltWidth*100)+" см",.25f,()=>{ToolRules.CycleWidth();Show(View.Settings);});
                    Row("Высота: "+Mathf.RoundToInt(ToolRules.BeltHeight*100)+" см",.15f,()=>{ToolRules.CycleHeight();Show(View.Settings);});
                    Row("Вперёд: "+Mathf.RoundToInt(ToolRules.BeltForward*100)+" см",.05f,()=>{ToolRules.CycleForward();Show(View.Settings);});
                    Row("Ведущая рука: "+(ToolRules.BeltMirrored?"левая":"правая"),-.05f,()=>{ToolRules.ToggleMirror();Show(View.Settings);});
                    Row("Поза охотника: "+(ToolRules.BeltSeated?"сидя":"стоя"),-.15f,()=>{ToolRules.ToggleSeated();Show(View.Settings);});
                    Row("Помощь: "+(HintsToggle.On?"ВКЛ":"ВЫКЛ"),-.25f,()=>{HintsToggle.Toggle();if(menuOnly)menuHints=HintsToggle.On;Show(View.Settings);});
                    Row("Назад",-.35f,()=>Show(parentView));
                    break;
                case View.Controls:
                    Title("УПРАВЛЕНИЕ");
                    Line(p.IsXR?"Левый стик: движение. Правый: поворот.": "WASD: ходьба  ·  Мышь: обзор",.34f,.038f,Color.white);
                    Line(p.IsXR?"Grip: взять / держать; у пояса отпустить.":"1–5 / X: инструменты  ·  I: мешочек",.24f,.038f,Color.white);
                    Line(p.IsXR?"X: снаряжение  ·  A: мешочек  ·  Grip: выбрать":"E: взять/действие  ·  Q: отпустить",.14f,.036f,Color.white);
                    Line(p.IsXR?"B: зелье  ·  Y: бестиарий":"6: зелье  ·  B: бестиарий",.04f,.038f,Color.white);
                    Line(p.IsXR?"Удержание A (0,7 с): пауза":"F2: пауза  ·  C: присесть",-.06f,.038f,Color.white);
                    Line(p.IsXR?"Добычу подноси к мешочку на поясе":"ЛКМ/ПКМ: взмах  ·  F: тычок",-.16f,.034f,Gold);
                    Row("Назад",-.36f,()=>Show(parentView));
                    break;
                case View.ConfirmNew:
                    Title("НОВАЯ ИГРА");
                    Line("Обычный прогресс будет заменён.",.20f,.044f,Gold);
                    Line("Режим со всеми инструментами не изменится.",.10f,.034f,Color.white);
                    Row("Начать новую игру",-.10f,()=>Switch(Destination.NewNormal));
                    Row("Отмена",-.28f,()=>Show(View.Main));
                    break;
                case View.ConfirmHome:
                    Title("В ГЛАВНОЕ МЕНЮ?");
                    Line("Вернёшься к последнему сохранению.",.16f,.042f,Gold);
                    Line(training?"Тренировка не изменит обычный прогресс.":"Незавершённая вылазка не сохраняется.",.06f,.038f,Color.white);
                    Row("В главное меню",-.13f,()=>Switch(Destination.Home));
                    Row("Отмена",-.30f,()=>Show(View.Pause));
                    break;
                case View.ConfirmExit:
                    Title("ВЫХОД ИЗ ИГРЫ?");
                    Row("Выйти",.05f,QuitGame);
                    Row("Отмена",-.13f,()=>Show(View.Main));
                    break;
            }
            navigation.Reset(next is View.ConfirmNew or View.ConfirmHome or View.ConfirmExit ? entries.Count-1 : 0); navigation.Ensure(entries.Count,i=>entries[i].Enabled);
            if(next!=View.Gear) Line(p.IsXR?"Курок: луч  ·  Клик: золотая метка  ·  A: центр":"Щёлкни по кнопке",-.438f,.030f,new Color(.85f,.78f,.62f));
            var dot=Quad("Указатель",0,0,.025f,.025f,Gold,-.033f);
            pointer=dot.transform;pointer.localRotation=Quaternion.Euler(0,0,45);
            focusCursor=Quad("Фокус стика",0,0,.027f,.027f,new Color(1f,.88f,.40f),-.034f).transform;
            focusCursor.localRotation=Quaternion.Euler(0,0,45);
            Prim.OnTop(panel);pointer.gameObject.SetActive(false);focusCursor.gameObject.SetActive(false);
            Layout();
        }

        void UpdateWristGuide(PlayerRig p)
        {
            var h=p.Left;
            bool show=p.IsXR&&Tools.InDungeon&&!HudPanel.ModalOpen&&h.CurrentTrackingAvailable&&!p.Health.IsDead;
            if(show)
            {
                var delta=p.HeadPos-h.transform.position;float distance=delta.magnitude;
                show=distance>.20f&&distance<.70f&&Vector3.Dot(h.transform.up,delta.normalized)>.82f&&Vector3.Dot(p.HeadForward,-delta.normalized)>.35f&&h.Velocity.magnitude<.8f;
            }
            if(!show){wristIntentAt=-1;if(wristGuide!=null)wristGuide.gameObject.SetActive(false);return;}
            if(wristIntentAt<0)wristIntentAt=Time.unscaledTime;
            if(Time.unscaledTime-wristIntentAt<.15f)return;
            if(wristGuide==null)
            {
                wristGuide=new GameObject("Карманный справочник").transform;wristGuide.SetParent(h.transform,false);
                MenuStyle.Frame(wristGuide,.22f,.13f,.008f);
                wristText=Prim.Text(wristGuide,Vector3.zero,"",.019f,Gold);Prim.OnTop(wristGuide);
                shownWristElixirs=-1;
            }
            wristGuide.gameObject.SetActive(true);
            wristGuide.position=h.transform.position+Vector3.up*.16f;
            Vector3 viewport=p.Cam.WorldToViewportPoint(wristGuide.position);
            if(viewport.z>0f)
            {
                viewport.x=Mathf.Clamp(viewport.x,.14f,.79f);viewport.y=Mathf.Clamp(viewport.y,.29f,.80f);
                wristGuide.position=p.Cam.ViewportToWorldPoint(viewport);
            }
            Prim.FaceTo(wristGuide,p.HeadPos);
            var held=p.Right.HeldTool??p.Left.HeldTool;
            ToolType? kind = held == null ? (ToolType?)null : held.Type;
            int elixirs=Elixirs.Count;
            if(shownWristTool!=kind||shownWristElixirs!=elixirs){
                shownWristTool=kind;shownWristElixirs=elixirs;
                wristText.text=(kind.HasValue?Tools.Name(kind.Value):"Руки свободны")+"\nЗелья: "+elixirs+"\nX: набор · A: мешочек";
                Prim.FitWidth(wristText,.198f);
            }
        }

        void Recenter()
        {
            var p=PlayerRig.I;if(panel==null||p==null||GearOpen)return;
            panel.SetParent(null,true);panel.SetPositionAndRotation(p.Cam.transform.position+p.Cam.transform.forward*HudPanel.Z,p.Cam.transform.rotation);
        }
        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        void Layout()
        {
            if(panel==null)return;
            var e=HudBottom.Extent;
            panel.localScale=Vector3.one*Mathf.Max(.22f,Mathf.Min(1.0f,Mathf.Min((e.x*2-.08f)/W,(e.y*2-.08f)/H)));
        }
        Renderer Quad(string name,float x,float y,float w,float h,Color c,float z)
        { var r=Prim.Quad(name,panel,new Vector3(x,y,z),new Vector2(w,h),c);Prim.Hud(r);Prim.SetOverlayColor(r,c);return r; }
        TextMesh Line(string s,float y,float h,Color c)
        {
            var t=Prim.Text(panel,new Vector3(0,y,-.012f),s,h,c);
            Prim.FitWidth(t,W-.10f);return t;
        }
        void Title(string text)
        {
            string key=view switch { View.Main=>"Main",View.Pause=>"Pause",View.Gear=>"Gear",View.Settings=>"Settings",View.Controls=>"Controls",View.ConfirmNew=>"New",View.ConfirmHome=>"Home",View.ConfirmExit=>"Exit",_=>"" };
            if(!MenuStyle.Title(panel,key,.411f,1.07f,.109f)){var t=Line(text,.421f,.065f,Gold);t.fontStyle=FontStyle.Bold;}
        }
        Entry Row(string s,float y,Action action)=>Button(s,0,y,1.10f,.095f,_=>action(),Brown,.050f);
        Entry Button(string label,float x,float y,float w,float h,Action<HandController> action,Color color,float font)
        {
            Quad("Рамка",x,y,w+.009f,h+.009f,Gold*.55f,.015f);
            var surf=Quad("Кнопка",x,y,w,h,color,.009f);MenuStyle.Texture(surf,"ButtonLeather");
            var t=Prim.Text(panel,new Vector3(x,y,-.001f),label,font,new Color(1f,.94f,.81f));Prim.FitWidth(t,w-.025f);
            var entry=new Entry{Area=new Rect(x-w/2,y-h/2,w,h),Action=action,Surface=surf,Base=color,Highlight=new Color(.47f,.31f,.14f),Label=t};
            entries.Add(entry); return entry;
        }
        void ImmortalityButton(float x,float y,float width,bool mainChoice)
        {
            Entry entry=null;
            entry=Button("",x,y,width,.095f,_=>
            {
                if(mainChoice ? view!=View.Main || !menuOnly : view!=View.Pause || !AllTools || training || menuOnly) return;
                immortalityRequested=!immortalityRequested;
                RefreshImmortality(entry,mainChoice);
            },Brown,mainChoice?.033f:.044f);
            float iconX=mainChoice?x-width*.5f+.045f:x-.30f;
            float iconSize=mainChoice?.064f:.070f;
            entry.Glow=MenuStyle.ShieldIcon(panel,new Vector3(iconX,y,.003f),iconSize*1.30f);
            entry.Icon=MenuStyle.ShieldIcon(panel,new Vector3(iconX,y,-.007f),iconSize);
            entry.Label.transform.localPosition=new Vector3(mainChoice?x+.04f:x+.05f,y,-.012f);
            RefreshImmortality(entry,mainChoice);
        }
        void RefreshImmortality(Entry entry,bool compact)
        {
            bool on=immortalityRequested;
            entry.Label.text=compact?"Бессмертие\n"+(on?"ВКЛ":"ВЫКЛ"):"Бессмертие: "+(on?"ВКЛ":"ВЫКЛ");
            entry.Label.color=on?Gold:new Color(.83f,.83f,.81f);
            Prim.FitWidth(entry.Label,compact?.205f:.71f);
            entry.Base=on?new Color(.38f,.25f,.075f):new Color(.19f,.17f,.145f);
            entry.Highlight=on?new Color(.60f,.39f,.11f):new Color(.37f,.29f,.19f);
            Prim.SetOverlayColor(entry.Surface,entries.IndexOf(entry)==hover?entry.Highlight:entry.Base);
            MenuStyle.ShieldTint(entry.Icon,on);
            entry.Glow.gameObject.SetActive(on);
            if(on)Prim.SetOverlayColor(entry.Glow,new Color(1f,.77f,.20f,.30f));
        }

        static readonly string[] IconKeys={"T01_Spatula","T02_Net","T03_Cleaver","T04_Hammer","T05_Shield"};
        void GearEntry(ToolType type,int index,float x,float y)
        {
            bool available=Hotbar.Available(type,out var note);
            var tool=PlayerRig.I.Tools.TryGetValue(type,out var existing)?existing:null;
            if (available && tool!=null && !tool.IsHome) {available=false;note=tool.Holder!=null?"В руке":"Не в креплении";}
            var entry=Button("",x,y,.34f,.23f,h=>ChooseGear(type,h),available?Brown:new Color(.10f,.09f,.075f),.041f);
            entry.Tool=type;
            entry.Label.transform.localPosition=new Vector3(x,y-.073f,-.015f);
            entry.Label.text=(PlayerRig.I.IsXR?"":(index+1)+": ")+Tools.Name(type);
            Prim.FitWidth(entry.Label,.30f);
            var texture=Resources.Load<Texture2D>("ApprovedToolIcons/"+IconKeys[index]+"_Icon");
            if(texture!=null)
            {
                var icon=Quad("Инструмент",x,y+.027f,.132f,.132f,available?Color.white:new Color(.65f,.65f,.65f,.55f),.001f); entry.Icon=icon;
                var m=new MaterialPropertyBlock(); icon.GetPropertyBlock(m);m.SetTexture("_MainTex",texture);icon.SetPropertyBlock(m);
            }
            entry.Availability=Prim.Text(panel,new Vector3(x,y+.092f,-.015f),"",.031f,Gold);
            var lockRoot=new GameObject("Замок").transform;lockRoot.SetParent(panel,false);
            var body=Quad("Замок корпус",x+.142f,y+.069f,.027f,.023f,Gold,-.020f);body.transform.SetParent(lockRoot,true);
            var shackle1=Quad("Замок дужка",x+.134f,y+.089f,.006f,.020f,Gold,-.020f);shackle1.transform.SetParent(lockRoot,true);
            var shackle2=Quad("Замок дужка",x+.150f,y+.089f,.006f,.020f,Gold,-.020f);shackle2.transform.SetParent(lockRoot,true);
            var top=Quad("Замок дужка",x+.142f,y+.099f,.022f,.005f,Gold,-.020f);top.transform.SetParent(lockRoot,true);
            entry.Lock=lockRoot.gameObject;
            entry.Note=null; RefreshGearCard(entry);
        }
        void RefreshGearCards(){foreach(var e in entries)if(e.Tool.HasValue)RefreshGearCard(e);}
        void RefreshGearCard(Entry e)
        {
            if(!e.Tool.HasValue)return;
            var kind=e.Tool.Value;
            bool available=Hotbar.Available(kind,out string note);
            if(available && PlayerRig.I.Tools.TryGetValue(kind,out var tool) && !tool.IsHome)
            {available=false;note=tool.Holder!=null?"В руке":"Не в креплении";}
            if(e.Note==note&&e.Available==available)return;
            e.Available=available;e.Note=note;
            e.Base=available?Brown:new Color(.10f,.09f,.075f);
            Prim.SetOverlayColor(e.Surface,entries.IndexOf(e)==hover?e.Highlight:e.Base);
            if(e.Icon!=null)Prim.SetOverlayColor(e.Icon,available?Color.white:new Color(.65f,.65f,.65f,.55f));
            e.Availability.text=available?"":note=="не куплен"?"НЕ КУПЛЕН":note;
            Prim.FitWidth(e.Availability,.30f);
            e.Availability.gameObject.SetActive(!available);
            e.Lock.SetActive(!available);
        }
        public static void NotifyTrainingComplete(){if(I!=null&&PauseOpen)I.Show(View.Pause);}
        void StowGear(HandController hand)
        {
            var p=PlayerRig.I;
            if(hand==null&&!p.IsXR)hand=p.Right.HeldTool!=null?p.Right:p.Left;
            var t=hand?.HeldTool;
            if(t==null){Say("Укажи рукой, в которой инструмент");return;}
            if(t.Type==ToolType.Net&&t.GetComponentInChildren<CapturedNetVisual>()!=null)
            {Say("Сначала забери добычу из сачка");return;}
            hand.ForceRelease();Close();
        }
        void ChooseGear(ToolType type, HandController hand)
        {
            if(!GearOpen || !CanOpen || !Tools.InDungeon) return;
            var p=PlayerRig.I;
            if(!Hotbar.Available(type,out var note) || !p.Tools.TryGetValue(type,out var tool))
            {Say("Недоступно: "+note);return;}
            if(hand==null && !p.IsXR)
            {
                hand=type==ToolType.Shield?p.Left:p.Right;
                if(hand.HeldTool==tool){Close();return;}
                if(!tool.IsHome || tool.Holder!=null || tool.Broken) {Say("Инструмент вне крепления");return;}
                if(hand.HeldTool!=null) hand.ForceRelease(); // desktop's chosen tool is safely returned to its holder
            }
            if(hand==null || !hand.CurrentTrackingAvailable || hand.Held!=null || hand.ElixirOut)
            {Say("Нужна свободная рука");return;}
            if(!tool.IsHome || tool.Holder!=null || tool.Broken || !tool.CanGrab(hand))
            {Say("Инструмент уже в руке или вне крепления");return;}
            if(p.IsXR && Tools.InDungeon && !FloorOneReach.ArmClear(RuinsHandPresentation.World,p,hand.transform.position))
            {Say("Убери руку от стены");return;}
            hand.Grab(tool);
            if(hand.HeldTool==tool) Close(); else Say("Не удалось взять инструмент");
        }
        void Say(string s) { if(status!=null)status.text=s; Sfx.Play(SfxId.Warn,panel.position,.4f); }
        void Sub(View next) {parentView=view;Show(next);}
        void Close(bool guard=true)
        {
            if(menuOnly)return;
            bool paused=view!=View.Gear;
            view=View.None;
            if(panel!=null){panel.gameObject.SetActive(false);Destroy(panel.gameObject);panel=null;}
            entries.Clear(); hover=-1;
            if(paused)DTime.Paused=false;
            if(guard)blockFrame=Time.frameCount;
            if(PlayerRig.I!=null && !PlayerRig.I.IsXR)PlayerRig.I.Capture(true);
        }
        void Switch(Destination to)
        {
            if(pending!=Destination.None)return;
            if(to!=Destination.AllTools)immortalityRequested=false;
            pending=to;
            awaitingNeutral=true;
            blockFrame=Time.frameCount;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}